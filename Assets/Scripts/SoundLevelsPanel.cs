using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Settings window with three volume sliders. Takes over the old
    /// "AUDIO: SOFT / NORMAL" button, which now opens it as "SOUND LEVELS".
    /// </summary>
    public sealed class SoundLevelsPanel : MonoBehaviour
    {
        private static readonly Color Veil = new Color(.07f, .10f, .05f, .6f);
        private static SoundLevelsPanel instance;
        private Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void TakeOverSettingsButton()
        {
            var flow = FindFirstObjectByType<FruitTreeScreenFlow>(FindObjectsInactive.Include);
            if (flow == null) return;
            foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (button.name != "Settings Quiet Audio") continue;
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
                Text label = button.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "SOUND LEVELS";
                if (flow.audioLevelLabel == label) flow.audioLevelLabel = null;
                GameObject settings = button.transform.parent.gameObject;
                Transform parent = settings.transform.parent;
                Font font = label != null ? label.font : null;
                GameObject home = flow.homePanel;
                button.onClick.AddListener(() => Open(parent, font, settings, home));
                return;
            }
        }

        public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

        public static void Open(Transform parent, Font font, params GameObject[] under)
        {
            if (instance == null) instance = Build(parent, font);
            // Settings (and the home menu under it) stay open; hide them so their
            // cards and buttons do not peek out round this smaller card.
            if (under != null && under.Length > 0) CoverBelow.On(instance.gameObject, under);
            instance.transform.SetAsLastSibling();
            instance.gameObject.SetActive(true);
        }

        /// <summary>Closes the window if it is showing; true when it did.</summary>
        public static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            instance.gameObject.SetActive(false);
            return true;
        }

        // Dragging changes the level every frame; write to disk once, when done.
        private void OnDisable()
        {
            PlayerPrefs.Save();
        }

        private static SoundLevelsPanel Build(Transform parent, Font font)
        {
            var root = Panel("Sound Levels Screen", parent, Vector2.zero, Vector2.one, Veil, 0f);
            root.GetComponent<RoundedPanel>().raycastTarget = true;
            var panel = root.gameObject.AddComponent<SoundLevelsPanel>();
            panel.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var card = Panel("Card", root, new Vector2(.07f, .2f), new Vector2(.93f, .8f), Color.white, 56f)
                .GetComponent<RoundedPanel>();
            UiStyle.PaintCard(card);
            Text title = panel.Label("Title", root, "", 70, UiStyle.Title, TextAnchor.MiddleCenter,
                new Vector2(.12f, .69f), new Vector2(.88f, .77f));
            UiStyle.StyleTitle(title, "Sound Levels", 70);
            UiSkin.Decorate(title);
            panel.Row(root, "Music", "piano", UiStyle.Music, UiStyle.Berry, AudioChannel.Music, .57f);
            panel.Row(root, "Nature", "rain, birds, brook", UiStyle.Leaf2, UiStyle.Leaf, AudioChannel.Nature, .45f);
            panel.Row(root, "Effects", "picking, leaves", UiStyle.Tap, UiStyle.Orange, AudioChannel.Effects, .33f);

            var back = Panel("Back", root, new Vector2(.27f, .23f), new Vector2(.73f, .3f), Color.white, 44f);
            var backFace = back.GetComponent<RoundedPanel>();
            // Panel() makes decorative, untappable shapes; a button face must catch taps.
            backFace.raycastTarget = true;
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.targetGraphic = backFace;
            panel.Label("Back Label", back, "BACK", 44, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            UiStyle.StyleButton(backButton, ButtonLook.Green, UiStyle.Back, 42);
            backButton.onClick.AddListener(() => CloseIfOpen());
            UiPolish.Apply(root.gameObject);
            PanelEntrance.For(root.gameObject, card.rectTransform);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Row(RectTransform root, string title, string caption, string glyph, Color tint, AudioChannel channel, float y)
        {
            var spot = new GameObject(title + " Badge Spot", typeof(RectTransform)).GetComponent<RectTransform>();
            spot.SetParent(root, false);
            Stretch(spot, new Vector2(.14f, y + .045f), new Vector2(.14f, y + .09f));
            RoundedPanel badge = UiStyle.Badge(spot, glyph, tint, 64f);
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(0f, .5f);
            badge.rectTransform.pivot = new Vector2(0f, .5f);
            badge.rectTransform.anchoredPosition = Vector2.zero;
            // Name and a small, paler hint on one line: "Nature  rain, birds, brook".
            string hint = "<size=27><color=#" + ColorUtility.ToHtmlStringRGB(UiStyle.Muted) + ">   " + caption + "</color></size>";
            Text rowName = Label(title + " Label", root, title + hint, 38, UiStyle.ButtonInk, TextAnchor.MiddleLeft,
                new Vector2(.14f, y + .045f), new Vector2(.72f, y + .09f));
            rowName.font = UiStyle.TitleFont;
            rowName.supportRichText = true;
            rowName.horizontalOverflow = HorizontalWrapMode.Overflow;
            rowName.rectTransform.offsetMin = new Vector2(84f, 0f);
            Text percent = Label(title + " Percent", root, "", 34, UiStyle.Accent, TextAnchor.MiddleRight,
                new Vector2(.7f, y + .045f), new Vector2(.86f, y + .09f));
            Slider slider = MakeSlider(root, new Vector2(.14f, y), new Vector2(.86f, y + .04f));
            slider.value = AudioLevels.Get(channel);
            percent.text = Mathf.RoundToInt(slider.value * 100f) + "%";
            slider.onValueChanged.AddListener(value =>
            {
                AudioLevels.Set(channel, value);
                percent.text = Mathf.RoundToInt(value * 100f) + "%";
            });
        }

        private static Slider MakeSlider(RectTransform parent, Vector2 min, Vector2 max)
        {
            var body = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            var rect = body.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Stretch(rect, min, max);
            var track = Panel("Track", rect, new Vector2(0f, .3f), new Vector2(1f, .7f), UiStyle.Track, 20f);
            var fillArea = Panel("Fill Area", rect, new Vector2(0f, .3f), new Vector2(1f, .7f), Color.clear, 0f);
            UiStyle.Colors(ButtonLook.Green, out Color fillTop, out Color fillBottom, out _, out _);
            var fill = Panel("Fill", fillArea, Vector2.zero, Vector2.one, fillTop, 20f);
            fill.GetComponent<RoundedPanel>().BottomColor = fillBottom;
            var handleArea = Panel("Handle Area", rect, Vector2.zero, Vector2.one, Color.clear, 0f);
            handleArea.offsetMin = new Vector2(30f, 0f);
            handleArea.offsetMax = new Vector2(-30f, 0f);
            var handle = Panel("Handle", handleArea, Vector2.zero, new Vector2(0f, 1f), Color.white, 35f);
            handle.sizeDelta = new Vector2(70f, -8f);
            UiStyle.Paint(handle.GetComponent<RoundedPanel>(), ButtonLook.Cream, 5f);
            // The handle can be grabbed directly, not only the track.
            handle.GetComponent<RoundedPanel>().raycastTarget = true;
            var slider = body.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<RoundedPanel>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            // The whole track is a target, so a tap anywhere moves the handle there.
            track.GetComponent<RoundedPanel>().raycastTarget = true;
            return slider;
        }

        private static RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max,
            Color color, float radius)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RoundedPanel));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Stretch(rect, min, max);
            var face = go.GetComponent<RoundedPanel>();
            face.color = color;
            face.CornerRadius = radius;
            face.raycastTarget = false;
            return rect;
        }

        private Text Label(string name, Transform parent, string value, int size, Color color,
            TextAnchor alignment, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>(), min, max);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.text = value;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = size / 2;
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

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
