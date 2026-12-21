using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.DLC;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry.Feature;
using Kingmaker.UnitLogic.Levelup.Selections.Feature;
using Kingmaker.UnitLogic.Progression.Features;
using Kingmaker.UnitLogic.Progression.Features.Advancements;
using Kingmaker.UnitLogic.Progression.Paths;
using UniRx;
using UnityEngine;

namespace LevelUpGuide
{
    /// <summary>Connects the guide to the game's level up slots. Only reads game state; AutoSelect makes the selection.</summary>
    public static class Advisor
    {
        private static readonly AccessTools.FieldRef<RankEntrySelectionFeatureVM, RankEntrySelectionVM> s_Owner =
            AccessTools.FieldRefAccess<RankEntrySelectionFeatureVM, RankEntrySelectionVM>("Owner");

        private static readonly AccessTools.FieldRef<RankEntrySelectionVM, ReactiveProperty<SelectionStateFeature>> s_State =
            AccessTools.FieldRefAccess<RankEntrySelectionVM, ReactiveProperty<SelectionStateFeature>>("m_SelectionStateFeature");

        // The list is sorted by recommendation, so one slot is asked for many times in the same frame.
        private static readonly Dictionary<RankEntrySelectionVM, Suggestion> s_Cache =
            new Dictionary<RankEntrySelectionVM, Suggestion>();
        private static int s_CacheFrame = -1;

        /// <summary>A companion's build, or the build chosen for the player character in this playthrough.</summary>
        public static Build BuildFor(BaseUnitEntity unit)
        {
            if (unit == null)
                return null;
            // Companions first: some story scenes make a companion the main character for a while.
            return Main.Guide?.ForBlueprint(unit.Blueprint?.AssetGuid) ?? (IsPlayerCharacter(unit) ? Main.PlayerBuild() : null);
        }

        /// <summary>
        /// The player's own character, or the level up screen's copy of it. IsMainCharacter alone is also true for a
        /// companion that a story scene made the main character for a while.
        /// </summary>
        public static bool IsPlayerCharacter(BaseUnitEntity unit)
        {
            if (unit == null || !unit.IsMainCharacter)
                return false;
            BaseUnitEntity original;
            try { original = Game.Instance?.Player?.MainCharacterOriginalEntity; }
            catch (System.NullReferenceException) { return false; } // main menu or character creation: no game yet
            return original != null && (unit == original || unit.CopyOf.Entity == original);
        }

        /// <summary>The archetypes the unit has at least one rank in.</summary>
        public static List<string> CareersOf(BaseUnitEntity unit)
        {
            var guids = new List<string>();
            foreach (var (career, rank) in unit.Progression.AllCareerPaths)
                if (rank > 0)
                    guids.Add(career.AssetGuid);
            return guids;
        }

        /// <summary>Null when the guide has nothing to say about this slot.</summary>
        public static Suggestion SuggestFor(RankEntrySelectionVM slot)
        {
            if (slot == null)
                return null;
            if (s_CacheFrame != Time.frameCount)
            {
                s_Cache.Clear();
                s_CacheFrame = Time.frameCount;
            }
            if (s_Cache.TryGetValue(slot, out Suggestion cached))
                return cached;

            Build build = BuildFor(slot.CareerPathVM?.Unit);
            Suggestion result = build?.Suggest(slot.CareerPathVM.CareerPath.AssetGuid, slot.Rank,
                slot.FeatureGroup.ToString(), pick => CanTake(slot, pick));
            s_Cache[slot] = result;
            return result;
        }

        public static void Invalidate() => s_CacheFrame = -1;

        /// <summary>True, false, or null when the guide has no opinion and the game's own marks should stay.</summary>
        public static bool? IsGuidePick(BaseRankEntryFeatureVM item)
        {
            if (!(item is RankEntrySelectionFeatureVM option))
                return null;
            Suggestion suggestion = SuggestFor(s_Owner(option));
            if (suggestion == null)
                return null;
            return suggestion.Take != null && SameFeature(suggestion.Take, option.Feature);
        }

        /// <summary>
        /// The slot can look empty while it still holds a choice that an earlier change took off the list.
        /// </summary>
        public static bool HasPendingChoice(RankEntrySelectionVM slot) =>
            s_State(slot).Value?.SelectionItem.HasValue == true;

        private static bool CanTake(RankEntrySelectionVM slot, Pick pick)
        {
            SelectionStateFeature state = s_State(slot).Value;
            if (state == null)
                return true; // not being levelled right now: just show the plan
            // Covers a choice already made here too: it stays selectable unless an earlier change made it invalid.
            foreach (FeatureSelectionItem item in state.Items)
                if (SameFeature(pick, item.Feature) && state.CanSelect(item))
                    return true;
            return false;
        }

        /// <summary>
        /// Attributes and skills exist as several blueprints (per archetype and origin) and the game shows one of
        /// them per stat, so those are compared by stat.
        /// </summary>
        private static bool SameFeature(Pick pick, BlueprintFeature feature)
        {
            if (feature == null)
                return false;
            if (feature.AssetGuid == pick.Feature)
                return true;
            return feature is BlueprintStatAdvancement shown
                && Resolve(pick) is BlueprintStatAdvancement wanted
                && shown.Stat == wanted.Stat;
        }

        private static BlueprintFeature Resolve(Pick pick)
        {
            var feature = ResourcesLibrary.TryGetBlueprint<BlueprintFeature>(pick.Feature);
            if (feature == null)
                Main.Warn($"'{pick.Name}' ({pick.Feature}) is not in this version of the game.");
            return feature;
        }

        public static bool NeedsMissingDlc(string career)
        {
            var path = ResourcesLibrary.TryGetBlueprint<BlueprintCareerPath>(career);
            return path != null && !path.IsAvailable;
        }

        /// <summary>False when one of the build's archetypes, or its homeworld or origin, needs a DLC this game does
        /// not have active.</summary>
        public static bool CanPlay(Build build)
        {
            foreach (CareerRef career in build.Careers)
                if (NeedsMissingDlc(career.Guid))
                    return false;
            foreach (string reward in build.Dlc)
                if (ResourcesLibrary.TryGetBlueprint<BlueprintDlcReward>(reward) is BlueprintDlcReward dlc && !dlc.IsActive)
                    return false;
            return true;
        }

        /// <summary>The name in the player's language, or the stored English one.</summary>
        public static string DisplayName(Pick pick)
        {
            BlueprintFeature feature = Resolve(pick);
            if (feature == null)
                return pick.ShortName + " (not in this game version)";
            return feature is BlueprintStatAdvancement || string.IsNullOrEmpty(feature.Name) ? pick.ShortName : feature.Name;
        }
    }
}
