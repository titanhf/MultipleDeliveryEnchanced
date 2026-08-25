using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.UI;

namespace MultipleDelivery_MOD.src
{
    /// <summary>
    /// Extends both dispenser presentations in the Control Panel:
    /// the compact result row and the selected-dispenser inspector.
    /// </summary>
    internal static class UIControlPanelPatch
    {
        private const float InspectorExtraRowHeight = 90f;
        private const float InspectorFilterSpacing = 60f;
        private const float InspectorRowLeftMargin = 44f;

        private sealed class EntrySlot
        {
            public CanvasGroup group;
            public UIButton button;
            public Image image;
            public Text countText;
        }

        private sealed class InspectorLayout
        {
            public UIFilter[] filters;
            public readonly RectTransform[] slotEmpties = new RectTransform[6];
            public readonly RectTransform[] slotItems = new RectTransform[6];
            public readonly Dictionary<RectTransform, Vector2> settingPositions = new Dictionary<RectTransform, Vector2>();
            public RectTransform storageModeBox;
        }

        private static readonly Dictionary<int, EntrySlot[]> entrySlots = new Dictionary<int, EntrySlot[]>();
        private static readonly Dictionary<int, InspectorLayout> inspectorLayouts = new Dictionary<int, InspectorLayout>();

        [HarmonyPatch(typeof(UIControlPanelDispenserEntry), "_OnCreate")]
        [HarmonyPostfix]
        public static void EntryOnCreate(UIControlPanelDispenserEntry __instance)
        {
            EnsureEntrySlots(__instance);
        }

        [HarmonyPatch(typeof(UIControlPanelDispenserEntry), "_OnUpdate")]
        [HarmonyPostfix]
        public static void EntryOnUpdate(UIControlPanelDispenserEntry __instance)
        {
            EntrySlot[] slots = EnsureEntrySlots(__instance);
            if (slots == null || __instance.dispenser == null || __instance.factory == null) {
                return;
            }

            int[] itemIds = GetAllFilters(__instance.factory.planet.id, __instance.dispenser);
            for (int i = 0; i < slots.Length; i++) {
                UpdateEntrySlot(slots[i], __instance.dispenser, itemIds[i]);
            }
        }

        [HarmonyPatch(typeof(UIControlPanelDispenserEntry), "_OnDestroy")]
        [HarmonyPrefix]
        public static void EntryOnDestroy(UIControlPanelDispenserEntry __instance)
        {
            entrySlots.Remove(__instance.GetInstanceID());
        }

        [HarmonyPatch(typeof(UIControlPanelDispenserInspector), "_OnCreate")]
        [HarmonyPrefix]
        public static void InspectorOnCreatePrefix(UIControlPanelDispenserInspector __instance)
        {
            // Reserve a second row inside the delivery section. The original method
            // captures this height and subsequently moves warning/power sections.
            if (__instance.deliveryRectTransform != null) {
                __instance.deliveryRectTransform.sizeDelta = new Vector2(
                    __instance.deliveryRectTransform.sizeDelta.x,
                    __instance.deliveryRectTransform.sizeDelta.y + InspectorExtraRowHeight);
            }
        }

        [HarmonyPatch(typeof(UIControlPanelDispenserInspector), "_OnCreate")]
        [HarmonyPostfix]
        public static void InspectorOnCreatePostfix(UIControlPanelDispenserInspector __instance)
        {
            EnsureInspectorLayout(__instance);
        }

        [HarmonyPatch(typeof(UIControlPanelDispenserInspector), "_OnUpdate")]
        [HarmonyPostfix]
        public static void InspectorOnUpdate(UIControlPanelDispenserInspector __instance)
        {
            InspectorLayout layout = EnsureInspectorLayout(__instance);
            if (layout == null || __instance.dispenser == null || __instance.factory == null || __instance.dispenser.id <= 0) {
                return;
            }

            ApplyInspectorRowLayout(layout, __instance);
            ApplyInspectorSettingsOffset(layout, __instance.dispenser.playerMode);
            for (int i = 0; i < layout.filters.Length; i++) {
                layout.filters[i].OnUpdate(__instance.dispenser, __instance.factory, __instance.dispenser.id);
            }
        }

        [HarmonyPatch(typeof(UIControlPanelDispenserInspector), "_OnDestroy")]
        [HarmonyPrefix]
        public static void InspectorOnDestroy(UIControlPanelDispenserInspector __instance)
        {
            inspectorLayouts.Remove(__instance.GetInstanceID());
        }

