using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace LevelUpGuide
{
    public sealed class Settings : UnityModManager.ModSettings
    {
        public bool MarkPicks = true;
        public bool AutoSelect = true;
        public bool ShowPanel = true;
        public bool PanelCollapsed;
        public float PanelX = 40f;
        public float PanelY = 140f;
        public float PanelScale = 1f;

        public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);
    }

    public static class Main
    {
        public static bool Enabled { get; private set; }
        public static Settings Settings { get; private set; }
        public static GuideData Guide { get; private set; }

        private static UnityModManager.ModEntry s_Entry;
        private static Harmony s_Harmony;
        private static readonly HashSet<string> s_Reported = new HashSet<string>();

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            s_Entry = modEntry;
            Settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
            Guide = GuideData.Parse(File.ReadAllText(Path.Combine(modEntry.Path, "builds.json")));
            modEntry.OnToggle = OnToggle;
            modEntry.OnGUI = OnGUI;
            modEntry.OnSaveGUI = entry => Settings.Save(entry);
            modEntry.Logger.Log($"Loaded {Guide.Builds.Count} builds.");
            return true;
        }

        private static bool OnToggle(UnityModManager.ModEntry modEntry, bool enable)
        {
            if (enable && s_Harmony == null)
            {
                var harmony = new Harmony(modEntry.Info.Id);
                try
                {
                    harmony.PatchAll(Assembly.GetExecutingAssembly());
                }
                catch (Exception)
                {
                    harmony.UnpatchAll(harmony.Id); // never leave the level up screen half patched
                    throw;
                }
                s_Harmony = harmony;
                Panel.Create();
            }
            else if (!enable && s_Harmony != null)
            {
                s_Harmony.UnpatchAll(s_Harmony.Id);
                s_Harmony = null;
                Panel.Remove();
            }
            Enabled = enable;
            return true;
        }

        private static void OnGUI(UnityModManager.ModEntry modEntry)
        {
            Settings.MarkPicks = GUILayout.Toggle(Settings.MarkPicks, " Mark the guide's pick in the level up list");
            Settings.AutoSelect = GUILayout.Toggle(Settings.AutoSelect, " Select the guide's pick for me when I open a slot (you still confirm the level up)");
            Settings.ShowPanel = GUILayout.Toggle(Settings.ShowPanel, " Show the guide panel on the level up screen");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Panel size: {Settings.PanelScale:0.0}x", GUILayout.Width(130));
            Settings.PanelScale = GUILayout.HorizontalSlider(Settings.PanelScale, 0.6f, 2f, GUILayout.Width(200));
            if (GUILayout.Button("Reset panel position", GUILayout.Width(180)))
            {
                var defaults = new Settings();
                Settings.PanelX = defaults.PanelX;
                Settings.PanelY = defaults.PanelY;
                Settings.PanelScale = defaults.PanelScale;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label("Builds for: " + string.Join(", ", Guide.Builds.ConvertAll(b => b.Companion).ToArray()));
        }

        public static void SaveSettings()
        {
            try { Settings.Save(s_Entry); }
            catch (Exception e) { Report("save settings", e); }
        }

        /// <summary>Logs a problem once. The guide must never break the level up screen.</summary>
        public static void Report(string where, Exception e)
        {
            if (s_Reported.Add(where + e.GetType().Name))
                s_Entry?.Logger.LogException(where, e);
        }

        public static void Warn(string message)
        {
            if (s_Reported.Add(message))
                s_Entry?.Logger.Warning(message);
        }
    }
}
