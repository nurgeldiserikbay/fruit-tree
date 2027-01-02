using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Keeps an icon and a button's label centred together as one group, side by
    /// side or (on a tile) the icon above the label. Lays out again when the label
    /// text or the button's size changes, and shrinks the label to fit. Labels
    /// written in capitals are shown in friendlier title case (UiStyle.ButtonCase).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IconLabel : MonoBehaviour
    {
        private const float Gap = 18f, Padding = 30f;
        [SerializeField] private Text label;
        [SerializeField] private Text icon;
        [SerializeField] private bool stacked;
        [SerializeField] private int labelSize;
        [SerializeField] private string glyphOn, glyphOff;
        private string shownText;
        private Vector2 shownSize;

        public Text Label => label;
        public Text IconText => icon;

        /// <summary>Uses <paramref name="text"/> as the label and puts <paramref name="glyph"/> in front of it.</summary>
        public void Bind(Text text, string glyph, Color tint, bool iconAbove = false)
        {
            label = text;
            stacked = iconAbove;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            labelSize = label.fontSize;
            if (icon == null)
            {
                icon = UiStyle.Icon(transform, glyph, 10, tint, "Button Icon");
                icon.transform.SetSiblingIndex(label.transform.GetSiblingIndex() + 1);
            }
            SetGlyph(glyph);
            SetColor(tint);
            shownText = null;
            Layout();
        }

        /// <summary>Shows <paramref name="off"/> instead while the label ends in "Off" (Sound Off).</summary>
        public void SetToggle(string on, string off)
        {
            glyphOn = on;
            glyphOff = off;
            shownText = null;
        }

        public void SetGlyph(string glyph)
        {
            if (icon == null) return;
            icon.gameObject.SetActive(!string.IsNullOrEmpty(glyph));
            if (!string.IsNullOrEmpty(glyph)) icon.text = glyph;
            shownText = null;
        }

        public void SetColor(Color tint)
        {
            if (icon == null) return;
            icon.color = tint;
            UiStyle.SetShadow(icon, tint == Color.white);
        }

        private void OnEnable() => shownText = null;

        private void LateUpdate()
        {
            if (label == null) return;
            Vector2 size = ((RectTransform)transform).rect.size;
            if (label.text == shownText && size == shownSize) return;
            Layout();
        }

        private void Layout()
        {
            if (label == null) return;
            var rect = (RectTransform)transform;
            Vector2 size = rect.rect.size;
            string cased = UiStyle.ButtonCase(label.text);
            if (cased != label.text) label.text = cased;
            shownText = label.text;
            shownSize = size;
            if (size.x <= 0f || size.y <= 0f) return;
            if (icon != null && !string.IsNullOrEmpty(glyphOff))
                icon.text = label.text.EndsWith("OFF", System.StringComparison.OrdinalIgnoreCase) ? glyphOff : glyphOn;
            bool hasIcon = icon != null && icon.gameObject.activeSelf;
            float iconSide = hasIcon ? Mathf.Min(size.y * (stacked ? .32f : .5f), 84f) : 0f;
            if (icon != null) icon.fontSize = Mathf.RoundToInt(iconSide);

            float room = size.x - Padding * 2f - (hasIcon && !stacked ? iconSide + Gap : 0f);
            int fontSize = labelSize;
            label.fontSize = fontSize;
            float width = label.preferredWidth;
            while (width > room && fontSize > labelSize / 2)
            {
                fontSize -= 2;
                label.fontSize = fontSize;
                width = label.preferredWidth;
            }
            width = Mathf.Min(width, room) + 4f;

            RectTransform text = label.rectTransform;
            text.anchorMin = text.anchorMax = new Vector2(.5f, .5f);
            text.pivot = new Vector2(.5f, .5f);
            label.alignment = TextAnchor.MiddleCenter;
            if (!hasIcon)
            {
                text.sizeDelta = new Vector2(width, size.y);
                text.anchoredPosition = Vector2.zero;
                return;
            }
            RectTransform glyph = icon.rectTransform;
            glyph.anchorMin = glyph.anchorMax = new Vector2(.5f, .5f);
            glyph.pivot = new Vector2(.5f, .5f);
            glyph.sizeDelta = new Vector2(iconSide, iconSide);
            if (stacked)
            {
                float lineHeight = fontSize * 1.25f;
                float total = iconSide + 12f + lineHeight;
                glyph.anchoredPosition = new Vector2(0f, total * .5f - iconSide * .5f);
                text.sizeDelta = new Vector2(width, lineHeight);
                text.anchoredPosition = new Vector2(0f, -total * .5f + lineHeight * .5f);
            }
            else
            {
                float total = iconSide + Gap + width;
                glyph.anchoredPosition = new Vector2(-total * .5f + iconSide * .5f, 0f);
                text.sizeDelta = new Vector2(width, size.y);
                text.anchoredPosition = new Vector2(total * .5f - width * .5f, 0f);
            }
        }
    }
}
