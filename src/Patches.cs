using System;
using HarmonyLib;
using Kingmaker.UI.MVVM.View.ServiceWindows.CharacterInfo.Sections.Careers.Common;
using Kingmaker.UI.MVVM.View.ServiceWindows.CharacterInfo.Sections.Careers.Common.CareerPathProgression.Items;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.CareerPath;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry;
using Kingmaker.UI.MVVM.VM.ServiceWindows.CharacterInfo.Sections.Careers.RankEntry.Feature;
using TMPro;

namespace LevelUpGuide
{
    /// <summary>
    /// The game already marks "recommended" options and sorts them to the top. For companions with a build that
    /// flag now means "the guide's pick for this exact slot".
    /// </summary>
    [HarmonyPatch(typeof(BaseRankEntryFeatureVM), nameof(BaseRankEntryFeatureVM.IsRecommended), MethodType.Getter)]
    internal static class RecommendedOptionPatch
    {
        private static void Postfix(BaseRankEntryFeatureVM __instance, ref bool __result)
        {
            if (!Main.Enabled || !Main.Settings.MarkPicks)
                return;
            try
            {
                bool? pick = Advisor.IsGuidePick(__instance);
                if (pick.HasValue)
                    __result = pick.Value;
            }
            catch (Exception e) { Main.Report("recommended option", e); }
        }
    }

    /// <summary>Same idea for the archetype list.</summary>
    [HarmonyPatch(typeof(CareerPathVM), "UpdateRecommendation")]
    internal static class RecommendedArchetypePatch
    {
        private static void Postfix(CareerPathVM __instance)
        {
            if (!Main.Enabled || !Main.Settings.MarkPicks)
                return;
            try
            {
                Build build = Advisor.BuildFor(__instance.Unit);
                if (build != null)
                    __instance.IsRecommended.Value = build.UsesCareer(__instance.CareerPath.AssetGuid);
            }
            catch (Exception e) { Main.Report("recommended archetype", e); }
        }
    }

    /// <summary>Heroic act upgrades are drawn without a recommend mark, so the text says it.</summary>
    [HarmonyPatch(typeof(RankEntryUltimateFeatureUpgradeItemCommonView), "BindViewImplementation")]
    internal static class HeroicActUpgradePatch
    {
        private static readonly AccessTools.FieldRef<RankEntryUltimateFeatureUpgradeItemCommonView, TextMeshProUGUI> s_Text =
            AccessTools.FieldRefAccess<RankEntryUltimateFeatureUpgradeItemCommonView, TextMeshProUGUI>("m_Description");

        private static void Postfix(RankEntryUltimateFeatureUpgradeItemCommonView __instance)
        {
            if (!Main.Enabled || !Main.Settings.MarkPicks)
                return;
            try
            {
                if (__instance.GetViewModel() is BaseRankEntryFeatureVM option && Advisor.IsGuidePick(option) == true)
                {
                    TextMeshProUGUI text = s_Text(__instance);
                    text.text = "<b><color=#B8860B>[Guide's pick]</color></b> " + text.text;
                }
            }
            catch (Exception e) { Main.Report("heroic act upgrade", e); }
        }
    }

    /// <summary>A choice can change what is available in later slots within the same frame.</summary>
    [HarmonyPatch(typeof(RankEntrySelectionVM), nameof(RankEntrySelectionVM.UpdateState))]
    internal static class SelectionChangedPatch
    {
        private static void Prefix() => Advisor.Invalidate();
        private static void Postfix() => Advisor.Invalidate();
    }

    /// <summary>Tells the panel which level up window is open.</summary>
    [HarmonyPatch(typeof(UnitProgressionCommonView), "BindViewImplementation")]
    internal static class WindowOpenedPatch
    {
        private static void Postfix(UnitProgressionCommonView __instance) => Panel.Window = __instance;
    }
}
