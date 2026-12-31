using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;

namespace LevelUpGuide
{
    /// <summary>One item of the game: what is scored about it, and whether it also does something that is not.</summary>
    public sealed class GearItem
    {
        [JsonProperty("n")] public string Name;
        /// <summary>helm, armour, cloak, neck, acc, gloves, boots, weapon, shield, pet or augment; voidship parts start
        /// with "ship-"</summary>
        [JsonProperty("k")] public string Kind;
        [JsonProperty("s")] public Dictionary<string, float> Stats = new Dictionary<string, float>();
        [JsonProperty("x")] public bool Special;
        [JsonProperty("range")] public string Range;
        [JsonProperty("family")] public string Family;
        [JsonProperty("type")] public string Type;
        [JsonProperty("two")] public bool TwoHanded;
        /// <summary>Voidship weapons: Prow, Dorsal, Port, Starboard. For an arsenal, where the weapon it changes must sit.</summary>
        [JsonProperty("slots")] public List<string> Slots = new List<string>();
        /// <summary>Voidship parts that can be compared by score.</summary>
        [JsonProperty("base")] public bool Base;

        /// <summary>Weapons, armour and shields always have base stats, so their scores can be compared even when they
        /// also have a special effect. Most other items are worn for their effect alone.</summary>
        public bool HasBaseStats => Base || Kind == "weapon" || Kind == "armour" || Kind == "shield";
    }

