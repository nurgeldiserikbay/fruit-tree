using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree.Garden
{
    /// <summary>
    /// The garden's overlay, built in code: a card on top with the bed and how
    /// the tree is doing, buttons at the bottom. The middle stays free, so the
    /// player can turn the tree and pick its fruit.
    /// </summary>
    public sealed class GardenScreen : MonoBehaviour
    {
        private static readonly Color Veil = new Color(.07f, .10f, .05f, .6f);

        private Font font;
        private Text bedLabel, nameLabel, statusLabel, seedsLabel, actionLabel, sunLabel;
        private Button actionButton, previousButton, nextButton, sunButton;
        private RectTransform growthBar, growthFill;
        private GameObject seedPicker;
        private RectTransform seedList;
        private readonly List<GameObject> seedButtons = new List<GameObject>();
        private Action<string> plant;

        public bool IsOpen => gameObject.activeSelf;
        public bool IsPickingSeed => seedPicker != null && seedPicker.activeSelf;

        public static GardenScreen Create(Transform parent, Font font, Action previous, Action next,
            Action action, Action sun, Action back, Action<string> plant)
        {
            var root = new GameObject("Garden Screen", typeof(RectTransform));
            var rect = root.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Stretch(rect, Vector2.zero, Vector2.one);
            var screen = root.AddComponent<GardenScreen>();
            screen.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            screen.plant = plant;

            // Top card: where we are and how the tree is doing.
            var top = Panel("Garden Card", rect, new Vector2(.05f, .785f), new Vector2(.95f, .965f), Color.white);
            UiStyle.PaintCard(top.GetComponent<RoundedPanel>(), 48f);
            Text title = screen.Label("Garden Title", top, "", 64, UiStyle.Title, new Vector2(.05f, .66f), new Vector2(.95f, .96f));
            UiStyle.StyleTitle(title, "My Garden", 64);
            UiSkin.Decorate(title);
            screen.bedLabel = screen.Label("Garden Bed", top, "", 32, UiStyle.Muted, new Vector2(.05f, .52f), new Vector2(.95f, .68f));
            screen.nameLabel = screen.Label("Garden Tree Name", top, "", 40, UiStyle.Accent, new Vector2(.05f, .30f), new Vector2(.95f, .54f));
            screen.nameLabel.font = UiStyle.TitleFont;
            screen.statusLabel = screen.Label("Garden Status", top, "", 36, UiStyle.Ink, new Vector2(.05f, .04f), new Vector2(.95f, .31f));
            screen.statusLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            // How far the tree has come: from sprout to fruit.
            screen.growthBar = Panel("Garden Growth", rect, new Vector2(.09f, .752f), new Vector2(.91f, .77f), UiStyle.Track);
            screen.growthBar.GetComponent<RoundedPanel>().CornerRadius = 12f;
            screen.growthBar.GetComponent<RoundedPanel>().SetOutline(UiStyle.PaperEdge, 3f);
            UiStyle.Colors(ButtonLook.Green, out Color leafTop, out Color leafBottom, out _, out _);
            screen.growthFill = Panel("Garden Growth Fill", screen.growthBar, Vector2.zero, new Vector2(.5f, 1f), leafTop);
            screen.growthFill.GetComponent<RoundedPanel>().BottomColor = leafBottom;
            screen.growthFill.GetComponent<RoundedPanel>().CornerRadius = 12f;
            screen.growthFill.GetComponent<RoundedPanel>().raycastTarget = false;

            // Optional sunshine: a short video (or free without ads) saves a little waiting.
            screen.sunButton = screen.MakeButton("Garden Sun", rect, "", new Vector2(.2f, .235f), new Vector2(.8f, .305f), Color.white, sun);
            UiStyle.StyleButton(screen.sunButton, ButtonLook.Sun, UiStyle.Sun, 36);
            screen.sunLabel = screen.sunButton.GetComponentInChildren<Text>();

            // Bottom: previous bed, the one useful action, next bed; then back.
            screen.previousButton = screen.MakeButton("Garden Previous", rect, "", new Vector2(.05f, .135f), new Vector2(.21f, .215f), Color.white, previous);
            UiStyle.StyleButton(screen.previousButton, ButtonLook.Cream, UiStyle.ChevronLeft, 40);
            screen.actionButton = screen.MakeButton("Garden Action", rect, "", new Vector2(.24f, .135f), new Vector2(.76f, .215f), Color.white, action);
            UiStyle.StyleButton(screen.actionButton, ButtonLook.Sky, UiStyle.Water, 40);
            screen.actionLabel = screen.actionButton.GetComponentInChildren<Text>();
            screen.nextButton = screen.MakeButton("Garden Next", rect, "", new Vector2(.79f, .135f), new Vector2(.95f, .215f), Color.white, next);
            UiStyle.StyleButton(screen.nextButton, ButtonLook.Cream, UiStyle.ChevronRight, 40);
            Button backButton = screen.MakeButton("Garden Back", rect, "BACK", new Vector2(.05f, .035f), new Vector2(.47f, .11f), Color.white, back);
            UiStyle.StyleButton(backButton, ButtonLook.Green, UiStyle.Back, 40);
            var seedsCard = Panel("Garden Seeds Card", rect, new Vector2(.53f, .035f), new Vector2(.95f, .11f), Color.white);
            UiStyle.PaintCard(seedsCard.GetComponent<RoundedPanel>(), 40f);
            seedsCard.GetComponent<RoundedPanel>().SetOutline(UiStyle.PaperEdge, 3f);
            RoundedPanel seedBadge = UiStyle.Badge(seedsCard, UiStyle.Seed, UiStyle.Leaf, 76f);
            RectTransform badgeRect = seedBadge.rectTransform;
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0f, .5f);
            badgeRect.pivot = new Vector2(0f, .5f);
            badgeRect.anchoredPosition = new Vector2(22f, 0f);
            screen.seedsLabel = screen.Label("Garden Seeds", seedsCard, "", 36, UiStyle.ButtonInk, new Vector2(.3f, 0f), new Vector2(.95f, 1f));
            screen.seedsLabel.font = UiStyle.TitleFont;

            screen.BuildSeedPicker(rect, back);
            UiPolish.Apply(root);
            root.SetActive(false);
            return screen;
        }

        public void Show()
        {
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            HideSeedPicker();
            gameObject.SetActive(false);
        }

        public void SetInfo(string bed, string name, string status, string action, bool actionEnabled,
            bool actionIsWater, int seeds, bool canBrowse, float growth, string sun, bool sunEnabled)
        {
            growthBar.gameObject.SetActive(growth >= 0f);
            growthFill.anchorMax = new Vector2(Mathf.Clamp(growth, .03f, 1f), 1f);
            sunButton.gameObject.SetActive(!string.IsNullOrEmpty(sun));
            sunLabel.text = sun ?? "";
            sunButton.interactable = sunEnabled;
            UiStyle.Repaint(sunButton, sunEnabled ? ButtonLook.Sun : ButtonLook.Disabled);
            bedLabel.text = bed;
            nameLabel.text = name;
            statusLabel.text = status;
            actionLabel.text = action;
            actionButton.interactable = actionEnabled;
            UiStyle.Repaint(actionButton, !actionEnabled ? ButtonLook.Disabled : actionIsWater ? ButtonLook.Sky : ButtonLook.Primary);
            IconLabel actionLayout = actionButton.GetComponent<IconLabel>();
            if (actionLayout != null) actionLayout.SetGlyph(actionIsWater ? UiStyle.Water : UiStyle.Yard);
            seedsLabel.text = seeds == 1 ? "1 seed" : seeds + " seeds";
            previousButton.interactable = canBrowse;
            nextButton.interactable = canBrowse;
        }

        // ---------- Seed picker ----------

        private void BuildSeedPicker(RectTransform parent, Action back)
        {
            seedPicker = Panel("Garden Seed Picker", parent, Vector2.zero, Vector2.one, Veil).gameObject;
            seedPicker.GetComponent<RoundedPanel>().CornerRadius = 0f;
            seedPicker.GetComponent<RoundedPanel>().raycastTarget = true;
            var pickerRect = (RectTransform)seedPicker.transform;
            var pickerCard = Panel("Seed Paper", pickerRect, new Vector2(.04f, .025f), new Vector2(.96f, .97f), Color.white);
            UiStyle.PaintCard(pickerCard.GetComponent<RoundedPanel>());
            Text seedTitle = Label("Seed Title", pickerRect, "", 64, UiStyle.Title, new Vector2(.06f, .86f), new Vector2(.94f, .94f));
            UiStyle.StyleTitle(seedTitle, "Plant a Seed", 66);
            UiSkin.Decorate(seedTitle);
            Label("Seed Subtitle", pickerRect, "It grows by itself. Watering is a kind extra, never a must.",
                28, UiStyle.Muted, new Vector2(.06f, .80f), new Vector2(.94f, .86f)).horizontalOverflow = HorizontalWrapMode.Wrap;
            var list = new GameObject("Seed List", typeof(RectTransform));
            seedList = list.GetComponent<RectTransform>();
            seedList.SetParent(pickerRect, false);
            Stretch(seedList, new Vector2(.12f, .16f), new Vector2(.88f, .78f));
            UiStyle.StyleButton(MakeButton("Seed Cancel", pickerRect, "CANCEL", new Vector2(.25f, .05f), new Vector2(.75f, .12f),
                Color.white, HideSeedPicker), ButtonLook.Green, UiStyle.Close, 40);
            seedPicker.SetActive(false);
        }

        public void ShowSeedPicker(IReadOnlyList<KeyValuePair<string, int>> seeds)
        {
            foreach (GameObject old in seedButtons) Destroy(old);
            seedButtons.Clear();
            const int perColumn = 6;
            for (int i = 0; i < seeds.Count; i++)
            {
                string species = seeds[i].Key;
                int column = seeds.Count > perColumn ? i / perColumn : 0;
                int row = seeds.Count > perColumn ? i % perColumn : i;
                float width = seeds.Count > perColumn ? .48f : 1f;
                float left = column * .52f;
                float top = 1f - row * (1f / perColumn);
                var button = MakeButton("Seed " + species, seedList, GardenController.TreeTitle(species).Replace(" TREE", "") +
                    "   x" + seeds[i].Value, new Vector2(left, top - 1f / perColumn + .02f), new Vector2(left + width, top),
                    Color.white, () => plant?.Invoke(species));
                UiStyle.StyleButton(button, ButtonLook.Cream, UiStyle.Seed, 38);
                seedButtons.Add(button.gameObject);
            }
            UiPolish.Apply(seedPicker);
            seedPicker.transform.SetAsLastSibling();
            seedPicker.SetActive(true);
        }

        public void HideSeedPicker()
        {
            if (seedPicker != null) seedPicker.SetActive(false);
        }

        // ---------- Building blocks ----------

        private static RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RoundedPanel));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Stretch(rect, min, max);
            var face = go.GetComponent<RoundedPanel>();
            face.CornerRadius = 48f;
            face.color = color;
            face.raycastTarget = true; // Taps on the card never reach the tree behind it.
            return rect;
        }

        private Button MakeButton(string name, Transform parent, string label, Vector2 min, Vector2 max,
            Color color, Action click)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(RoundedPanel), typeof(Button));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>(), min, max);
            var face = go.GetComponent<RoundedPanel>();
            face.CornerRadius = 34f;
            face.color = color;
            var button = go.GetComponent<Button>();
            button.targetGraphic = face;
            UiStyle.NeutralTints(button);
            Label(name + " Label", go.transform, label, 40, UiStyle.ButtonInk, Vector2.zero, Vector2.one);
            if (click != null) button.onClick.AddListener(() => click());
            return button;
        }

        private Text Label(string name, Transform parent, string value, int size, Color color, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>(), min, max);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.text = value;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(18, size * 2 / 3);
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
