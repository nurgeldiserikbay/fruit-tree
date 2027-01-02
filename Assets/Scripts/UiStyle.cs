using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// The kinds of button: Primary (the one main action, a cream pill), Green and
    /// Sky (actions on a card), Sun (the highlighted choice), Cream (the quiet rest
    /// of a card), Glass (frosted, over the orchard itself) and Disabled.
    /// </summary>
    public enum ButtonLook { Primary, Green, Sky, Sun, Cream, Disabled, Glass }

    /// <summary>
    /// The one look shared by every menu, light frosted glass: the orchard shows
    /// through soft white glass over the scene, windows are warm milky cards,
    /// the main action is a cream pill with deep green words. Titles are set in
    /// a soft serif (Fraunces), everything else in a clean sans (Manrope), with
    /// simple rounded icons. Everything is drawn from vertex colours and fonts,
    /// without sprites.
    /// </summary>
    public static class UiStyle
    {
        public const string TitleFontPath = "Fonts/Fraunces-SemiBold";
        public const string LabelFontPath = "Fonts/Manrope-Bold";
        public const string IconFontPath = "Fonts/MaterialIconsRound-Regular";

        // Cards and ink.
        public static readonly Color Veil = new Color(.04f, .06f, .03f, .30f);
        public static readonly Color Paper = new Color(1f, .984f, .95f, .93f);
        public static readonly Color PaperBottom = new Color(.988f, .965f, .918f, .93f);
        public static readonly Color PaperEdge = new Color(1f, 1f, 1f, .75f);
        public static readonly Color PaperShade = new Color(.95f, .93f, .87f, 1f);
        public static readonly Color Title = new Color(.18f, .29f, .12f, 1f);
        public static readonly Color Ink = new Color(.18f, .23f, .14f, 1f);
        public static readonly Color Muted = new Color(.48f, .48f, .38f, 1f);
        public static readonly Color Accent = new Color(.78f, .53f, .18f, 1f);
        public static readonly Color ButtonInk = new Color(.18f, .29f, .12f, 1f);
        public static readonly Color Track = new Color(.24f, .27f, .16f, .14f);
        /// <summary>A quiet line between rows on a card.</summary>
        public static readonly Color Divider = new Color(.24f, .27f, .16f, .12f);

        // Frosted glass over the orchard.
        public static readonly Color GlassTop = new Color(1f, 1f, 1f, .24f);
        public static readonly Color GlassBottom = new Color(1f, 1f, 1f, .15f);
        public static readonly Color GlassEdge = new Color(1f, 1f, 1f, .5f);
        public static readonly Color GlassShadow = new Color(.08f, .14f, .04f, .16f);
        /// <summary>White words on glass keep a soft dark halo so they read over bright leaves and sky.</summary>
        public static readonly Color GlassInk = Color.white;
        /// <summary>The main action's cream pill.</summary>
        public static readonly Color Cream = new Color(1f, .969f, .91f, 1f);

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

        private static Font titleFont, labelFont, iconFont;
        private static readonly Dictionary<Color, Texture2D> fruitIcons = new Dictionary<Color, Texture2D>();
        private static Texture2D glow, fade;

        /// <summary>The soft serif for titles.</summary>
        public static Font TitleFont
        {
            get
            {
                if (titleFont == null) titleFont = Resources.Load<Font>(TitleFontPath);
                return titleFont != null ? titleFont : UiPolish.Font;
            }
        }

        /// <summary>The bold sans for buttons, rows and counters.</summary>
        public static Font LabelFont
        {
            get
            {
                if (labelFont == null) labelFont = Resources.Load<Font>(LabelFontPath);
                return labelFont != null ? labelFont : UiPolish.Font;
            }
        }

        public static Font IconFont => iconFont != null ? iconFont : iconFont = Resources.Load<Font>(IconFontPath);

        /// <summary>Face top, face bottom, edge and label colours of a button look.</summary>
        public static void Colors(ButtonLook look, out Color top, out Color bottom, out Color edge, out Color label)
        {
            switch (look)
            {
                case ButtonLook.Primary:
                    top = new Color(1f, .978f, .935f); bottom = Cream;
                    edge = Color.clear; label = ButtonInk; break;
                case ButtonLook.Green:
                    top = new Color(.49f, .65f, .35f); bottom = new Color(.41f, .57f, .28f);
                    edge = Color.clear; label = Color.white; break;
                case ButtonLook.Sky:
                    top = new Color(.45f, .65f, .76f); bottom = new Color(.37f, .56f, .68f);
                    edge = Color.clear; label = Color.white; break;
                case ButtonLook.Sun:
                    top = new Color(.99f, .88f, .62f); bottom = new Color(.95f, .79f, .49f);
                    edge = Color.clear; label = Ink; break;
                case ButtonLook.Disabled:
                    top = new Color(.24f, .27f, .16f, .07f); bottom = new Color(.24f, .27f, .16f, .09f);
                    edge = Color.clear; label = new Color(.55f, .55f, .47f); break;
                case ButtonLook.Glass:
                    top = GlassTop; bottom = GlassBottom;
                    edge = GlassEdge; label = GlassInk; break;
                default:
                    top = new Color(1f, 1f, 1f, .72f); bottom = new Color(1f, 1f, 1f, .6f);
                    edge = new Color(.18f, .29f, .12f, .13f); label = ButtonInk; break;
            }
        }

        /// <summary>
        /// Paints a button face in one of the looks: flat and soft, with a gentle
        /// shadow. <paramref name="lip"/> only sets how far the shadow falls.
        /// </summary>
        public static void Paint(RoundedPanel face, ButtonLook look, float lip = 8f)
        {
            if (face == null) return;
            Colors(look, out Color top, out Color bottom, out Color edge, out _);
            face.color = top;
            face.BottomColor = bottom;
            face.SetLip(Color.clear, 0f);
            face.SetOutline(edge, edge.a > 0f ? 2f : 0f);
            face.Gloss = look == ButtonLook.Glass ? .1f : 0f;
            bool flat = look == ButtonLook.Cream || look == ButtonLook.Disabled;
            face.ShadowColor = look == ButtonLook.Glass ? GlassShadow :
                flat ? Color.clear : new Color(.16f, .12f, .04f, .22f);
            face.ShadowOffset = new Vector2(0f, -Mathf.Max(4f, lip));
        }

        /// <summary>A warm milky card with a white edge and a soft shadow: the surface of every window.</summary>
        public static void PaintCard(RoundedPanel card, float radius = 56f)
        {
            if (card == null) return;
            card.color = Paper;
            card.BottomColor = PaperBottom;
            card.SetLip(Color.clear, 0f);
            card.SetOutline(PaperEdge, 3f);
            card.Gloss = 0f;
            card.ShadowColor = new Color(.08f, .12f, .04f, .22f);
            card.ShadowOffset = new Vector2(0f, -14f);
            card.CornerRadius = radius;
        }

        /// <summary>Frosted glass over the orchard: soft white, a bright edge and a faint halo.</summary>
        public static void PaintGlass(RoundedPanel panel, float radius = 48f)
        {
            if (panel == null) return;
            panel.color = GlassTop;
            panel.BottomColor = GlassBottom;
            panel.SetLip(Color.clear, 0f);
            panel.SetOutline(GlassEdge, 2f);
            panel.Gloss = .1f;
            panel.ShadowColor = GlassShadow;
            panel.ShadowOffset = new Vector2(0f, -8f);
            panel.CornerRadius = radius;
        }

        /// <summary>White words for glass, with a soft dark halo so they read over leaves and sky.</summary>
        public static void GlassText(Text text, Font font, int size)
        {
            if (text == null) return;
            text.font = font;
            text.color = GlassInk;
            if (size > 0)
            {
                text.fontSize = size;
                text.resizeTextMaxSize = size;
            }
            SetShadow(text, true, .38f);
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
                label.font = LabelFont;
                label.color = ink;
                if (labelSize > 0) label.fontSize = labelSize;
                // A white label keeps a soft halo; on glass a stronger one, over bright leaves.
                SetShadow(label, ink == Color.white, look == ButtonLook.Glass ? .38f : .18f);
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
                SetShadow(label, ink == Color.white, look == ButtonLook.Glass ? .38f : .18f);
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
            shadow.effectColor = new Color(.04f, .08f, .02f, alpha);
            shadow.effectDistance = new Vector2(0f, -2f);
        }

        /// <summary>A window title: the serif, deep leaf green, title case.</summary>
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

        /// <summary>A round pale badge with the icon in a deeper shade of <paramref name="tint"/>, sized <paramref name="side"/> units.</summary>
        public static RoundedPanel Badge(Transform parent, string glyph, Color tint, float side, string name = "Badge")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RoundedPanel));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(side, side);
            var face = go.GetComponent<RoundedPanel>();
            face.raycastTarget = false;
            face.CornerRadius = side * .5f;
            PaintBadge(face, tint);
            Text icon = Icon(rect, glyph, Mathf.RoundToInt(side * .56f), BadgeInk(tint));
            Fill(icon.rectTransform);
            return face;
        }

        /// <summary>A badge's face: a pale wash of its colour.</summary>
        public static void PaintBadge(RoundedPanel face, Color tint)
        {
            if (face == null) return;
            face.color = Color.Lerp(tint, Color.white, .8f);
            face.BottomColor = Color.Lerp(tint, Color.white, .72f);
            face.SetLip(Color.clear, 0f);
            face.SetOutline(Color.clear, 0f);
            face.Gloss = 0f;
            face.ShadowColor = Color.clear;
        }

        /// <summary>A badge's icon: its colour, deepened to read on the pale face.</summary>
        public static Color BadgeInk(Color tint) => Color.Lerp(tint, new Color(.12f, .16f, .08f), .35f);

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

        /// <summary>White, solid at the bottom and fading smoothly to nothing at the top: a soft shade for a screen edge.</summary>
        public static Texture2D Fade
        {
            get
            {
                if (fade != null) return fade;
                const int height = 64;
                fade = new Texture2D(1, height, TextureFormat.RGBA32, false)
                {
                    name = "Soft Fade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                var pixels = new Color32[height];
                for (int y = 0; y < height; y++)
                {
                    float a = Mathf.SmoothStep(1f, 0f, (y + .5f) / height);
                    pixels[y] = new Color(1f, 1f, 1f, a);
                }
                fade.SetPixels32(pixels);
                fade.Apply(false, true);
                return fade;
            }
        }
    }
}
