using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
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
        public bool GearTooltip = true;
        public bool GearMarks = true;
        public bool GearAlerts = true;
        public bool GearPanel = true;
        // Starts as a small "Gear" bar, so it does not cover the inventory until it is wanted.
        public bool GearPanelCollapsed = true;
        public float GearPanelX = 40f;
        public float GearPanelY = 140f;
        /// <summary>Stat weights the player changed, see WeightEdits.</summary>
        public List<string> GearWeights = new List<string>();
        /// <summary>The player character build of each playthrough, see PlayerChoices.</summary>
        public List<string> PlayerBuilds = new List<string>();
        /// <summary>The voidship style of each playthrough, see PlayerChoices.</summary>
        public List<string> ShipStyles = new List<string>();

        public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);
    }

    public static class Main
    {
        public static bool Enabled { get; private set; }
        public static Settings Settings { get; private set; }
        public static GuideData Guide { get; private set; }
        /// <summary>Null when gear.json could not be read: the level up guide works without it.</summary>
        public static GearData Gear { get; private set; }

        private static UnityModManager.ModEntry s_Entry;
        private static Harmony s_Harmony;
        private static readonly HashSet<string> s_Reported = new HashSet<string>();

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            s_Entry = modEntry;
            Settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
            Guide = GuideData.Parse(File.ReadAllText(Path.Combine(modEntry.Path, "builds.json")));
            try { Gear = GearData.Parse(File.ReadAllText(Path.Combine(modEntry.Path, "gear.json"))); }
            catch (Exception e) { Report("gear.json", e); }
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
                GearAlerts.Create();
            }
            else if (!enable && s_Harmony != null)
            {
                s_Harmony.UnpatchAll(s_Harmony.Id);
                s_Harmony = null;
                Panel.Remove();
                GearAlerts.Remove();
                ForgetPendingBuild(); // the patches that would end character creation properly are gone
            }
            Enabled = enable;
            return true;
        }

        /// <summary>The playthrough loaded now, or null on the main menu.</summary>
        public static string GameId
        {
            get
            {
                if (!Game.HasInstance) // Game.Instance would create a game
                    return null;
                try { return Game.Instance.Player?.GameId; }
                catch (NullReferenceException) { return null; } // the game has no state yet
            }
        }

        private static List<Build> s_Playable;
        private static int s_PlayableFrame = -1;

        /// <summary>The player builds this game can use: builds whose archetypes need a DLC the player does not have
        /// are left out. Worked out at most once a frame.</summary>
        public static List<Build> PlayableBuilds()
        {
            if (s_Playable == null || s_PlayableFrame != Time.frameCount)
            {
                s_Playable = Guide == null ? new List<Build>() : Guide.PlayerBuilds.Where(Advisor.CanPlay).ToList();
                s_PlayableFrame = Time.frameCount;
            }
            return s_Playable;
        }

        public static Build PlayerBuild() => Guide?.ForPlayer(PlayerChoices.Get(Settings.PlayerBuilds, GameId));

        /// <summary>The player chose "No build" for this playthrough: the level up panel leaves the character alone.</summary>
        public static bool PlayerBuildDeclined() =>
            PlayerChoices.Get(Settings.PlayerBuilds, GameId) == PlayerChoices.NoBuild;

        /// <summary>null means "No build", which is remembered so the panel stops offering builds.</summary>
        public static void ChoosePlayerBuild(Build build)
        {
            PlayerChoices.Set(Settings.PlayerBuilds, GameId, build?.PlayerId ?? PlayerChoices.NoBuild);
            Advisor.Invalidate();
            SaveSettings();
        }

        // The build chosen in character creation, before the new game has an id. Kept in memory only, so a crash or
        // a closed game never carries it to another playthrough.
        private static string s_PendingBuild;
        private static bool s_CharGenCompleted;

        public static Build PendingBuild() => Guide?.ForPlayer(s_PendingBuild);

        public static void ChooseForNewGame(Build build) => s_PendingBuild = build?.PlayerId;

        /// <summary>Character creation opened or closed without starting the game: forget its choice.</summary>
        public static void ForgetPendingBuild()
        {
            s_PendingBuild = null;
            s_CharGenCompleted = false;
        }

        /// <summary>The player confirmed character creation; the new game is about to start.</summary>
        public static void CharGenCompleted(bool completed = true) => s_CharGenCompleted = completed;

        public static bool IsCharGenCompleted => s_CharGenCompleted;

        /// <summary>
        /// Called when a new game has created its id. Only a game started from a completed character creation takes
        /// the build chosen there; either way the choice is used up.
        /// </summary>
        public static void ApplyPendingBuild()
        {
            string pending = s_CharGenCompleted ? s_PendingBuild : null, gameId = GameId;
            ForgetPendingBuild();
            if (string.IsNullOrEmpty(pending) || gameId == null)
                return;
            PlayerChoices.Set(Settings.PlayerBuilds, gameId, pending);
            Advisor.Invalidate();
            SaveSettings();
        }

        /// <summary>The player character build list in the mod manager window. The level up panel offers the same.</summary>
        private static void PlayerBuildGUI()
        {
            GUILayout.Space(10);
            GUILayout.Label("<b>Player character build</b> (for the playthrough that is loaded now)");
            BaseUnitEntity hero = null;
            if (GameId != null)
                try { hero = Game.Instance.Player.MainCharacterOriginalEntity; }
                catch (Exception) { } // on the main menu there is no player character to look at
            if (GameId == null || hero == null)
            {
                GUILayout.Label("Load a save to choose. You can also choose on your character's level up screen.");
                return;
            }
            Build current = PlayerBuild();
            GUILayout.Label("Now: " + (current != null ? $"{current.Author}'s {current.Companion}"
                : PlayerBuildDeclined() ? "No build (the level up panel leaves your character alone)" : "none chosen yet"));
            if (!PlayerBuildDeclined() && GUILayout.Button("No build for the player character", GUILayout.Width(300)))
                ChoosePlayerBuild(null);
            var taken = Advisor.CareersOf(hero);
            if (PlayableBuilds().Count < Guide.PlayerBuilds.Count())
                GUILayout.Label("Builds whose archetypes need a DLC you do not have are not listed.");
            foreach (var group in PlayableBuilds().GroupBy(b => b.Careers[0].Name))
            {
                GUILayout.Label("<b>" + group.Key + "</b>");
                foreach (Build build in group)
                {
                    GUILayout.BeginHorizontal();
                    string label = (build == current ? "> " : "") + build.Companion;
                    if (GUILayout.Button(label, GUILayout.Width(300)) && build != current)
                        ChoosePlayerBuild(build);
                    GUILayout.Label(string.Join(" > ", build.Careers.Select(c => c.Name).ToArray())
                        + (build.Fits(taken) ? "" : "   (does not match your archetypes)"));
                    GUILayout.EndHorizontal();
                    if (build.About != null)
                        GUILayout.Label("      " + build.About.Tagline);
                }
            }
        }

        private static void OnGUI(UnityModManager.ModEntry modEntry)
        {
            Settings.MarkPicks = GUILayout.Toggle(Settings.MarkPicks, " Mark the guide's pick in the level up list");
            Settings.AutoSelect = GUILayout.Toggle(Settings.AutoSelect, " Select the guide's pick for me when I open a slot (you still confirm the level up)");
            Settings.ShowPanel = GUILayout.Toggle(Settings.ShowPanel, " Show the guide panel on the level up screen");
            Settings.GearTooltip = GUILayout.Toggle(Settings.GearTooltip, " Say in item tooltips who the item is good for");
            Settings.GearMarks = GUILayout.Toggle(Settings.GearMarks, " Mark item icons: gold diamond for BIS, green arrow for an upgrade");
            Settings.GearAlerts = GUILayout.Toggle(Settings.GearAlerts, " Tell me when I pick up, or send to cargo, something a character wants");
            Settings.GearPanel = GUILayout.Toggle(Settings.GearPanel, " Show the gear plan on the inventory and voidship screens");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Panel size: {Settings.PanelScale:0.0}x", GUILayout.Width(130));
            Settings.PanelScale = GUILayout.HorizontalSlider(Settings.PanelScale, 0.6f, 2f, GUILayout.Width(200));
            if (GUILayout.Button("Reset panel position", GUILayout.Width(180)))
            {
                var defaults = new Settings();
                Settings.PanelX = defaults.PanelX;
                Settings.PanelY = defaults.PanelY;
                Settings.PanelScale = defaults.PanelScale;
                Settings.GearPanelX = defaults.GearPanelX;
                Settings.GearPanelY = defaults.GearPanelY;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label("Companion builds: " + string.Join(", ", Guide.CompanionBuilds.Select(b => b.Companion).ToArray()));
            PlayerBuildGUI();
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
