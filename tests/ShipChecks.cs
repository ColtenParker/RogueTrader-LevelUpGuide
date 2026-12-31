using System;
using System.Collections.Generic;
using System.Linq;
using LevelUpGuide;

/// <summary>What "Equip best" plans for the voidship, on the real part data.</summary>
internal static class ShipChecks
{
    private static readonly string[] s_Lists = { "prow", "prow", "dorsal", "side", "side", "shield", "armour", "auger", "drive", "arsenal1", "arsenal2" };
    private static readonly string[] s_Weapons = { "Prow", "Prow", "Dorsal", "Port", "Starboard" };
    // The sword-class frigate the game starts with.
    private static readonly string[] s_Start = { "Voss-Pattern Torpedo Tubes (Plasma)", null, null, "Mars-Pattern Macro-Battery",
        "Mars-Pattern Macro-Battery", "Single Void Shield Array", "Military Plasteel Voidship Plating", "Mark-100 Augur Array",
        "Lathe-Pattern 2a Engine", "Maintenance Deck", null };

    public static void Run(GearData gear, Action<string, bool> check)
    {
        check("four ship styles with weights", gear.Ship.Styles.Count == 4
            && gear.Ship.Styles.Values.All(s => s.Weights.Count > 20 && s.Title != null && s.About != null && s.Author == "Revan619"));
        check("every listed ship part exists", gear.Ship.Styles.Values.SelectMany(s => s.Bis).SelectMany(b => b.Items)
            .All(e => e.Guids.Count > 0 && e.Guids.All(g => gear.ShipItem(g) != null)));
        check("ship parts and character items do not overlap", !gear.ShipItems.Keys.Any(gear.Items.ContainsKey));
        check("part names are unique, so no enemy copy slipped in",
            gear.ShipItems.Values.GroupBy(i => i.Name).All(g => g.Count() == 1));
        check("every part goes somewhere", gear.ShipItems.Values.All(i => s_Lists.Select((l, n) => Place(l, n, null)).Any(p => p.Takes(i))));

        Func<string, string> id = name => name == null ? null : gear.ShipItems.Single(i => i.Value.Name == name).Key;
        Func<string, string, string[], string[], string[]> plan = (style, fight, worn, bag) =>
        {
            GearBuild build = gear.Ship.Styles[style];
            var planner = new ShipPlanner { Style = build, Situation = fight, Item = gear.ShipItem, Weight = s => WeightEdits.Get(null, build, s) };
            planner.Places = s_Lists.Select((l, i) => Place(l, i, id(worn[i]))).ToList();
            foreach (var g in bag.GroupBy(n => n))
                planner.Bag[id(g.Key)] = g.Count();
            string[] target = planner.Plan();
            check($"{style}/{fight}: every part fits its place", target.Select((g, i) => g == null || planner.Places[i].Takes(gear.ShipItem(g))).All(x => x));
            foreach (var g in target.Where(t => t != null).GroupBy(t => t))
                check($"{style}/{fight}: enough copies of {gear.ShipItem(g.Key).Name}",
                    g.Count() <= bag.Count(n => id(n) == g.Key) + worn.Count(n => id(n) == g.Key));
            return target.Select(g => gear.ShipItem(g)?.Name).ToArray();
        };
        Action<string, string[], int, string> at = (what, got, place, expected) => check($"{what}: {got[place] ?? "-"}", got[place] == expected);

        foreach (string style in gear.Ship.Styles.Keys)
            check($"{style}: nothing in the bag, nothing changes", plan(style, "any", s_Start, new string[0]).SequenceEqual(s_Start));

        string[] all = gear.ShipItems.Values.SelectMany(i => new[] { i.Name, i.Name }).ToArray();
        string[] lance = plan("lance", "any", s_Start, all);
        at("lance style takes a lance in the prow", lance, 0, "Voidsunder Lance Battery");
        at("lance style takes the listed dorsal lance", lance, 2, "Godsbane Lance Weapon");
        check("lance style uses the Focusing Lens", lance.Contains("Focusing Lens"));
        string[] ram = plan("ram", "any", s_Start, all);
        at("ram style keeps its shield when ramming", ram, 5, "Deceiver Shifting Shield");
        at("ram style armours the front", ram, 6, "Voidship Tech-Chains");
        string[] torpedo = plan("torpedo", "any", s_Start, all);
        check("torpedo style installs the listed fighters", torpedo.Contains("Fighters Deck (Wrath Starfighters)"));
        string[] broadside = plan("broadside", "any", s_Start, all);
        check("broadside takes the listed plasma battery on both sides", broadside[3] == "Archeotech Plasma Battery" && broadside[4] == broadside[3]);
        at("broadside takes the listed shield", broadside, 5, "Archeotech Glimmer-Pattern Void Shield Array");
        string[] flak = plan("broadside", "aeldari", s_Start, all);
        check("against Aeldari: dual-module batteries with flak", flak[3] == "Stygian-Pattern Dual-Module Macro-Battery" && flak[4] == flak[3]
            && flak.Contains("Flak Ammo Arsenal (Upgrade)") && !flak.Contains("Flak Ammo Arsenal"));

        string[] ship = (string[])s_Start.Clone();
        ship[3] = "Hecutor-Pattern Plasma Battery";
        string[] one = plan("broadside", "any", ship, new[] { "Archeotech Plasma Battery" });
        check("one better battery replaces the weaker side", one[3] == "Hecutor-Pattern Plasma Battery" && one[4] == "Archeotech Plasma Battery");
        ship[4] = "Hecutor-Pattern Plasma Battery";
        check("flak is not installed on plasma guns", !plan("broadside", "aeldari", ship, new[] { "Flak Ammo Arsenal" }).Contains("Flak Ammo Arsenal"));
        ship[0] = "Mezoa Lance Weapon";
        check("fighters are not installed without torpedo tubes",
            !plan("torpedo", "any", ship, new[] { "Fighters Deck (Fury Interceptors)" }).Contains("Fighters Deck (Fury Interceptors)"));
        string[] tubes = plan("broadside", "any", s_Start, new[] { "Titanforge Lance Weapon", "Voidsunder Lance Battery", "Fighters Deck (Fury Interceptors)" });
        check("listed fighters keep a place for torpedo tubes", tubes[0] == "Voss-Pattern Torpedo Tubes (Plasma)"
            && tubes[1] == "Voidsunder Lance Battery" && tubes.Contains("Fighters Deck (Fury Interceptors)"));
        string[] lances = plan("broadside", "any", s_Start, new[] { "Titanforge Lance Weapon", "Voidsunder Lance Battery" });
        check("without fighters the lances take both places", lances[0] != s_Start[0] && lances[1] != null);
        var fitted = s_Start.Take(5).Select((n, i) => (s_Weapons[i], gear.ShipItem(id(n)))).ToList();
        check("only arsenals can be useless on a ship", gear.ShipItems.Values.Where(i => i.Kind != "ship-arsenal").All(i => ShipPlanner.Works(i, fitted))
            && !ShipPlanner.Works(gear.ShipItem(id("Disruption Plasma Arsenal")), fitted) && ShipPlanner.Works(gear.ShipItem(id("Flak Ammo Arsenal")), fitted));
        ship[1] = "Plasma Autoloader";
        at("an unscored effect is not traded for points", plan("broadside", "any", ship, new[] { "Titanforge Lance Weapon" }), 1, "Plasma Autoloader");
        ship = (string[])s_Start.Clone();
        ship[10] = "Fighters Deck (Fury Interceptors)";
        string[] stay = plan("torpedo", "any", ship, new[] { "Power Shield Amplifier" });
        check("a listed arsenal stays in its place", stay[10] == "Fighters Deck (Fury Interceptors)" && stay[9] == "Power Shield Amplifier");

        // Any ship, any bag: applying the plan and planning again must change nothing.
        var random = new Random(7);
        var names = gear.ShipItems.Values.Select(i => i.Name).ToArray();
        int unstable = 0;
        for (int n = 0; n < 3000; n++)
        {
            GearBuild build = gear.Ship.Styles.Values.ElementAt(n % 4);
            string fight = n % 8 < 4 ? "any" : "aeldari";
            var bag = new Dictionary<string, int>();
            for (int i = random.Next(25); i > 0; i--)
                bag[id(names[random.Next(names.Length)])] = 1 + random.Next(2);
            string[] worn = s_Start.Select(id).ToArray();
            for (int round = 0; round < 3; round++)
            {
                var planner = new ShipPlanner { Style = build, Situation = fight, Item = gear.ShipItem, Weight = s => WeightEdits.Get(null, build, s),
                    Places = s_Lists.Select((l, i) => Place(l, i, worn[i])).ToList(), Bag = new Dictionary<string, int>(bag) };
                string[] target = planner.Plan();
                if (target.SequenceEqual(worn))
                    break;
                if (round == 1 && unstable++ < 3)
                    Console.WriteLine($"      {build.Key}/{fight}: " + string.Join("; ", target.Select((g, i) => (g, i)).Where(t => t.g != worn[t.i])
                        .Select(t => $"{s_Lists[t.i]} {gear.ShipItem(worn[t.i])?.Name ?? "-"} -> {gear.ShipItem(t.g)?.Name ?? "-"}")));
                foreach (string g in target.Where((g, i) => g != worn[i]).Where(g => g != null))
                    bag[g] = (bag.TryGetValue(g, out int have) ? have : 0) - 1;
                foreach (string g in worn.Where((g, i) => g != target[i]).Where(g => g != null))
                    bag[g] = (bag.TryGetValue(g, out int have) ? have : 0) + 1;
                if (bag.Values.Any(v => v < 0))
                    check("never uses a part that is not there", false);
                foreach (string g in bag.Where(b => b.Value == 0).Select(b => b.Key).ToList())
                    bag.Remove(g);
                worn = target;
            }
        }
        check($"one click is enough on 3000 random ships ({unstable} needed another)", unstable == 0);
    }

    private static ShipPlace Place(string list, int index, string worn) =>
        new ShipPlace { List = list, Weapon = index < s_Weapons.Length ? s_Weapons[index] : null, Worn = worn };
}
