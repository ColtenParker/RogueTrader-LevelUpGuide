using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Items.Components;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.Inventory;
using Kingmaker.Code.UI.MVVM.VM.ShipCustomization;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.GameCommands;
using Kingmaker.GameModes;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UI.Common;
using Warhammer.SpaceCombat.Blueprints.Slots;

namespace LevelUpGuide
{
    /// <summary>Connects the ship lists to the player's voidship. Nothing is said until a style is chosen.</summary>
    public static class ShipAdvisor
    {
        /// <summary>A place on the ship with the game's own slot behind it.</summary>
        public sealed class Slot
        {
            public ShipPlace Place;
            public string Title;
            public ItemSlot Item;
            public ShipComponentSlotType Type;
            /// <summary>Position among the ship's weapons or arsenals, -1 for the other places.</summary>
            public int Index;
        }

        public sealed class Change
        {
            public Slot Slot;
            public string Guid;
            public string Name => ShipAdvisor.Name(Guid);
        }

        public static string Name(string guid) =>
            ResourcesLibrary.TryGetBlueprint<BlueprintItem>(guid)?.Name ?? Main.Gear.ShipItem(guid)?.Name;

        public static GearBuild Style()
        {
            string id = Main.GameId == null ? null : PlayerChoices.Get(Main.Settings.ShipStyles, Main.GameId);
            return id != null && Main.Gear != null && Main.Gear.Ship.Styles.TryGetValue(id, out GearBuild style) ? style : null;
        }

        public static void Choose(string id)
        {
            PlayerChoices.Set(Main.Settings.ShipStyles, Main.GameId, id);
            Main.SaveSettings();
        }

        private static StarshipEntity Ship => Main.GameId == null ? null : Game.Instance.Player.PlayerShip;

        public static List<Slot> Slots()
        {
            var slots = new List<Slot>();
            var hull = Ship?.Hull?.HullSlots;
            if (hull == null)
                return slots;
            var sides = 0;
            for (int i = 0; i < hull.WeaponSlots.Count; i++)
            {
                WeaponSlotType type = hull.WeaponSlots[i].Type;
                if (type == WeaponSlotType.Prow)
                    slots.Add(Make("prow", sides++ == 0 ? "Prow weapon 1" : "Prow weapon 2", hull.WeaponSlots[i], ShipComponentSlotType.Prow1, i, "Prow"));
                else if (type == WeaponSlotType.Dorsal)
                    slots.Add(Make("dorsal", "Dorsal weapon", hull.WeaponSlots[i], ShipComponentSlotType.Dorsal, i, "Dorsal"));
                else if (type == WeaponSlotType.Port)
                    slots.Add(Make("side", "Port weapon", hull.WeaponSlots[i], ShipComponentSlotType.Port, i, "Port"));
                else if (type == WeaponSlotType.Starboard)
                    slots.Add(Make("side", "Starboard weapon", hull.WeaponSlots[i], ShipComponentSlotType.Starboard, i, "Starboard"));
            }
            slots.Add(Make("shield", "Void shield", hull.VoidShieldGenerator, ShipComponentSlotType.VoidShieldGenerator));
            slots.Add(Make("armour", "Armour plating", hull.ArmorPlating, ShipComponentSlotType.ArmorPlating));
            slots.Add(Make("auger", "Augur array", hull.AugerArray, ShipComponentSlotType.AugerArray));
            slots.Add(Make("drive", "Plasma drive", hull.PlasmaDrives, ShipComponentSlotType.PlasmaDrives));
            for (int i = 0; i < hull.Arsenals.Count && i < 2; i++)
                slots.Add(Make($"arsenal{i + 1}", $"Arsenal {i + 1}", hull.Arsenals[i], ShipComponentSlotType.Arsenal, i));
            return slots;
        }

        private static Slot Make(string list, string title, ItemSlot item, ShipComponentSlotType type, int index = -1, string weapon = null) => new Slot
        {
            Title = title, Item = item, Type = type, Index = index,
            Place = new ShipPlace
            {
                List = list, Weapon = weapon, Worn = item.MaybeItem?.Blueprint.AssetGuid,
                Locked = item.Lock || (item.HasItem && !item.CanRemoveItem())
            }
        };

        public static float Score(GearBuild style, string guid) =>
            Main.Gear.ShipItem(guid)?.Stats.Sum(s => s.Value * GearAdvisor.Weight(style, s.Key)) ?? 0f;

