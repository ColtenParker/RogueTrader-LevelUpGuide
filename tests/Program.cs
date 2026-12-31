using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LevelUpGuide;

internal static class Program
{
    private static int s_Failed;

    private static void Check(string what, bool ok)
    {
        if (!ok) s_Failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    // UnsafeLoadFrom: UnityModManager.dll carries the "downloaded file" flag, which .NET would otherwise refuse.
    // args: <folder with the built mod> <game Managed folder> <UnityModManager folder>
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = new AssemblyName(e.Name).Name + ".dll";
            string path = args.Select(a => Path.Combine(a, file)).FirstOrDefault(File.Exists);
            return path == null ? null : Assembly.UnsafeLoadFrom(path);
        };
        Logic(File.ReadAllText(Path.Combine(args[0], "builds.json")));
        GearChecks(GuideData.Parse(File.ReadAllText(Path.Combine(args[0], "builds.json"))),
            GearData.Parse(File.ReadAllText(Path.Combine(args[0], "gear.json"))));
        HandChecks.Run(GearData.Parse(File.ReadAllText(Path.Combine(args[0], "gear.json"))), Check);
        ShipChecks.Run(GearData.Parse(File.ReadAllText(Path.Combine(args[0], "gear.json"))), Check);
        Hooks(Path.Combine(args[0], "LevelUpGuide.dll"));
        Console.WriteLine(s_Failed == 0 ? "All passed." : s_Failed + " failed.");
        return s_Failed == 0 ? 0 : 1;
    }

    private static void Logic(string json)
    {
        GuideData guide = GuideData.Parse(json);
        Check("14 companions", guide.CompanionBuilds.Count() == 14);
        Check("16 player character builds", guide.PlayerBuilds.Count() == 16);
        Check("every build names its author", guide.Builds.All(b => !string.IsNullOrEmpty(b.Author)));
        foreach (Build b in guide.Builds)
        {
            Check($"{b.Companion}: one pick per slot",
                b.Picks.GroupBy(p => (p.Career, p.Rank, p.Group)).All(g => g.Count() == 1));
            Check($"{b.Companion}: picks from join level to 54",
                b.Picks.Min(p => p.Level) > b.JoinLevel && b.Picks.Max(p => p.Level) == 54);
            Check($"{b.Companion}: level matches archetype and rank", b.Picks.All(p =>
                p.Level == p.Rank + new[] { 0, 15, 35 }[b.Careers.FindIndex(c => c.Guid == p.Career)]));
        }

        PlayerBuildChecks(guide);

        Build abelard = guide.ForBlueprint("51604d37ac0e499da70e2c4a4f086066");
        Check("finds Abelard by blueprint", abelard?.Companion == "Abelard");
        Check("unknown unit has no build", guide.ForBlueprint("nope") == null && guide.ForBlueprint(null) == null);
        string warrior = abelard.Careers[0].Guid;
        Check("planned pick", abelard.Suggest(warrior, 4, "Talent", _ => true).Take.Name == "Thick Skin");
        Check("no slot, no advice", abelard.Suggest(warrior, 3, "Talent", _ => true) == null);
        Check("other archetype, no advice", abelard.Suggest("other", 4, "Talent", _ => true) == null);

        // Player took Clenched Teeth at 4 instead: at 5 the missed Thick Skin is offered.
        Suggestion s = abelard.Suggest(warrior, 5, "Talent", p => p.Name != "Clenched Teeth");
        Check("missed talent is offered first", s.IsFallback && s.Take.Name == "Thick Skin");
        // Nothing missed, planned one impossible: the next one is pulled forward.
        s = abelard.Suggest(warrior, 5, "Talent", p => p.Level > 5);
        Check("next talent is pulled forward", s.IsFallback && s.Take.Level > 5);
        s = abelard.Suggest(warrior, 5, "Talent", _ => false);
        Check("nothing fits", s.IsFallback && s.Take == null && s.Planned.Name == "Clenched Teeth");
        // Weapon Skill already maxed: look ahead rather than repeat an earlier characteristic.
        Pick planned = abelard.Find(warrior, 7, "Attribute");
        s = abelard.Suggest(warrior, 7, "Attribute", p => p.Feature != planned.Feature);
        Check("characteristic looks ahead", s.Take.Rank > 7);
    }

    private static void PlayerBuildChecks(GuideData guide)
    {
        foreach (Build b in guide.PlayerBuilds)
        {
            Check($"{b.Companion}: no unit blueprint, starts at level 2, has a background",
                b.Blueprints.Count == 0 && b.JoinLevel == 0 && b.Picks.Min(p => p.Level) == 2 && !string.IsNullOrEmpty(b.Background));
            Check($"{b.Companion}: id finds it", guide.ForPlayer(b.PlayerId) == b);
            Check($"{b.Companion}: says what to pick in character creation", b.Chargen != null
                && new[] { b.Chargen.Homeworld, b.Chargen.Origin, b.Chargen.Triumph, b.Chargen.Darkest, b.Chargen.Stats }
                    .All(x => !string.IsNullOrEmpty(x)));
        }
        foreach (Build b in guide.PlayerBuilds)
            Check($"{b.Companion}: has a description and quiz tags", b.About != null
                && new[] { b.About.Tagline, b.About.Plays, b.About.Compare }.All(x => !string.IsNullOrEmpty(x))
                && (b.About.Range == "melee" || b.About.Range == "ranged") && b.About.Roles.Count > 0
                && new[] { "beginner", "standard", "advanced" }.Contains(b.About.Level));
        QuizChecks(guide);
        Check("the Arbitrator origin's DLC is recorded for Judge Dreadd and The Tax Man only",
            guide.PlayerBuilds.Where(b => b.Dlc.Count > 0).Select(b => b.PlayerId).OrderBy(id => id)
                .SequenceEqual(new[] { "judge-dreadd", "tax-man" })
            && guide.PlayerBuilds.Where(b => b.Dlc.Count > 0)
                .All(b => b.Dlc.SequenceEqual(new[] { "c8d8f708659d4aa9a2c87869337fc66e" })));
        var declined = new List<string>();
        PlayerChoices.Set(declined, "game1", PlayerChoices.NoBuild);
        Check("No build is remembered and is not a build",
            PlayerChoices.Get(declined, "game1") == PlayerChoices.NoBuild && guide.ForPlayer(PlayerChoices.NoBuild) == null);
        Check("player ids are unique", guide.PlayerBuilds.Select(b => b.PlayerId).Distinct().Count() == guide.PlayerBuilds.Count());
        Check("no id, no build", guide.ForPlayer(null) == null && guide.ForPlayer("") == null && guide.ForPlayer("nope") == null);
        Check("blueprint lookup never returns a player build",
            guide.CompanionBuilds.SelectMany(b => b.Blueprints).All(g => !guide.ForBlueprint(g).IsPlayerBuild));

        Build star = guide.ForPlayer("star-child");
        string soldier = star.Careers[0].Guid, tactician = star.Careers[1].Guid;
        Check("fits a fresh character", star.Fits(new string[0]));
        Check("fits its own archetypes", star.Fits(new[] { soldier }) && star.Fits(new[] { soldier, tactician }));
        Check("does not fit another archetype", !star.Fits(new[] { soldier, "other" }));

        var entries = new List<string>();
        Check("no choice yet", PlayerChoices.Get(entries, "game1") == null);
        PlayerChoices.Set(entries, "game1", "star-child");
        PlayerChoices.Set(entries, "game2", "tax-man");
        PlayerChoices.Set(entries, "game1", "arch-cardinal");
        Check("choice per playthrough, last one wins", PlayerChoices.Get(entries, "game1") == "arch-cardinal"
            && PlayerChoices.Get(entries, "game2") == "tax-man" && entries.Count == 2);
        PlayerChoices.Set(entries, "game1", null);
        Check("choice can be cleared", PlayerChoices.Get(entries, "game1") == null && entries.Count == 1);
        Check("no game, no choice", PlayerChoices.Get(entries, null) == null && PlayerChoices.Get(null, "game2") == null);
        Check("a game id that is a prefix of another does not match",
            PlayerChoices.Get(new List<string> { "game22|x" }, "game2") == null);
    }

    private static void QuizChecks(GuideData guide)
    {
        List<Build> all = guide.PlayerBuilds.ToList();
        Func<QuizAnswers, string[]> exact = a => all.Where(b => BuildQuiz.Misses(b, a) == 0).Select(b => b.PlayerId).ToArray();
        Check("no answers: every build fits", exact(new QuizAnswers()).Length == all.Count);
        Check("the two Bladedancer > Executioner builds differ on psychic powers",
            exact(new QuizAnswers { Range = "melee", Psyker = "no" }).Contains("arch-cardinal")
            && !exact(new QuizAnswers { Range = "melee", Psyker = "no" }).Contains("revans-pyromancer")
            && exact(new QuizAnswers { Range = "melee", Psyker = "yes" }).Contains("revans-pyromancer"));
        string[] tanks = exact(new QuizAnswers { Role = "tank" });
        Check("tanks are melee builds", tanks.Length >= 2 && tanks.All(id => guide.ForPlayer(id).About.Range == "melee"));
        Check("new players are never sent to an advanced build",
            exact(new QuizAnswers { Experience = "new" }).All(id => guide.ForPlayer(id).About.Level == "beginner")
            && exact(new QuizAnswers { Experience = "some" }).All(id => guide.ForPlayer(id).About.Level != "advanced"));
        Check("new player, ranged, psyker: the gun wizard",
            exact(new QuizAnswers { Range = "ranged", Psyker = "yes", Experience = "new" }).SequenceEqual(new[] { "spells-and-shells" }));
        var answers = new QuizAnswers { Range = "melee", Role = "tank", Psyker = "yes", Experience = "new" };
        List<Build> ranked = BuildQuiz.Rank(all, answers);
        Check("ranking puts the best fit first and keeps every build",
            ranked.Count == all.Count && ranked[0].PlayerId == "land-raider-redeemer"
            && ranked.Select(b => BuildQuiz.Misses(b, answers)).SequenceEqual(ranked.Select(b => BuildQuiz.Misses(b, answers)).OrderBy(m => m)));
        Check("every quiz answer has at least one build", new[] {
                new QuizAnswers { Range = "melee" }, new QuizAnswers { Range = "ranged" }, new QuizAnswers { Role = "damage" },
                new QuizAnswers { Role = "tank" }, new QuizAnswers { Role = "leader" }, new QuizAnswers { Psyker = "yes" },
                new QuizAnswers { Psyker = "no" }, new QuizAnswers { Experience = "new" } }
            .All(a => exact(a).Length > 0));
    }

    private static void GearChecks(GuideData guide, GearData gear)
    {
        foreach (Build b in guide.Builds)
        {
            GearBuild g = gear.For(b);
            Check($"{b.Companion}: has a gear list and weights", g != null && g.Bis.Count > 10 && g.Weights.Count > 20);
            Check($"{b.Companion}: every listed item exists", g.Bis.SelectMany(x => x.Items).SelectMany(e => e.Guids).All(x => gear.Item(x) != null));
            Check($"{b.Companion}: values its listed Act 4 weapons", g.List("set1main", "4").SelectMany(e => e.Guids)
                .All(x => g.Score(gear.Item(x), gear, s => WeightEdits.Get(null, g, s)) > 0f));
        }
        Check("30 gear lists, one per build", gear.Builds.Count == guide.Builds.Count);

        GearBuild abelard = gear.Builds["abelard"], argenta = gear.Builds["argenta"];
        Func<string, string> id = name => gear.Items.First(i => i.Value.Name == name).Key;
        Check("BIS label joins acts", abelard.Match(id("Malpian Shroud")).Label == "BIS Act 2-4");
        Check("BIS label, one act", abelard.Match(id("Xenopelt Cloak")).Label == "BIS Act 1");
        Check("alternative only", abelard.Match(id("Tactical Genius")).Label == "BIS alternative");
        Check("filled slots are marked", abelard.Match(id("Adaptive Gloves")).Fill && !abelard.Match(id("Pneumo Boots")).Fill);
        Check("unlisted item", abelard.Match(id("Commissar Cap")) == null && abelard.Match(null) == null);
        Check("BIS now or later", abelard.Match(id("Xenopelt Cloak")).NowOrLater(1) && !abelard.Match(id("Xenopelt Cloak")).NowOrLater(2));

        Func<string, float> one = s => 1f;
        GearItem gloves = gear.Item(id("Augmented Gloves"));
        Check("Augmented Gloves: +10 WS, +5 STR", gloves.Stats["WS"] == 10f && gloves.Stats["STR"] == 5f && !gloves.Special);
        Check("score is stat times weight", abelard.Score(gloves, gear, s => s == "WS" ? 2f : 0f) == 20f);
        Check("a melee build has no use for a gun", abelard.Score(gear.Item(id("Shuriken Pistol")), gear, one) == null);
        Check("a build without a shield has no use for one", argenta.Score(gear.Item(id("Heavy Shield")), gear, one) == null
            && abelard.Score(gear.Item(id("Heavy Shield")), gear, one) > 0f);
        var bolter = new GearItem { Kind = "weapon", Range = "Ranged", Family = "none", Type = "none", Stats = { { "WeaponDamage", 10f } } };
        Check("a weapon of another kind counts for less", Math.Abs(argenta.Score(bolter, gear, one).Value - 6f) < 0.01f);

        var edits = new List<string>();
        WeightEdits.Set(edits, abelard, "WS", 2.5f);
        Check("weight can be changed for one build", WeightEdits.Get(edits, abelard, "WS") == 2.5f
            && WeightEdits.Get(edits, argenta, "WS") == argenta.Weights["WS"] && WeightEdits.Any(edits, abelard));
        WeightEdits.Set(edits, abelard, "WS", -1f);
        Check("weight never goes below zero", WeightEdits.Get(edits, abelard, "WS") == 0f && edits.Count == 1);
        WeightEdits.Set(edits, abelard, "WS", abelard.Weights["WS"]);
        Check("setting the build's own weight clears the change", edits.Count == 0);
        WeightEdits.Set(edits, abelard, "STR", 9f);
        WeightEdits.Set(edits, argenta, "BS", 9f);
        WeightEdits.Reset(edits, abelard);
        Check("reset clears one build only", edits.Count == 1 && WeightEdits.Get(edits, argenta, "BS") == 9f);

        Func<string, float, bool, bool, GearCandidate<string>> c = (guid, score, worn, special) =>
            new GearCandidate<string> { Item = guid, Guid = guid, Score = score, Worn = worn, Special = special };
        var list = new[] { new GearEntry { Guids = { "first" } }, new GearEntry { Guids = { "second" } } };
        Check("listed item beats any score", GearChoice.Pick(new[] { c("junk", 99f, false, false), c("second", 0f, false, true) }, list).Item == "second");
        Check("list order decides", GearChoice.Pick(new[] { c("second", 5f, true, false), c("first", 0f, false, false) }, list).Item == "first");
        Check("higher score wins without a listed item", GearChoice.Pick(new[] { c("a", 5f, true, false), c("b", 6f, false, false) }, list).Item == "b");
        Check("equal score keeps the worn item", GearChoice.Pick(new[] { c("a", 5f, false, false), c("b", 5f, true, false) }, list).Item == "b");
        Check("a worn effect is not traded for a few points", GearChoice.Pick(new[] { c("a", 0f, true, true), c("b", 6f, false, false) }, list).Item == "a");
        Check("empty slot, nothing of value", GearChoice.Pick(new[] { c("a", 0f, false, true) }, list) == null);
    }

    private static void Hooks(string dll)
    {
        Assembly mod = Assembly.LoadFrom(dll);
        var harmony = new Harmony("test");
        Type[] types;
        try { types = mod.GetTypes(); }
        catch (ReflectionTypeLoadException e)
        {
            foreach (string m in e.LoaderExceptions.Select(x => x.Message).Distinct()) Check(m, false);
            types = e.Types.Where(t => t != null).ToArray();
        }
        var patches = types.Where(t => t.GetCustomAttributes<HarmonyPatch>().Any()).ToList();
        Check("found the patch classes", patches.Count == 13);
        foreach (Type patch in patches)
        {
            try
            {
                RuntimeHelpers.RunClassConstructor(patch.TypeHandle); // resolves the private fields they use
                List<MethodInfo> done = harmony.CreateClassProcessor(patch).Patch();
                Check($"{patch.Name} applies", done != null && done.Count == 1);
            }
            catch (Exception e) { Check($"{patch.Name}: {e.GetBaseException().Message}", false); }
        }
        try
        {
            RuntimeHelpers.RunClassConstructor(mod.GetType("LevelUpGuide.Advisor").TypeHandle);
            RuntimeHelpers.RunClassConstructor(mod.GetType("LevelUpGuide.AutoSelect").TypeHandle);
            RuntimeHelpers.RunClassConstructor(mod.GetType("LevelUpGuide.GearEquip").TypeHandle);
            Check("private fields of the level up slots exist", true);
        }
        catch (Exception e) { Check("private fields: " + e.GetBaseException().Message, false); }
    }
}
