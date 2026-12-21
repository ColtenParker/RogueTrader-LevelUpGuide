using System;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints.Area;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Persistence;
using Kingmaker.UI.MVVM.VM.CharGen;

namespace LevelUpGuide
{
    /// <summary>
    /// Character creation for a new game: the panel lets the player choose a build there. The new playthrough has no id
    /// yet, so the choice waits in memory and is attached to the game once the game creates its id.
    /// Mercenary creation and appearance changes are left alone.
    /// </summary>
    [HarmonyPatch(typeof(CharGenVM), MethodType.Constructor,
        new[] { typeof(CharGenConfig), typeof(Action), typeof(Action<BaseUnitEntity>), typeof(bool) })]
    internal static class CharGenOpenedPatch
    {
        private static void Postfix(CharGenVM __instance, CharGenConfig config, bool isCustomCompanionChargen)
        {
            try
            {
                if (config?.Mode == CharGenConfig.CharGenMode.NewGame && !isCustomCompanionChargen)
                {
                    Panel.CharGen = __instance;
                    Main.ForgetPendingBuild();
                }
            }
            catch (Exception e) { Main.Report("character creation opened", e); }
        }
    }

    /// <summary>Character creation closed. Unless the player confirmed it, the choice made there is dropped.</summary>
    [HarmonyPatch(typeof(CharGenVM), "DisposeImplementation")]
    internal static class CharGenClosedPatch
    {
        private static void Postfix(CharGenVM __instance)
        {
            if (Panel.CharGen != __instance)
                return;
            Panel.CharGen = null;
            if (!Main.IsCharGenCompleted)
                Main.ForgetPendingBuild();
        }
    }

    /// <summary>The player confirmed character creation: the game starts a few frames later. It is marked before the
    /// method runs because the method itself disposes character creation; if it fails, the mark is taken back.</summary>
    [HarmonyPatch(typeof(CharGenVM), "CloseWithComplete")]
    internal static class CharGenCompletedPatch
    {
        private static void Prefix(CharGenVM __instance)
        {
            if (Panel.CharGen == __instance)
                Main.CharGenCompleted();
        }

        private static Exception Finalizer(CharGenVM __instance, Exception __exception)
        {
            // Still open means the game was not started (it is closed after the new game begins loading).
            if (__exception != null && Panel.CharGen == __instance)
                Main.CharGenCompleted(false);
            return __exception;
        }
    }

    /// <summary>The new game has just received its id: the build chosen in character creation becomes its build.</summary>
    [HarmonyPatch(typeof(Game), nameof(Game.LoadNewGame), new[] { typeof(BlueprintAreaPreset), typeof(SaveInfo) })]
    internal static class NewGamePatch
    {
        private static void Postfix()
        {
            try { Main.ApplyPendingBuild(); }
            catch (Exception e) { Main.Report("new game", e); }
        }
    }
}
