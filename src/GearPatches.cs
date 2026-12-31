using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints.Items;
using Kingmaker.Code.UI.MVVM.View.Slots;
using Kingmaker.Code.UI.MVVM.VM.ServiceWindows.Inventory;
using Kingmaker.Code.UI.MVVM.VM.ShipCustomization;
using Kingmaker.Code.UI.MVVM.VM.Slots;
using Kingmaker.Code.UI.MVVM.VM.Tooltip.Bricks;
using Kingmaker.Code.UI.MVVM.VM.Tooltip.Templates;
using Kingmaker.Code.UI.MVVM.VM.WarningNotification;
using Kingmaker.EntitySystem.Entities.Base;
using Kingmaker.EntitySystem.Persistence;
using Kingmaker.GameCommands;
using Kingmaker.Items;
using Kingmaker.PubSubSystem;
using Kingmaker.PubSubSystem.Core;
using Owlcat.Runtime.UI.Tooltips;
using UnityEngine;
using UnityEngine.UI;

namespace LevelUpGuide
{
    /// <summary>Adds who the item is good for to the end of its tooltip.</summary>
    [HarmonyPatch(typeof(TooltipTemplateItem), nameof(TooltipTemplateItem.GetBody))]
    internal static class GearTooltipPatch
    {
        private static readonly AccessTools.FieldRef<TooltipTemplateItem, BlueprintItem> s_Blueprint =
            AccessTools.FieldRefAccess<TooltipTemplateItem, BlueprintItem>("m_BlueprintItem");
        private static readonly AccessTools.FieldRef<TooltipTemplateItem, bool> s_Comparative =
            AccessTools.FieldRefAccess<TooltipTemplateItem, bool>("m_Comparative");

        private static void Postfix(TooltipTemplateItem __instance, ref IEnumerable<ITooltipBrick> __result)
        {
            // The comparison tooltips beside the main one show what is worn already.
            if (!Main.Enabled || !Main.Settings.GearTooltip || s_Comparative(__instance))
                return;
            try
            {
                List<string> lines = GearAdvisor.TooltipLines(s_Blueprint(__instance));
                if (lines.Count > 0)
                    __result = __result.Concat(new ITooltipBrick[]
                    {
                        new TooltipBrickSeparator(TooltipBrickElementType.Small),
                        new TooltipBrickText("<b>Gear guide</b>\n" + string.Join("\n", lines.ToArray()), TooltipTextType.Simple)
                    });
            }
            catch (Exception e) { Main.Report("item tooltip", e); }
        }
    }

    /// <summary>
    /// Every item icon in the inventory, loot windows, vendors and cargo is drawn by this view, so one patch marks them all.
    /// </summary>
    [HarmonyPatch(typeof(ItemSlotBaseView), "BindViewImplementation")]
    internal static class GearIconPatch
    {
        private static void Postfix(ItemSlotBaseView __instance)
        {
            try
            {
                ItemSlotVM slot = __instance.SlotVM;
                bool wearing = slot is EquipSlotVM || slot is ShipComponentSlotVM || slot is AugmentationsSlotVM;
                GearMark mark = __instance.GetComponent<GearMark>();
                if (mark == null && (wearing || slot == null))
                    return;
                (mark != null ? mark : __instance.gameObject.AddComponent<GearMark>()).View = wearing ? null : __instance;
            }
            catch (Exception e) { Main.Report("item icon", e); }
        }
    }

    /// <summary>The gold (BIS) or green (upgrade) arrow in the corner of an item icon.</summary>
    internal sealed class GearMark : MonoBehaviour
    {
        public ItemSlotBaseView View;
        private Image m_Image;
        private string m_Guid;
        private float m_NextCheck;

        private void OnEnable() => m_NextCheck = 0f;

        private void Update()
        {
            BlueprintItem blueprint = null;
            try
            {
                blueprint = Main.Enabled && Main.Settings.GearMarks && View != null ? View.SlotVM?.Item?.Value?.Blueprint : null;
                string guid = blueprint?.AssetGuid;
                if (guid == m_Guid && Time.unscaledTime < m_NextCheck)
                    return;
                m_Guid = guid;
                m_NextCheck = Time.unscaledTime + 1f;
                Show(blueprint == null ? GearAdvisor.Mark.None : GearAdvisor.MarkFor(blueprint));
            }
            catch (Exception e)
            {
                m_NextCheck = Time.unscaledTime + 5f;
                Main.Report("item mark", e);
            }
        }

