using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.Inventory;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.GameCommands;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UI.Common;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Enums;
using UnityEngine;
using Kingmaker.Code.UI.MVVM.VM.ShipCustomization;

namespace LevelUpGuide
{
    /// <summary>
    /// The panel's two buttons. Items go through the same game commands as a click in the inventory, so the game's own
    /// rules apply. Items worn by other characters are never touched.
    /// </summary>
    public static class GearEquip
    {
        public sealed class Change
        {
            public GearPlace Place;
            public ItemEntity Item;
            /// <summary>Weapon hands are planned by kind of item. A null guid only takes the worn item off.</summary>
            public string Guid;
            public bool IsHand;
            public ItemEntity Removes;

            public string ItemName => !IsHand ? Item.Name
                : Guid == null ? null : ResourcesLibrary.TryGetBlueprint<BlueprintItem>(Guid)?.Name ?? Main.Gear.Item(Guid)?.Name;
        }

        // The game's own rule: some talents and bodies hold two-handed weapons in one hand.
        private static readonly Func<HandSlot, HandSlot, ItemEntity, bool> s_OneHand = (Func<HandSlot, HandSlot, ItemEntity, bool>)
            Delegate.CreateDelegate(typeof(Func<HandSlot, HandSlot, ItemEntity, bool>), AccessTools.Method(typeof(HandSlot), "CanHoldInOneHand"));

        private static bool BothHands(GearPlace place, ItemEntity item) =>
            item is ItemEntityWeapon && place.Slot is HandSlot hand && !s_OneHand(hand, hand, item);

        /// <summary>Null when the buttons can be used, else why not.</summary>
        public static string Blocked(BaseUnitEntity unit)
        {
            if (Game.Instance.Player.IsInCombat || Game.Instance.TurnController.TurnBasedModeActive)
                return "Not during combat.";
            return unit.CanBeControlled() ? null : "This character cannot be changed right now.";
        }

        /// <summary>What "Equip best" would change on this character.</summary>
        public static List<Change> Plan(BaseUnitEntity unit)
        {
            var changes = new List<Change>();
            GearBuild build = GearAdvisor.BuildFor(unit);
            if (build == null)
                return changes;
            string act = GearAdvisor.Act.ToString();
            List<ItemEntity> free = Game.Instance.Player.Inventory.Items
                .Where(i => i.HoldingSlot == null && Main.Gear.Item(i.Blueprint.AssetGuid) != null).ToList();
            var used = new HashSet<ItemEntity>();
            List<GearPlace> places = GearAdvisor.Places(unit);

            foreach (GearPlace place in places.Where(p => !p.List.StartsWith("set", StringComparison.Ordinal) && !p.List.StartsWith("acc", StringComparison.Ordinal)))
                Add(changes, place, Choose(build, place, free, used, build.List(place.List, act)));
            PlanAccessories(build, places.Where(p => p.List.StartsWith("acc", StringComparison.Ordinal)).ToList(), act, free, used, changes);
            PlanWeapons(unit, build, places, act, changes);

            BaseUnitEntity pet = GearAdvisor.PetOf(unit);
            if (pet?.Body?.PetProtocol != null)
            {
                var place = new GearPlace { List = "pet", Title = "Pet", Type = EquipSlotType.PetProtocol, Slot = pet.Body.PetProtocol };
                Add(changes, place, Choose(build, place, free, used, build.List("pet", act), listOnly: true));
            }
            return changes;
        }

        private static void Add(List<Change> changes, GearPlace place, ItemEntity item)
        {
            if (item != null && item != place.Slot.MaybeItem)
                changes.Add(new Change { Place = place, Item = item });
        }

        private static List<GearCandidate<ItemEntity>> Candidates(GearBuild build, GearPlace place, IEnumerable<ItemEntity> free, HashSet<ItemEntity> used)
        {
            var found = free.Where(i => !used.Contains(i) && place.Slot.CanInsertItem(i)).ToList();
            if (place.Slot.HasItem && !used.Contains(place.Slot.Item))
                found.Add(place.Slot.Item);
            return found.Select(i =>
            {
                string guid = i.Blueprint.AssetGuid;
                GearItem item = Main.Gear.Item(guid);
                return new GearCandidate<ItemEntity>
                {
                    Item = i, Guid = guid, Worn = i == place.Slot.MaybeItem, Special = item?.Special ?? true,
                    HasBaseStats = item?.HasBaseStats ?? false, Score = item == null ? 0f : GearAdvisor.Score(build, item) ?? 0f
                };
            }).ToList();
        }

