using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Code.UI.MVVM;
using UnityEngine;

namespace LevelUpGuide
{
    /// <summary>The gear plan on the voidship screen: choose a style, see its parts per place, install the best at hand.</summary>
    public sealed partial class Panel
    {
        private sealed class ShipRow
        {
            public string Title;
            public readonly List<(string Text, bool AtHand)> Wanted = new List<(string, bool)>();
            public string Change;
        }

        private readonly List<ShipRow> m_ShipRows = new List<ShipRow>();
        private GearBuild m_ShipStyle;
        private string m_ShipSituation = ShipPlanner.AnyFight;
        private float m_ShipBuiltAt = -10f;
        private int m_ShipChanges;
        private string m_ShipBlocked;
        private bool m_ShipChoosing;
        private bool m_ShipWeights;

        private bool DrawShip()
        {
            if (!Main.Settings.GearPanel || Main.GameId == null || Main.Gear == null || Main.Gear.Ship.Styles.Count == 0
                || RootUIContext.Instance?.IsShipInventoryShown != true)
            {
                m_ShipChoosing = false;
                return false;
            }
            // Unity lays the window out and draws it in separate passes, which must see the same rows.
            if (Event.current.type == EventType.Layout)
            {
                GearBuild style = ShipAdvisor.Style();
                if (style != m_ShipStyle || Time.unscaledTime - m_ShipBuiltAt > 1f)
                    CollectShip(style);
            }
            DrawWindow(DrawShipContent, true);
            return true;
        }

        private void CollectShip(GearBuild style)
        {
            m_ShipStyle = style;
            m_ShipBuiltAt = Time.unscaledTime;
            m_ShipRows.Clear();
            m_ShipChanges = 0;
            if (style == null || Main.Settings.GearPanelCollapsed)
                return;
            m_ShipBlocked = ShipAdvisor.Blocked();
            List<ShipAdvisor.Slot> slots = ShipAdvisor.Slots();
            List<ShipAdvisor.Change> plan = ShipAdvisor.Plan(style, m_ShipSituation);
            m_ShipChanges = plan.Count;
            var free = new HashSet<string>(Game.Instance.Player.Inventory.Items.Where(i => i.HoldingSlot == null).Select(i => i.Blueprint.AssetGuid));
            foreach (ShipAdvisor.Slot slot in slots)
            {
                string worn = slot.Place.Worn;
                var row = new ShipRow
                {
                    Title = slot.Title + ": " + (worn == null ? "empty" : $"{slot.Item.MaybeItem.Name} ({ShipAdvisor.Score(style, worn):0.#})"),
                    Change = plan.Where(c => c.Slot.Title == slot.Title)
                        .Select(c => $"Equip best installs: {c.Name} ({ShipAdvisor.Score(style, c.Guid):0.#})").FirstOrDefault()
                };
                foreach (GearEntry entry in ShipPlanner.ListFor(style, slot.Place.List, m_ShipSituation))
                {
                    bool installed = slots.Any(s => (s == slot || (s.Place.IsArsenal && slot.Place.IsArsenal)) && entry.Guids.Contains(s.Place.Worn));
                    bool have = entry.Guids.Any(free.Contains);
                    row.Wanted.Add((ShipAdvisor.Name(entry.Guids[0]) + (entry.Fill ? "*" : "") + (installed ? "  [installed]" : have ? "  [in inventory]" : "")
                        + (string.IsNullOrEmpty(entry.Note) ? "" : $" ({entry.Note})"), installed || have));
                }
                m_ShipRows.Add(row);
            }
        }

        private void DrawShipContent(float screenHeight)
        {
            GearBuild style = m_ShipStyle;
            bool choosing = style == null || m_ShipChoosing;
            DrawTitle(choosing ? "Choose a ship style" : "Voidship: " + style.Title, () =>
            {
                if (choosing)
                    return;
                if (GUILayout.Button("Change", m_Button))
                    m_ShipChoosing = true;
                if (GUILayout.Button(m_ShipWeights ? "Gear plan" : "Stat weights", m_Button))
                    m_ShipWeights = !m_ShipWeights;
            }, true);
            if (Main.Settings.GearPanelCollapsed)
                return;
            if (choosing)
                DrawShipStyles();
            else if (m_ShipWeights)
                DrawGearWeights(style, screenHeight);
            else
                DrawShipPlan(style, screenHeight);
        }

        private void DrawShipStyles()
        {
            foreach (var pair in Main.Gear.Ship.Styles)
            {
                if (GUILayout.Button((pair.Value == m_ShipStyle ? "> " : "") + pair.Value.Title, m_Button))
                {
                    ShipAdvisor.Choose(pair.Key);
                    m_ShipChoosing = false;
                    m_ShipBuiltAt = -10f;
                }
                GUILayout.Label(pair.Value.About, m_Dim);
            }
            GUILayout.Label("The choice is kept for this playthrough. Ship parts are marked and scored for it.", m_Dim);
        }

        private void DrawShipPlan(GearBuild style, float screenHeight)
        {
            GUILayout.BeginHorizontal();
            foreach (var (id, label) in new[] { (ShipPlanner.AnyFight, "Most fights"), (ShipPlanner.Aeldari, "Aeldari and Drukhari") })
                if (GUILayout.Button((id == m_ShipSituation ? "> " : "") + label, m_Button))
                {
                    m_ShipSituation = id;
                    m_ShipBuiltAt = -10f;
                }
            GUILayout.EndHorizontal();

            m_GearScroll = GUILayout.BeginScrollView(m_GearScroll, GUILayout.Height(Mathf.Min(560f, screenHeight * 0.55f)));
            foreach (ShipRow row in m_ShipRows)
            {
                GUILayout.Label(row.Title, m_Title);
                foreach (var wanted in row.Wanted)
                    GUILayout.Label("   " + wanted.Text, wanted.AtHand ? m_Text : m_Dim);
                if (row.Change != null)
                    GUILayout.Label("   " + row.Change, m_Text);
            }
            GUILayout.EndScrollView();

            if (m_ShipBlocked != null)
                GUILayout.Label(m_ShipBlocked, m_Dim);
            else
            {
                GUI.enabled = m_ShipChanges > 0;
                if (GUILayout.Button(m_ShipChanges > 0 ? $"Equip best ({m_ShipChanges})" : "Best parts are installed", m_Button))
                {
                    ShipAdvisor.EquipBest(style, m_ShipSituation);
                    m_ShipChanges = 0; // a second click before that would work from the old state
                    m_ShipBuiltAt = Time.unscaledTime - 0.5f; // the game installs the parts in its next step
                }
                GUI.enabled = true;
            }
            GUILayout.Label($"Listed parts: {style.Author}, {style.Source}. Places without a list, and the numbers, go by this mod's score.", m_Dim);
            GUILayout.Label("* fits his advice, but not a part he names", m_Dim);
        }
    }
}