        private static EntrySlot[] EnsureEntrySlots(UIControlPanelDispenserEntry entry)
        {
            if (entry == null || entry.transitItemGroup == null || entry.transitItemButton == null || entry.transitItemImage == null || entry.transitItemText == null) {
                return null;
            }

            int key = entry.GetInstanceID();
            EntrySlot[] existing;
            if (entrySlots.TryGetValue(key, out existing)) {
                return existing;
            }

            EntrySlot[] slots = new EntrySlot[6];
            slots[0] = new EntrySlot {
                group = entry.transitItemGroup,
                button = entry.transitItemButton,
                image = entry.transitItemImage,
                countText = entry.transitItemText
            };

            RectTransform originalRect = entry.transitItemGroup.transform as RectTransform;
            Vector2 origin = originalRect != null ? originalRect.anchoredPosition : Vector2.zero;
            Vector3 originalScale = entry.transitItemGroup.transform.localScale;
            Vector3 compactScale = originalScale * 0.58f;
            entry.transitItemGroup.transform.localScale = compactScale;
            if (originalRect != null) {
                originalRect.anchoredPosition = origin;
            }

            string buttonPath = RelativePath(entry.transitItemGroup.transform, entry.transitItemButton.transform);
            string imagePath = RelativePath(entry.transitItemGroup.transform, entry.transitItemImage.transform);
            string textPath = RelativePath(entry.transitItemGroup.transform, entry.transitItemText.transform);

            for (int i = 1; i < slots.Length; i++) {
                GameObject clone = UnityEngine.Object.Instantiate(entry.transitItemGroup.gameObject, entry.transitItemGroup.transform.parent);
                clone.name = "multi-transit-item-" + (i + 1);
                clone.transform.localScale = compactScale;
                RectTransform cloneRect = clone.transform as RectTransform;
                if (cloneRect != null) {
                    cloneRect.anchoredPosition = origin + new Vector2(i * 42f, 0f);
                }

                Transform buttonTransform = FindRelative(clone.transform, buttonPath);
                Transform imageTransform = FindRelative(clone.transform, imagePath);
                Transform textTransform = FindRelative(clone.transform, textPath);
                slots[i] = new EntrySlot {
                    group = clone.GetComponent<CanvasGroup>(),
                    button = buttonTransform != null ? buttonTransform.GetComponent<UIButton>() : null,
                    image = imageTransform != null ? imageTransform.GetComponent<Image>() : null,
                    countText = textTransform != null ? textTransform.GetComponent<Text>() : null
                };
            }

            // Six compact cells share one row so they cannot overlap the next entry.
            entrySlots[key] = slots;
            return slots;
        }

        private static void UpdateEntrySlot(EntrySlot slot, DispenserComponent dispenser, int itemId)
        {
            if (slot == null || slot.group == null) {
                return;
            }

            ItemProto itemProto = itemId > 0 ? LDB.items.Select(itemId) : null;
            bool visible = itemProto != null;
            slot.group.alpha = visible ? 1f : 0f;
            slot.group.blocksRaycasts = visible;
            if (!visible) {
                return;
            }

            if (slot.image != null) {
                slot.image.sprite = itemProto.iconSprite;
            }
            if (slot.button != null) {
                slot.button.tips.itemId = itemId;
                slot.button.tips.itemInc = 0;
                slot.button.tips.itemCount = 0;
                slot.button.tips.type = UIButton.ItemTipType.Other;
            }
            if (slot.countText != null) {
                CalculateStorageTotalCount(dispenser, itemId, out int count, out int inc);
                slot.countText.text = count.ToString();
                if (slot.button != null) {
                    slot.button.tips.itemCount = count;
                    slot.button.tips.itemInc = inc;
                }
            }
        }

        private static InspectorLayout EnsureInspectorLayout(UIControlPanelDispenserInspector inspector)
        {
            if (inspector == null || inspector.selectItemButton == null || inspector.itemButton == null) {
                return null;
            }

            int key = inspector.GetInstanceID();
            InspectorLayout existing;
            if (inspectorLayouts.TryGetValue(key, out existing)) {
                return existing;
            }

            RectTransform emptyRect = inspector.selectItemButton.transform as RectTransform;
            RectTransform itemRect = inspector.itemButton.transform as RectTransform;
            if (emptyRect == null || itemRect == null) {
                return null;
            }

            InspectorLayout layout = new InspectorLayout {
                filters = new UIFilter[5],
                storageModeBox = inspector.storageModeBox
            };
            layout.slotEmpties[0] = emptyRect;
            layout.slotItems[0] = itemRect;
            for (int i = 0; i < layout.filters.Length; i++) {
                GameObject emptyClone = UnityEngine.Object.Instantiate(inspector.selectItemButton.gameObject, inspector.selectItemButton.transform.parent);
                GameObject itemClone = UnityEngine.Object.Instantiate(inspector.itemButton.gameObject, inspector.itemButton.transform.parent);
                emptyClone.name = "multi-filter-empty-" + (i + 2);
                itemClone.name = "multi-filter-item-" + (i + 2);
                emptyClone.transform.localScale = Vector3.one;
                itemClone.transform.localScale = Vector3.one;
                layout.slotEmpties[i + 1] = emptyClone.transform as RectTransform;
                layout.slotItems[i + 1] = itemClone.transform as RectTransform;
                layout.filters[i] = new UIFilter(i, emptyClone, itemClone, inspector.transform);
            }

            RememberSettingRoots(layout, inspector);
            ApplyInspectorRowLayout(layout, inspector);
            ApplyInspectorSettingsOffset(layout, EPlayerDeliveryMode.None);
            inspectorLayouts[key] = layout;
            return layout;
        }

