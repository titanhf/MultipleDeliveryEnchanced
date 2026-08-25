using HarmonyLib;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MultipleDelivery_MOD.src
{
    /// <summary>
    /// Adds a per-dispenser, direct courier load setting to the normal dispenser window.
    /// A value of zero follows the current vanilla technology value.
    /// </summary>
    internal static class CourierCapacityUIPatch
    {
        private const int MaxCourierCarries = 1000000;

        private static InputField capacityInput;
        private static Text capacityLabel;
        private static UIDispenserWindow dispenserWindow;
        private static int displayedPlanetId;
        private static int displayedDispenserId;

        [HarmonyPatch(typeof(VFPreload), "InvokeOnLoadWorkEnded")]
        [HarmonyPostfix]
        [HarmonyPriority(-100)]
        public static void CreateCapacityEditor()
        {
            if (capacityInput != null) {
                return;
            }

            GameObject windowObject = GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Dispenser Window");
            GameObject panelObject = GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Dispenser Window/panel-mid");
            if (windowObject == null || panelObject == null) {
                MultipleDelivery.LogWarning("Could not create courier-capacity UI: dispenser window was not found.");
                return;
            }

            dispenserWindow = windowObject.GetComponent<UIDispenserWindow>();
            if (dispenserWindow == null || dispenserWindow.maxChargePowerValue == null) {
                MultipleDelivery.LogWarning("Could not create courier-capacity UI: text template was not found.");
                return;
            }

            RectTransform sliderRect = dispenserWindow.maxChargePowerSlider != null
                ? dispenserWindow.maxChargePowerSlider.GetComponent<RectTransform>()
                : null;
            if (sliderRect == null) {
                MultipleDelivery.LogWarning("Could not create courier-capacity UI: charge-power slider was not found.");
                return;
            }

            // The slider lives inside a nested settings container. New controls
            // must share that parent; using panel-mid mixes two coordinate spaces.
            // Positions must be derived from the slider's rendered corners, NOT
            // from its anchoredPosition: that value is relative to the slider's
            // own anchor/pivot setup, and guessing it has already sent this row
            // outside the window twice (upper-right once, lower-left once).
            Transform parent = sliderRect.parent;
            Vector3[] sliderCorners = new Vector3[4];
            sliderRect.GetWorldCorners(sliderCorners);
            Vector3 sliderBottomLeft = parent.InverseTransformPoint(sliderCorners[0]);
            float rowY = sliderBottomLeft.y - 24f;

            capacityLabel = CreateTextClone(dispenserWindow.maxChargePowerValue, parent, "courier-capacity-label");
            RectTransform labelRect = capacityLabel.rectTransform;
            SetCenterAnchors(labelRect);
            labelRect.sizeDelta = new Vector2(190f, 30f);
            labelRect.localPosition = new Vector3(sliderBottomLeft.x - 103f, rowY, 0f);
            capacityLabel.alignment = TextAnchor.MiddleRight;
            capacityLabel.text = "单次货运数量（0=原版）";

            GameObject inputObject = new GameObject("courier-capacity-input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField));
            inputObject.transform.SetParent(parent, false);
            RectTransform inputRect = inputObject.GetComponent<RectTransform>();
            SetCenterAnchors(inputRect);
            inputRect.sizeDelta = new Vector2(120f, 30f);
            inputRect.localPosition = new Vector3(sliderBottomLeft.x + 60f, rowY, 0f);

            MultipleDelivery.LogInfo(string.Format(
                "Courier capacity row created under '{0}': slider bottom-left=({1:F1}, {2:F1}), rowY={3:F1}",
                parent.name, sliderBottomLeft.x, sliderBottomLeft.y, rowY));

            Image background = inputObject.GetComponent<Image>();
            background.color = new Color(0.055f, 0.09f, 0.11f, 0.92f);

            Text inputText = CreateTextClone(dispenserWindow.maxChargePowerValue, inputObject.transform, "text");
            inputText.alignment = TextAnchor.MiddleCenter;
            inputText.raycastTarget = false;
            Stretch(inputText.rectTransform, 6f, 4f);

            Text placeholder = CreateTextClone(dispenserWindow.maxChargePowerValue, inputObject.transform, "placeholder");
            placeholder.text = "0";
            placeholder.alignment = TextAnchor.MiddleCenter;
            placeholder.color = new Color(1f, 1f, 1f, 0.25f);
            placeholder.raycastTarget = false;
            Stretch(placeholder.rectTransform, 6f, 4f);

            capacityInput = inputObject.GetComponent<InputField>();
            capacityInput.targetGraphic = background;
            capacityInput.textComponent = inputText;
            capacityInput.placeholder = placeholder;
            capacityInput.contentType = InputField.ContentType.IntegerNumber;
            capacityInput.characterLimit = 7;
            capacityInput.lineType = InputField.LineType.SingleLine;
            capacityInput.onEndEdit.AddListener(OnCapacityEndEdit);
        }

        [HarmonyPatch(typeof(UIDispenserWindow), "OnDispenserIdChange")]
        [HarmonyPostfix]
        public static void OnDispenserIdChange(UIDispenserWindow __instance)
        {
            RefreshCapacityEditor(__instance, true);
        }

        [HarmonyPatch(typeof(UIDispenserWindow), "_OnUpdate")]
        [HarmonyPostfix]
        public static void OnWindowUpdate(UIDispenserWindow __instance)
        {
            RefreshCapacityEditor(__instance, false);
        }

        private static void RefreshCapacityEditor(UIDispenserWindow window, bool force)
        {
            if (capacityInput == null || window == null || window.factory == null || window.dispenserId <= 0) {
                if (capacityInput != null) {
                    capacityInput.gameObject.SetActive(false);
                }
                if (capacityLabel != null) {
                    capacityLabel.gameObject.SetActive(false);
                }
                displayedPlanetId = 0;
                displayedDispenserId = 0;
                return;
            }

            int planetId = window.factory.planet.id;
            int dispenserId = window.dispenserId;
            bool targetChanged = planetId != displayedPlanetId || dispenserId != displayedDispenserId;

            capacityInput.gameObject.SetActive(true);
            capacityLabel.gameObject.SetActive(true);
            if ((force || targetChanged) && !capacityInput.isFocused) {
                int configured = DispenserMutiFilterManager.Instance.GetConfiguredCourierCarries(planetId, dispenserId);
                capacityInput.SetTextWithoutNotify(configured.ToString());
            }
            displayedPlanetId = planetId;
            displayedDispenserId = dispenserId;
        }

        private static void OnCapacityEndEdit(string value)
        {
            if (dispenserWindow == null || dispenserWindow.factory == null || dispenserWindow.dispenserId <= 0) {
                return;
            }

            int courierCarries;
            if (!int.TryParse(value, out courierCarries)) {
                courierCarries = 0;
            }
            courierCarries = Math.Max(0, Math.Min(MaxCourierCarries, courierCarries));
            int planetId = dispenserWindow.factory.planet.id;
            int dispenserId = dispenserWindow.dispenserId;
            DispenserMutiFilterManager.Instance.SetCourierCarries(planetId, dispenserId, courierCarries);
            capacityInput.SetTextWithoutNotify(courierCarries.ToString());
        }

        private static Text CreateTextClone(Text template, Transform parent, string name)
        {
            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, parent);
            clone.name = name;
            clone.transform.localScale = Vector3.one;
            return clone.GetComponent<Text>();
        }

        private static void Stretch(RectTransform rect, float horizontalInset, float verticalInset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(horizontalInset, verticalInset);
            rect.offsetMax = new Vector2(-horizontalInset, -verticalInset);
            rect.localScale = Vector3.one;
        }

        private static void SetCenterAnchors(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
        }
    }
}
