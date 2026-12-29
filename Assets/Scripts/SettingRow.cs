using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Shows a settings button as a row: a coloured icon badge, the setting's
    /// name, and on the right an on/off switch, the chosen value or an arrow.
    /// The game keeps writing "NAME: VALUE" into the button's original label,
    /// which stays hidden; the row reads it whenever it changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingRow : MonoBehaviour
    {
        private const float SwitchWidth = 96f, SwitchHeight = 52f, Knob = 40f;
        [SerializeField] private Text source;
        [SerializeField] private Text nameText;
        [SerializeField] private Text valueText;
        [SerializeField] private Text chevron;
        [SerializeField] private RoundedPanel badge;
        [SerializeField] private RoundedPanel track;
        [SerializeField] private RoundedPanel knob;
        private Button button;
        private CanvasGroup group;
        private string shownText, shownName;
        private Vector2 shownSize;
        private bool switchOn;
        private float knobAt = -1f;

        /// <summary>Turns a settings button into a row; calling it again changes nothing.</summary>
        public static SettingRow Attach(Button target)
        {
            if (target == null) return null;
            var row = target.GetComponent<SettingRow>();
            if (row == null) row = target.gameObject.AddComponent<SettingRow>();
            row.Build();
            return row;
        }

        /// <summary>"SOUND: ON" → ("Sound", "ON"); "PRIVACY POLICY" → ("Privacy policy", null).</summary>
        public static void Split(string text, out string name, out string value)
        {
            text = text ?? "";
            int colon = text.IndexOf(':');
            name = Sentence(colon < 0 ? text : text.Substring(0, colon));
            value = colon < 0 ? null : text.Substring(colon + 1).Trim();
        }

        /// <summary>"HOW TO PLAY" → "How to play".</summary>
        public static string Sentence(string words)
        {
            words = (words ?? "").Trim().ToLowerInvariant();
            return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words.Substring(1);
        }

        /// <summary>The icon and badge colour for a settings button, by its name and current value.</summary>
        public static string Glyph(string buttonName, string value, out Color tint)
        {
            bool off = value == "OFF";
            switch (buttonName)
            {
                case "Settings Sound": tint = UiStyle.Orange; return off ? UiStyle.VolumeOff : UiStyle.VolumeOn;
                case "Settings Quiet Audio": tint = UiStyle.Teal; return UiStyle.Tune;
                case "Settings Music": tint = UiStyle.Berry; return off ? UiStyle.MusicOff : UiStyle.Music;
                case "Settings Motion": tint = UiStyle.Blue; return UiStyle.Air;
                case "Settings Vibration": tint = UiStyle.Lavender; return UiStyle.Vibration;
                case "Settings Scenery": tint = UiStyle.Leaf; return UiStyle.Landscape;
                case "Settings Graphics": tint = UiStyle.Gold; return UiStyle.Sparkle;
                case "Settings Privacy": tint = UiStyle.Slate; return UiStyle.Privacy;
                case "Settings Controls": tint = UiStyle.Orange; return UiStyle.Help;
                default: tint = UiStyle.Slate; return UiStyle.Settings;
            }
        }

        private void Build()
        {
            button = GetComponent<Button>();
            UiStyle.Paint(button.targetGraphic as RoundedPanel, ButtonLook.Cream, 6f);
            UiStyle.NeutralTints(button);
            if (source == null)
                foreach (Text text in GetComponentsInChildren<Text>(true))
                    if (!UiStyle.IsIcon(text) && text != nameText && text != valueText) { source = text; break; }
            if (source != null) source.enabled = false;
            var rect = (RectTransform)transform;
            if (badge == null)
            {
                badge = UiStyle.Badge(rect, UiStyle.Settings, UiStyle.Slate, 10f, "Row Badge");
                var badgeRect = badge.rectTransform;
                badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0f, .5f);
                badgeRect.pivot = new Vector2(0f, .5f);
            }
            if (nameText == null)
            {
                nameText = NewText("Row Name", UiStyle.TitleFont, 38, UiStyle.ButtonInk, TextAnchor.MiddleLeft);
                nameText.resizeTextForBestFit = true;
                nameText.resizeTextMinSize = 22;
                nameText.resizeTextMaxSize = 38;
            }
            if (valueText == null)
            {
                valueText = NewText("Row Value", UiPolish.Font, 32, UiStyle.Accent, TextAnchor.MiddleRight);
                valueText.resizeTextForBestFit = true;
                valueText.resizeTextMinSize = 18;
                valueText.resizeTextMaxSize = 32;
            }
            if (chevron == null)
            {
                chevron = UiStyle.Icon(rect, UiStyle.ChevronRight, 56, UiStyle.Muted, "Row Arrow");
                var arrow = chevron.rectTransform;
                arrow.anchorMin = arrow.anchorMax = new Vector2(1f, .5f);
                arrow.pivot = new Vector2(1f, .5f);
                arrow.sizeDelta = new Vector2(56f, 56f);
                arrow.anchoredPosition = new Vector2(-18f, 0f);
            }
            if (track == null)
            {
                track = NewShape("Row Switch", rect, SwitchHeight * .5f);
                var trackRect = track.rectTransform;
                trackRect.anchorMin = trackRect.anchorMax = new Vector2(1f, .5f);
                trackRect.pivot = new Vector2(1f, .5f);
                trackRect.sizeDelta = new Vector2(SwitchWidth, SwitchHeight);
                trackRect.anchoredPosition = new Vector2(-22f, 0f);
                knob = NewShape("Row Switch Knob", trackRect, Knob * .5f);
                var knobRect = knob.rectTransform;
                knobRect.anchorMin = knobRect.anchorMax = new Vector2(0f, .5f);
                knobRect.pivot = new Vector2(.5f, .5f);
                knobRect.sizeDelta = new Vector2(Knob, Knob);
                knob.color = Color.white;
                knob.BottomColor = new Color(.94f, .92f, .88f);
                knob.ShadowColor = new Color(0f, 0f, 0f, .22f);
                knob.ShadowOffset = new Vector2(0f, -3f);
            }
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            shownText = null;
            Refresh();
        }

        private Text NewText(string name, Font font, int size, Color tint, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(transform, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = tint;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private static RoundedPanel NewShape(string name, Transform parent, float radius)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RoundedPanel));
            go.transform.SetParent(parent, false);
            var shape = go.GetComponent<RoundedPanel>();
            shape.CornerRadius = radius;
            shape.raycastTarget = false;
            return shape;
        }

        private void OnEnable() => shownText = null;

        private void LateUpdate()
        {
            if (source == null) return;
            if (source.text != shownText || name != shownName) Refresh();
            else if (((RectTransform)transform).rect.size != shownSize) Layout();
            if (group != null && button != null) group.alpha = button.interactable ? 1f : .55f;
            MoveKnob(false);
        }

        private void Refresh()
        {
            if (source == null || nameText == null) return;
            shownText = source.text;
            shownName = name;
            Split(shownText, out string title, out string value);
            nameText.text = title;
            string glyph = Glyph(name, value, out Color tint);
            badge.color = Color.Lerp(tint, Color.white, .12f);
            badge.BottomColor = Color.Lerp(tint, Color.black, .1f);
            badge.SetLip(Color.Lerp(tint, Color.black, .3f), 4f);
            Text badgeIcon = badge.GetComponentInChildren<Text>(true);
            if (badgeIcon != null) badgeIcon.text = glyph;

            bool isSwitch = value == "ON" || value == "OFF";
            switchOn = value == "ON";
            track.gameObject.SetActive(isSwitch);
            chevron.gameObject.SetActive(value == null);
            valueText.gameObject.SetActive(!isSwitch && value != null);
            valueText.text = value == null ? "" : Sentence(value);
            if (isSwitch)
            {
                UiStyle.Colors(switchOn ? ButtonLook.Green : ButtonLook.Disabled, out Color top, out Color bottom, out _, out _);
                track.color = switchOn ? bottom : new Color(.86f, .83f, .76f);
                track.BottomColor = switchOn ? top : new Color(.90f, .88f, .82f);
                MoveKnob(knobAt < 0f);
            }
            Layout();
        }

        private void MoveKnob(bool snap)
        {
            if (knob == null || !track.gameObject.activeSelf) return;
            float target = switchOn ? 1f : 0f;
            knobAt = snap || knobAt < 0f ? target : Mathf.MoveTowards(knobAt, target, Time.unscaledDeltaTime * 7f);
            float travel = SwitchWidth - Knob - 12f;
            knob.rectTransform.anchoredPosition = new Vector2(6f + Knob * .5f + travel * Mathf.SmoothStep(0f, 1f, knobAt), 0f);
        }

        private void Layout()
        {
            var rect = (RectTransform)transform;
            shownSize = rect.rect.size;
            float height = Mathf.Max(1f, rect.rect.height);
            float side = Mathf.Clamp(height * .64f, 40f, 76f);
            var badgeRect = badge.rectTransform;
            badgeRect.sizeDelta = new Vector2(side, side);
            badgeRect.anchoredPosition = new Vector2(20f, 0f);
            badge.CornerRadius = side * .5f;
            Text badgeIcon = badge.GetComponentInChildren<Text>(true);
            if (badgeIcon != null) badgeIcon.fontSize = Mathf.RoundToInt(side * .62f);

            float right = track.gameObject.activeSelf ? SwitchWidth + 40f :
                chevron.gameObject.activeSelf ? 80f : 0f;
            float valueWidth = valueText.gameObject.activeSelf ? Mathf.Min(rect.rect.width * .34f, 220f) : 0f;
            var nameRect = nameText.rectTransform;
            nameRect.anchorMin = Vector2.zero;
            nameRect.anchorMax = Vector2.one;
            nameRect.offsetMin = new Vector2(20f + side + 22f, 0f);
            nameRect.offsetMax = new Vector2(-(right + valueWidth + 16f), 0f);
            if (valueText.gameObject.activeSelf)
            {
                var valueRect = valueText.rectTransform;
                valueRect.anchorMin = new Vector2(1f, 0f);
                valueRect.anchorMax = new Vector2(1f, 1f);
                valueRect.pivot = new Vector2(1f, .5f);
                valueRect.sizeDelta = new Vector2(valueWidth, 0f);
                valueRect.anchoredPosition = new Vector2(-28f, 0f);
            }
        }
    }
}
