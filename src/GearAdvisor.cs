using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Items.Components;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.Inventory;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UnitLogic.Parts;
using UnityEngine;

namespace LevelUpGuide
{
    /// <summary>What one item means for one character.</summary>
    public sealed class GearAdvice
    {
        public BaseUnitEntity Unit;
        public BisMatch Bis;
        public float? Score;
        public float WornScore;
        /// <summary>The worn item has an effect the score leaves out, so the two scores do not settle it.</summary>
        public bool WornSpecial;
        public bool BeatsWorn;
        /// <summary>The character already wears one of these.</summary>
        public bool Wearing;
        public bool CanWear;
        /// <summary>Why it cannot be worn now, and whether that can still change.</summary>
        public string Reason;
        public bool Never;

        public bool IsUpgrade => CanWear && !Wearing && BeatsWorn;
    }

    /// <summary>A place on the character, with the name the gear lists use for it.</summary>
    public struct GearPlace
    {
        public string List;
        public string Title;
        public EquipSlotType Type;
        public int Set;
        public ItemSlot Slot;
    }

    /// <summary>Connects the gear lists to the game's characters and items. Only reads game state.</summary>
    public static class GearAdvisor
    {
        private const float CacheSeconds = 1f;
        private static readonly Dictionary<string, List<GearAdvice>> s_Cache = new Dictionary<string, List<GearAdvice>>();
        private static float s_CacheTime;

        public static void Invalidate() => s_Cache.Clear();

        /// <summary>The story's current act; the game's chapters are numbered the same. The lists end at act 4.</summary>
        public static int Act => Mathf.Clamp(Game.Instance?.Player?.Chapter ?? 1, 1, 4);

        public static GearBuild BuildFor(BaseUnitEntity unit) => Main.Gear?.For(Advisor.BuildFor(unit));

        public static float Weight(GearBuild build, string stat) => WeightEdits.Get(Main.Settings.GearWeights, build, stat);

        public static float? Score(GearBuild build, GearItem item) => build.Score(item, Main.Gear, stat => Weight(build, stat));

        /// <summary>The player's character and every companion recruited, in the party or left on the ship, with a build.</summary>
        public static IEnumerable<BaseUnitEntity> Characters()
        {
            foreach (BaseUnitEntity unit in Game.Instance.Player.AllCharacters)
            {
                if (unit == null || unit.IsPet || unit.IsDisposed)
                    continue;
                CompanionState state = unit.GetCompanionState() ?? CompanionState.None;
                bool here = state == CompanionState.InParty || state == CompanionState.Remote || state == CompanionState.InPartyDetached;
                if ((here || Advisor.IsPlayerCharacter(unit)) && BuildFor(unit) != null)
                    yield return unit;
            }
        }

        public static BaseUnitEntity PetOf(BaseUnitEntity unit) => unit.GetOptional<UnitPartPetOwner>()?.PetUnit;

        public static List<GearPlace> Places(BaseUnitEntity unit)
        {
            var body = unit.Body;
            var places = new List<GearPlace>
            {
                Place("helm", "Helmet", EquipSlotType.Head, body.Head),
                Place("armour", "Armour", EquipSlotType.Armor, body.Armor),
                Place("cloak", "Cloak", EquipSlotType.Shoulders, body.Shoulders),
                Place("neck", "Neck", EquipSlotType.Neck, body.Neck),
                Place("acc1", "Accessory 1", EquipSlotType.Ring1, body.Ring1),
                Place("acc2", "Accessory 2", EquipSlotType.Ring2, body.Ring2),
                Place("gloves", "Gloves", EquipSlotType.Gloves, body.Gloves),
                Place("boots", "Boots", EquipSlotType.Feet, body.Feet),
            };
            for (int i = 0; i < body.HandsEquipmentSets.Count && i < 2; i++)
            {
                places.Add(Place($"set{i + 1}main", $"Weapon set {i + 1}", EquipSlotType.PrimaryHand, body.HandsEquipmentSets[i].PrimaryHand, i));
                places.Add(Place($"set{i + 1}off", $"Weapon set {i + 1}, second", EquipSlotType.SecondaryHand, body.HandsEquipmentSets[i].SecondaryHand, i));
            }
            return places;
        }

        private static GearPlace Place(string list, string title, EquipSlotType type, ItemSlot slot, int set = 0) =>
            new GearPlace { List = list, Title = title, Type = type, Slot = slot, Set = set };

        private static bool Takes(GearPlace place, GearItem item)
        {
            switch (item.Kind)
            {
                case "acc": return place.List.StartsWith("acc", StringComparison.Ordinal);
                case "weapon": return place.List.StartsWith("set", StringComparison.Ordinal);
                case "shield": return place.List.EndsWith("off", StringComparison.Ordinal);
                default: return place.List == item.Kind;
            }
        }

