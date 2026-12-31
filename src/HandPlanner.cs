using System;
using System.Collections.Generic;
using System.Linq;

namespace LevelUpGuide
{
    /// <summary>
    /// Works out what "Equip best" puts in the four hands: 0 and 1 are weapon set 1's main and second hand, 2 and 3 are
    /// set 2's. It plans on item kinds and counts, so two copies of a weapon and weapons that change hands are handled.
    ///
    /// The game's rules it respects: a weapon held in both hands leaves the second hand empty, and without the Shield
    /// Mastery talent a shield is shared by both sets, which then cannot hold anything else in the second hand or a
    /// weapon in both hands. Such a shield is always counted in hand 1, wherever the game keeps it.
    /// </summary>
    public sealed class HandPlanner
    {
        public const int Hands = 4;

        public string[] Worn = new string[Hands];
        /// <summary>Hands whose item cannot be taken off.</summary>
        public bool[] Locked = new bool[Hands];
        /// <summary>How many of each item are in the shared inventory.</summary>
        public Dictionary<string, int> Bag = new Dictionary<string, int>();
        /// <summary>This act's gear list for each hand.</summary>
        public List<GearEntry>[] Lists = new List<GearEntry>[Hands];
        public Func<int, string, bool> Fits;
        public Func<int, string, bool> BothHands;
        public Func<string, GearItem> Item;
        public Func<string, float> Score;
        public bool ShieldMastery;

        private bool IsShield(string guid) => guid != null && Item(guid)?.Kind == "shield";

        /// <summary>What each hand should hold. Applying it and planning again gives the same answer.</summary>
        public string[] Plan()
        {
            string[] worn = Worn;
            Dictionary<string, int> bag = Bag;
            for (int round = 0; ; round++)
            {
                Dictionary<string, int> left = Copy(bag);
                foreach (string guid in worn.Where(g => g != null))
                    Put(left, guid);
                string[] next = Once(worn, bag, left);
                // An item this plan takes off may suit another hand, so look again with it in the inventory.
                if (next.SequenceEqual(worn) || round == 8)
                    return next;
                worn = next;
                bag = left;
            }
        }

        private static Dictionary<string, int> Copy(Dictionary<string, int> counts) => new Dictionary<string, int>(counts);

        private static void Put(Dictionary<string, int> pool, string guid) =>
            pool[guid] = (pool.TryGetValue(guid, out int n) ? n : 0) + 1;

        private static bool Has(Dictionary<string, int> pool, string guid) => pool.TryGetValue(guid, out int n) && n > 0;

        /// <summary>pool starts with everything worn and in the inventory, and ends with what is left over.</summary>
        private string[] Once(string[] worn, Dictionary<string, int> bag, Dictionary<string, int> pool)
        {
            var target = new string[Hands];
            Action<int, string> give = (hand, guid) =>
            {
                target[hand] = guid;
                if (guid != null)
                    pool[guid]--;
            };
            for (int hand = 0; hand < Hands; hand++)
                if (Locked[hand] && worn[hand] != null)
                    give(hand, worn[hand]);

            for (int main = 0; main < Hands; main += 2)
            {
                int off = main + 1;
                bool shared = main == 2 && !ShieldMastery && IsShield(target[1]);
                Func<string, bool> mainOk = guid => Fits(main, guid)
                    && !(BothHands(main, guid) && (shared || target[off] != null));
                Func<string, bool> offOk = guid => Fits(off, guid) && !BothHands(off, guid);

                if (target[main] == null)
                {
                    string listed = First(Lists[main], pool, mainOk);
                    if (listed != null)
                        give(main, listed);
                    else if (target[off] == null && !shared)
                    {
                        // Techpriests and Space Marines hold guns and blades in fixed hands: the listed weapon may only
                        // go in the other one.
                        string other = First(Lists[main], pool, guid => !Fits(main, guid) && offOk(guid));
                        if (other != null)
                            give(off, other);
                    }
                    if (target[main] == null)
                        give(main, main == 0 && target[off] == null ? ByScore(worn, bag, pool, mainOk)
                            : worn[main] != null && Has(pool, worn[main]) && mainOk(worn[main]) ? worn[main] : null);
                }
                if (target[off] != null || shared || (target[main] != null && BothHands(main, target[main])))
                    continue;
                // A shared shield also takes set 1's second hand, and rules out a two-handed grip there.
                bool shieldOk = main == 0 || ShieldMastery || (target[1] == null && (target[0] == null || !BothHands(0, target[0])));
                string second = First(Lists[off], pool, guid => offOk(guid) && (shieldOk || !IsShield(guid)));
                if (second == null && worn[off] != null && Has(pool, worn[off]) && offOk(worn[off]) && (shieldOk || !IsShield(worn[off])))
                    second = worn[off];
                if (second == null)
                    continue;
                bool shareIt = main == 2 && !ShieldMastery && IsShield(second);
                if (shareIt && target[2] != null && BothHands(2, target[2]))
                    continue;
                give(shareIt ? 1 : off, second);
            }
            return target;
        }

        private static string First(List<GearEntry> list, Dictionary<string, int> pool, Func<string, bool> ok) =>
            list.SelectMany(e => e.Guids).FirstOrDefault(g => Has(pool, g) && ok(g));

        /// <summary>
        /// Set 1 without a listed weapon at hand: the worn one, unless the inventory has a better one with the same
        /// grip. Weapons listed for the other hands are left for them.
        /// </summary>
        private string ByScore(string[] worn, Dictionary<string, int> bag, Dictionary<string, int> pool, Func<string, bool> ok)
        {
            string now = worn[0] != null && Has(pool, worn[0]) && ok(worn[0]) ? worn[0] : null;
            var reserved = new HashSet<string>(Lists.Skip(1).SelectMany(l => l).SelectMany(e => e.Guids));
            bool? grip = now == null ? (bool?)null : Item(now)?.TwoHanded ?? false;
            string best = null;
            float bestScore = now == null ? 0f : Score(now);
            foreach (string guid in bag.Keys.OrderBy(g => g, StringComparer.Ordinal))
            {
                GearItem item = Item(guid);
                if (!Has(bag, guid) || !Has(pool, guid) || item?.Kind != "weapon" || reserved.Contains(guid) || !ok(guid)
                    || (grip != null && item.TwoHanded != grip) || (grip == null && worn[1] != null && BothHands(0, guid)))
                    continue;
                float score = Score(guid);
                if (score > bestScore + 0.01f)
                {
                    best = guid;
                    bestScore = score;
                }
            }
            return best ?? now;
        }
    }
}
