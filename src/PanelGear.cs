using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Code.UI.MVVM;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using UnityEngine;

namespace LevelUpGuide
{
    /// <summary>The gear plan on the inventory screen: what the build wants per slot and act, and what is at hand.</summary>
    public sealed partial class Panel
    {
        private sealed class GearRow
        {
            public string Title;
            public string Worn;
            public readonly List<(string Text, bool AtHand)> Wanted = new List<(string, bool)>();
            public string Change;
        }

        private static readonly string[] s_Augments = { "optical", "somatic", "cortical", "sinistral", "dextral", "musculoskeletal" };

        private readonly List<GearRow> m_GearRows = new List<GearRow>();
        private BaseUnitEntity m_GearUnit;
        private string m_GearAct; // null follows the story
        private string m_GearShownAct;
        private float m_GearBuiltAt = -10f;
        private bool m_GearWeights;
        private int m_GearChanges;
        private Vector2 m_GearScroll;

        /// <summary>The character on the inventory screen, or null when it is closed.</summary>
        private static BaseUnitEntity InventoryUnit()
        {
            if (Main.GameId == null || Main.Gear == null || RootUIContext.Instance?.IsInventoryShow != true)
                return null;
            BaseUnitEntity unit = Game.Instance.SelectionCharacter?.SelectedUnitInUI?.Value;
            return unit != null && unit.IsPet ? unit.Master : unit;
        }

        private bool DrawGear()
        {
            if (!Main.Settings.GearPanel)
                return false;
            BaseUnitEntity unit = InventoryUnit();
            GearBuild build = unit == null ? null : GearAdvisor.BuildFor(unit);
            if (build == null)
                return false;
            // Unity lays the window out and draws it in separate passes, which must see the same rows.
            if (Event.current.type == EventType.Layout && (unit != m_GearUnit || Time.unscaledTime - m_GearBuiltAt > 1f))
                CollectGear(unit, build);
            if (unit == m_GearUnit)
                DrawWindow(screenHeight => DrawGearContent(unit, build, screenHeight), true);
            return true;
        }

        private void CollectGear(BaseUnitEntity unit, GearBuild build)
        {
            if (unit != m_GearUnit)
            {
                m_GearScroll = Vector2.zero;
                m_GearAct = null;
            }
            m_GearUnit = unit;
            m_GearBuiltAt = Time.unscaledTime;
            m_GearShownAct = m_GearAct ?? GearAdvisor.Act.ToString();
            m_GearRows.Clear();
            if (Main.Settings.GearPanelCollapsed)
                return;
            List<ItemEntity> owned = Game.Instance.Player.Inventory.Items.ToList();
            List<GearEquip.Change> plan = GearEquip.Plan(unit);
            m_GearChanges = plan.Count;
            foreach (GearPlace place in GearAdvisor.Places(unit))
            {
                GearEquip.Change change = plan.FirstOrDefault(c => c.Place.List == place.List);
                AddGearRow(unit, build, place.List, place.Title, place.Slot.MaybeItem?.Name,
                    change == null ? null : change.ItemName == null ? "Equip best takes this off" : "Equip best puts on: " + change.ItemName, owned,
                    showEmpty: !place.List.EndsWith("off", StringComparison.Ordinal));
            }
            BaseUnitEntity pet = GearAdvisor.PetOf(unit);
            AddGearRow(unit, build, "pet", "Pet", pet?.Body?.PetProtocol?.MaybeItem?.Name,
                plan.Where(c => c.Place.List == "pet").Select(c => "Equip best puts on: " + c.ItemName).FirstOrDefault(), owned, false);
            foreach (string augment in s_Augments)
                AddGearRow(unit, build, augment, char.ToUpperInvariant(augment[0]) + augment.Substring(1) + " implant", null, null, owned, false);
        }