        /// <summary>Null when parts can be changed now, else why not.</summary>
        public static string Blocked()
        {
            if (Game.Instance.CurrentMode == GameModeType.SpaceCombat || Game.Instance.Player.IsInCombat || Game.Instance.TurnController.TurnBasedModeActive)
                return "Not during combat.";
            return Ship == null ? "There is no ship to change right now." : null;
        }

        public static List<Change> Plan(GearBuild style, string situation)
        {
            List<Slot> slots = Slots();
            var planner = new ShipPlanner
            {
                Style = style, Situation = situation, Places = slots.Select(s => s.Place).ToList(),
                Item = Main.Gear.ShipItem, Weight = stat => GearAdvisor.Weight(style, stat),
            };
            foreach (ItemEntity item in Game.Instance.Player.Inventory.Items)
            {
                string guid = item.Blueprint.AssetGuid;
                if (item.HoldingSlot != null || Main.Gear.ShipItem(guid) == null || !item.CanBeEquippedBy(Ship))
                    continue;
                planner.Bag[guid] = (planner.Bag.TryGetValue(guid, out int n) ? n : 0) + item.Count;
            }
            string[] target = planner.Plan();
            return slots.Select((s, i) => new Change { Slot = s, Guid = target[i] }).Where(c => c.Guid != c.Slot.Place.Worn).ToList();
        }

        public static void EquipBest(GearBuild style, string situation)
        {
            if (Blocked() != null)
                return;
            var taken = new Dictionary<ItemEntity, int>();
            // Arsenals go last: they change the weapons that are in place by then.
            foreach (Change change in Plan(style, situation).OrderBy(c => c.Slot.Place.IsArsenal))
            {
                ItemEntity item = Game.Instance.Player.Inventory.Items.FirstOrDefault(i => i.HoldingSlot == null
                    && i.Blueprint.AssetGuid == change.Guid && i.Count > (taken.TryGetValue(i, out int n) ? n : 0));
                if (item == null)
                    continue;
                taken[item] = (taken.TryGetValue(item, out int used) ? used : 0) + 1;
                // The same command and slot reference as dropping the part on that place.
                Game.Instance.GameCommandQueue.EquipItem(item, Ship,
                    new ItemSlotRef(EquipSlotType.PrimaryHand, change.Slot.Index, -1, item, item.Collection, change.Slot.Type));
            }
            GearAdvisor.Invalidate();
        }

        /// <summary>What a part means for the ship as it is now.</summary>
        private sealed class Advice
        {
            public GearBuild Style;
            public readonly List<string> Situations = new List<string>();
            public string Note;
            /// <summary>Fits the author's advice, but the author did not name it.</summary>
            public bool Fill;
            public float Score, Worn;
            public bool WornSpecial, Installed;
            /// <summary>Better than a part in place, by the list or by score.</summary>
            public bool BetterListed, BetterScore;
            public string Reason;
        }