        /// <summary>Everyone the item is on a list for or scored for, best first. Never null.</summary>
        public static List<GearAdvice> Advise(BlueprintItem blueprint)
        {
            if (blueprint == null || Main.Gear == null || Main.GameId == null)
                return new List<GearAdvice>();
            if (Time.unscaledTime - s_CacheTime > CacheSeconds || Time.unscaledTime < s_CacheTime)
            {
                s_Cache.Clear();
                s_CacheTime = Time.unscaledTime;
            }
            string guid = blueprint.AssetGuid;
            if (s_Cache.TryGetValue(guid, out List<GearAdvice> known))
                return known;
            GearItem item = Main.Gear.Item(guid);
            int act = Act;
            List<GearAdvice> all = item == null ? new List<GearAdvice>() : Characters()
                .Select(unit => For(unit, blueprint, guid, item)).Where(a => a != null)
                .OrderByDescending(a => a.Bis == null ? 0 : a.Bis.NowOrLater(act) ? 3 : a.Bis.Acts.Count > 0 ? 2 : 1)
                .ThenByDescending(a => a.IsUpgrade)
                .ThenByDescending(a => (a.Score ?? 0f) - a.WornScore).ToList();
            s_Cache[guid] = all;
            return all;
        }

        private static GearAdvice For(BaseUnitEntity unit, BlueprintItem blueprint, string guid, GearItem item)
        {
            GearBuild build = BuildFor(unit);
            var advice = new GearAdvice { Unit = unit, Bis = build.Match(guid), Score = Score(build, item) };
            if (advice.Bis == null && !(advice.Score > 0f))
                return null;
            BaseUnitEntity wearer = item.Kind == "pet" ? PetOf(unit) : unit;
            if (wearer == null)
                advice.Reason = "needs a pet";
            else
                CheckWearable(wearer, blueprint, Advisor.BuildFor(unit), advice);
            if (item.Kind == "pet" || item.Kind == "augment")
            {
                advice.Wearing = wearer != null && Game.Instance.Player.Inventory.Items
                    .Any(i => i.HoldingSlot?.Owner == wearer && i.Blueprint.AssetGuid == guid);
                return advice;
            }

            List<GearPlace> places = Places(unit).Where(p => Takes(p, item)).ToList();
            if (advice.CanWear && places.All(p => p.Slot.HasItem ? p.Slot.Item.IsNonRemovable : (bool)p.Slot.Lock))
            {
                advice.CanWear = false;
                advice.Never = true;
                advice.Reason = "that slot cannot be changed";
            }
            var worn = places.Where(p => p.Slot.HasItem).Select(p => p.Slot.Item.Blueprint.AssetGuid).ToList();
            advice.Wearing = places.Where(p => p.Slot.HasItem && p.Slot.Item.Blueprint.AssetGuid == guid).Select(p => p.Slot).Distinct().Count() >= build.Copies(guid);
            // Compared with the weakest worn item it could replace. Weapons only compete with weapons of the same range,
            // and a two-handed one has to beat the best of them.
            var rivals = worn.Select(g => Main.Gear.Item(g)).Where(i => i != null)
                .Where(i => item.Kind != "weapon" || (i.Kind == "weapon" && i.Range == item.Range))
                .Select(i => (Item: i, Score: Score(build, i) ?? 0f)).OrderBy(r => r.Score).ToList();
            bool freePlace = item.Kind == "acc" && places.Any(p => !p.Slot.HasItem);
            if (rivals.Count > 0 && !freePlace)
            {
                var rival = item.Kind == "weapon" && (item.TwoHanded || rivals.Any(r => r.Item.TwoHanded)) ? rivals[rivals.Count - 1] : rivals[0];
                advice.WornScore = rival.Score;
                advice.WornSpecial = rival.Item.Special && !rival.Item.HasBaseStats;
            }
            // A worn BIS item of this act is what the build wants; a better score does not make it wrong.
            int act = Act;
            bool wornBis = worn.Count > 0 && !freePlace && worn.All(g => build.Match(g)?.Acts.Contains(act) == true);
            advice.BeatsWorn = advice.Score.HasValue && !wornBis
                && GearChoice.Beats(advice.Score.Value, advice.WornScore, advice.WornSpecial, item.HasBaseStats);
            return advice;
        }