        private static ItemEntity Choose(GearBuild build, GearPlace place, List<ItemEntity> free, HashSet<ItemEntity> used,
            IEnumerable<GearEntry> list, bool listOnly = false)
        {
            if (place.Slot.HasItem && !place.Slot.CanRemoveItem())
                return null;
            var candidates = Candidates(build, place, free, used);
            if (listOnly)
                candidates.ForEach(c => c.Score = 0f);
            ItemEntity chosen = GearChoice.Pick(candidates, list)?.Item;
            if (chosen != null)
                used.Add(chosen);
            return chosen;
        }

        /// <summary>The two accessory places are the same to the game, so a listed item already worn in either one stays put.</summary>
        private static void PlanAccessories(GearBuild build, List<GearPlace> places, string act, List<ItemEntity> free,
            HashSet<ItemEntity> used, List<Change> changes)
        {
            List<GearEntry>[] lists = { build.List("acc1", act).ToList(), build.List("acc2", act).ToList() };
            var open = new List<GearPlace>(places.Where(p => !p.Slot.HasItem || p.Slot.CanRemoveItem()));
            var wanted = new List<ItemEntity>();
            foreach (List<GearEntry> list in lists)
            {
                if (wanted.Count == open.Count)
                    break;
                var pool = open.Select(p => p.Slot.MaybeItem).Where(i => i != null)
                    .Concat(free.Where(i => open.Any(p => p.Slot.CanInsertItem(i)))).Where(i => !used.Contains(i)).ToList();
                ItemEntity item = list.Select(e => pool.FirstOrDefault(i => e.Guids.Contains(i.Blueprint.AssetGuid))).FirstOrDefault(i => i != null);
                if (item == null)
                    continue;
                used.Add(item);
                wanted.Add(item);
            }
            foreach (GearPlace place in open.ToList())
                if (place.Slot.HasItem && wanted.Remove(place.Slot.Item))
                    open.Remove(place);
            // Listed items first take empty places, then the weaker worn item's.
            open = open.OrderBy(p => p.Slot.HasItem).ThenBy(p => p.Slot.HasItem
                ? GearAdvisor.Score(build, Main.Gear.Item(p.Slot.Item.Blueprint.AssetGuid)) ?? 0f : 0f).ToList();
            foreach (ItemEntity item in wanted)
            {
                Add(changes, open[0], item);
                open.RemoveAt(0);
            }
            foreach (GearPlace place in open)
                Add(changes, place, Choose(build, place, free, used, new GearEntry[0]));
        }

        private static readonly string[] s_HandLists = { "set1main", "set1off", "set2main", "set2off" };

        /// <summary>What each hand holds now, and what the planner wants there. Null when the body has no two weapon sets.</summary>
        private static HandPlanner Planner(BaseUnitEntity unit, GearBuild build, List<GearPlace> places, string act)
        {
            GearPlace[] hands = s_HandLists.Select(l => places.FirstOrDefault(p => p.List == l)).ToArray();
            if (hands.Any(h => h.Slot == null))
                return null;
            var samples = new Dictionary<string, ItemEntity>();
            var planner = new HandPlanner
            {
                ShieldMastery = unit.HasMechanicFeature(MechanicsFeatureType.OverrideShieldWeaponSetsPlacement),
                Item = Main.Gear.Item,
                Score = guid => GearAdvisor.Score(build, Main.Gear.Item(guid)) ?? 0f,
            };
            foreach (ItemEntity item in Game.Instance.Player.Inventory.Items)
            {
                string guid = item.Blueprint.AssetGuid, kind = Main.Gear.Item(guid)?.Kind;
                if (item.HoldingSlot != null || (kind != "weapon" && kind != "shield"))
                    continue;
                samples[guid] = item;
                planner.Bag[guid] = (planner.Bag.TryGetValue(guid, out int n) ? n : 0) + item.Count;
            }
            // Without Shield Mastery both sets show the same slot for a shield; count it once, in the first set.
            bool shared = hands[1].Slot == hands[3].Slot;
            for (int i = 0; i < HandPlanner.Hands; i++)
            {
                planner.Lists[i] = build.List(s_HandLists[i], act).ToList();
                ItemEntity worn = i == 3 && shared ? null : hands[i].Slot.MaybeItem;
                planner.Locked[i] = worn != null && !hands[i].Slot.CanRemoveItem();
                planner.Worn[i] = worn?.Blueprint.AssetGuid;
                if (worn != null && !samples.ContainsKey(planner.Worn[i]))
                    samples[planner.Worn[i]] = worn;
            }
            planner.Fits = (hand, guid) => planner.Worn[hand] == guid
                || (samples.TryGetValue(guid, out ItemEntity item) && hands[hand].Slot.CanInsertItem(item));
            planner.BothHands = (hand, guid) => samples.TryGetValue(guid, out ItemEntity item) && BothHands(hands[hand], item);
            return planner;
        }

