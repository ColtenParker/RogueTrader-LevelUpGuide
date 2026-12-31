using System;
using System.Collections.Generic;
using System.Linq;
using LevelUpGuide;

/// <summary>
/// "Equip best" for weapons, played out against the game's own hand rules (HandSlot.OnItemInserted,
/// OnBeforeItemRemoved and HandsEquipmentSet.ClearForShieldInOtherSet), copied here so the game need not run.
/// </summary>
internal static class HandChecks
{
    private sealed class GameHands
    {
        public readonly string[] Slot = new string[4];
        public readonly Dictionary<string, int> Bag = new Dictionary<string, int>();
        public bool Mastery;
        public Func<int, string, bool> Both;
        public Func<string, bool> Shield;
        private readonly bool[] m_Override = new bool[2]; // the set's second hand shows the other set's shield

        private int Real(int hand) => hand == 1 && m_Override[0] ? 3 : hand == 3 && m_Override[1] ? 1 : hand;
        public string Seen(int hand) => Slot[Real(hand)];
        public bool Shared => m_Override[0] || m_Override[1];

        public void Add(string item) => Bag[item] = (Bag.TryGetValue(item, out int n) ? n : 0) + 1;

        public void Remove(int hand) => RemoveReal(Real(hand));

        private void RemoveReal(int hand)
        {
            string item = Slot[hand];
            if (item == null)
                return;
            if (Shield(item) && !Mastery)
                m_Override[1 - hand / 2] = false;
            Slot[hand] = null;
            Add(item);
        }

        public void Insert(int hand, string item)
        {
            hand = Real(hand);
            if (!Bag.TryGetValue(item, out int n) || n == 0)
                throw new InvalidOperationException("not in the inventory");
            RemoveReal(hand);
            Bag[item]--;
            Slot[hand] = item;
            int set = hand / 2, pair = hand ^ 1, otherMain = (1 - set) * 2, otherOff = otherMain + 1;
            bool main = hand % 2 == 0;
            if (!Mastery && (!main || Both(hand, item)) && Shield(Slot[otherOff]))
                RemoveReal(otherOff);
            if (!Shield(item))
            {
                if (main && Both(hand, item))
                    Remove(pair);
                else if (!main && !Both(hand, item))
                {
                    if (Slot[pair] != null && Both(pair, Slot[pair]))
                        RemoveReal(pair);
                }
                else if (!main)
                {
                    RemoveReal(pair);
                    RemoveReal(hand);
                    Insert(pair, item);
                }
                return;
            }
            if (Slot[pair] != null && Both(pair, Slot[pair]))
                RemoveReal(pair);
            if (Mastery)
                return;
            if (Slot[otherMain] != null && Both(otherMain, Slot[otherMain]))
                RemoveReal(otherMain);
            RemoveReal(otherOff);
            m_Override[1 - set] = true;
        }

