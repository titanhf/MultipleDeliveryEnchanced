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
        private static RectTransform windowRect;
        private static RectTransform sliderRect;
        private static Text powerRowLabel;
        private static bool fitIneffective;
        private static int displayedPlanetId;
        private static int displayedDispenserId;

        private const float FitMargin = 16f;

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

            sliderRect = dispenserWindow.maxChargePowerSlider != null
                ? dispenserWindow.maxChargePowerSlider.GetComponent<RectTransform>()
                : null;
            if (sliderRect == null) {
                MultipleDelivery.LogWarning("Could not create courier-capacity UI: charge-power slider was not found.");
                return;
            }

            // The slider lives inside the 'max-charging-power' row container.
            // New controls must share that parent; using panel-mid mixes two
            // coordinate spaces. All positioning happens in ApplyRowLayout from
            // rendered corners, NOT from anchoredPosition (anchor/pivot dependent,
            // already sent the row outside the window twice).
            windowRect = windowObject.GetComponent<RectTransform>();
            Transform parent = sliderRect.parent;
            powerRowLabel = FindPowerRowLabel(parent);

            capacityLabel = CreateTextClone(dispenserWindow.maxChargePowerValue, parent, "courier-capacity-label");
            RectTransform labelRect = capacityLabel.rectTransform;
            SetCenterAnchors(labelRect);
            labelRect.sizeDelta = new Vector2(200f, 30f);
            capacityLabel.alignment = TextAnchor.MiddleLeft;
            capacityLabel.text = "单次货运数量（0=原版）";

            GameObject inputObject = new GameObject("courier-capacity-input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField));
            inputObject.transform.SetParent(parent, false);
            RectTransform inputRect = inputObject.GetComponent<RectTransform>();
            SetCenterAnchors(inputRect);
            inputRect.sizeDelta = new Vector2(120f, 30f);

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

            ApplyRowLayout();
        }

        [HarmonyPatch(typeof(UIDispenserWindow), "OnDispenserIdChange")]
        [HarmonyPostfix]
        public static void OnDispenserIdChange(UIDispenserWindow __instance)
        {
            // The game re-applies its own window size when the window opens, so
            // the preload-time layout does not survive; redo it on every open.
            fitIneffective = false;
            ApplyRowLayout();
            RefreshCapacityEditor(__instance, true);
        }

        /// <summary>
        /// Positions the label/input as a row below the max-charging-power row
        /// and grows the window until the row fits inside it. Idempotent; must
        /// run again whenever the game may have re-laid-out the window.
        /// </summary>
        private static void ApplyRowLayout()
        {
            if (capacityInput == null || capacityLabel == null || sliderRect == null || windowRect == null) {
                return;
            }

            Transform parent = sliderRect.parent;
            Vector3[] corners = new Vector3[4];
            sliderRect.GetWorldCorners(corners);
            Vector3 sliderBottomLeft = parent.InverseTransformPoint(corners[0]);
            float rowY = sliderBottomLeft.y - 24f;

            // Align the label's left edge with the vanilla row label so the two
            // rows read as one settings column.
            float labelLeft = sliderBottomLeft.x - 152f;
            if (powerRowLabel != null) {
                powerRowLabel.rectTransform.GetWorldCorners(corners);
                labelLeft = parent.InverseTransformPoint(corners[0]).x;
            }

            RectTransform labelRect = capacityLabel.rectTransform;
            labelRect.localPosition = new Vector3(labelLeft + labelRect.sizeDelta.x * 0.5f, rowY, 0f);

            // Input starts after the label text, but never left of the slider.
            float inputLeft = Mathf.Max(sliderBottomLeft.x, labelLeft + capacityLabel.preferredWidth + 12f);
            RectTransform inputRect = (RectTransform)capacityInput.transform;
            inputRect.localPosition = new Vector3(inputLeft + inputRect.sizeDelta.x * 0.5f, rowY, 0f);

            FitWindowHeight(inputRect);
        }

        private static void FitWindowHeight(RectTransform rowRect)
        {
            float deficit = RowBottomDeficit(rowRect, FitMargin);
            if (deficit <= 0.5f) {
                return;
            }
            // How much clearance one unit of extra height buys depends on the
            // window pivot and the row's anchoring, so measure instead of
            // assuming and iterate until the row clears the bottom edge.
            for (int i = 0; i < 4 && deficit > 0.5f; i++) {
                windowRect.sizeDelta = new Vector2(windowRect.sizeDelta.x, windowRect.sizeDelta.y + deficit);
                float remaining = RowBottomDeficit(rowRect, FitMargin);
                if (remaining >= deficit - 0.5f) {
                    fitIneffective = true;
                    MultipleDelivery.LogWarning(string.Format(
                        "Courier capacity fit: growing the window has no effect (row anchored to bottom?), remaining deficit {0:F1}",
                        remaining));
                    return;
                }
                deficit = remaining;
            }
            MultipleDelivery.LogInfo(string.Format(
                "Courier capacity fit: window resized to {0:F0}x{1:F0}, remaining deficit {2:F1}",
                windowRect.sizeDelta.x, windowRect.sizeDelta.y, deficit));
        }

        private static float RowBottomDeficit(RectTransform rowRect, float margin)
        {
            Vector3[] corners = new Vector3[4];
            windowRect.GetWorldCorners(corners);
            float windowBottom = windowRect.InverseTransformPoint(corners[0]).y;
            rowRect.GetWorldCorners(corners);
            float rowBottom = windowRect.InverseTransformPoint(corners[0]).y;
            return windowBottom + margin - rowBottom;
        }

        private static Text FindPowerRowLabel(Transform parent)
        {
            for (int i = 0; i < parent.childCount; i++) {
                Text text = parent.GetChild(i).GetComponent<Text>();
                if (text != null && text != dispenserWindow.maxChargePowerValue) {
                    return text;
                }
            }
            return null;
        }

        [HarmonyPatch(typeof(UIDispenserWindow), "_OnUpdate")]
        [HarmonyPostfix]
        public static void OnWindowUpdate(UIDispenserWindow __instance)
        {
            RefreshCapacityEditor(__instance, false);

            // Self-heal if the game re-laid-out the window after our open-time
            // pass; fitIneffective stops a hopeless case from retrying per frame.
            if (!fitIneffective && capacityInput != null && windowRect != null
                && capacityInput.gameObject.activeSelf
                && RowBottomDeficit((RectTransform)capacityInput.transform, FitMargin) > 0.5f) {
                ApplyRowLayout();
            }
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
