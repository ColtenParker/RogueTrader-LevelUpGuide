using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.MVVM.VM.CharGen;
using Kingmaker.UI.MVVM.View.ServiceWindows.CharacterInfo.Sections.Careers.Common;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.CareerPath;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry;
using UnityEngine;
using UnityEngine.UI;

namespace LevelUpGuide
{
    /// <summary>Small movable window on the level up screen: the current pick, its note, and what comes next.</summary>
    public sealed partial class Panel : MonoBehaviour
    {
        private const float Width = 400f;
        private const int WindowId = 0x4C5547; // "LUG"

        private static Panel s_Instance;

        /// <summary>The level up window that was opened last. Unity makes it compare equal to null once destroyed.</summary>
        public static UnitProgressionCommonView Window;

        /// <summary>Character creation for a new game while it is open, else null. Set by CharGenOpenedPatch.</summary>
        public static CharGenVM CharGen;

        private bool m_ShowAll;
        // The unit whose build is being changed; other units and later windows show their build as usual.
        private BaseUnitEntity m_ChoosingFor;
        private bool m_ShowAllBuilds;
        private bool m_ChoosingInCharGen;
        private Build m_Preview;
        private object m_PreviewIn; // the level up unit or character creation the preview belongs to
        private bool m_Quiz;
        private readonly QuizAnswers m_Answers = new QuizAnswers();
        private Vector2 m_ChooserScroll;
        private bool m_Dragging;
        private Vector2 m_Scroll;
        private string m_ScrolledFor;
        private RectTransform m_ClickBlocker;
        private int m_DrawnFrame;
        private float m_Height;
        private GUIStyle m_Box, m_Title, m_Pick, m_Text, m_Dim, m_Button, m_Choice;

        public static void Create()
        {
            if (s_Instance != null)
                return;
            var host = new GameObject("LevelUpGuidePanel");
            DontDestroyOnLoad(host);
            s_Instance = host.AddComponent<Panel>();
            s_Instance.m_ClickBlocker = MakeClickBlocker(host.transform);
        }

