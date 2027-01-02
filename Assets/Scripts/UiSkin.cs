using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Puts the storybook look (<see cref="UiStyle"/>) on the menus and the HUD
    /// built into the scene, once every bootstrap has added its buttons. Windows
    /// made while playing (calm, diary, trees, garden) build themselves in the
    /// same style.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class UiSkin : MonoBehaviour
    {
        private FruitTreeScreenFlow flow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var screens = FindFirstObjectByType<FruitTreeScreenFlow>(FindObjectsInactive.Include);
            if (screens == null) return;
            new GameObject("UI Skin").AddComponent<UiSkin>().flow = screens;
        }

        private void Start()
        {
            if (flow == null) return;
            SkinHome();
            SkinSettings();
            SkinHelp();
            SkinPrivacy();
            SkinPause();
            SkinHud();
            Layer();
        }

        // A window opened over another hides the one below while it is open, so
        // the lower card's edges and buttons never peek out round the upper one.
        private void Layer()
        {
            // The home screen's title and tiles hide too, so only the orchard shows round a window.
            CoverBelow.On(flow.helpPanel, flow.settingsPanel, flow.homePanel);
            CoverBelow.On(flow.privacyPanel, flow.settingsPanel, flow.homePanel);
            CoverBelow.On(flow.settingsPanel, flow.homePanel);
            if (flow.pause != null) CoverBelow.On(flow.settingsPanel, flow.pause.panel);
        }

        // ---------- Home ----------

        private void SkinHome()
        {
            if (flow.homePanel == null) return;
            Transform home = flow.homePanel.transform;
            // No flat veil: the orchard stays bright. A soft shade at the top and the
            // bottom lets the white title and the glass buttons read.
            var veil = home.GetComponent<Image>();
            if (veil != null) veil.color = Color.clear;
            Fade("Home Top Shade", home, new Vector2(0f, .72f), new Vector2(1f, 1f), new Color(.04f, .08f, .03f, .26f), true);
            Fade("Home Bottom Shade", home, new Vector2(0f, 0f), new Vector2(1f, .42f), new Color(.06f, .09f, .03f, .44f), false);

            var hero = Find<RoundedPanel>(home, "Home Orchard Title Card");
            if (hero != null)
            {
                hero.color = Color.clear;
                hero.ShadowColor = Color.clear;
                UiStyle.Anchor(hero.rectTransform, new Vector2(.04f, .79f), new Vector2(.96f, .95f));
            }
            // A set title in place of the painted logo: the soft serif, white on the sky.
            Text title = Find<Text>(home, "Game Logo");
            if (title != null)
            {
                title.gameObject.SetActive(true);
                title.text = "Fruit Tree";
                UiStyle.Anchor(title.rectTransform, new Vector2(0f, .34f), new Vector2(1f, 1f));
                title.alignment = TextAnchor.MiddleCenter;
                title.resizeTextForBestFit = false;
                UiStyle.GlassText(title, UiStyle.TitleFont, 136);
                UiStyle.SetShadow(title, true, .45f);
                // A soft dark glow behind the words, so white reads on a bright sky.
                if (hero != null && hero.transform.Find("Title Glow") == null)
                {
                    var glow = new GameObject("Title Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                    var glowRect = glow.GetComponent<RectTransform>();
                    glowRect.SetParent(hero.transform, false);
                    glowRect.SetAsFirstSibling();
                    UiStyle.Anchor(glowRect, new Vector2(.02f, .02f), new Vector2(.98f, 1.1f));
                    var glowImage = glow.GetComponent<RawImage>();
                    glowImage.texture = UiStyle.Glow;
                    glowImage.color = new Color(.05f, .09f, .03f, .3f);
                    glowImage.raycastTarget = false;
                }
            }
            Text eyebrow = Find<Text>(home, "Home Eyebrow");
            if (eyebrow != null) eyebrow.gameObject.SetActive(false);
            Text tagline = Find<Text>(home, "Home Tagline");
            if (tagline != null)
            {
                tagline.text = "A QUIET ORCHARD";
                UiStyle.Anchor(tagline.rectTransform, new Vector2(.04f, .06f), new Vector2(.96f, .32f));
                tagline.resizeTextForBestFit = false;
                UiStyle.GlassText(tagline, UiStyle.LabelFont, 34);
                UiStyle.SetShadow(tagline, true, .5f);
            }

            Text progress = flow.homeProgressLabel;
            if (progress != null)
            {
                var pill = Shape("Home Progress Chip", home, new Vector2(.16f, .272f), new Vector2(.84f, .31f));
                pill.transform.SetSiblingIndex(progress.transform.GetSiblingIndex());
                UiStyle.PaintGlass(pill, 40f);
                UiStyle.Anchor(progress.rectTransform, new Vector2(.16f, .272f), new Vector2(.84f, .31f));
                progress.rectTransform.offsetMin = new Vector2(84f, 0f);
                progress.rectTransform.offsetMax = new Vector2(-28f, 0f);
                progress.resizeTextForBestFit = true;
                progress.resizeTextMinSize = 20;
                UiStyle.GlassText(progress, UiPolish.Font, 30);
                progress.alignment = TextAnchor.MiddleCenter;
                RawImage fruit = FruitBadge.Create(home, flow.orchard);
                var fruitRect = fruit.rectTransform;
                fruitRect.anchorMin = fruitRect.anchorMax = new Vector2(.16f, .291f);
                fruitRect.sizeDelta = new Vector2(56f, 56f);
                fruitRect.anchoredPosition = new Vector2(50f, 1f);
            }
            Text footer = Find<Text>(home, "Home Footer");
            if (footer != null) footer.gameObject.SetActive(false);
            PanelEntrance.For(flow.homePanel);
            LayoutHome(home);
        }

        /// <summary>Home tiles, left to right, and the words and icon on each.</summary>
        private static readonly (string name, string words, string glyph)[] HomeTiles =
        {
            ("Home Collection", "My Trees", UiStyle.Park),
            ("Home Garden", "Garden", UiStyle.Yard),
            ("Home Settings", "Settings", UiStyle.Tune),
            ("Home How To Play", "How to Play", UiStyle.Help)
        };

        /// <summary>
        /// Places and styles the home buttons: a cream PLAY pill, and below it a row
        /// of frosted glass tiles (MY TREES, GARDEN, SETTINGS, HOW TO PLAY). Safe to
        /// call again after GARDEN is added.
        /// </summary>
        public static void LayoutHome(Transform home)
        {
            if (home == null) return;
            Button play = Find<Button>(home, "Home Play");
            if (play != null)
            {
                UiStyle.Anchor((RectTransform)play.transform, new Vector2(.13f, .183f), new Vector2(.87f, .253f));
                UiStyle.StyleButton(play, ButtonLook.Primary, UiStyle.Play, 52);
                if (play.targetGraphic is RoundedPanel face) face.CornerRadius = 84f;
            }
            var tiles = new List<Button>();
            foreach (var tile in HomeTiles)
            {
                Button button = Find<Button>(home, tile.name);
                if (button != null) tiles.Add(button);
            }
            // Square tiles spread evenly across the bottom, whether there are three or
            // four, as wide as the screen allows and kept square on any screen shape.
            const float left = .075f, right = .925f, middleHeight = .1f, gap = .028f;
            float step = (right - left + gap) / Mathf.Max(1, tiles.Count);
            for (int i = 0; i < tiles.Count; i++)
            {
                Button button = tiles[i];
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(left + step * i, middleHeight);
                rect.anchorMax = new Vector2(left + step * (i + 1) - gap, middleHeight);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = Vector2.zero;
                rect.anchoredPosition = Vector2.zero;
                var square = button.GetComponent<AspectRatioFitter>();
                if (square == null) square = button.gameObject.AddComponent<AspectRatioFitter>();
                square.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
                square.aspectRatio = 1f;
                foreach (var tile in HomeTiles)
                {
                    if (tile.name != button.name) continue;
                    Text label = UiStyle.MainLabel(button.transform);
                    if (label != null) label.text = tile.words;
                    UiStyle.StyleButton(button, ButtonLook.Glass, tile.glyph, 26, true);
                }
                if (button.targetGraphic is RoundedPanel face) face.CornerRadius = 56f;
            }
            var entrance = home.GetComponent<PanelEntrance>();
            if (entrance != null)
            {
                var items = new List<RectTransform>();
                if (play != null) items.Add((RectTransform)play.transform);
                foreach (Button b in tiles) items.Add((RectTransform)b.transform);
                entrance.SetItems(items);
            }
        }

        /// <summary>A soft shade that fades out towards the middle of the screen, from the top or from the bottom.</summary>
        private static void Fade(string name, Transform parent, Vector2 min, Vector2 max, Color shade, bool fromTop)
        {
            if (parent.Find(name) != null) return;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.SetAsFirstSibling();
            UiStyle.Anchor(rect, min, max);
            // Past the safe area too, under the status bar and the gesture bar, so no edge shows.
            if (fromTop) rect.offsetMax = new Vector2(0f, 240f);
            else rect.offsetMin = new Vector2(0f, -240f);
            var image = go.GetComponent<RawImage>();
            image.texture = UiStyle.Fade;
            image.color = shade;
            image.raycastTarget = false;
            if (fromTop) image.uvRect = new Rect(0f, 1f, 1f, -1f);
        }

        // ---------- Settings, help, privacy ----------

        private void SkinSettings()
        {
            if (flow.settingsPanel == null) return;
            Transform settings = flow.settingsPanel.transform;
            RoundedPanel card = Dialog(flow.settingsPanel, "Settings Calm Card", "Settings Title", "Settings");
            if (card != null) UiStyle.Anchor(card.rectTransform, new Vector2(.055f, .045f), new Vector2(.945f, .905f));
            Text title = Find<Text>(settings, "Settings Title");
            if (title != null) UiStyle.Anchor(title.rectTransform, new Vector2(.12f, .805f), new Vector2(.88f, .88f));
            UiPolish.RelayoutSettings(settings);
        }

        private static readonly (string glyph, Color tint, string words)[] HelpLines =
        {
            (UiStyle.Swipe, UiStyle.Blue, "Swipe to turn the tree"),
            (UiStyle.Pinch, UiStyle.Teal, "Pinch to come closer or step back"),
            (UiStyle.Tap, UiStyle.Orange, "Tap a fruit to pick it"),
            (UiStyle.Park, UiStyle.Leaf, "Pick every fruit to open the next tree"),
            (UiStyle.Flower, UiStyle.Berry, "Let an old tree bloom again whenever you like"),
            (UiStyle.TimerOff, UiStyle.Gold, "No timers, no rush. Enjoy the moment.")
        };

        private void SkinHelp()
        {
            if (flow.helpPanel == null) return;
            Transform help = flow.helpPanel.transform;
            RoundedPanel card = Dialog(flow.helpPanel, "Help Calm Card", "Help Title", "How to Play");
            if (card != null) UiStyle.Anchor(card.rectTransform, new Vector2(.06f, .1f), new Vector2(.94f, .895f));
            Text title = Find<Text>(help, "Help Title");
            if (title != null) UiStyle.Anchor(title.rectTransform, new Vector2(.12f, .78f), new Vector2(.88f, .86f));
            Text content = Find<Text>(help, "Help Content");
            if (content != null)
            {
                content.gameObject.SetActive(false);
                const float top = .755f, step = .078f;
                for (int i = 0; i < HelpLines.Length; i++)
                {
                    float y = top - i * step;
                    var line = new GameObject("Help Line " + (i + 1), typeof(RectTransform));
                    var rect = line.GetComponent<RectTransform>();
                    rect.SetParent(help, false);
                    rect.SetSiblingIndex(content.transform.GetSiblingIndex());
                    UiStyle.Anchor(rect, new Vector2(.12f, y - step + .01f), new Vector2(.88f, y));
                    RoundedPanel badge = UiStyle.Badge(rect, HelpLines[i].glyph, HelpLines[i].tint, 84f);
                    var badgeRect = badge.rectTransform;
                    badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0f, .5f);
                    badgeRect.pivot = new Vector2(0f, .5f);
                    badgeRect.anchoredPosition = Vector2.zero;
                    var words = new GameObject("Words", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                    var wordsRect = words.GetComponent<RectTransform>();
                    wordsRect.SetParent(rect, false);
                    UiStyle.Fill(wordsRect);
                    wordsRect.offsetMin = new Vector2(112f, 0f);
                    var text = words.GetComponent<Text>();
                    text.text = HelpLines[i].words;
                    text.alignment = TextAnchor.MiddleLeft;
                    text.horizontalOverflow = HorizontalWrapMode.Wrap;
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = 24;
                    text.resizeTextMaxSize = 38;
                    text.raycastTarget = false;
                    UiStyle.StyleBody(text, UiStyle.Ink, 38);
                }
            }
            Button back = Find<Button>(help, "Help Back");
            if (back != null)
            {
                UiStyle.Anchor((RectTransform)back.transform, new Vector2(.28f, .145f), new Vector2(.72f, .22f));
                UiStyle.StyleButton(back, ButtonLook.Green, UiStyle.Back, 42);
            }
        }

        private void SkinPrivacy()
        {
            if (flow.privacyPanel == null) return;
            Transform privacy = flow.privacyPanel.transform;
            Dialog(flow.privacyPanel, "Privacy Calm Card", "Privacy Heading", "Privacy Policy");
            UiStyle.StyleBody(Find<Text>(privacy, "Privacy Summary"), UiStyle.Ink, 38);
            UiStyle.StyleBody(Find<Text>(privacy, "Privacy Status"), UiStyle.Muted, 30);
            UiStyle.StyleButton(Find<Button>(privacy, "Open Privacy Website"), ButtonLook.Cream, UiStyle.OpenOutside, 38);
            UiStyle.StyleButton(Find<Button>(privacy, "Privacy Back"), ButtonLook.Green, UiStyle.Back, 42);
        }

        // ---------- Pause ----------

        private void SkinPause()
        {
            if (flow.pause == null || flow.pause.panel == null) return;
            GameObject menu = flow.pause.panel;
            Transform root = menu.transform;
            RoundedPanel card = Dialog(menu, "Pause Calm Card", "Paused Title", "Paused");
            if (card != null) UiStyle.Anchor(card.rectTransform, new Vector2(.09f, .06f), new Vector2(.91f, .9f));
            Text title = Find<Text>(root, "Paused Title");
            if (title != null) UiStyle.Anchor(title.rectTransform, new Vector2(.15f, .79f), new Vector2(.85f, .865f));
            Place(root, "Resume", ButtonLook.Green, UiStyle.Play, .655f, .75f, 48);
            Place(root, "Tree Collection", ButtonLook.Cream, UiStyle.Park, .55f, .632f, 42);
            Place(root, "Pause Settings", ButtonLook.Cream, UiStyle.Settings, .452f, .532f, 42);
            Button sound = Place(root, "Sound", ButtonLook.Cream, UiStyle.VolumeOn, .354f, .434f, 42);
            IconLabel soundLayout = sound != null ? sound.GetComponent<IconLabel>() : null;
            if (soundLayout != null) soundLayout.SetToggle(UiStyle.VolumeOn, UiStyle.VolumeOff);
            Place(root, "Enter Zen Mode", ButtonLook.Cream, UiStyle.Spa, .256f, .336f, 42);
            Place(root, "Pause Main Menu", ButtonLook.Cream, UiStyle.Home, .158f, .238f, 42);
            Place(root, "Parent Access", ButtonLook.Cream, UiStyle.Lock, .075f, .14f, 34);

            if (flow.pause.parentPanel != null) SkinParent(flow.pause.parentPanel);
        }

        private static Button Place(Transform root, string name, ButtonLook look, string glyph, float bottom, float top, int size)
        {
            Button button = Find<Button>(root, name);
            if (button == null) return null;
            UiStyle.Anchor((RectTransform)button.transform, new Vector2(.17f, bottom), new Vector2(.83f, top));
            UiStyle.StyleButton(button, look, glyph, size);
            return button;
        }

        private static void SkinParent(GameObject parentPanel)
        {
            Transform root = parentPanel.transform;
            var veil = parentPanel.GetComponent<Image>();
            if (veil != null) veil.color = new Color(.07f, .10f, .05f, .72f);
            var card = Shape("Parent Card", root, new Vector2(.07f, .11f), new Vector2(.93f, .86f));
            card.transform.SetSiblingIndex(0);
            UiStyle.PaintCard(card);
            UiStyle.StyleTitle(Find<Text>(root, "Parent Heading"), "Parent Options", 64);
            UiStyle.StyleBody(Find<Text>(root, "Store Message"), UiStyle.Ink, 34);
            UiStyle.StyleBody(Find<Text>(root, "Localized Store Price"), UiStyle.Accent, 32);
            UiStyle.StyleButton(Find<Button>(root, "Remove Ads"), ButtonLook.Primary, UiStyle.Star, 42);
            UiStyle.StyleButton(Find<Button>(root, "Restore Purchases"), ButtonLook.Cream, UiStyle.Refresh, 38);
            UiStyle.StyleButton(Find<Button>(root, "Close Parent Options"), ButtonLook.Green, UiStyle.Back, 42);
            PanelEntrance.For(parentPanel, card.rectTransform);
        }

        // ---------- Playing ----------

        private void SkinHud()
        {
            if (flow.gameplayControls == null) return;
            Transform hud = flow.gameplayControls.transform;

            // The harvest as a frosted pill at the top: the fruit, the count and a thin white line.
            var counter = Find<RoundedPanel>(hud, "Counter Background");
            if (counter != null)
            {
                UiStyle.Anchor(counter.rectTransform, new Vector2(.3f, .894f), new Vector2(.7f, .952f));
                UiStyle.PaintGlass(counter, 70f);
                RawImage fruit = FruitBadge.Create(hud, flow.orchard);
                fruit.transform.SetSiblingIndex(counter.transform.GetSiblingIndex() + 1);
                var fruitRect = fruit.rectTransform;
                fruitRect.anchorMin = fruitRect.anchorMax = new Vector2(.3f, .923f);
                fruitRect.sizeDelta = new Vector2(64f, 64f);
                fruitRect.anchoredPosition = new Vector2(62f, 0f);
            }
            Text count = Find<Text>(hud, "Apple Counter");
            if (count != null)
            {
                UiStyle.Anchor(count.rectTransform, new Vector2(.3f, .905f), new Vector2(.7f, .95f));
                count.rectTransform.offsetMin = new Vector2(100f, 0f);
                count.rectTransform.offsetMax = new Vector2(-30f, 0f);
                UiStyle.GlassText(count, UiStyle.LabelFont, 50);
            }
            var track = Find<RoundedPanel>(hud, "Harvest Progress Track");
            if (track != null)
            {
                UiStyle.Anchor(track.rectTransform, new Vector2(.4f, .9035f), new Vector2(.66f, .9065f));
                UiStyle.PaintInset(track, new Color(1f, 1f, 1f, .32f));
                track.CornerRadius = 4f;
                var fill = Find<RoundedPanel>(track.transform, "Harvest Progress Fill");
                if (fill != null)
                {
                    UiStyle.PaintInset(fill, Color.white);
                    fill.CornerRadius = 4f;
                }
            }
            Text treeName = Find<Text>(hud, "Current Tree Name");
            if (treeName != null)
            {
                UiStyle.Anchor(treeName.rectTransform, new Vector2(.3f, .862f), new Vector2(.7f, .89f));
                UiStyle.GlassText(treeName, UiStyle.LabelFont, 28);
                treeName.color = new Color(1f, 1f, 1f, .9f);
            }

            RoundButton(Find<Button>(hud, "Pause"), UiStyle.Pause, new Vector2(.9f, .923f));
            Button calm = Find<Button>(hud, "Calm");
            if (calm != null)
            {
                foreach (RawImage moon in calm.GetComponentsInChildren<RawImage>(true)) moon.gameObject.SetActive(false);
                RoundButton(calm, UiStyle.Moon, new Vector2(.1f, .923f));
            }

            var hintFace = Find<RoundedPanel>(hud, "Hint Background");
            if (hintFace != null)
            {
                UiStyle.Anchor(hintFace.rectTransform, new Vector2(.15f, .05f), new Vector2(.85f, .092f));
                UiStyle.PaintGlass(hintFace, 50f);
            }
            Text hint = Find<Text>(hud, "Control Hint");
            if (hint != null)
            {
                UiStyle.Anchor(hint.rectTransform, new Vector2(.17f, .052f), new Vector2(.83f, .09f));
                UiStyle.GlassText(hint, UiPolish.Font, 30);
            }

            Button find = Find<Button>(hud, "Find Remaining Fruit");
            if (find != null)
            {
                UiStyle.Anchor((RectTransform)find.transform, new Vector2(.58f, .112f), new Vector2(.94f, .164f));
                UiStyle.StyleButton(find, ButtonLook.Glass, UiStyle.Search, 30);
                if (find.targetGraphic is RoundedPanel face) face.CornerRadius = 62f;
            }
            var done = Find<RoundedPanel>(hud, "Quiet Harvest Completion");
            if (done != null)
            {
                UiStyle.Anchor(done.rectTransform, new Vector2(.14f, .245f), new Vector2(.86f, .315f));
                UiStyle.PaintCard(done, 40f);
                Text message = Find<Text>(done.transform, "Completion Message");
                if (message != null)
                {
                    message.font = UiStyle.TitleFont;
                    message.color = UiStyle.Title;
                    UiStyle.SetShadow(message, false);
                }
            }
            Button next = Find<Button>(hud, "Completion Next Tree");
            if (next != null)
            {
                UiStyle.Anchor((RectTransform)next.transform, new Vector2(.2f, .132f), new Vector2(.8f, .2f));
                UiStyle.StyleButton(next, ButtonLook.Primary, UiStyle.Forward, 44);
                if (next.targetGraphic is RoundedPanel face) face.CornerRadius = 82f;
            }

            if (flow.zenExitPanel != null)
            {
                Button leave = Find<Button>(flow.zenExitPanel.transform, "Leave Zen Mode");
                if (leave != null)
                {
                    UiStyle.Anchor((RectTransform)leave.transform, new Vector2(.32f, .9f), new Vector2(.68f, .948f));
                    UiStyle.StyleButton(leave, ButtonLook.Glass, UiStyle.Close, 30);
                    if (leave.targetGraphic is RoundedPanel face) face.CornerRadius = 58f;
                    var fade = leave.gameObject.GetComponent<CanvasGroup>();
                    if (fade == null) fade = leave.gameObject.AddComponent<CanvasGroup>();
                    fade.alpha = .82f;
                }
            }
        }

        /// <summary>A round frosted button with a single white icon, kept round on any screen shape.</summary>
        private static void RoundButton(Button button, string glyph, Vector2 at)
        {
            if (button == null) return;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = at;
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(116f, 116f);
            rect.anchoredPosition = Vector2.zero;
            UiStyle.StyleButton(button, ButtonLook.Glass);
            var face = button.targetGraphic as RoundedPanel;
            if (face != null) face.CornerRadius = 58f;
            foreach (Text text in button.GetComponentsInChildren<Text>(true))
                if (!UiStyle.IsIcon(text)) text.enabled = false;
            Text icon = UiStyle.Icon(rect, glyph, 56, UiStyle.GlassInk, "Round Icon");
            UiStyle.SetShadow(icon, true, .3f);
            UiStyle.Fill(icon.rectTransform);
        }

        // ---------- Helpers ----------

        /// <summary>Veil, paper card, title and entrance for a window built into the scene.</summary>
        private static RoundedPanel Dialog(GameObject overlay, string cardName, string titleName, string title)
        {
            var veil = overlay.GetComponent<Image>();
            if (veil != null) veil.color = UiStyle.Veil;
            var card = Find<RoundedPanel>(overlay.transform, cardName);
            UiStyle.PaintCard(card);
            Text heading = Find<Text>(overlay.transform, titleName);
            UiStyle.StyleTitle(heading, title, 76);
            foreach (Text text in overlay.GetComponentsInChildren<Text>(true))
                if (text != heading && text.GetComponentInParent<Button>(true) == null && !UiStyle.IsIcon(text))
                    UiStyle.StyleBody(text, UiStyle.Ink);
            PanelEntrance.For(overlay, card != null ? card.rectTransform : null);
            return card;
        }

        private static RoundedPanel Shape(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RoundedPanel));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            UiStyle.Anchor(rect, min, max);
            var shape = go.GetComponent<RoundedPanel>();
            shape.raycastTarget = false;
            return shape;
        }

        /// <summary>The first component of type <typeparamref name="T"/> on an object with this name, active or not.</summary>
        public static T Find<T>(Transform root, string name) where T : Component
        {
            if (root == null) return null;
            foreach (T item in root.GetComponentsInChildren<T>(true))
                if (item.name == name) return item;
            return null;
        }
    }

    /// <summary>The current tree's fruit as a little picture, redrawn when the tree changes.</summary>
    public sealed class FruitBadge : MonoBehaviour
    {
        private OrchardGameController orchard;
        private RawImage image;
        private Color shown = Color.clear;

        public static RawImage Create(Transform parent, OrchardGameController orchard)
        {
            var go = new GameObject("Fruit Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<RawImage>();
            image.raycastTarget = false;
            var badge = go.AddComponent<FruitBadge>();
            badge.orchard = orchard;
            badge.image = image;
            badge.Refresh();
            return image;
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            Color fruit = orchard != null ? orchard.ActiveFruitColor : new Color(.86f, .2f, .16f);
            if (fruit == shown && image.texture != null) return;
            shown = fruit;
            image.texture = UiStyle.FruitIcon(fruit);
        }
    }
}