        public string Everything() => string.Join(",", Bag.SelectMany(b => Enumerable.Repeat(b.Key, b.Value))
            .Concat(Slot.Where(s => s != null)).OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    private static readonly string[] s_Lists = { "set1main", "set1off", "set2main", "set2off" };

    private static HandPlanner Planner(GearData gear, GearBuild build, string act, GameHands game)
    {
        var planner = new HandPlanner
        {
            Bag = new Dictionary<string, int>(game.Bag), ShieldMastery = game.Mastery, Item = gear.Item, BothHands = game.Both,
            Fits = (hand, guid) => gear.Item(guid).Kind == "weapon" || hand % 2 == 1,
            Score = guid => build.Score(gear.Item(guid), gear, s => WeightEdits.Get(null, build, s)) ?? 0f
        };
        for (int i = 0; i < 4; i++)
        {
            planner.Lists[i] = build.List(s_Lists[i], act).ToList();
            planner.Worn[i] = i == 3 && game.Shared ? null : game.Seen(i);
        }
        return planner;
    }

    /// <summary>Plans and applies as GearEquip does: empty the changed hands, then fill them. Returns the changes made.</summary>
    private static int Click(GearData gear, GearBuild build, string act, GameHands game, out string[] target)
    {
        HandPlanner planner = Planner(gear, build, act, game);
        target = planner.Plan();
        string[] wanted = target;
        int[] changed = Enumerable.Range(0, 4).Where(i => wanted[i] != planner.Worn[i]).ToArray();
        foreach (int hand in changed)
            game.Remove(hand);
        foreach (int hand in changed.Where(h => wanted[h] != null))
            game.Insert(hand, wanted[hand]);
        return changed.Length;
    }

    private static GameHands Game(GearData gear, bool mastery, bool oneHanded) => new GameHands
    {
        Mastery = mastery, Shield = g => g != null && gear.Item(g).Kind == "shield",
        Both = (hand, g) => !oneHanded && gear.Item(g).Kind == "weapon" && gear.Item(g).TwoHanded
    };

    public static void Run(GearData gear, Action<string, bool> check)
    {
        var random = new Random(40000);
        string[] weapons = gear.Items.Where(i => i.Value.Kind == "weapon" || i.Value.Kind == "shield").Select(i => i.Key).ToArray();
        int plays = 0, unstable = 0, lost = 0, missed = 0, disarmed = 0;
        string example = "";
        foreach (GearBuild build in gear.Builds.Values)
            for (int act = 1; act <= 4; act++)
            {
                string a = act.ToString();
                string[] listed = build.Bis.Where(b => b.Slot.StartsWith("set")).SelectMany(b => b.Items).SelectMany(e => e.Guids).Distinct().ToArray();
                string[] now = s_Lists.SelectMany(s => build.List(s, a)).SelectMany(e => e.Guids).ToArray();
                for (int n = 0; n < 250; n++)
                {
                    GameHands game = Game(gear, random.Next(2) == 0, random.Next(4) == 0);
                    int count = random.Next(1, 8);
                    for (int i = 0; i < count; i++)
                    {
                        string[] from = random.Next(5) == 0 || listed.Length == 0 ? weapons : random.Next(2) == 0 && now.Length > 0 ? now : listed;
                        game.Add(from[random.Next(from.Length)]);
                    }
                    for (int hand = 0; hand < 4; hand++) // a random start, reached through the game's rules
                    {
                        string[] have = game.Bag.Where(b => b.Value > 0 && (hand % 2 == 1 || gear.Item(b.Key).Kind == "weapon")).Select(b => b.Key).ToArray();
                        if (have.Length > 0 && random.Next(3) > 0)
                            game.Insert(hand, have[random.Next(have.Length)]);
                    }
                    string before = game.Everything(), start = string.Join(" | ", game.Slot.Select(g => g == null ? "-" : gear.Item(g).Name).ToArray());
                    bool armed = game.Slot[0] != null;
                    Click(gear, build, a, game, out string[] target);
                    plays++;
                    if (game.Everything() != before)
                        lost++;
                    if (Enumerable.Range(0, 4).Any(i => !(i == 3 && game.Shared) && game.Seen(i) != target[i]))
                        missed++;
                    if (armed && game.Slot[0] == null && game.Seen(1) == null)
                        disarmed++;
                    if (Click(gear, build, a, game, out _) != 0)
                    {
                        unstable++;
                        if (example == "")
                            example = $"  e.g. {build.Key} act {a} from {start}";
                    }
                }
            }
        check($"equip best: {plays} random loadouts keep every item", plays == 30000 && lost == 0);
        check($"equip best: the game ends up with what was planned ({missed} did not)", missed == 0);
        check($"equip best: a second click changes nothing ({unstable} did){example}", unstable == 0);
        check($"equip best: never leaves set 1 empty when it held a weapon ({disarmed} did)", disarmed == 0);

        Func<string, string> id = name => gear.Items.First(i => i.Value.Name == name).Key;
        Action<string, string, string, bool, string[], string[], string[]> play = (what, key, act, mastery, worn, bag, expected) =>
        {
            GameHands game = Game(gear, mastery, false);
            for (int i = 0; i < 4; i++)
                if (worn[i] != null)
                {
                    game.Add(id(worn[i]));
                    game.Insert(i, id(worn[i]));
                }
            foreach (string item in bag)
                game.Add(id(item));
            Click(gear, gear.Builds[key], act, game, out _);
            string got = string.Join(" | ", Enumerable.Range(0, 4).Select(i => game.Seen(i) == null ? "-" : gear.Item(game.Seen(i)).Name).ToArray());
            check($"{what}: {got}", got == string.Join(" | ", expected.Select(e => e ?? "-").ToArray()));
        };
        play("a listed two-hander is not put in the second hand", "pc-navy-breacher", "4", true, new string[4],
            new[] { "Tearing Vengeance", "Excruciating Shriek" }, new[] { "Tearing Vengeance", null, null, null });
        play("a weapon moves to the hand it is listed for", "heinrix", "4", false, new[] { "Cursebringer", "Veilrender", null, null },
            new[] { "Incinerator" }, new[] { "Incinerator", "Cursebringer", null, null });
        play("two copies fill both hands", "kibellah", "4", false, new string[4],
            new[] { "Imminent Torment", "Imminent Torment" }, new[] { "Imminent Torment", "Imminent Torment", null, null });
        play("Shield Mastery pairs a shield set with a two-handed set", "abelard", "2", true, new[] { "Heavy Maul", "Heavy Shield", null, null },
            new[] { "Heavy Emergency Cutter" }, new[] { "Heavy Maul", "Heavy Shield", "Heavy Emergency Cutter", null });
        play("without it the shield wins", "abelard", "2", false, new[] { "Heavy Maul", null, "Heavy Emergency Cutter", null },
            new[] { "Heavy Shield" }, new[] { "Heavy Maul", "Heavy Shield", null, "Heavy Shield" });
        play("a weapon listed for set 2 goes there", "argenta", "2", false, new[] { "Modified Bolter", null, null, null },
            new[] { "Fiery Retribution" }, new[] { "Modified Bolter", null, "Fiery Retribution", null });
    }
}