        private static Advice Advise(BlueprintItem blueprint)
        {
            GearBuild style = Style();
            GearItem item = Main.Gear?.ShipItem(blueprint?.AssetGuid);
            if (style == null || item == null)
                return null;
            string guid = blueprint.AssetGuid;
            List<Slot> all = Slots(), slots = all.Where(s => s.Place.Takes(item)).ToList();
            if (slots.Count == 0)
                return null;
            var advice = new Advice { Style = style, Score = Score(style, guid) };
            if (!blueprint.GetComponents<EquipmentRestriction>().All(r => r.CanBeEquippedBy(Ship)))
                advice.Reason = "this ship cannot use it";
            else if (!ShipPlanner.Works(item, all.Where(s => s.Place.Weapon != null).Select(s => (s.Place.Weapon, Main.Gear.ShipItem(s.Place.Worn)))))
                advice.Reason = "does nothing without " + Needs(item);
            else if (slots.All(s => s.Place.Locked))
                advice.Reason = "that place cannot be changed now";

            List<string> worn = slots.Select(s => s.Place.Worn).ToList();
            bool arsenal = item.Kind == "ship-arsenal";
            advice.Installed = arsenal ? worn.Contains(guid) : worn.All(g => g == guid);
            foreach (GearSlotList list in style.Bis.Where(b => slots.Any(s => s.Place.List == b.Slot) || (arsenal && b.Slot.StartsWith("arsenal", StringComparison.Ordinal))))
            {
                int rank = list.Items.FindIndex(e => e.Guids.Contains(guid));
                if (rank < 0)
                    continue;
                if (!advice.Situations.Contains(list.Act))
                    advice.Situations.Add(list.Act);
                advice.Note = advice.Note ?? list.Items[rank].Note;
                advice.Fill |= list.Items[rank].Fill;
                // A spare is no find when enough better listed parts are owned already.
                int places = arsenal ? 1 : slots.Count(s => s.Place.List == list.Slot);
                int better = Game.Instance.Player.Inventory.Items
                    .Where(i => list.Items.Take(rank).Any(e => e.Guids.Contains(i.Blueprint.AssetGuid))).Sum(i => i.Count);
                if (better >= places)
                    continue;
                Func<string, bool> asGood = g => g != null && list.Items.Take(rank + 1).Any(e => e.Guids.Contains(g));
                advice.BetterListed |= arsenal ? !worn.Any(asGood) : slots.Any(s => s.Place.List == list.Slot && !asGood(s.Place.Worn));
            }

            // Compared with the weakest part it could replace. A listed part is what the style wants, whatever its score.
            var rivals = slots.Where(s => !s.Place.Locked).Select(s => s.Place.Worn)
                .Select(g => (Guid: g, Score: g == null ? 0f : Score(style, g))).OrderBy(r => r.Guid == null ? 0 : 1).ThenBy(r => r.Score).ToList();
            if (rivals.Count == 0)
                return advice;
            GearItem weakest = Main.Gear.ShipItem(rivals[0].Guid);
            advice.Worn = rivals[0].Score;
            advice.WornSpecial = rivals[0].Guid != null && (weakest == null || (weakest.Special && !weakest.HasBaseStats));
            advice.BetterScore = !(arsenal && advice.Installed) && rivals.Any(r => r.Guid != guid && !Listed(style, r.Guid)
                && GearChoice.Beats(advice.Score, r.Score, r.Guid != null && (Main.Gear.ShipItem(r.Guid)?.Special ?? true),
                    r.Guid == null || (Main.Gear.ShipItem(r.Guid)?.HasBaseStats ?? false)));
            return advice;
        }

        private static bool Listed(GearBuild style, string guid) => guid != null && style.Bis.Any(b => b.Items.Any(e => e.Guids.Contains(guid)));

        private static string Needs(GearItem arsenal)
        {
            string where = arsenal.Slots.Count == 1 ? arsenal.Slots[0].ToLowerInvariant() + " " : "";
            return arsenal.Type == "TorpedoTubes" ? "torpedo tubes" : arsenal.Type == "Lances" ? where + "lances"
                : arsenal.Family == "Impact" ? "kinetic macro-cannons on the sides" : "plasma macro-cannons on the sides";
        }

        private static string Label(Advice a) => (a.Situations.Contains(ShipPlanner.AnyFight) ? "BIS" : "BIS against Aeldari and Drukhari") + (a.Fill ? "*" : "");

        public static GearAdvisor.Mark MarkFor(BlueprintItem blueprint)
        {
            Advice a = Advise(blueprint);
            if (a == null || a.Reason != null || a.Installed)
                return GearAdvisor.Mark.None;
            return a.BetterListed ? GearAdvisor.Mark.Bis : a.BetterScore ? GearAdvisor.Mark.Upgrade : GearAdvisor.Mark.None;
        }

        public static List<string> TooltipLines(BlueprintItem blueprint)
        {
            var lines = new List<string>();
            Advice a = Advise(blueprint);
            if (a == null)
                return lines;
            string score = $"score {a.Score:0.#}";
            if (!a.Installed)
                score += $", installed {a.Worn:0.#}" + (a.Worn > 0.05f ? $" ({(a.Score / a.Worn - 1f) * 100f:+0;-0;0}%)" : "")
                    + (a.WornSpecial ? ", but the installed part's effect is not scored" : "");
            lines.Add($"<b>Voidship ({a.Style.Title})</b>: " + (a.Situations.Count == 0 ? score
                    : $"<b>{Label(a)}</b>" + (string.IsNullOrEmpty(a.Note) ? "" : $" ({a.Note})") + ", " + score)
                + (a.Installed ? ", installed" : "") + (a.Reason == null ? "" : " - " + a.Reason));
            if (a.Fill)
                lines.Add($"<i>* fits {a.Style.Author}'s advice, but not a part he names</i>");
            if (Main.Gear.ShipItem(blueprint.AssetGuid).Special)
                lines.Add("<i>Has a special effect, not scored</i>");
            return lines;
        }

        public static string WhoWants(BlueprintItem blueprint)
        {
            Advice a = Advise(blueprint);
            return a == null || a.Reason != null || a.Installed || !(a.BetterListed || a.BetterScore) ? null
                : $"the voidship ({(a.BetterListed ? Label(a) : "upgrade")})";
        }
    }
}