        /// <summary>
        /// Lays the six slots out left-to-right (vanilla slot first, matching the
        /// entry row) starting from the delivery section's rendered left edge.
        /// The slots' parents sit in a coordinate space whose origin is nowhere
        /// near the visible panel, so fixed anchoredPosition offsets have already
        /// pushed slots off the panel; measuring the delivery rect is the only
        /// reliable reference. Runs every update so it survives game re-layouts.
        /// </summary>
        private static void ApplyInspectorRowLayout(InspectorLayout layout, UIControlPanelDispenserInspector inspector)
        {
            if (inspector.deliveryRectTransform == null) {
                return;
            }
            Vector3[] corners = new Vector3[4];
            inspector.deliveryRectTransform.GetWorldCorners(corners);
            Vector3 deliveryLeft = corners[0];
            for (int i = 0; i < layout.slotEmpties.Length; i++) {
                float offset = InspectorRowLeftMargin + i * InspectorFilterSpacing;
                PositionSlot(layout.slotEmpties[i], deliveryLeft, offset);
                PositionSlot(layout.slotItems[i], deliveryLeft, offset);
            }
        }

        private static void PositionSlot(RectTransform rect, Vector3 worldReference, float offset)
        {
            RectTransform parentRect = rect != null ? rect.parent as RectTransform : null;
            if (parentRect == null) {
                return;
            }
            float left = parentRect.InverseTransformPoint(worldReference).x;
            Vector3 position = rect.localPosition;
            rect.localPosition = new Vector3(left + offset, position.y, position.z);
        }

        private static void RememberSettingRoots(InspectorLayout layout, UIControlPanelDispenserInspector inspector)
        {
            Transform[] controls = {
                inspector.playerModeToggle != null ? inspector.playerModeToggle.transform : null,
                inspector.storageModeToggle != null ? inspector.storageModeToggle.transform : null,
                inspector.playerModeText != null ? inspector.playerModeText.transform : null,
                inspector.storageModeText != null ? inspector.storageModeText.transform : null,
                inspector.storageModeButton != null ? inspector.storageModeButton.transform : null,
                inspector.playerModeSwitch != null ? inspector.playerModeSwitch.transform : null,
                inspector.storageModeSwitch != null ? inspector.storageModeSwitch.transform : null,
                inspector.recycleAllToggle != null ? inspector.recycleAllToggle.transform : null,
                inspector.storageModeIcon != null ? inspector.storageModeIcon.transform : null,
                inspector.pairTipText != null ? inspector.pairTipText.transform : null
            };

            Transform itemRoot1 = DirectChildOf(inspector.deliveryRectTransform, inspector.selectItemButton.transform);
            Transform itemRoot2 = DirectChildOf(inspector.deliveryRectTransform, inspector.itemButton.transform);
            foreach (Transform control in controls) {
                Transform root = DirectChildOf(inspector.deliveryRectTransform, control);
                RectTransform rect = root as RectTransform;
                if (rect == null || root == itemRoot1 || root == itemRoot2 || rect == layout.storageModeBox || layout.settingPositions.ContainsKey(rect)) {
                    continue;
                }
                layout.settingPositions[rect] = rect.anchoredPosition;
            }
        }

        private static void ApplyInspectorSettingsOffset(InspectorLayout layout, EPlayerDeliveryMode playerMode)
        {
            foreach (KeyValuePair<RectTransform, Vector2> pair in layout.settingPositions) {
                if (pair.Key != null) {
                    pair.Key.anchoredPosition = new Vector2(pair.Value.x, pair.Value.y - InspectorExtraRowHeight);
                }
            }
            if (layout.storageModeBox != null) {
                float baseY = playerMode == EPlayerDeliveryMode.Recycle ? -62f : -42f;
                layout.storageModeBox.anchoredPosition = new Vector2(layout.storageModeBox.anchoredPosition.x, baseY - InspectorExtraRowHeight);
            }
        }

        private static Transform DirectChildOf(Transform ancestor, Transform descendant)
        {
            if (ancestor == null || descendant == null) {
                return null;
            }
            Transform current = descendant;
            while (current.parent != null && current.parent != ancestor) {
                current = current.parent;
            }
            return current.parent == ancestor ? current : null;
        }