        /// <summary>
        /// The panel is drawn outside the game's UI, so clicks on it would also reach the talents underneath.
        /// An invisible image of the same size catches them.
        /// </summary>
        private static RectTransform MakeClickBlocker(Transform parent)
        {
            var canvasObject = new GameObject("ClickBlocker", typeof(Canvas), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var image = new GameObject("Area", typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(canvasObject.transform, false);
            image.color = Color.clear;
            RectTransform area = image.rectTransform;
            area.anchorMin = area.anchorMax = area.pivot = new Vector2(0f, 1f);
            area.gameObject.SetActive(false);
            return area;
        }

        private void Update()
        {
            bool visible = Time.frameCount - m_DrawnFrame <= 1;
            if (m_ClickBlocker != null && m_ClickBlocker.gameObject.activeSelf != visible)
                m_ClickBlocker.gameObject.SetActive(visible);
            try { AutoSelect.Tick(); }
            catch (Exception e) { Main.Report("auto select", e); }
            try { GearEquip.Tick(); }
            catch (Exception e) { Main.Report("equip best", e); }
            try { GearAlerts.Tick(); }
            catch (Exception e) { Main.Report("loot alert", e); }
        }

        /// <summary>The level up window on screen, or null. Character creation does not count.</summary>
        public static UnitProgressionVM OpenLevelUp() =>
            Window != null && Window.isActiveAndEnabled && Window.GetViewModel() is UnitProgressionVM vm && !vm.IsCharGen
                ? vm
                : null;

        public static void Remove()
        {
            CharGen = null;
            if (s_Instance != null)
                Destroy(s_Instance.gameObject);
            s_Instance = null;
        }

        private void OnGUI()
        {
            if (m_ChoosingFor != null && OpenLevelUp()?.Unit.Value != m_ChoosingFor)
                EndChoosing(); // the window closed or shows someone else
            object showing = (object)OpenLevelUp()?.Unit.Value ?? CharGen;
            if (showing != m_PreviewIn)
            {
                m_Preview = null; // a build's details page is never carried over to another window
                m_PreviewIn = showing;
            }
            if (!Main.Enabled)
                return;
            try
            {
                UnitProgressionVM vm = OpenLevelUp();
                if (vm == null && CharGen == null && (DrawGear() || DrawShip()))
                    return;
                if (!Main.Settings.ShowPanel)
                    return;
                if (vm == null)
                {
                    if (CharGen != null && CharGen.IsMainCharacter.Value && Main.PlayableBuilds().Count > 0)
                        DrawWindow(DrawCharGenContent);
                    else if (m_ChoosingInCharGen)
                        EndChoosing();
                    return;
                }
                BaseUnitEntity unit = vm.Unit.Value;
                Build build = Advisor.BuildFor(unit);
                // The player character gets the build list until a build, or "No build", is chosen for this playthrough.
                if (build != null || (Advisor.IsPlayerCharacter(unit) && !Main.PlayerBuildDeclined()
                                      && Main.PlayableBuilds().Count > 0))
                    DrawWindow(screenHeight => DrawContent(vm, unit, build, screenHeight));
            }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { Main.Report("panel", e); }
        }

        /// <summary>The movable window; content draws inside it and gets the screen height in panel units.</summary>
        private void DrawWindow(Action<float> content, bool gear = false)
        {
            MakeStyles();
            Settings settings = Main.Settings;
            float scale = Mathf.Max(0.3f, Screen.height / 1080f * settings.PanelScale);
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            try
            {
                float width = (gear ? settings.GearPanelCollapsed : settings.PanelCollapsed) ? 150f : Width;
                float screenWidth = Screen.width / scale, screenHeight = Screen.height / scale;
                var rect = new Rect(
                    Mathf.Clamp(gear ? settings.GearPanelX : settings.PanelX, 0f, Mathf.Max(0f, screenWidth - width)),
                    Mathf.Clamp(gear ? settings.GearPanelY : settings.PanelY, 0f, Mathf.Max(0f, screenHeight - 60f)),
                    width, 0f);
                Rect moved = GUILayout.Window(WindowId, rect, id => DrawFrame(content, screenHeight),
                    GUIContent.none, m_Box, GUILayout.Width(width));
                if (moved.x != rect.x || moved.y != rect.y)
                {
                    if (gear)
                    {
                        settings.GearPanelX = moved.x;
                        settings.GearPanelY = moved.y;
                    }
                    else
                    {
                        settings.PanelX = moved.x;
                        settings.PanelY = moved.y;
                    }
                    m_Dragging = true;
                }
                if (Event.current.type == EventType.Repaint && m_ClickBlocker != null)
                {
                    m_DrawnFrame = Time.frameCount;
                    m_ClickBlocker.anchoredPosition = new Vector2(moved.x, -moved.y) * scale;
                    m_ClickBlocker.sizeDelta = new Vector2(width, m_Height) * scale;
                }
                if (m_Dragging && Event.current.rawType == EventType.MouseUp)
                {
                    m_Dragging = false;
                    Main.SaveSettings();
                }
            }
            finally { GUI.matrix = before; }
        }

        private void DrawFrame(Action<float> content, float screenHeight)
        {
            // Unity calls this after OnGUI returned, so it needs its own guard.
            try
            {
                content(screenHeight);
                if (Event.current.type == EventType.Repaint)
                    m_Height = GUILayoutUtility.GetLastRect().yMax + m_Box.padding.bottom;
                GUI.DragWindow();
            }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { Main.Report("panel content", e); }
        }

        /// <summary>The title row: the title, extra buttons while open, and Hide/Show.</summary>
        private void DrawTitle(string title, Action buttons, bool gear = false)
        {
            Settings settings = Main.Settings;
            bool collapsed = gear ? settings.GearPanelCollapsed : settings.PanelCollapsed;
            GUILayout.BeginHorizontal();
            GUILayout.Label(collapsed ? (gear ? "Gear" : "Guide") : title, m_Title);
            GUILayout.FlexibleSpace();
            if (!collapsed)
                buttons?.Invoke();
            if (GUILayout.Button(collapsed ? "Show" : "Hide", m_Button))
            {
                if (gear)
                    {
                    settings.GearPanelCollapsed = !collapsed;
                    m_GearBuiltAt = m_ShipBuiltAt = -10f;
                }
                else
                    settings.PanelCollapsed = !collapsed;
                Main.SaveSettings();
            }
            GUILayout.EndHorizontal();
        }

        private static string TitleOf(Build build) =>
            (string.IsNullOrEmpty(build.Author) ? "" : build.Author + "'s ") + build.Companion;

        private void DrawContent(UnitProgressionVM vm, BaseUnitEntity unit, Build build, float screenHeight)
        {
                Settings settings = Main.Settings;
                // build is null only for the player character without a chosen build
                bool choosing = build == null || (m_ChoosingFor == unit && build.IsPlayerBuild);
                DrawTitle(choosing ? "Choose a build" : TitleOf(build), () =>
                {
                    if (choosing)
                        return;
                    if (build.IsPlayerBuild && GUILayout.Button("Change", m_Button))
                        m_ChoosingFor = unit;
                    if (GUILayout.Button(m_ShowAll ? "This level" : "Full plan", m_Button))
                        m_ShowAll = !m_ShowAll;
                });

                if (!settings.PanelCollapsed && choosing)
                    DrawChooser(Advisor.CareersOf(unit), build, screenHeight, Main.ChoosePlayerBuild,
                        "The choice is kept for this playthrough. Click the slot again to see the marks. "
                        + "No build hides this list; you can still choose one in the mod settings (Ctrl+F10).");
                else if (!settings.PanelCollapsed)
                {
                    GUILayout.Label(string.Join("  >  ", build.Careers.Select(c => c.Name).ToArray()), m_Dim);
                    if (m_ShowAll)
                        DrawPlan(build, unit, screenHeight);
                    else
                        DrawCurrent(vm, unit, build);
                    GUILayout.Label($"Source: {build.VideoTitle} ({build.VideoDate})", m_Dim);
                    if (!string.IsNullOrEmpty(build.Note))
                        GUILayout.Label(build.Note, m_Dim);
                    if (!string.IsNullOrEmpty(build.Background))
                        GUILayout.Label("Background: " + build.Background, m_Dim);
                }
        }

        /// <summary>
        /// Character creation: choose a build, then see what to pick in each step. The build is kept for the new game.
        /// </summary>
        private void DrawCharGenContent(float screenHeight)
        {
            Build build = Main.PendingBuild();
            bool choosing = build == null || m_ChoosingInCharGen;
            DrawTitle(choosing ? "Choose a build" : TitleOf(build), () =>
            {
                if (!choosing && GUILayout.Button("Change", m_Button))
                    m_ChoosingInCharGen = true;
            });
            if (Main.Settings.PanelCollapsed)
                return;
            if (choosing)
            {
                DrawChooser(null, build, screenHeight, Main.ChooseForNewGame,
                    "The build is kept for the game you are creating. Level ups are guided from level 2.");
                return;
            }
            if (build.About != null)
                GUILayout.Label(build.About.Tagline, m_Dim);
            GUILayout.Label("Pick in character creation:", m_Text);
            ChargenInfo chargen = build.Chargen ?? new ChargenInfo();
            DrawStep("Homeworld", chargen.Homeworld);
            DrawStep("Origin", chargen.Origin);
            DrawStep("Moment of triumph", chargen.Triumph);
            DrawStep("Darkest hour", chargen.Darkest);
            DrawStep("Archetype", build.Careers[0].Name);
            DrawStep("Characteristics", chargen.Stats);
            GUILayout.Label(string.Join("  >  ", build.Careers.Select(c => c.Name).ToArray()), m_Dim);
            DrawUpcoming(build, 1, 3);
            GUILayout.Label($"Source: {build.VideoTitle} ({build.VideoDate})", m_Dim);
            GUILayout.Label("The build is kept for the game you are creating. Level ups are guided from level 2.", m_Dim);
        }

        private void DrawStep(string step, string pick)
        {
            if (!string.IsNullOrEmpty(pick))
                GUILayout.Label($"{step}: {pick}", m_Text);
        }

        /// <summary>
        /// The player character build list: first the builds that fit the archetypes already taken.
        /// taken is null in character creation, where every build is open.
        /// </summary>
        private void DrawChooser(List<string> taken, Build current, float screenHeight, Action<Build> choose, string footer)
        {
            if (m_Preview != null)
            {
                DrawPreview(current, choose);
                return;
            }
            List<Build> all = Main.PlayableBuilds();
            List<Build> fitting = taken == null ? all : all.Where(b => b.Fits(taken)).ToList();
            bool showAll = m_ShowAllBuilds || fitting.Count == 0;
            List<Build> shown = showAll ? all : fitting;

            GUILayout.BeginHorizontal();
            GUILayout.Label(taken == null ? "Builds for your character:"
                : fitting.Count == 0 ? "No build matches your archetypes, so all builds are listed."
                : showAll ? "All builds:" : "Builds that match your archetypes:", m_Text);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(m_Quiz ? "Hide questions" : "Help me choose", m_Button))
                m_Quiz = !m_Quiz;
            GUILayout.EndHorizontal();
            bool ranking = m_Quiz && m_Answers.Any;
            if (m_Quiz)
                DrawQuiz();
            if (ranking)
                shown = BuildQuiz.Rank(shown, m_Answers);

            m_ChooserScroll = GUILayout.BeginScrollView(m_ChooserScroll, GUILayout.Height(Mathf.Min(m_Quiz ? 360f : 480f, screenHeight * 0.5f)));
            foreach (Build b in shown)
            {
                int misses = ranking ? BuildQuiz.Misses(b, m_Answers) : 0;
                string fit = !ranking ? "" : misses == 0 ? "   [fits all your answers]" : $"   [{misses} answer{(misses > 1 ? "s" : "")} not matched]";
                if (GUILayout.Button($"{(b == current ? "> " : "")}{b.Companion}{fit}", m_Choice))
                    m_Preview = b;
                GUILayout.Label(b.About?.Tagline ?? b.Note ?? "", m_Dim);
            }
            GUILayout.EndScrollView();
            GUILayout.Label("Click a build to read how it plays.", m_Dim);
            GUILayout.BeginHorizontal();
            if (fitting.Count > 0 && fitting.Count < all.Count
                && GUILayout.Button(m_ShowAllBuilds ? "Only matching builds" : "Show all builds", m_Button))
                m_ShowAllBuilds = !m_ShowAllBuilds;
            if (current != null && GUILayout.Button("Keep current", m_Button))
                EndChoosing();
            // In a level up (taken is known) "No build" can also turn the build list off for this playthrough.
            if ((current != null || taken != null) && GUILayout.Button("No build", m_Button))
            {
                choose(null);
                EndChoosing();
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(footer, m_Dim);
        }

        private void EndChoosing()
        {
            m_ChoosingFor = null;
            m_ChoosingInCharGen = false;
            m_Preview = null;
        }

        private void DrawQuiz()
        {
            m_Answers.Range = DrawQuestion("Where do you want to fight?", m_Answers.Range,
                ("Up close", "melee"), ("At range", "ranged"));
            m_Answers.Role = DrawQuestion("Your job in the party?", m_Answers.Role,
                ("Deal damage", "damage"), ("Protect the team", "tank"), ("Lead and buff", "leader"));
            m_Answers.Psyker = DrawQuestion("Use psychic powers?", m_Answers.Psyker,
                ("Yes, a psyker", "yes"), ("No", "no"));
            m_Answers.Experience = DrawQuestion("How well do you know the game?", m_Answers.Experience,
                ("New to it", "new"), ("Played some", "some"), ("Know it well", "well"));
        }

        /// <summary>One question as a row of buttons; the chosen one is marked. Returns the new answer.</summary>
        private string DrawQuestion(string question, string answer, params (string Label, string Value)[] options)
        {
            GUILayout.Label(question, m_Dim);
            GUILayout.BeginHorizontal();
            foreach (var option in options)
                if (GUILayout.Button((answer == option.Value ? "* " : "") + option.Label, m_Button))
                    answer = option.Value;
            if (GUILayout.Button((answer == null ? "* " : "") + "Either", m_Button))
                answer = null;
            GUILayout.EndHorizontal();
            return answer;
        }

        private static readonly Dictionary<string, string> s_RoleNames = new Dictionary<string, string>
            { { "damage", "damage dealer" }, { "tank", "tank" }, { "leader", "leader and buffer" } };

        /// <summary>One build in full before choosing it: who you are, how it plays, what to pick in character creation.</summary>
        private void DrawPreview(Build current, Action<Build> choose)
        {
            Build b = m_Preview;
            BuildAbout about = b.About;
            GUILayout.Label(b.Companion, m_Pick);
            if (about != null)
            {
                GUILayout.Label(about.Tagline, m_Text);
                string roles = string.Join(", ", about.Roles.Select(r => s_RoleNames.TryGetValue(r, out string n) ? n : r).ToArray());
                string level = about.Level == "beginner" ? "beginner friendly" : about.Level == "advanced" ? "advanced" : "standard difficulty";
                GUILayout.Label($"{(about.Range == "melee" ? "Melee" : "Ranged")}, {roles}, "
                    + $"{(about.Psyker ? "psyker" : "no psychic powers")}, {level}", m_Dim);
                GUILayout.Label("How it plays", m_Title);
                GUILayout.Label(about.Plays, m_Text);
                GUILayout.Label(about.Compare, m_Text);
            }
            GUILayout.Label(string.Join("  >  ", b.Careers.Select(c => c.Name).ToArray()), m_Dim);
            ChargenInfo chargen = b.Chargen;
            if (chargen != null)
                GUILayout.Label($"Character creation: {chargen.Homeworld}, {chargen.Origin}, {chargen.Triumph}, {chargen.Darkest}", m_Dim);
            if (!string.IsNullOrEmpty(b.Note))
                GUILayout.Label("From Revan619's sheet: " + b.Note, m_Dim);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(b == current ? "Keep this build" : "Choose this build", m_Button))
            {
                if (b != current)
                    choose(b);
                EndChoosing();
                m_ShowAll = false;
            }
            if (GUILayout.Button("Back", m_Button))
                m_Preview = null;
            GUILayout.EndHorizontal();
        }

        private void DrawCurrent(UnitProgressionVM vm, BaseUnitEntity unit, Build build)
        {
            CareerPathVM career = vm.CurrentCareer.Value;
            int level = unit.Progression.CharacterLevel;
            if (career == null)
            {
                Pick nextPick = build.Picks.FirstOrDefault(p => p.Level > level);
                GUILayout.Label(nextPick == null
                    ? "The build is complete."
                    : "Archetype: " + build.Careers.First(c => c.Guid == nextPick.Career).Name, m_Pick);
                if (nextPick != null)
                    DrawDlcHint(nextPick.Career);
                DrawUpcoming(build, level, 3);
                return;
            }

            string guid = career.CareerPath.AssetGuid;
            if (!build.UsesCareer(guid))
            {
                GUILayout.Label($"{career.Name} is not part of this build.", m_Text);
                return;
            }

            var item = vm.CurrentRankEntryItem.Value;
            var slot = item as RankEntrySelectionVM;
            int rank = item?.EntryRank ?? career.CurrentRank.Value + 1;
            List<Pick> here = build.Picks.Where(p => p.Career == guid && p.Rank == rank).ToList();
            Suggestion suggestion = Advisor.SuggestFor(slot);

            GUILayout.Label($"{career.Name} rank {rank}" + (here.Count > 0 ? $"  (level {here[0].Level})" : ""), m_Text);
            if (suggestion != null)
                DrawSuggestion(suggestion);
            else if (slot != null)
                GUILayout.Label("The build has no pick for this slot.", m_Text);
            foreach (Pick pick in here.Where(p => p != suggestion?.Planned))
                GUILayout.Label($"{SlotName(pick)}: {Label(pick)}", m_Text);
            DrawUpcoming(build, here.Count > 0 ? here[0].Level : level, 3);
        }

        private void DrawSuggestion(Suggestion suggestion)
        {
            Pick planned = suggestion.Planned, take = suggestion.Take;
            if (!suggestion.IsFallback)
            {
                GUILayout.Label($"{SlotName(planned)}: {Label(planned)}", m_Pick);
                DrawNote(planned, false);
                DrawFiller(planned);
                return;
            }
            string reason = $"The build takes {Advisor.DisplayName(planned)} here, which is not available.";
            if (take == null)
            {
                GUILayout.Label($"{SlotName(planned)}: your choice", m_Pick);
                GUILayout.Label(reason, m_Dim);
                DrawNote(planned, true);
                return;
            }
            GUILayout.Label($"{SlotName(planned)}: {Label(take)}", m_Pick);
            GUILayout.Label(reason + $" This one is from level {take.Level}.", m_Dim);
            DrawNote(planned, true);
            DrawNote(take, true);
            DrawFiller(take);
        }

        private void DrawNote(Pick pick, bool withName)
        {
            if (!string.IsNullOrEmpty(pick.Note))
                GUILayout.Label((withName ? Advisor.DisplayName(pick) + ": " : "") + pick.Note, m_Text);
        }

        private void DrawFiller(Pick pick)
        {
            if (pick.Filler)
                GUILayout.Label(FillerText, m_Dim);
        }

        private const string FillerText = "* not from the video, filled in by this mod";

        private static string Label(Pick pick) => Advisor.DisplayName(pick) + (pick.Filler ? "*" : "");

        private void DrawDlcHint(string career)
        {
            if (Advisor.NeedsMissingDlc(career))
                GUILayout.Label("This archetype needs a DLC that is not active, so this build cannot be followed from here.", m_Text);
        }

        private void DrawUpcoming(Build build, int afterLevel, int levels)
        {
            var next = build.Picks.Where(p => p.Level > afterLevel).GroupBy(p => p.Level).Take(levels).ToList();
            if (next.Count == 0)
                return;
            GUILayout.Label("Next", m_Dim);
            foreach (var group in next)
                GUILayout.Label($"{group.Key}: " + string.Join(", ", group.Select(Label).ToArray()), m_Dim);
        }

        private void DrawPlan(Build build, BaseUnitEntity unit, float screenHeight)
        {
            int level = unit.Progression.CharacterLevel;
            if (m_ScrolledFor != build.Companion)
            {
                m_ScrolledFor = build.Companion;
                m_Scroll = Vector2.zero;
            }
            m_Scroll = GUILayout.BeginScrollView(m_Scroll, GUILayout.Height(Mathf.Min(560f, screenHeight * 0.55f)));
            string career = null;
            foreach (var group in build.Picks.GroupBy(p => p.Level))
            {
                if (group.First().Career != career)
                {
                    career = group.First().Career;
                    GUILayout.Label(build.Careers.First(c => c.Guid == career).Name, m_Title);
                }
                string names = string.Join(", ", group.Select(Label).ToArray());
                GUILayout.Label($"{group.Key}: {names}", group.Key <= level ? m_Dim : m_Text);
                foreach (Pick pick in group.Where(p => !string.IsNullOrEmpty(p.Note)))
                    GUILayout.Label($"      {Advisor.DisplayName(pick)}: {pick.Note}", m_Dim);
            }
            GUILayout.EndScrollView();
            if (build.Picks.Any(p => p.Filler))
                GUILayout.Label(FillerText, m_Dim);
        }

        private static string SlotName(Pick pick)
        {
            switch (pick.Group)
            {
                case "Attribute": return "Characteristic";
                case "Skill": return "Skill";
                case "UltimateUpgradeAbility": return "Heroic act upgrade";
                case "AscensionTalent": return "Exemplar talent";
                case "CommonTalent": return "Common talent";
                default: return pick.Group.EndsWith("Ability", StringComparison.Ordinal) ? "Ability" : "Talent";
            }
        }

        private void MakeStyles()
        {
            if (m_Box != null && m_Box.normal.background != null)
                return;
            var background = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            background.SetPixel(0, 0, new Color(0.06f, 0.07f, 0.06f, 0.94f));
            background.Apply();

            m_Box = new GUIStyle { padding = new RectOffset(12, 12, 8, 10) };
            m_Box.normal.background = background;
            m_Text = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, margin = new RectOffset(0, 0, 2, 2) };
            m_Text.normal.textColor = new Color(0.88f, 0.88f, 0.82f);
            m_Dim = new GUIStyle(m_Text) { fontSize = 13 };
            m_Dim.normal.textColor = new Color(0.64f, 0.66f, 0.6f);
            m_Title = new GUIStyle(m_Text) { fontSize = 16, fontStyle = FontStyle.Bold };
            m_Title.normal.textColor = new Color(0.55f, 0.85f, 0.5f);
            m_Pick = new GUIStyle(m_Text) { fontSize = 19, fontStyle = FontStyle.Bold };
            m_Pick.normal.textColor = new Color(0.97f, 0.8f, 0.35f);
            m_Button = new GUIStyle(GUI.skin.button) { fontSize = 13 };
            m_Choice = new GUIStyle(GUI.skin.button) { fontSize = 14, wordWrap = true, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 5, 5) };
        }
    }
}