        private void Show(GearAdvisor.Mark mark)
        {
            if (mark == GearAdvisor.Mark.None)
            {
                if (m_Image != null)
                    m_Image.gameObject.SetActive(false);
                return;
            }
            if (m_Image == null)
            {
                m_Image = new GameObject("GearGuideMark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                m_Image.transform.SetParent(transform, false);
                m_Image.raycastTarget = false; // clicks and hovers belong to the item
                m_Image.preserveAspect = true;
                RectTransform area = m_Image.rectTransform;
                area.anchorMin = new Vector2(0.04f, 0.64f);
                area.anchorMax = new Vector2(0.36f, 0.96f);
                area.offsetMin = area.offsetMax = Vector2.zero;
            }
            m_Image.transform.SetAsLastSibling();
            m_Image.sprite = mark == GearAdvisor.Mark.Bis ? Bis : Upgrade;
            m_Image.gameObject.SetActive(true);
        }

        private static Sprite s_Bis, s_Upgrade;
        private static Sprite Bis => s_Bis != null ? s_Bis : s_Bis = Draw(new Color(1f, 0.78f, 0.2f), true);
        private static Sprite Upgrade => s_Upgrade != null ? s_Upgrade : s_Upgrade = Draw(new Color(0.35f, 0.9f, 0.35f), false);

        /// <summary>An up arrow, or a diamond for BIS, with a dark edge so it reads on any icon.</summary>
        private static Sprite Draw(Color color, bool diamond)
        {
            const int Size = 32;
            Func<int, int, int, bool> inside = (x, y, grow) =>
            {
                float dx = Mathf.Abs(x - 15.5f), dy = y - 15.5f;
                if (diamond)
                    return dx + Mathf.Abs(dy) <= 11f + grow;
                bool head = dy >= -grow && dx <= 12f - dy + grow && dy <= 12f + grow;
                bool stem = dx <= 4f + grow && dy <= 0f && dy >= -12f - grow;
                return head || stem;
            };
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < Size; x++)
                for (int y = 0; y < Size; y++)
                    texture.SetPixel(x, y, inside(x, y, 0) ? color : inside(x, y, 3) ? new Color(0f, 0f, 0f, 0.9f) : Color.clear);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
        }
    }

    /// <summary>Says so when an item someone wants is sent to cargo. The item still goes.</summary>
    [HarmonyPatch(typeof(GameCommandQueueExtensions), nameof(GameCommandQueueExtensions.TransferItemsToCargo))]
    internal static class GearCargoPatch
    {
        private static void Prefix(List<EntityRef<ItemEntity>> items)
        {
            if (!Main.Enabled || !Main.Settings.GearAlerts || items == null)
                return;
            try { GearAlerts.Say("Sent to cargo", items.Select(i => i.Entity?.Blueprint)); }
            catch (Exception e) { Main.Report("cargo warning", e); }
        }
    }

    /// <summary>A short message when a BIS item or an upgrade reaches the shared inventory.</summary>
    internal sealed class GearAlerts : IItemsCollectionHandler
    {
        private static GearAlerts s_Instance;
        private static readonly List<ItemEntity> s_New = new List<ItemEntity>();
        private static float s_SayAt;

        public static void Create()
        {
            if (s_Instance == null)
                EventBus.Subscribe(s_Instance = new GearAlerts());
        }

        public static void Remove()
        {
            if (s_Instance != null)
                EventBus.Unsubscribe(s_Instance);
            s_Instance = null;
            s_New.Clear();
        }

        public void HandleItemsAdded(ItemsCollection collection, ItemEntity item, int count)
        {
            try
            {
                if (!Main.Enabled || !Main.Settings.GearAlerts || Main.GameId == null || LoadingProcess.Instance.IsLoadingInProcess
                    || collection != Game.Instance.Player.Inventory || item?.HoldingSlot != null
                    || (Main.Gear?.Item(item?.Blueprint?.AssetGuid) == null && Main.Gear?.ShipItem(item?.Blueprint?.AssetGuid) == null))
                    return;
                s_New.Add(item);
                s_SayAt = Time.unscaledTime + 0.4f; // taking everything adds the items one by one: say it once
            }
            catch (Exception e) { Main.Report("loot alert", e); }
        }

        public void HandleItemsRemoved(ItemsCollection collection, ItemEntity item, int count) { }

        /// <summary>Called every frame.</summary>
        public static void Tick()
        {
            if (s_New.Count == 0 || Time.unscaledTime < s_SayAt)
                return;
            // Taking one item off a stack to wear it also counts as adding it; by now it is in its slot.
            BlueprintItem[] items = s_New.Where(i => i.HoldingSlot == null).Select(i => i.Blueprint).ToArray();
            s_New.Clear();
            if (Main.GameId != null)
                Say("Gear guide", items);
        }

        public static void Say(string prefix, IEnumerable<BlueprintItem> items)
        {
            const int Most = 3;
            List<string> wanted = items.Where(i => i != null).Distinct()
                .Select(i => (i.Name, Who: GearAdvisor.WhoWants(i))).Where(x => x.Who != null)
                .Select(x => $"{x.Name} for {x.Who}").ToList();
            if (wanted.Count == 0)
                return;
            string text = $"{prefix}: " + string.Join("; ", wanted.Take(Most).ToArray())
                + (wanted.Count > Most ? $"; and {wanted.Count - Most} more" : "");
            EventBus.RaiseEvent(delegate(IWarningNotificationUIHandler h)
            {
                h.HandleWarning(text, addToLog: true, WarningNotificationFormat.Attention, withSound: false);
            });
        }
    }
}