        private void AddGearRow(BaseUnitEntity unit, GearBuild build, string slot, string title, string worn, string change,
            List<ItemEntity> owned, bool showEmpty)
        {
            // The sheet has one list of implants for all acts.
            string act = s_Augments.Contains(slot) ? "alt" : m_GearShownAct;
            var row = new GearRow { Title = title, Worn = worn, Change = change };
            foreach (GearEntry entry in build.List(slot, act))
            {
                BlueprintItem blueprint = entry.Guids.Select(g => ResourcesLibrary.TryGetBlueprint<BlueprintItem>(g)).FirstOrDefault(b => b != null);
                string name = blueprint == null || string.IsNullOrEmpty(blueprint.Name) ? entry.Name : blueprint.Name;
                List<ItemEntity> have = owned.Where(i => entry.Guids.Contains(i.Blueprint.AssetGuid)).ToList();
                bool wearing = have.Any(i => i.HoldingSlot?.Owner == unit || (i.HoldingSlot?.Owner as BaseUnitEntity)?.Master == unit);
                bool free = have.Any(i => i.HoldingSlot == null);
                string other = have.Select(i => i.HoldingSlot?.Owner as BaseUnitEntity).FirstOrDefault(u => u != null)?.CharacterName;
                string state = entry.Guids.Count == 0 ? "" : wearing ? "worn" : free ? "in inventory" : other != null ? "worn by " + other : "not found";
                string text = name + (entry.Fill ? "*" : "") + (state == "" ? "" : $"  [{state}]");
                if (free && !wearing && blueprint != null)
                {
                    GearAdvice advice = GearAdvisor.Advise(blueprint).FirstOrDefault(a => a.Unit == unit);
                    if (advice != null && !advice.CanWear)
                        text += " " + advice.Reason;
                }
                if (!string.IsNullOrEmpty(entry.Note))
                    text += $" ({entry.Note})";
                row.Wanted.Add((text, wearing || free));
            }
            if (showEmpty || row.Wanted.Count > 0 || worn != null || change != null)
                m_GearRows.Add(row);
        }

        private void DrawGearContent(BaseUnitEntity unit, GearBuild build, float screenHeight)
        {
            DrawTitle("Gear: " + unit.CharacterName, () =>
            {
                if (GUILayout.Button(m_GearWeights ? "Gear plan" : "Stat weights", m_Button))
                    m_GearWeights = !m_GearWeights;
            }, true);
            if (Main.Settings.GearPanelCollapsed)
                return;
            if (m_GearWeights)
                DrawGearWeights(build, screenHeight);
            else
                DrawGearPlan(unit, build, screenHeight);
        }

        private void DrawGearPlan(BaseUnitEntity unit, GearBuild build, float screenHeight)
        {
            GUILayout.BeginHorizontal();
            foreach (string act in new[] { "1", "2", "3", "4", "alt" })
            {
                string label = act == "alt" ? "Alternatives" : "Act " + act;
                if (GUILayout.Button((act == m_GearShownAct ? "> " : "") + label, m_Button))
                {
                    m_GearAct = act;
                    m_GearBuiltAt = -10f;
                }
            }
            GUILayout.EndHorizontal();

            m_GearScroll = GUILayout.BeginScrollView(m_GearScroll, GUILayout.Height(Mathf.Min(560f, screenHeight * 0.55f)));
            foreach (GearRow row in m_GearRows)
            {
                GUILayout.Label(row.Title + (row.Worn == null ? "" : ": " + row.Worn), m_Title);
                foreach (var wanted in row.Wanted)
                    GUILayout.Label("   " + wanted.Text, wanted.AtHand ? m_Text : m_Dim);
                if (row.Wanted.Count == 0)
                    GUILayout.Label("   nothing listed for this act", m_Dim);
                if (row.Change != null)
                    GUILayout.Label("   " + row.Change, m_Text);
            }
            GUILayout.EndScrollView();

            string blocked = GearEquip.Blocked(unit);
            if (blocked != null)
                GUILayout.Label(blocked, m_Dim);
            else
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = m_GearChanges > 0;
                if (GUILayout.Button(m_GearChanges > 0 ? $"Equip best ({m_GearChanges})" : "Best gear is on", m_Button))
                {
                    GearEquip.EquipBest(unit);
                    m_GearBuiltAt = Time.unscaledTime - 0.7f; // the game puts the items on in its next step
                }
                GUI.enabled = true;
                if (GUILayout.Button("Unequip all", m_Button))
                {
                    GearEquip.UnequipAll(unit);
                    m_GearBuiltAt = Time.unscaledTime - 0.7f;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"List: {build.Author}, {build.Source}", m_Dim);
            if (!string.IsNullOrEmpty(build.Fill))
                GUILayout.Label("* not from the build's author, filled from " + build.Fill, m_Dim);
        }

