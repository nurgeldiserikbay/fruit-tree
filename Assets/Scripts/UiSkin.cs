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
            CoverBelow.On(flow.helpPanel, flow.settingsPanel);
            CoverBelow.On(flow.privacyPanel, flow.settingsPanel);
            if (flow.pause != null) CoverBelow.On(flow.settingsPanel, flow.pause.panel);
        }

        // ---------- Home ----------

        private void SkinHome()
        {
            if (flow.homePanel == null) return;
            Transform home = flow.homePanel.transform;
            var veil = home.GetComponent<Image>();
            if (veil != null) veil.color = new Color(.05f, .09f, .04f, .16f);

            var hero = Find<RoundedPanel>(home, "Home Orchard Title Card");
            if (hero != null)
            {
                hero.color = Color.clear;
                hero.ShadowColor = Color.clear;
                UiStyle.Anchor(hero.rectTransform, new Vector2(.03f, .655f), new Vector2(.97f, .965f));
                var glow = new GameObject("Logo Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                var glowRect = glow.GetComponent<RectTransform>();
                glowRect.SetParent(hero.transform, false);
                glowRect.SetAsFirstSibling();
                UiStyle.Anchor(glowRect, new Vector2(-.04f, .08f), new Vector2(1.04f, 1.12f));
                var glowImage = glow.GetComponent<RawImage>();
                glowImage.texture = UiStyle.Glow;
                glowImage.color = new Color(1f, .98f, .9f, .62f);
                glowImage.raycastTarget = false;
                Transform logo = hero.transform.Find("Game Logo Area");
                if (logo != null) UiStyle.Anchor((RectTransform)logo, new Vector2(0f, .27f), new Vector2(1f, 1f));
            }
            Text tagline = Find<Text>(home, "Home Tagline");
            if (tagline != null)
            {
                UiStyle.Anchor(tagline.rectTransform, new Vector2(.04f, .03f), new Vector2(.96f, .27f));
                UiStyle.StyleBody(tagline, Color.white, 42);
                UiStyle.SetShadow(tagline, true, .5f);
            }

            Text progress = flow.homeProgressLabel;
            if (progress != null)
            {
                var chip = Shape("Home Progress Chip", home, new Vector2(.15f, .585f), new Vector2(.85f, .64f));
                chip.transform.SetSiblingIndex(progress.transform.GetSiblingIndex());
                UiStyle.PaintCard(chip, 40f);
                chip.SetOutline(UiStyle.PaperEdge, 3f);
                chip.ShadowOffset = new Vector2(0f, -6f);
                UiStyle.Anchor(progress.rectTransform, new Vector2(.15f, .585f), new Vector2(.85f, .64f));
                progress.rectTransform.offsetMin = new Vector2(96f, 0f);
                progress.rectTransform.offsetMax = new Vector2(-28f, 0f);
                UiStyle.StyleBody(progress, UiStyle.Ink, 32);
                progress.alignment = TextAnchor.MiddleCenter;
                RawImage fruit = FruitBadge.Create(home, flow.orchard);
                var fruitRect = fruit.rectTransform;
                fruitRect.anchorMin = fruitRect.anchorMax = new Vector2(.15f, .6125f);
                fruitRect.sizeDelta = new Vector2(76f, 76f);
                fruitRect.anchoredPosition = new Vector2(56f, 2f);
            }
            Text footer = Find<Text>(home, "Home Footer");
            if (footer != null)
            {
                UiStyle.Anchor(footer.rectTransform, new Vector2(.06f, .085f), new Vector2(.94f, .13f));
                UiStyle.StyleBody(footer, new Color(1f, 1f, .95f, .92f), 27);
                UiStyle.SetShadow(footer, true, .55f);
            }
            PanelEntrance.For(flow.homePanel);
            LayoutHome(home);
        }

        /// <summary>
        /// Places and styles the home buttons: a big PLAY, MY TREES and MY GARDEN as
        /// two tiles, SETTINGS and HOW TO PLAY side by side. Safe to call again
        /// after MY GARDEN is added.
        /// </summary>
        public static void LayoutHome(Transform home)
        {
            if (home == null) return;
            Button play = Find<Button>(home, "Home Play");
            Button trees = Find<Button>(home, "Home Collection");
            Button garden = Find<Button>(home, "Home Garden");
            Button settings = Find<Button>(home, "Home Settings");
            Button help = Find<Button>(home, "Home How To Play");
            if (play != null)
            {
                UiStyle.Anchor((RectTransform)play.transform, new Vector2(.12f, .455f), new Vector2(.88f, .56f));
                UiStyle.StyleButton(play, ButtonLook.Primary, UiStyle.Play, 68);
            }
            if (trees != null)
            {
                UiStyle.Anchor((RectTransform)trees.transform, new Vector2(.12f, .29f),
                    new Vector2(garden != null ? .49f : .88f, .425f));
                UiStyle.StyleButton(trees, ButtonLook.Green, UiStyle.Park, 44, garden != null);
            }
            if (garden != null)
            {
                UiStyle.Anchor((RectTransform)garden.transform, new Vector2(.51f, .29f), new Vector2(.88f, .425f));
                UiStyle.StyleButton(garden, ButtonLook.Sky, UiStyle.Yard, 44, true);
            }
            if (settings != null)
            {
                UiStyle.Anchor((RectTransform)settings.transform, new Vector2(.12f, .18f), new Vector2(.49f, .255f));
                UiStyle.StyleButton(settings, ButtonLook.Cream, UiStyle.Settings, 40);
            }
            if (help != null)
            {
                UiStyle.Anchor((RectTransform)help.transform, new Vector2(.51f, .18f), new Vector2(.88f, .255f));
                UiStyle.StyleButton(help, ButtonLook.Cream, UiStyle.Help, 40);
            }
            var entrance = home.GetComponent<PanelEntrance>();
            if (entrance != null)
            {
                var items = new List<RectTransform>();
                foreach (Button b in new[] { play, trees, garden, settings, help })
                    if (b != null) items.Add((RectTransform)b.transform);
                entrance.SetItems(items);
            }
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
            Place(root, "Resume", ButtonLook.Primary, UiStyle.Play, .655f, .75f, 52);
            Place(root, "Tree Collection", ButtonLook.Green, UiStyle.Park, .55f, .632f, 44);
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

            var counter = Find<RoundedPanel>(hud, "Counter Background");
            if (counter != null)
            {
                UiStyle.Anchor(counter.rectTransform, new Vector2(.29f, .872f), new Vector2(.71f, .968f));
                UiStyle.PaintCard(counter, 50f);
                counter.SetOutline(UiStyle.PaperEdge, 4f);
                counter.ShadowOffset = new Vector2(0f, -8f);
                RawImage fruit = FruitBadge.Create(hud, flow.orchard);
                fruit.transform.SetSiblingIndex(counter.transform.GetSiblingIndex() + 1);
                var fruitRect = fruit.rectTransform;
                fruitRect.anchorMin = fruitRect.anchorMax = new Vector2(.29f, .925f);
                fruitRect.sizeDelta = new Vector2(80f, 80f);
                fruitRect.anchoredPosition = new Vector2(64f, 0f);
            }
            Text count = Find<Text>(hud, "Apple Counter");
            if (count != null)
            {
                UiStyle.Anchor(count.rectTransform, new Vector2(.29f, .886f), new Vector2(.71f, .962f));
                count.rectTransform.offsetMin = new Vector2(104f, 0f);
                count.rectTransform.offsetMax = new Vector2(-22f, 0f);
                count.font = UiStyle.TitleFont;
                count.color = UiStyle.Ink;
                count.fontSize = 60;
                count.resizeTextMaxSize = 60;
            }
            var track = Find<RoundedPanel>(hud, "Harvest Progress Track");
            if (track != null)
            {
                UiStyle.Anchor(track.rectTransform, new Vector2(.38f, .8805f), new Vector2(.66f, .8875f));
                UiStyle.PaintInset(track, UiStyle.Track);
                track.CornerRadius = 8f;
                var fill = Find<RoundedPanel>(track.transform, "Harvest Progress Fill");
                if (fill != null)
                {
                    UiStyle.Colors(ButtonLook.Primary, out Color top, out Color bottom, out _, out _);
                    UiStyle.PaintInset(fill, top);
                    fill.BottomColor = bottom;
                    fill.CornerRadius = 8f;
                }
            }
            Text treeName = Find<Text>(hud, "Current Tree Name");
            if (treeName != null)
            {
                var pill = Shape("Tree Name Pill", hud, new Vector2(.345f, .834f), new Vector2(.655f, .864f));
                pill.transform.SetSiblingIndex(treeName.transform.GetSiblingIndex());
                UiStyle.Paint(pill, ButtonLook.Green, 4f);
                pill.raycastTarget = false;
                UiStyle.Anchor(treeName.rectTransform, new Vector2(.345f, .834f), new Vector2(.655f, .864f));
                treeName.rectTransform.offsetMin = new Vector2(16f, 2f);
                treeName.rectTransform.offsetMax = new Vector2(-16f, 0f);
                treeName.font = UiStyle.TitleFont;
                treeName.color = Color.white;
                treeName.fontSize = 30;
                treeName.resizeTextMaxSize = 30;
                UiStyle.SetShadow(treeName, true);
            }

            RoundButton(Find<Button>(hud, "Pause"), UiStyle.Pause, new Vector2(.905f, .92f));
            Button calm = Find<Button>(hud, "Calm");
            if (calm != null)
            {
                foreach (RawImage moon in calm.GetComponentsInChildren<RawImage>(true)) moon.gameObject.SetActive(false);
                RoundButton(calm, UiStyle.Moon, new Vector2(.095f, .92f));
            }

            var hintFace = Find<RoundedPanel>(hud, "Hint Background");
            if (hintFace != null)
            {
                UiStyle.Anchor(hintFace.rectTransform, new Vector2(.12f, .045f), new Vector2(.88f, .108f));
                UiStyle.PaintCard(hintFace, 40f);
                hintFace.SetOutline(UiStyle.PaperEdge, 3f);
                hintFace.color = new Color(1f, .976f, .918f, .95f);
                hintFace.ShadowOffset = new Vector2(0f, -6f);
            }
            Text hint = Find<Text>(hud, "Control Hint");
            if (hint != null)
            {
                UiStyle.Anchor(hint.rectTransform, new Vector2(.14f, .049f), new Vector2(.86f, .104f));
                UiStyle.StyleBody(hint, UiStyle.Ink, 36);
            }

            Button find = Find<Button>(hud, "Find Remaining Fruit");
            if (find != null)
            {
                UiStyle.Anchor((RectTransform)find.transform, new Vector2(.6f, .132f), new Vector2(.94f, .198f));
                UiStyle.StyleButton(find, ButtonLook.Green, UiStyle.Search, 36);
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
                UiStyle.Anchor((RectTransform)next.transform, new Vector2(.25f, .132f), new Vector2(.75f, .215f));
                UiStyle.StyleButton(next, ButtonLook.Primary, UiStyle.Forward, 46);
            }

            if (flow.zenExitPanel != null)
            {
                Button leave = Find<Button>(flow.zenExitPanel.transform, "Leave Zen Mode");
                if (leave != null)
                {
                    UiStyle.Anchor((RectTransform)leave.transform, new Vector2(.32f, .912f), new Vector2(.68f, .966f));
                    UiStyle.StyleButton(leave, ButtonLook.Cream, UiStyle.Close, 34);
                    var fade = leave.gameObject.GetComponent<CanvasGroup>();
                    if (fade == null) fade = leave.gameObject.AddComponent<CanvasGroup>();
                    fade.alpha = .82f;
                }
            }
        }

        /// <summary>A round cream button with a single icon, kept round on any screen shape.</summary>
        private static void RoundButton(Button button, string glyph, Vector2 at)
        {
            if (button == null) return;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = at;
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(116f, 116f);
            rect.anchoredPosition = Vector2.zero;
            UiStyle.StyleButton(button, ButtonLook.Cream);
            var face = button.targetGraphic as RoundedPanel;
            if (face != null) face.CornerRadius = 58f;
            foreach (Text text in button.GetComponentsInChildren<Text>(true))
                if (!UiStyle.IsIcon(text)) text.enabled = false;
            Text icon = UiStyle.Icon(rect, glyph, 64, UiStyle.ButtonInk, "Round Icon");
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
            Decorate(heading);
            foreach (Text text in overlay.GetComponentsInChildren<Text>(true))
                if (text != heading && text.GetComponentInParent<Button>(true) == null && !UiStyle.IsIcon(text))
                    UiStyle.StyleBody(text, UiStyle.Ink);
            PanelEntrance.For(overlay, card != null ? card.rectTransform : null);
            return card;
        }

        /// <summary>Two small leaves either side of a window title.</summary>
        public static void Decorate(Text title)
        {
            if (title == null || UiStyle.IconFont == null || title.transform.Find("Title Leaf Left") != null) return;
            title.resizeTextForBestFit = false;
            float half = title.preferredWidth * .5f + 46f;
            for (int side = -1; side <= 1; side += 2)
            {
                Text leaf = UiStyle.Icon(title.transform, UiStyle.Leaf2, 52, UiStyle.Leaf,
                    side < 0 ? "Title Leaf Left" : "Title Leaf Right");
                var rect = leaf.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(60f, 60f);
                rect.anchoredPosition = new Vector2(side * half, 2f);
                rect.localScale = new Vector3(side < 0 ? -1f : 1f, 1f, 1f);
                rect.localRotation = Quaternion.Euler(0f, 0f, side * -12f);
            }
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