        private static void PlanWeapons(BaseUnitEntity unit, GearBuild build, List<GearPlace> places, string act, List<Change> changes)
        {
            HandPlanner planner = Planner(unit, build, places, act);
            if (planner == null)
                return;
            string[] target = planner.Plan();
            for (int i = 0; i < HandPlanner.Hands; i++)
                if (target[i] != planner.Worn[i])
                    changes.Add(new Change { Place = places.First(p => p.List == s_HandLists[i]), Guid = target[i], IsHand = true });
        }

        // The second half of an "Equip best": the hands are emptied first and filled once the game has done that, so it
        // never has to move a weapon out of the way itself.
        private static BaseUnitEntity s_Unit;
        private static List<Change> s_Hands;
        private static float s_GiveUpAt;

        /// <summary>Called every frame.</summary>
        public static void Tick()
        {
            if (s_Hands == null)
                return;
            if (Main.GameId == null || s_Unit.IsDisposed)
            {
                s_Hands = null;
                return;
            }
            List<GearPlace> places = GearAdvisor.Places(s_Unit);
            bool waiting = s_Hands.Any(c => c.Removes != null && places.First(p => p.List == c.Place.List).Slot.MaybeItem == c.Removes);
            if (waiting && Time.unscaledTime < s_GiveUpAt)
                return;
            List<Change> hands = s_Hands;
            s_Hands = null;
            var taken = new Dictionary<ItemEntity, int>();
            foreach (Change change in hands.Where(c => c.Guid != null))
            {
                // Looked up now, because an item taken off may have joined a stack of the same item.
                ItemEntity item = Game.Instance.Player.Inventory.Items.FirstOrDefault(i => i.HoldingSlot == null
                    && i.Blueprint.AssetGuid == change.Guid && i.Count > (taken.TryGetValue(i, out int n) ? n : 0));
                if (item == null)
                    continue;
                taken[item] = (taken.TryGetValue(item, out int used) ? used : 0) + 1;
                Game.Instance.GameCommandQueue.EquipItem(item, s_Unit, Ref(change.Place, item));
            }
            GearAdvisor.Invalidate();
        }

        public static int EquipBest(BaseUnitEntity unit)
        {
            if (Blocked(unit) != null || s_Hands != null)
                return 0;
            List<Change> plan = Plan(unit);
            foreach (Change change in plan.Where(c => !c.IsHand))
            {
                if (change.Place.List == "pet")
                    Game.Instance.GameCommandQueue.EquipItem(change.Item, GearAdvisor.PetOf(unit), null);
                else
                    Game.Instance.GameCommandQueue.EquipItem(change.Item, unit, Ref(change.Place, change.Item));
            }
            s_Unit = unit;
            s_Hands = plan.Where(c => c.IsHand).ToList();
            s_GiveUpAt = Time.unscaledTime + 1.5f;
            foreach (Change change in s_Hands)
            {
                change.Removes = change.Place.Slot.MaybeItem;
                if (change.Removes != null)
                    Game.Instance.GameCommandQueue.UnequipItem(unit, Ref(change.Place, change.Removes), null);
            }
            GearAdvisor.Invalidate();
            return plan.Count;
        }

        /// <summary>Takes off armour, weapons and accessories. Quick slots, implants and the pet's gear stay.</summary>
        public static int UnequipAll(BaseUnitEntity unit)
        {
            if (Blocked(unit) != null || s_Hands != null)
                return 0;
            int count = 0;
            foreach (GearPlace place in GearAdvisor.Places(unit))
            {
                if (!place.Slot.HasItem || !place.Slot.CanRemoveItem())
                    continue;
                Game.Instance.GameCommandQueue.UnequipItem(unit, Ref(place, place.Slot.Item), null);
                count++;
            }
            GearAdvisor.Invalidate();
            return count;
        }

        // Slot index -1 marks a place on the character, as in the game's own InventoryHelper.ToSlotRef.
        private static ItemSlotRef Ref(GearPlace place, ItemEntity item) =>
            new ItemSlotRef(place.Type, place.Set, -1, item, item.Collection, ShipComponentSlotType.PlasmaDrives);
    }
}