        private void DrawGearWeights(GearBuild build, float screenHeight)
        {
            GUILayout.Label("Points an item gets per 1 of each stat. They rank items that are not on the list.", m_Dim);
            List<string> edits = Main.Settings.GearWeights;
            m_GearScroll = GUILayout.BeginScrollView(m_GearScroll, GUILayout.Height(Mathf.Min(560f, screenHeight * 0.55f)));
            foreach (string stat in build.Weights.Keys)
            {
                float value = WeightEdits.Get(edits, build, stat), step = value >= 5f ? 1f : value >= 1f ? 0.25f : 0.05f;
                bool edited = Math.Abs(value - build.Weights[stat]) > 0.001f;
                GUILayout.BeginHorizontal();
                GUILayout.Label(StatTitle(stat) + (edited ? $"  (was {build.Weights[stat]:0.##})" : ""), edited ? m_Text : m_Dim);
                GUILayout.FlexibleSpace();
                float now = value;
                if (GUILayout.Button("-", m_Button, GUILayout.Width(28f)))
                    now = value - step;
                GUILayout.Label(value.ToString("0.##"), m_Text, GUILayout.Width(44f));
                if (GUILayout.Button("+", m_Button, GUILayout.Width(28f)))
                    now = value + step;
                GUILayout.EndHorizontal();
                if (now != value)
                {
                    WeightEdits.Set(edits, build, stat, now);
                    WeightsChanged();
                }
            }
            GUILayout.EndScrollView();
            GUI.enabled = WeightEdits.Any(edits, build);
            if (GUILayout.Button("Reset the weights", m_Button))
            {
                WeightEdits.Reset(edits, build);
                WeightsChanged();
            }
            GUI.enabled = true;
        }

        private void WeightsChanged()
        {
            GearAdvisor.Invalidate();
            m_GearBuiltAt = m_ShipBuiltAt = -10f;
            Main.SaveSettings();
        }

        private static readonly Dictionary<string, string> s_StatTitles = new Dictionary<string, string>
        {
            { "WS", "Weapon Skill" }, { "BS", "Ballistic Skill" }, { "STR", "Strength" }, { "TGH", "Toughness" }, { "AGI", "Agility" },
            { "INT", "Intelligence" }, { "PER", "Perception" }, { "WIL", "Willpower" }, { "FEL", "Fellowship" },
            { "Armour", "Armour %" }, { "Dodge", "Dodge %" }, { "DodgePenalty", "Armour's dodge penalty %" }, { "Parry", "Parry %" },
            { "Block", "Block %" }, { "MP", "Movement points" }, { "AP", "Action points" }, { "HitChance", "Hit chance %" },
            { "CritChance", "Critical chance %" }, { "CritDamage", "Critical damage %" }, { "DamagePercent", "Damage %" },
            { "Penetration", "Armour penetration %" }, { "WeaponDamage", "Weapon: average damage" },
            { "WeaponPenetration", "Weapon: penetration" }, { "RateOfFire", "Weapon: each extra shot" }, { "PsyRating", "Psy Rating" },
            { "TechUse", "Tech-Use" }, { "LoreXenos", "Lore (Xenos)" }, { "LoreWarp", "Lore (Warp)" }, { "LoreImperium", "Lore (Imperium)" },
            { "MacroDamage", "Macro-cannons: damage per salvo" }, { "MacroHit", "Macro-cannons: damage per shot" },
            { "MacroRange", "Macro-cannons: range" }, { "LanceDamage", "Lances: damage" }, { "LanceRange", "Lances: range" },
            { "WideArc", "Lances: wide firing arc" }, { "TorpedoDamage", "Torpedoes: damage per launch" },
            { "ShieldFore", "Shield, front" }, { "ShieldSides", "Shield, sides" }, { "ShieldAft", "Shield, rear" },
            { "ShieldBlast", "Shield: extra against blast" }, { "ShieldKinetic", "Shield: extra against kinetic" },
            { "ShieldRam", "Shield kept when ramming" }, { "ArmourFore", "Plating, front" }, { "ArmourSides", "Plating, sides" },
            { "ArmourAft", "Plating, rear" }, { "Evasion", "Evasion %" }, { "TurnDistance", "Shorter distance between turns" },
            { "RamSpeed", "Extra movement when ramming" }, { "Hull", "Hull integrity" }, { "ShieldPercent", "Shield strength %" },
            { "LanceDamagePercent", "Lance damage %" }, { "AttackCraft", "Arsenal: attack craft" },
            { "LanceMode", "Arsenal: lance firing mode" }, { "MacroMode", "Arsenal: macro-cannon firing mode" }
        };

        private static string StatTitle(string stat) => s_StatTitles.TryGetValue(stat, out string title) ? title : stat;
    }
}
