using System;
using System.Collections.Generic;
using System.Linq;

namespace LevelUpGuide
{
    /// <summary>One place on the voidship.</summary>
    public sealed class ShipPlace
    {
        /// <summary>shield, auger, armour, drive, side, dorsal, prow, arsenal1 or arsenal2: the name the lists use.</summary>
        public string List;
        /// <summary>Prow, Dorsal, Port or Starboard; null when it is not a weapon place.</summary>
        public string Weapon;
        public string Worn;
        public bool Locked;

        public bool IsArsenal => List.StartsWith("arsenal", StringComparison.Ordinal);

        public bool Takes(GearItem item) => item != null && (Weapon != null
            ? item.Kind == "ship-weapon" && item.Slots.Contains(Weapon)
            : item.Kind == (IsArsenal ? "ship-arsenal" : "ship-" + List));
    }

    /// <summary>Works out what "Equip best" puts on the voidship. Knows nothing of the running game, so it can be tested.</summary>
    public sealed class ShipPlanner
    {
        public const string AnyFight = "any", Aeldari = "aeldari";

        public GearBuild Style;
        public string Situation = AnyFight;
        public List<ShipPlace> Places = new List<ShipPlace>();
        /// <summary>Free parts in the inventory: guid and how many.</summary>
        public Dictionary<string, int> Bag = new Dictionary<string, int>();
        public Func<string, GearItem> Item;
        public Func<string, float> Weight;

        /// <summary>The list for the fight, or the general one when the fight has none for that place.</summary>
        public static List<GearEntry> ListFor(GearBuild style, string place, string situation)
        {
            List<GearEntry> own = style.List(place, situation).ToList();
            return own.Count > 0 ? own : style.List(place, AnyFight).ToList();
        }

        /// <summary>An arsenal that changes a kind of weapon does nothing without one in the right place. Other parts always work.</summary>
        public static bool Works(GearItem arsenal, IEnumerable<(string Place, GearItem Weapon)> weapons) =>
            arsenal.Kind != "ship-arsenal" || arsenal.Type == null || weapons.Any(w => w.Weapon != null && w.Weapon.Type == arsenal.Type
                && (arsenal.Family == null || w.Weapon.Family == arsenal.Family)
                && (arsenal.Slots.Count == 0 || arsenal.Slots.Contains(w.Place)));

        private static bool Names(GearEntry entry, string guid) => guid != null && entry.Guids.Contains(guid);

        private float Score(string guid) => Item(guid)?.Stats.Sum(s => s.Value * Weight(s.Key)) ?? 0f;

        private void Take(string guid)
        {
            if (--Bag[guid] == 0)
                Bag.Remove(guid);
        }

        /// <summary>The part each place should hold, in the order of Places. Uses up the bag.</summary>
        public string[] Plan()
        {
            var target = Places.Select(p => p.Worn).ToArray();
            int kept = KeepForArsenal(target, out Func<int, string, bool> serves);
            // Of two equal places the weaker part is replaced first.
            foreach (int i in Enumerable.Range(0, Places.Count).Where(i => i != kept && !Places[i].IsArsenal && !Places[i].Locked)
                .OrderBy(i => Places[i].Worn == null ? float.MinValue : Score(Places[i].Worn)))
                target[i] = Choose(Places[i].Worn, Bag.Keys.Where(g => Places[i].Takes(Item(g))), ListFor(Style, Places[i].List, Situation));
            // The kept place comes last, so a part it gives up is never better than what the others hold. When another
            // place ended up with such a weapon anyway, this one is free to take any part.
            if (kept >= 0)
            {
                bool free = Enumerable.Range(0, Places.Count).Any(i => i != kept && Places[i].Weapon != null && serves(i, target[i]));
                if (free && target[kept] != Places[kept].Worn)
                {
                    Bag[target[kept]] = (Bag.TryGetValue(target[kept], out int n) ? n : 0) + 1;
                    target[kept] = Places[kept].Worn;
                }
                if (target[kept] == Places[kept].Worn)
                    target[kept] = Choose(Places[kept].Worn, Bag.Keys.Where(g => Places[kept].Takes(Item(g)) && (free || serves(kept, g))), new List<GearEntry>());
            }
            PlanArsenals(target);
            return target;
        }