        private static void CheckWearable(BaseUnitEntity unit, BlueprintItem blueprint, Build build, GearAdvice advice)
        {
            var reasons = new List<string>();
            foreach (EquipmentRestriction restriction in blueprint.GetComponents<EquipmentRestriction>())
            {
                if (restriction.CanBeEquippedBy(unit))
                    continue;
                if (restriction is EquipmentRestrictionStat stat)
                    reasons.Add($"needs {StatName(stat)} {stat.MinValue}");
                else if (restriction is EquipmentRestrictionHasFacts facts && !facts.Inverted)
                {
                    List<BlueprintUnitFact> missing = facts.Facts.Where(f => f != null && !unit.Facts.Contains(f)).ToList();
                    Pick pick = build?.Picks.FirstOrDefault(p => missing.Any(f => f.AssetGuid == p.Feature));
                    if (pick != null)
                        reasons.Add($"needs {Advisor.DisplayName(pick)}, which the build takes at level {pick.Level}");
                    else
                    {
                        string[] names = missing.Select(f => f.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(3).ToArray();
                        reasons.Add(names.Length == 0 ? "not for this character" : "needs " + string.Join(facts.All ? " and " : " or ", names));
                        // Convictions and proficiencies can still be earned, but no level of this build brings them.
                        advice.Never = true;
                    }
                }
                else
                {
                    reasons.Add("not for this character");
                    advice.Never = true;
                }
            }
            advice.CanWear = reasons.Count == 0;
            advice.Reason = string.Join("; ", reasons.Distinct().ToArray());
        }

        private static string StatName(EquipmentRestrictionStat restriction)
        {
            string name = restriction.Stat.ToString();
            foreach (string prefix in new[] { "Warhammer", "Skill" })
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                    name = name.Substring(prefix.Length);
            return System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
        }

        public enum Mark { None, Upgrade, Bis }

        /// <summary>The mark on the item's icon: only for items someone can wear now and does not have yet.</summary>
        public static Mark MarkFor(BlueprintItem blueprint)
        {
            if (Main.Gear?.ShipItem(blueprint?.AssetGuid) != null)
                return ShipAdvisor.MarkFor(blueprint);
            int act = Act;
            Mark mark = Mark.None;
            foreach (GearAdvice a in Advise(blueprint))
            {
                if (!a.CanWear || a.Wearing)
                    continue;
                if (a.Bis != null && a.Bis.NowOrLater(act))
                    return Mark.Bis;
                if (a.IsUpgrade || (a.Bis != null && a.Bis.Alternative))
                    mark = Mark.Upgrade;
            }
            return mark;
        }

        /// <summary>One tooltip line per character, BIS first.</summary>
        public static List<string> TooltipLines(BlueprintItem blueprint)
        {
            const int Most = 6;
            if (Main.Gear?.ShipItem(blueprint?.AssetGuid) != null)
                return ShipAdvisor.TooltipLines(blueprint);
            GearItem item = Main.Gear?.Item(blueprint?.AssetGuid);
            var lines = new List<string>();
            if (item == null)
                return lines;
            List<GearAdvice> shown = Advise(blueprint).Where(a => a.Bis != null
                || (!a.Wearing && a.CanWear && a.Score > a.WornScore + 0.01f)
                || (!a.CanWear && !a.Never && a.BeatsWorn)).ToList();
            foreach (GearAdvice a in shown.Take(Most))
                lines.Add(Line(a));
            if (shown.Count > Most)
                lines.Add($"and {shown.Count - Most} more");
            if (item.Special && shown.Any(a => a.Bis == null))
                lines.Add("<i>Has a special effect, not scored</i>");
            return lines;
        }

        private static string Line(GearAdvice a)
        {
            string text = $"<b>{a.Unit.CharacterName}</b>: ";
            if (a.Bis != null)
                text += $"<b>{a.Bis.Label}</b>" + (string.IsNullOrEmpty(a.Bis.Note) ? "" : $" ({a.Bis.Note})") + (a.Wearing ? ", worn" : "");
            else
            {
                text += $"score {a.Score:0.#}, worn {a.WornScore:0.#}";
                if (a.WornScore > 0.05f)
                    text += $" ({(a.Score.Value / a.WornScore - 1f) * 100f:+0}%)";
                if (!a.BeatsWorn && a.WornSpecial)
                    text += ", but the worn item's effect is not scored";
            }
            return a.CanWear || a.Wearing ? text : text + $" - {a.Reason}";
        }

        /// <summary>"Argenta (BIS Act 2), Jae (upgrade)", or null when nobody gains from the item now or later.</summary>
        public static string WhoWants(BlueprintItem blueprint)
        {
            if (Main.Gear?.ShipItem(blueprint?.AssetGuid) != null)
                return ShipAdvisor.WhoWants(blueprint);
            int act = Act;
            string[] who = Advise(blueprint).Where(a => !a.Wearing
                    && ((a.Bis != null && a.Bis.NowOrLater(act)) || a.IsUpgrade))
                .Take(3).Select(a => $"{a.Unit.CharacterName} ({(a.Bis != null && a.Bis.NowOrLater(act) ? a.Bis.Label : "upgrade")})").ToArray();
            return who.Length == 0 ? null : string.Join(", ", who);
        }
    }
}
