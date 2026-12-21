using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace LevelUpGuide
{
    /// <summary>One recommended choice: what to take in a given archetype, rank and slot type.</summary>
    public sealed class Pick
    {
        [JsonProperty("level")] public int Level;
        [JsonProperty("career")] public string Career;
        [JsonProperty("rank")] public int Rank;
        [JsonProperty("group")] public string Group;
        [JsonProperty("feature")] public string Feature;
        [JsonProperty("name")] public string Name;
        [JsonProperty("note")] public string Note;

        /// <summary>True when the video gives no usable pick for this slot and we chose one ourselves.</summary>
        [JsonProperty("filler")] public bool Filler;

        public string ShortName => Name.EndsWith(" Advancement", StringComparison.Ordinal)
            ? "+" + Name.Substring(0, Name.Length - " Advancement".Length)
            : Name;
    }

    /// <summary>What a player character build picks in character creation, worded as on Revan619's sheet.</summary>
    public sealed class ChargenInfo
    {
        [JsonProperty("homeworld")] public string Homeworld;
        [JsonProperty("origin")] public string Origin;
        [JsonProperty("triumph")] public string Triumph;
        [JsonProperty("darkest")] public string Darkest;
        /// <summary>The characteristics to raise, as the build's author wrote them.</summary>
        [JsonProperty("stats")] public string Stats;
    }

    /// <summary>This mod's plain-language description of a player character build, and tags for the quiz.</summary>
    public sealed class BuildAbout
    {
        [JsonProperty("tagline")] public string Tagline;
        [JsonProperty("plays")] public string Plays;
        [JsonProperty("compare")] public string Compare;
        /// <summary>melee or ranged</summary>
        [JsonProperty("range")] public string Range;
        /// <summary>damage, tank and/or leader</summary>
        [JsonProperty("roles")] public List<string> Roles = new List<string>();
        [JsonProperty("psyker")] public bool Psyker;
        /// <summary>beginner, standard or advanced</summary>
        [JsonProperty("level")] public string Level;
    }

    /// <summary>The quiz answers; null means "either".</summary>
    public sealed class QuizAnswers
    {
        public string Range;      // melee, ranged
        public string Role;       // damage, tank, leader
        public string Psyker;     // yes, no
        public string Experience; // new, some, well

        public bool Any => Range != null || Role != null || Psyker != null || Experience != null;
    }

    public static class BuildQuiz
    {
        /// <summary>How many of the given answers the build does not fit; questions left on "Either" never count.
        /// New players only fit beginner builds, and players who have played some do not fit advanced builds.</summary>
        public static int Misses(Build build, QuizAnswers answers)
        {
            BuildAbout about = build.About;
            if (about == null) // no tags: it fits nothing that was asked
                return new[] { answers.Range, answers.Role, answers.Psyker, answers.Experience }.Count(a => a != null);
            int misses = 0;
            if (answers.Range != null && about.Range != answers.Range)
                misses++;
            if (answers.Role != null && !about.Roles.Contains(answers.Role))
                misses++;
            if (answers.Psyker != null && about.Psyker != (answers.Psyker == "yes"))
                misses++;
            if ((answers.Experience == "new" && about.Level != "beginner")
                || (answers.Experience == "some" && about.Level == "advanced"))
                misses++;
            return misses;
        }

        /// <summary>Best fits first; the order is otherwise kept.</summary>
        public static List<Build> Rank(IEnumerable<Build> builds, QuizAnswers answers) =>
            builds.Select((b, i) => (b, i)).OrderBy(x => Misses(x.b, answers)).ThenBy(x => x.i).Select(x => x.b).ToList();
    }

    public sealed class CareerRef
    {
        [JsonProperty("guid")] public string Guid;
        [JsonProperty("name")] public string Name;
    }

    public sealed class Build
    {
        /// <summary>For a player character build: its id, else null. Companion then holds the build's name.</summary>
        [JsonProperty("player")] public string PlayerId;
        /// <summary>Player character builds: homeworld, origin, moment of triumph and darkest hour to pick.</summary>
        [JsonProperty("background")] public string Background;
        [JsonProperty("chargen")] public ChargenInfo Chargen;
        [JsonProperty("about")] public BuildAbout About;
        /// <summary>DLC rewards the build's character creation picks need, besides its archetypes' own.</summary>
        [JsonProperty("dlc")] public List<string> Dlc = new List<string>();
        [JsonProperty("companion")] public string Companion;
        [JsonProperty("blueprints")] public List<string> Blueprints = new List<string>();
        [JsonProperty("author")] public string Author = "cRPG Bro";
        [JsonProperty("videoTitle")] public string VideoTitle;
        [JsonProperty("videoId")] public string VideoId;
        [JsonProperty("videoDate")] public string VideoDate;
        [JsonProperty("note")] public string Note;
        [JsonProperty("joinLevel")] public int JoinLevel;
        [JsonProperty("careers")] public List<CareerRef> Careers = new List<CareerRef>();
        [JsonProperty("picks")] public List<Pick> Picks = new List<Pick>();

        public bool IsPlayerBuild => !string.IsNullOrEmpty(PlayerId);

        public bool UsesCareer(string guid) => Careers.Any(c => c.Guid == guid);

        /// <summary>True when every archetype the character already has is one of this build's.</summary>
        public bool Fits(IEnumerable<string> careersTaken) => careersTaken.All(UsesCareer);

        public Pick Find(string career, int rank, string group) =>
            Picks.FirstOrDefault(p => p.Rank == rank && p.Career == career && p.Group == group);

        /// <summary>
        /// The pick to show for a slot. Normally the build's own pick. If that one cannot be taken, for example
        /// because an earlier level was spent differently, offers another pick of the same build and slot type:
        /// first talents/abilities missed earlier, then the ones coming up. Attributes and skills repeat, so an
        /// earlier one being available does not mean it was missed; those look ahead first.
        /// </summary>
        public Suggestion Suggest(string career, int rank, string group, Func<Pick, bool> canTake)
        {
            Pick planned = Find(career, rank, group);
            if (planned == null)
                return null;
            if (canTake(planned))
                return new Suggestion(planned, planned);

            var others = Picks.Where(p => p.Career == career && p.Group == group && p.Rank != rank).ToList();
            bool repeatable = group == "Attribute" || group == "Skill";
            var earlier = others.Where(p => p.Rank < rank);
            var later = others.Where(p => p.Rank > rank);
            Pick other = (repeatable ? later.Concat(earlier) : earlier.Concat(later)).FirstOrDefault(canTake);
            return new Suggestion(planned, other);
        }
    }

    /// <summary>What the build planned for a slot and what to take now (null when nothing from the build fits).</summary>
    public sealed class Suggestion
    {
        public readonly Pick Planned;
        public readonly Pick Take;

        public Suggestion(Pick planned, Pick take)
        {
            Planned = planned;
            Take = take;
        }

        public bool IsFallback => Take != Planned;
    }

    public sealed class GuideData
    {
        [JsonProperty("schema")] public int Schema;
        [JsonProperty("builds")] public List<Build> Builds = new List<Build>();

        private Dictionary<string, Build> m_ByBlueprint;

        public static GuideData Parse(string json)
        {
            var data = JsonConvert.DeserializeObject<GuideData>(json);
            if (data == null || data.Schema != 1 || data.Builds.Count == 0)
                throw new InvalidOperationException("builds.json is empty or from another version of the mod");
            data.m_ByBlueprint = new Dictionary<string, Build>();
            foreach (Build build in data.Builds)
                foreach (string guid in build.Blueprints)
                    data.m_ByBlueprint[guid] = build;
            return data;
        }

        public Build ForBlueprint(string guid) =>
            guid != null && m_ByBlueprint.TryGetValue(guid, out Build build) ? build : null;

        public IEnumerable<Build> PlayerBuilds => Builds.Where(b => b.IsPlayerBuild);

        public IEnumerable<Build> CompanionBuilds => Builds.Where(b => !b.IsPlayerBuild);

        public Build ForPlayer(string id) =>
            string.IsNullOrEmpty(id) ? null : PlayerBuilds.FirstOrDefault(b => b.PlayerId == id);
    }

    /// <summary>
    /// Which player character build each playthrough uses, stored in the settings as "gameId|buildId" lines
    /// (the settings file is XML, which cannot hold a dictionary).
    /// </summary>
    public static class PlayerChoices
    {
        /// <summary>Stored for a playthrough whose player chose "No build".</summary>
        public const string NoBuild = "none";

        public static string Get(List<string> entries, string gameId)
        {
            if (entries == null || string.IsNullOrEmpty(gameId))
                return null;
            string prefix = gameId + "|";
            string entry = entries.LastOrDefault(e => e != null && e.StartsWith(prefix, StringComparison.Ordinal));
            return entry?.Substring(prefix.Length);
        }

        /// <summary>buildId null or empty forgets the choice.</summary>
        public static void Set(List<string> entries, string gameId, string buildId)
        {
            if (entries == null || string.IsNullOrEmpty(gameId))
                return;
            string prefix = gameId + "|";
            entries.RemoveAll(e => e == null || e.StartsWith(prefix, StringComparison.Ordinal));
            if (!string.IsNullOrEmpty(buildId))
                entries.Add(prefix + buildId);
        }
    }
}
