using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.PubSubSystem.Core;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry.Feature;

namespace LevelUpGuide
{
    /// <summary>
    /// Selects the guide's pick when an empty slot is opened, the same way a click on it would. Going to the next
    /// slot and confirming the level up stay with the player, and a choice that was already made is never replaced.
    /// </summary>
    internal static class AutoSelect
    {
        // While the window opens, the game can jump to the first open slot twice, and a slot filled in between
        // would make it skip ahead. So wait until it has settled.
        private const int SettleFrames = 3;

        private static readonly AccessTools.FieldRef<RankEntrySelectionVM, List<RankEntryFeatureGroupVM>> s_Groups =
            AccessTools.FieldRefAccess<RankEntrySelectionVM, List<RankEntryFeatureGroupVM>>("m_ShowGroupList");

        private static RankEntrySelectionVM s_Opened;
        private static int s_FramesLeft;

        public static void SlotOpened(RankEntrySelectionVM slot)
        {
            s_Opened = slot;
            s_FramesLeft = SettleFrames;
        }

        /// <summary>Called every frame. Each opening of a slot gets one attempt.</summary>
        public static void Tick()
        {
            if (s_Opened == null || --s_FramesLeft > 0)
                return;
            RankEntrySelectionVM slot = s_Opened;
            s_Opened = null;
            // The game moves on one slot when it asks whether to discard the level up. Leave that slot to the player.
            if (Game.Instance?.RootUiContext?.IsMessageWindowShow == true)
                return;
            if (!Main.Enabled || !Main.Settings.AutoSelect)
                return;

            UnitProgressionVM window = Panel.OpenLevelUp();
            if (window == null || window.CurrentRankEntryItem.Value != slot)
                return; // closed or moved on
            if (slot.CareerPathVM.ReadOnly.Value || slot.SelectionMade || Advisor.HasPendingChoice(slot) || !slot.IsFirstSelectable)
                return;

            Advisor.Invalidate();
            RankEntrySelectionFeatureVM option = s_Groups(slot)?
                .SelectMany(group => group.FeatureList)
                .OfType<RankEntrySelectionFeatureVM>()
                .FirstOrDefault(o => Advisor.IsGuidePick(o) == true
                    && o.FeatureState.Value == RankFeatureState.Selectable && o.CanSelect());
            if (option == null)
                return;
            option.Select();
            EventBus.RaiseEvent(delegate(IRankEntryFocusHandler h) { h.SetFocusOn(option); });
        }
    }

    [HarmonyPatch(typeof(RankEntrySelectionVM), nameof(RankEntrySelectionVM.HandleClick))]
    internal static class SlotOpenedPatch
    {
        private static void Postfix(RankEntrySelectionVM __instance)
        {
            try { AutoSelect.SlotOpened(__instance); }
            catch (Exception e) { Main.Report("slot opened", e); }
        }
    }
}
