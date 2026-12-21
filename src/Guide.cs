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

    public sealed class CareerRef
    {
        [JsonProperty("guid")] public string Guid;
        [JsonProperty("name")] public string Name;
    }

    public sealed class Build
    {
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

        public bool UsesCareer(string guid) => Careers.Any(c => c.Guid == guid);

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
    }
}