        private static int[] GetAllFilters(int planetId, DispenserComponent dispenser)
        {
            int[] result = new int[6];
            result[0] = dispenser.filter;
            Dictionary<int, int[]> planetData = DispenserMutiFilterManager.Instance.GetMutiFilterdata(planetId);
            int[] extra;
            if (planetData != null && planetData.TryGetValue(dispenser.id, out extra) && extra != null) {
                int count = Mathf.Min(5, extra.Length);
                for (int i = 0; i < count; i++) {
                    result[i + 1] = extra[i];
                }
            }
            return result;
        }

        private static void CalculateStorageTotalCount(DispenserComponent dispenser, int itemId, out int count, out int inc)
        {
            count = 0;
            inc = 0;
            if (dispenser == null || dispenser.storage == null || itemId <= 0) {
                return;
            }

            StorageComponent storage = dispenser.storage;
            do {
                count += storage.GetItemCount(itemId, out int itemInc);
                inc += itemInc;
                storage = storage.previousStorage;
            }
            while (storage != null);
        }

        private static string RelativePath(Transform root, Transform child)
        {
            if (root == child) {
                return string.Empty;
            }
            List<string> names = new List<string>();
            Transform current = child;
            while (current != null && current != root) {
                names.Add(current.name);
                current = current.parent;
            }
            names.Reverse();
            return string.Join("/", names.ToArray());
        }

        private static Transform FindRelative(Transform root, string path)
        {
            return string.IsNullOrEmpty(path) ? root : root.Find(path);
        }
    }

    /// <summary>
    /// Makes the control panel's item filter match dispensers on any of the six
    /// filter slots instead of only the vanilla slot. Vanilla only tests
    /// DispenserComponent.filter, so multi-item dispensers were filtered out
    /// unless the vanilla slot happened to hold the selected item.
    /// </summary>
    internal static class UIControlPanelWindowFilterPatch
    {
        [HarmonyPatch(typeof(UIControlPanelWindow), "DetermineFilterResults")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> DetermineFilterResults_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            FieldInfo dispenserFilter = AccessTools.Field(typeof(DispenserComponent), nameof(DispenserComponent.filter));
            MethodInfo itemFilterPass = AccessTools.Method(typeof(ControlPanelFilter), nameof(ControlPanelFilter.ItemFilterPass));
            MethodInfo replacement = AccessTools.Method(typeof(UIControlPanelWindowFilterPatch), nameof(DispenserItemFilterPass));
            // The dispenser branch is the only place ItemFilterPass is fed from
            // DispenserComponent.filter (station branches read StationStore.itemId):
            //   [ldloc dispenser][ldfld DispenserComponent.filter][call ItemFilterPass]
            // Rewriting to [ldloc dispenser][call DispenserItemFilterPass] keeps the
            // dispenser on the stack so the helper can look up the mod slots.
            for (int i = 1; i < list.Count; i++) {
                if (list[i].Calls(itemFilterPass) && list[i - 1].LoadsField(dispenserFilter)) {
                    list[i - 1].opcode = OpCodes.Call;
                    list[i - 1].operand = replacement;
                    list.RemoveAt(i);
                    return list;
                }
            }
            MultipleDelivery.LogWarning("Control panel filter transpiler: pattern not found, item filter only matches the vanilla slot.");
            return list;
        }

        public static bool DispenserItemFilterPass(ref ControlPanelFilter filter, DispenserComponent dispenser)
        {
            if (filter.ItemFilterPass(dispenser.filter)) {
                return true;
            }
            int planetId = FindDispenserPlanetId(dispenser);
            if (planetId <= 0) {
                return false;
            }
            Dictionary<int, int[]> planetData = DispenserMutiFilterManager.Instance.GetMutiFilterdata(planetId);
            int[] extra;
            if (planetData == null || !planetData.TryGetValue(dispenser.id, out extra) || extra == null) {
                return false;
            }
            for (int i = 0; i < extra.Length; i++) {
                if (extra[i] > 0 && filter.ItemFilterPass(extra[i])) {
                    return true;
                }
            }
            return false;
        }

        // DispenserComponent carries no planet reference, and dispenser ids are
        // only unique per planet, so identify the owning factory by reference.
        private static int FindDispenserPlanetId(DispenserComponent dispenser)
        {
            GameData data = GameMain.data;
            if (data == null || dispenser == null || dispenser.id <= 0) {
                return 0;
            }
            for (int i = 0; i < data.factoryCount; i++) {
                PlanetFactory factory = data.factories[i];
                if (factory == null || factory.transport == null) {
                    continue;
                }
                DispenserComponent[] pool = factory.transport.dispenserPool;
                if (pool != null && dispenser.id < pool.Length && ReferenceEquals(pool[dispenser.id], dispenser)) {
                    return factory.planetId;
                }
            }
            return 0;
        }
    }
}
