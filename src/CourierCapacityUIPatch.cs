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
            // must share that parent; using panel-mid mixes two coordinate spaces
            // and sends the label/input to the upper-right of the window.
            Transform parent = sliderRect.parent;
            float rowY = sliderRect.anchoredPosition.y - 42f;
            float sliderWidth = Mathf.Max(160f, sliderRect.rect.width);
            capacityLabel = CreateTextClone(dispenserWindow.maxChargePowerValue, parent, "courier-capacity-label");
            RectTransform labelRect = capacityLabel.rectTransform;
            CopyAnchors(sliderRect, labelRect);
            labelRect.sizeDelta = new Vector2(190f, 30f);
            labelRect.anchoredPosition = new Vector2(
                sliderRect.anchoredPosition.x - sliderWidth * 0.5f - 103f,
                rowY);
            capacityLabel.alignment = TextAnchor.MiddleRight;
            capacityLabel.text = "单次货运数量（0=原版）";

            GameObject inputObject = new GameObject("courier-capacity-input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField));
            inputObject.transform.SetParent(parent, false);
            RectTransform inputRect = inputObject.GetComponent<RectTransform>();
            CopyAnchors(sliderRect, inputRect);
            inputRect.sizeDelta = new Vector2(120f, 30f);
            inputRect.anchoredPosition = new Vector2(
                sliderRect.anchoredPosition.x - sliderWidth * 0.5f + 60f,
                rowY);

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

        private static void CopyAnchors(RectTransform source, RectTransform target)
        {
            target.anchorMin = source.anchorMin;
            target.anchorMax = source.anchorMax;
            target.pivot = source.pivot;
            target.localScale = Vector3.one;
        }
    }
}