    /// <summary>One name on a build's gear list. Without guids it is advice such as "Any Power Armour".</summary>
    public sealed class GearEntry
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("g")] public List<string> Guids = new List<string>();
        [JsonProperty("note")] public string Note;
        /// <summary>True when it fills a slot the build's own author left open.</summary>
        [JsonProperty("fill")] public bool Fill;
    }

    public sealed class GearSlotList
    {
        [JsonProperty("slot")] public string Slot;
        /// <summary>1 to 4, or alt</summary>
        [JsonProperty("act")] public string Act;
        [JsonProperty("items")] public List<GearEntry> Items = new List<GearEntry>();
    }

    /// <summary>Where a build's list names an item.</summary>
    public sealed class BisMatch
    {
        public readonly List<int> Acts;
        public readonly bool Alternative;
        public readonly bool Fill;
        public readonly string Note;

        public BisMatch(List<int> acts, bool alternative, bool fill, string note)
        {
            Acts = acts;
            Alternative = alternative;
            Fill = fill;
            Note = note;
        }

        /// <summary>Still wanted in this act or a later one.</summary>
        public bool NowOrLater(int act) => Acts.Any(a => a >= act);

        /// <summary>"BIS Act 2", "BIS Act 2-4", "BIS Act 1, 3" or "BIS alternative".</summary>
        public string Label
        {
            get
            {
                if (Acts.Count == 0)
                    return "BIS alternative";
                bool run = Acts.Count > 1 && Acts[Acts.Count - 1] - Acts[0] == Acts.Count - 1;
                return "BIS Act " + (run ? $"{Acts[0]}-{Acts[Acts.Count - 1]}" : string.Join(", ", Acts.Select(a => a.ToString()).ToArray()));
            }
        }
    }

    public sealed class GearBuild
    {
        /// <summary>The key in gear.json: the companion's name in lower case, "pc-" and the player build's id, or "ship-"
        /// and the voidship style.</summary>
        [JsonIgnore] public string Key;
        [JsonProperty("author")] public string Author;
        [JsonProperty("source")] public string Source;
        [JsonProperty("fill")] public string Fill;
        /// <summary>Voidship styles only.</summary>
        [JsonProperty("title")] public string Title;
        [JsonProperty("about")] public string About;
        [JsonProperty("weights")] public Dictionary<string, float> Weights = new Dictionary<string, float>();
        /// <summary>"range|family|type" of the weapons on the list.</summary>
        [JsonProperty("weapons")] public List<string> Weapons = new List<string>();
        [JsonProperty("bis")] public List<GearSlotList> Bis = new List<GearSlotList>();

        private Dictionary<string, BisMatch> m_Matches;

        public IEnumerable<GearEntry> List(string slot, string act) =>
            Bis.Where(b => b.Slot == slot && b.Act == act).SelectMany(b => b.Items);

        /// <summary>Null when the list does not name the item.</summary>
        public BisMatch Match(string guid)
        {
            if (m_Matches == null)
                m_Matches = Bis.SelectMany(b => b.Items.SelectMany(e => e.Guids.Select(g => (g, b.Act, e))))
                    .GroupBy(x => x.g)
                    .ToDictionary(x => x.Key, x => new BisMatch(
                        x.Where(y => y.Act != "alt").Select(y => int.Parse(y.Act, CultureInfo.InvariantCulture)).Distinct().OrderBy(a => a).ToList(),
                        x.Any(y => y.Act == "alt"), x.All(y => y.e.Fill), x.Select(y => y.e.Note).FirstOrDefault(n => !string.IsNullOrEmpty(n))));
            return guid != null && m_Matches.TryGetValue(guid, out BisMatch match) ? match : null;
        }

        /// <summary>How many of the item one act's list asks for: 2 for a weapon listed for both hands.</summary>
        public int Copies(string guid) => Math.Max(1, Bis.Where(b => b.Act != "alt" && b.Items.Any(e => e.Guids.Contains(guid)))
            .GroupBy(b => b.Act).Select(a => a.Count()).DefaultIfEmpty(1).Max());

        public bool UsesShield(GearData data) =>
            Bis.Any(b => b.Items.Any(e => e.Guids.Any(g => data.Item(g)?.Kind == "shield")));

        /// <summary>
        /// The item's value for this build: each stat times its weight. Null when the build has no use for it: a weapon
        /// of the wrong range, or a shield for a build without one. Weapons of a kind the list does not use count for
        /// 60%, because the build's talents are for the others.
        /// </summary>
        public float? Score(GearItem item, GearData data, Func<string, float> weight)
        {
            if (item == null || item.Kind == "pet" || item.Kind == "augment")
                return null;
            if (item.Kind == "shield" && !UsesShield(data))
                return null;
            float total = item.Stats.Sum(s => s.Value * weight(s.Key));
            if (item.Kind != "weapon")
                return total;
            if (!Weapons.Any(w => w.StartsWith(item.Range + "|", StringComparison.Ordinal)))
                return null;
            return Weapons.Contains($"{item.Range}|{item.Family}|{item.Type}") ? total : total * 0.6f;
        }
    }

    public sealed class ShipData
    {
        [JsonProperty("link")] public string Link;
        [JsonProperty("styles")] public Dictionary<string, GearBuild> Styles = new Dictionary<string, GearBuild>();
    }

    public sealed class GearData
    {
        [JsonProperty("schema")] public int Schema;
        [JsonProperty("builds")] public Dictionary<string, GearBuild> Builds = new Dictionary<string, GearBuild>();
        [JsonProperty("items")] public Dictionary<string, GearItem> Items = new Dictionary<string, GearItem>();
        [JsonProperty("ship")] public ShipData Ship = new ShipData();
        [JsonProperty("shipItems")] public Dictionary<string, GearItem> ShipItems = new Dictionary<string, GearItem>();

        public static GearData Parse(string json)
        {
            var data = JsonConvert.DeserializeObject<GearData>(json);
            if (data == null || data.Schema != 1 || data.Builds.Count == 0)
                throw new InvalidOperationException("gear.json is empty or from another version of the mod");
            foreach (var pair in data.Builds)
                pair.Value.Key = pair.Key;
            foreach (var pair in data.Ship.Styles)
                pair.Value.Key = "ship-" + pair.Key;
            return data;
        }

        public GearItem Item(string guid) => guid != null && Items.TryGetValue(guid, out GearItem item) ? item : null;

        public GearItem ShipItem(string guid) => guid != null && ShipItems.TryGetValue(guid, out GearItem item) ? item : null;

        public GearBuild For(Build build) =>
            build != null && Builds.TryGetValue(build.IsPlayerBuild ? "pc-" + build.PlayerId : build.Companion.ToLowerInvariant(), out GearBuild gear)
                ? gear : null;
    }

    /// <summary>Weights the player changed, stored in the settings as "build|stat|value" lines.</summary>
    public static class WeightEdits
    {
        public static float Get(List<string> edits, GearBuild build, string stat)
        {
            string prefix = $"{build.Key}|{stat}|";
            string line = edits?.LastOrDefault(e => e != null && e.StartsWith(prefix, StringComparison.Ordinal));
            if (line != null && float.TryParse(line.Substring(prefix.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float edited))
                return edited;
            return build.Weights.TryGetValue(stat, out float weight) ? weight : 0f;
        }

        /// <summary>A value equal to the build's own weight removes the edit.</summary>
        public static void Set(List<string> edits, GearBuild build, string stat, float value)
        {
            string prefix = $"{build.Key}|{stat}|";
            edits.RemoveAll(e => e == null || e.StartsWith(prefix, StringComparison.Ordinal));
            value = (float)Math.Round(Math.Max(0f, value), 2);
            if (!build.Weights.TryGetValue(stat, out float own) || Math.Abs(own - value) > 0.001f)
                edits.Add(prefix + value.ToString("0.##", CultureInfo.InvariantCulture));
        }

        public static void Reset(List<string> edits, GearBuild build) =>
            edits.RemoveAll(e => e == null || e.StartsWith(build.Key + "|", StringComparison.Ordinal));

        public static bool Any(List<string> edits, GearBuild build) =>
            edits.Any(e => e != null && e.StartsWith(build.Key + "|", StringComparison.Ordinal));
    }

    /// <summary>One item that could go in a slot.</summary>
    public sealed class GearCandidate<T>
    {
        public T Item;
        public string Guid;
        public bool Worn;
        public float Score;
        public bool Special;
        public bool HasBaseStats;
    }

    public static class GearChoice
    {
        /// <summary>
        /// True when a new item beats the worn one on score. A worn item with an unscored effect is left alone in the
        /// slots where the effect is the point (boots, rings...), because its score says nothing about it.
        /// </summary>
        public static bool Beats(float score, float worn, bool wornSpecial, bool hasBaseStats) =>
            score > worn + 0.01f && (hasBaseStats || !wornSpecial);

        /// <summary>
        /// What "Equip best" puts in a slot: the first item of this act's list that is at hand, in the list's order;
        /// otherwise the worn item, unless something beats it on score. Null when there is nothing.
        /// </summary>
        public static GearCandidate<T> Pick<T>(IList<GearCandidate<T>> candidates, IEnumerable<GearEntry> list)
        {
            foreach (GearEntry entry in list)
            {
                GearCandidate<T> listed = candidates.Where(c => entry.Guids.Contains(c.Guid))
                    .OrderByDescending(c => c.Score).ThenByDescending(c => c.Worn).FirstOrDefault();
                if (listed != null)
                    return listed;
            }
            GearCandidate<T> worn = candidates.FirstOrDefault(c => c.Worn);
            GearCandidate<T> best = candidates.Where(c => !c.Worn && c.Score > 0f).OrderByDescending(c => c.Score).FirstOrDefault();
            if (worn == null || (best != null && Beats(best.Score, worn.Score, worn.Special, worn.HasBaseStats)))
                return best;
            return worn;
        }
    }
}
