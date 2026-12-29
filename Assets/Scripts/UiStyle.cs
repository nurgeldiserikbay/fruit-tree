using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>The kinds of raised button in the storybook style.</summary>
    public enum ButtonLook { Primary, Green, Sky, Sun, Cream, Disabled }

    /// <summary>
    /// The one look shared by every menu: cream paper cards with a warm edge,
    /// chunky raised buttons (orange for the main action, green for places to go,
    /// cream for the rest), a rounded display font and simple icons. Everything
    /// is drawn from vertex colours and fonts, without sprites.
    /// </summary>
    public static class UiStyle
    {
        public const string TitleFontPath = "Fonts/Sniglet-ExtraBold";
        public const string IconFontPath = "Fonts/MaterialIconsRound-Regular";

        // Paper and ink.
        public static readonly Color Veil = new Color(.07f, .10f, .05f, .46f);
        public static readonly Color Paper = new Color(1f, .976f, .918f, 1f);
        public static readonly Color PaperBottom = new Color(.985f, .945f, .858f, 1f);
        public static readonly Color PaperEdge = new Color(.83f, .70f, .50f, 1f);
        public static readonly Color PaperShade = new Color(.95f, .91f, .82f, 1f);
        public static readonly Color Title = new Color(.30f, .50f, .18f, 1f);
        public static readonly Color Ink = new Color(.33f, .29f, .20f, 1f);
        public static readonly Color Muted = new Color(.58f, .52f, .40f, 1f);
        public static readonly Color Accent = new Color(.84f, .46f, .14f, 1f);
        public static readonly Color ButtonInk = new Color(.30f, .42f, .18f, 1f);
        public static readonly Color Track = new Color(.89f, .83f, .70f, 1f);

        // Icon badge colours.
        public static readonly Color Orange = new Color(.98f, .62f, .27f, 1f);
        public static readonly Color Berry = new Color(.90f, .42f, .52f, 1f);
        public static readonly Color Blue = new Color(.36f, .66f, .88f, 1f);
        public static readonly Color Leaf = new Color(.45f, .72f, .30f, 1f);
        public static readonly Color Gold = new Color(.95f, .74f, .25f, 1f);
        public static readonly Color Lavender = new Color(.63f, .53f, .86f, 1f);
        public static readonly Color Teal = new Color(.30f, .68f, .66f, 1f);
        public static readonly Color Slate = new Color(.50f, .58f, .72f, 1f);

        // Material Icons Round code points.
        public const string Play = "\ue037", Pause = "\ue034", Park = "\uea63", Yard = "\uf089",
            Settings = "\ue8b8", Help = "\ue887", Home = "\ue88a", Back = "\ue5c4", Forward = "\ue5c8",
            Close = "\ue5cd", Check = "\ue5ca", ChevronLeft = "\ue5cb", ChevronRight = "\ue5cc",
            VolumeOn = "\ue050", VolumeOff = "\ue04f", Music = "\ue405", MusicOff = "\ue440",
            Tune = "\ue429", Air = "\uefd8", Vibration = "\ue62d", Landscape = "\ue3f7",
            Sparkle = "\ue65f", Privacy = "\uf0dc", Spa = "\ueb4c", Moon = "\uef44", Book = "\ue666",
            Search = "\ue8b6", Star = "\ue838", Lock = "\ue897", OpenOutside = "\ue89e", Swipe = "\ue9ec",
            Pinch = "\ueb38", Tap = "\ue913", Flower = "\ue545", Refresh = "\ue5d5", TimerOff = "\ue426",
            Leaf2 = "\uea35", Water = "\ue798", Sun = "\ue430", Seed = "\uf205";

        private static Font titleFont, iconFont;
        private static readonly Dictionary<Color, Texture2D> fruitIcons = new Dictionary<Color, Texture2D>();
        private static Texture2D glow;

        /// <summary>The chunky rounded display font for titles and buttons.</summary>
        public static Font TitleFont
        {
            get
            {
                if (titleFont == null) titleFont = Resources.Load<Font>(TitleFontPath);
                return titleFont != null ? titleFont : UiPolish.Font;
            }
        }

        public static Font IconFont => iconFont != null ? iconFont : iconFont = Resources.Load<Font>(IconFontPath);

        /// <summary>Face top, face bottom, rim and label colours of a button look.</summary>
        public static void Colors(ButtonLook look, out Color top, out Color bottom, out Color lip, out Color label)
        {
            switch (look)
            {
                case ButtonLook.Primary:
                    top = new Color(1f, .74f, .32f); bottom = new Color(.98f, .52f, .20f);
                    lip = new Color(.78f, .34f, .12f); label = Color.white; break;
                case ButtonLook.Green:
                    top = new Color(.60f, .82f, .36f); bottom = new Color(.40f, .66f, .24f);
                    lip = new Color(.26f, .46f, .15f); label = Color.white; break;
                case ButtonLook.Sky:
                    top = new Color(.47f, .80f, .86f); bottom = new Color(.28f, .63f, .75f);
                    lip = new Color(.16f, .44f, .56f); label = Color.white; break;
                case ButtonLook.Sun:
                    top = new Color(1f, .91f, .50f); bottom = new Color(.98f, .78f, .30f);
                    lip = new Color(.80f, .58f, .18f); label = Ink; break;
                case ButtonLook.Disabled:
                    top = new Color(.91f, .89f, .83f); bottom = new Color(.85f, .83f, .77f);
                    lip = new Color(.71f, .69f, .62f); label = new Color(.60f, .58f, .52f); break;
                default:
                    top = new Color(1f, 1f, .975f); bottom = new Color(.975f, .94f, .86f);
                    lip = new Color(.84f, .75f, .58f); label = ButtonInk; break;
            }
        }

        /// <summary>Paints a raised button face in one of the looks.</summary>
        public static void Paint(RoundedPanel face, ButtonLook look, float lip = 8f)
        {
            if (face == null) return;
            Colors(look, out Color top, out Color bottom, out Color rim, out _);
            face.color = top;
            face.BottomColor = bottom;
            face.SetLip(rim, lip);
            face.SetOutline(Color.clear, 0f);
            face.Gloss = look == ButtonLook.Cream || look == ButtonLook.Disabled ? .5f : .3f;
            face.ShadowColor = new Color(.08f, .06f, .02f, .2f);
            face.ShadowOffset = new Vector2(0f, -7f);
        }

        /// <summary>Cream paper with a warm edge and a soft shadow: the surface of every window.</summary>
        public static void PaintCard(RoundedPanel card, float radius = 56f)
        {
            if (card == null) return;
            card.color = Paper;
            card.BottomColor = PaperBottom;
            card.SetLip(Color.clear, 0f);
            card.SetOutline(PaperEdge, 5f);
            card.Gloss = 0f;
            card.ShadowColor = new Color(.10f, .07f, .02f, .32f);
            card.ShadowOffset = new Vector2(0f, -12f);
            card.CornerRadius = radius;
        }

        /// <summary>A flat inset panel on a card, such as a diary page.</summary>
        public static void PaintInset(RoundedPanel panel, Color tint)
        {
            if (panel == null) return;
            panel.color = tint;
            panel.BottomColor = Color.clear;
            panel.SetLip(Color.clear, 0f);
            panel.SetOutline(Color.clear, 0f);
            panel.Gloss = 0f;
            panel.ShadowColor = Color.clear;
        }

        /// <summary>
        /// Restyles a button: its face, neutral press tints, the display font on its
        /// label and, when given, an icon in front of the label.
        /// </summary>
        public static void StyleButton(Button button, ButtonLook look, string glyph = null, int labelSize = 0,
            bool iconAbove = false)
        {
            if (button == null) return;
            var face = button.targetGraphic as RoundedPanel;
            Paint(face, look);
            NeutralTints(button);
            Colors(look, out _, out _, out _, out Color ink);
            Text label = MainLabel(button.transform);
            if (label != null)
            {
                label.font = TitleFont;
                label.color = ink;
                if (labelSize > 0) label.fontSize = labelSize;
                SetShadow(label, ink == Color.white);
            }
            IconLabel layout = button.GetComponent<IconLabel>();
            if (glyph != null && label != null)
            {
                if (layout == null) layout = button.gameObject.AddComponent<IconLabel>();
                layout.Bind(label, glyph, ink, iconAbove);
            }
            else if (layout != null) layout.SetGlyph(null);
        }

        /// <summary>Repaints a button already styled (its label colour follows the look).</summary>
        public static void Repaint(Button button, ButtonLook look)
        {
            if (button == null) return;
            Paint(button.targetGraphic as RoundedPanel, look);
            Colors(look, out _, out _, out _, out Color ink);
            Text label = MainLabel(button.transform);
            if (label != null)
            {
                label.color = ink;
                SetShadow(label, ink == Color.white);
            }
            IconLabel layout = button.GetComponent<IconLabel>();
            if (layout != null) layout.SetColor(ink);
        }

        /// <summary>The first text under a button that is not an icon.</summary>
        public static Text MainLabel(Transform root)
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
                if (!IsIcon(text)) return text;
            return null;
        }

        public static bool IsIcon(Text text) => text != null && IconFont != null && text.font == IconFont;

        public static void NeutralTints(Selectable selectable)
        {
            ColorBlock tint = selectable.colors;
            tint.normalColor = Color.white;
            tint.highlightedColor = Color.white;
            tint.selectedColor = Color.white;
            tint.pressedColor = new Color(.88f, .88f, .86f);
            tint.disabledColor = new Color(1f, 1f, 1f, .55f);
            tint.fadeDuration = .08f;
            selectable.colors = tint;
        }

        /// <summary>A soft dark drop under white text so it reads on any colour.</summary>
        public static void SetShadow(Text text, bool on, float alpha = .28f)
        {
            if (text == null) return;
            var shadow = text.GetComponent<Shadow>();
            if (!on)
            {
                if (shadow != null) shadow.enabled = false;
                return;
            }
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.enabled = true;
            shadow.effectColor = new Color(0f, 0f, 0f, alpha);
            shadow.effectDistance = new Vector2(0f, -3f);
        }

        /// <summary>A window title: display font, leaf green, title case.</summary>
        public static void StyleTitle(Text title, string words, int size = 72)
        {
            if (title == null) return;
            title.font = TitleFont;
            title.text = words;
            title.color = Title;
            title.fontSize = size;
            title.resizeTextMaxSize = size;
            title.resizeTextMinSize = size / 2;
            SetShadow(title, false);
        }

        public static void StyleBody(Text text, Color tint, int size = 0)
        {
            if (text == null) return;
            text.font = UiPolish.Font != null ? UiPolish.Font : text.font;
            text.color = tint;
            if (size > 0)
            {
                text.fontSize = size;
                text.resizeTextMaxSize = size;
            }
            SetShadow(text, false);
        }

        /// <summary>"APPLE TREE" → "Apple Tree".</summary>
        public static string TitleCase(string words)
        {
            if (string.IsNullOrEmpty(words)) return words ?? "";
            char[] letters = words.ToLowerInvariant().ToCharArray();
            for (int i = 0; i < letters.Length; i++)
                if (i == 0 || letters[i - 1] == ' ') letters[i] = char.ToUpperInvariant(letters[i]);
            return new string(letters);
        }

        private static readonly string[] SmallWords = { "a", "an", "and", "at", "by", "for", "in", "of", "or", "the", "to" };

        /// <summary>
        /// "HOW TO PLAY" → "How to Play", "SOUND: ON" → "Sound: On": capitals in
        /// the round title font look cramped on a button. Text already in mixed
        /// case, and short marks such as "II", are left as they are.
        /// </summary>
        public static string ButtonCase(string words)
        {
            if (string.IsNullOrEmpty(words)) return words ?? "";
            int letters = 0;
            foreach (char c in words)
            {
                if (char.IsLower(c)) return words;
                if (char.IsLetter(c)) letters++;
            }
            if (letters < 3) return words;
            string[] parts = words.ToLowerInvariant().Split(' ');
            bool capital = true;
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part.Length == 0) continue;
                if (capital || System.Array.IndexOf(SmallWords, part) < 0)
                {
                    int first = 0;
                    while (first < part.Length && !char.IsLetter(part[first])) first++;
                    if (first < part.Length)
                        part = part.Substring(0, first) + char.ToUpperInvariant(part[first]) + part.Substring(first + 1);
                }
                parts[i] = part;
                char last = part[part.Length - 1];
                capital = last == ':' || last == '-' || last == '\u00b7';
            }
            return string.Join(" ", parts);
        }

        /// <summary>A single icon glyph filling its rectangle.</summary>
        public static Text Icon(Transform parent, string glyph, int size, Color tint, string name = "Icon")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = IconFont;
            text.text = glyph;
            text.fontSize = size;
            text.color = tint;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>A round coloured badge with a white icon, sized <paramref name="side"/> units.</summary>
        public static RoundedPanel Badge(Transform parent, string glyph, Color tint, float side, string name = "Badge")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RoundedPanel));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(side, side);
            var face = go.GetComponent<RoundedPanel>();
            face.raycastTarget = false;
            face.CornerRadius = side * .5f;
            face.color = Color.Lerp(tint, Color.white, .12f);
            face.BottomColor = Color.Lerp(tint, Color.black, .1f);
            face.SetLip(Color.Lerp(tint, Color.black, .3f), 4f);
            face.Gloss = .28f;
            Text icon = Icon(rect, glyph, Mathf.RoundToInt(side * .62f), Color.white);
            Fill(icon.rectTransform);
            return face;
        }

        public static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>A little round fruit in the given colour with a stem and a leaf, for counters.</summary>
        public static Texture2D FruitIcon(Color fruit)
        {
            fruit.a = 1f;
            if (fruitIcons.TryGetValue(fruit, out Texture2D cached) && cached != null) return cached;
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Fruit Icon", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            Color stem = new Color(.45f, .30f, .16f), leaf = new Color(.40f, .68f, .24f);
            float edge = 1.5f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size, v = (y + .5f) / size;
                // Body: a circle with a soft dip at the top, shaded from the lower right.
                float dx = u - .5f, dy = v - .44f;
                float dip = .035f * Mathf.Exp(-dx * dx / .004f) * (dy > 0f ? 1f : 0f);
                float body = Mathf.Clamp01((.37f - dip - Mathf.Sqrt(dx * dx + dy * dy)) / edge + .5f);
                float shade = Mathf.Clamp01(.5f + (dx - dy) * 1.1f);
                Color c = Color.Lerp(Color.Lerp(fruit, Color.white, .12f), Color.Lerp(fruit, Color.black, .28f), shade);
                float shine = Mathf.Clamp01((.085f - Mathf.Sqrt((u - .37f) * (u - .37f) + (v - .58f) * (v - .58f))) / .05f);
                c = Color.Lerp(c, Color.white, shine * .75f);
                float a = body;
                // Stem and leaf on top.
                float stemMask = Mathf.Clamp01((.022f - Mathf.Abs(u - .5f - (v - .78f) * .25f)) / edge + .5f) *
                                 (v > .74f && v < .93f ? 1f : 0f);
                float lx = (u - .63f) * Mathf.Cos(.6f) + (v - .86f) * Mathf.Sin(.6f);
                float ly = -(u - .63f) * Mathf.Sin(.6f) + (v - .86f) * Mathf.Cos(.6f);
                float leafMask = Mathf.Clamp01((1f - Mathf.Sqrt(lx * lx / (.12f * .12f) + ly * ly / (.055f * .055f))) / .12f);
                if (stemMask > 0f) { c = Color.Lerp(c, stem, stemMask); a = Mathf.Max(a, stemMask); }
                if (leafMask > 0f) { c = Color.Lerp(c, leaf, leafMask); a = Mathf.Max(a, leafMask); }
                c.a = a;
                pixels[y * size + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            fruitIcons[fruit] = texture;
            return texture;
        }

        /// <summary>A white round glow fading to nothing at the edge.</summary>
        public static Texture2D Glow
        {
            get
            {
                if (glow != null) return glow;
                const int size = 128;
                glow = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Soft Glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size * 2f - 1f, v = (y + .5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                    float a = Mathf.SmoothStep(1f, 0f, d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
                glow.SetPixels32(pixels);
                glow.Apply(false, true);
                return glow;
            }
        }
    }
}