        /// <summary>
        /// A listed arsenal at hand may need a weapon that would lose its place on score, such as torpedo tubes for
        /// fighters. One place without a list of its own is kept for such a weapon: the place that has the best one, or
        /// else the weakest place, which gets the best one at hand. Returns that place, or -1.
        /// </summary>
        private int KeepForArsenal(string[] target, out Func<int, string, bool> keeps)
        {
            keeps = null;
            foreach (string list in new[] { "arsenal1", "arsenal2" })
            {
                GearItem arsenal = ListFor(Style, list, Situation).SelectMany(e => e.Guids)
                    .Where(g => Bag.ContainsKey(g) || Places.Any(p => p.IsArsenal && p.Worn == g)).Select(Item).FirstOrDefault();
                if (arsenal?.Type == null)
                    continue;
                Func<int, string, bool> serves = (i, g) => Item(g) != null && Works(arsenal, new[] { (Places[i].Weapon, Item(g)) });
                List<int> places = Enumerable.Range(0, Places.Count).Where(i => Places[i].Weapon != null
                    && ListFor(Style, Places[i].List, Situation).Count == 0).ToList();
                if (places.Any(i => Places[i].Locked && serves(i, Places[i].Worn)))
                    continue;
                places.RemoveAll(i => Places[i].Locked);
                List<int> serving = places.Where(i => serves(i, Places[i].Worn)).OrderByDescending(i => Score(Places[i].Worn)).ToList();
                int place = serving.Count > 0 ? serving[0]
                    : places.OrderBy(i => Places[i].Worn == null ? float.MinValue : Score(Places[i].Worn)).DefaultIfEmpty(-1).First();
                if (place < 0)
                    continue;
                if (serving.Count == 0)
                {
                    string best = Bag.Keys.Where(g => Places[place].Takes(Item(g)) && serves(place, g)).OrderByDescending(Score).FirstOrDefault();
                    if (best == null)
                        continue;
                    Take(best);
                    target[place] = best;
                }
                keeps = serves;
                return place;
            }
            return -1;
        }

        /// <summary>First listed part at hand; else the one in place, unless something beats it on score.</summary>
        private string Choose(string worn, IEnumerable<string> free, List<GearEntry> list)
        {
            var candidates = free.Select(g => Candidate(g, false)).ToList();
            if (worn != null)
                candidates.Add(Candidate(worn, true));
            GearCandidate<string> best = GearChoice.Pick(candidates, list);
            if (best != null && !best.Worn)
                Take(best.Guid);
            return best == null ? worn : best.Guid;
        }

        private GearCandidate<string> Candidate(string guid, bool worn)
        {
            GearItem item = Item(guid);
            return new GearCandidate<string>
            {
                // A part this mod does not know is treated as special, so it is never traded for points.
                Item = guid, Guid = guid, Worn = worn, Score = Score(guid), Special = item?.Special ?? true, HasBaseStats = item?.HasBaseStats ?? false
            };
        }

        /// <summary>The two arsenal places are the same to the game, so a listed arsenal already in either one stays put.
        /// Two of the same arsenal would do nothing more.</summary>
        private void PlanArsenals(string[] target)
        {
            var weapons = Places.Select((p, i) => (p.Weapon, Item(target[i]))).Where(w => w.Weapon != null).ToList();
            Func<string, bool> works = g => Item(g) == null || Works(Item(g), weapons);
            List<int> all = Enumerable.Range(0, Places.Count).Where(i => Places[i].IsArsenal).ToList();
            List<int> open = all.Where(i => !Places[i].Locked).ToList();
            var wanted = new List<string>();
            var done = new HashSet<string>(all.Except(open).Select(i => target[i]).Where(g => g != null));
            foreach (string list in new[] { "arsenal1", "arsenal2" })
            {
                List<GearEntry> entries = ListFor(Style, list, Situation);
                if (wanted.Count == open.Count || entries.Any(e => done.Any(g => Names(e, g))))
                    continue;
                string found = entries.SelectMany(e => e.Guids)
                    .FirstOrDefault(g => (Bag.ContainsKey(g) || open.Any(i => target[i] == g)) && works(g));
                if (found == null)
                    continue;
                wanted.Add(found);
                done.Add(found);
            }
            foreach (int i in open.ToList())
                if (target[i] != null && wanted.Remove(target[i]))
                    open.Remove(i);
            open = open.OrderBy(i => target[i] == null ? float.MinValue : works(target[i]) ? Score(target[i]) : -1000f).ToList();
            foreach (string guid in wanted)
            {
                target[open[0]] = guid;
                Take(guid);
                open.RemoveAt(0);
            }
            foreach (int i in open)
            {
                bool useless = target[i] != null && !works(target[i]);
                string best = Bag.Keys.Where(g => Item(g)?.Kind == "ship-arsenal" && works(g) && !done.Contains(g)
                        && open.All(o => target[o] != g))
                    .OrderByDescending(Score).FirstOrDefault(g => Score(g) > 0f);
                if (best == null || (target[i] != null && !useless && Score(best) <= Score(target[i]) + 0.01f))
                    continue;
                target[i] = best;
                Take(best);
            }
        }
    }
}
