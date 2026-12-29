using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// The moon button in the top-left corner of play opens a low sheet of calm
    /// choices: keep a weather, keep a time of day, a sleep timer, and a slow
    /// view that drifts round the tree. The sheet leaves the sky and the crown
    /// in sight, so each choice is seen as it happens. Every choice but the
    /// timer is remembered.
    /// </summary>
    public sealed class CalmPanel : MonoBehaviour
    {
        private static readonly Color Veil = new Color(.07f, .10f, .05f, .3f);
        private static CalmPanel instance;

        private Font font;
        private WeatherController weather;
        private Text timerLabel;
        private int shownMinutes = -1;
        private readonly List<ChipGroup> groups = new List<ChipGroup>();

        private sealed class ChipGroup
        {
            public Func<int> Selected;
            public readonly List<(int value, RoundedPanel face, Text label)> Chips = new List<(int, RoundedPanel, Text)>();

            public void Refresh()
            {
                int selected = Selected();
                foreach (var chip in Chips)
                {
                    bool on = chip.value == selected;
                    UiStyle.Paint(chip.face, on ? ButtonLook.Green : ButtonLook.Cream, 5f);
                    chip.label.color = on ? Color.white : UiStyle.ButtonInk;
                    UiStyle.SetShadow(chip.label, on);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AddMoonButton()
        {
            var flow = FindFirstObjectByType<FruitTreeScreenFlow>(FindObjectsInactive.Include);
            if (flow == null || flow.gameplayControls == null) return;
            Transform pause = flow.gameplayControls.transform.Find("Pause");
            if (pause == null) return;
            Transform sheetParent = flow.pause != null && flow.pause.panel != null ?
                flow.pause.panel.transform.parent : flow.gameplayControls.transform.parent;
            Text pauseLabel = pause.GetComponentInChildren<Text>(true);
            Font font = pauseLabel != null ? pauseLabel.font : null;

            var moon = Instantiate(pause.gameObject, pause.parent);
            moon.name = "Calm";
            var rect = moon.GetComponent<RectTransform>();
            var pauseRect = pause.GetComponent<RectTransform>();
            // Mirror of the pause button across the screen's middle.
            rect.anchorMin = new Vector2(1f - pauseRect.anchorMax.x, pauseRect.anchorMin.y);
            rect.anchorMax = new Vector2(1f - pauseRect.anchorMin.x, pauseRect.anchorMax.y);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var button = moon.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => Open(sheetParent, font));
            foreach (Text text in moon.GetComponentsInChildren<Text>(true)) Destroy(text.gameObject);

            var icon = new GameObject("Moon Icon", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(RawImage), typeof(AspectRatioFitter));
            var iconRect = icon.GetComponent<RectTransform>();
            iconRect.SetParent(moon.transform, false);
            iconRect.anchorMin = new Vector2(.5f, .5f);
            iconRect.anchorMax = new Vector2(.5f, .5f);
            iconRect.localScale = Vector3.one * .62f;
            var fitter = icon.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            var image = icon.GetComponent<RawImage>();
            image.texture = MoonTexture(96);
            image.color = new Color(.22f, .30f, .19f, 1f);
            image.raycastTarget = false;
        }

        public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

        public static void Open(Transform parent, Font font)
        {
            if (instance == null) instance = Build(parent, font);
            instance.transform.SetAsLastSibling();
            instance.gameObject.SetActive(true);
            instance.RefreshAll();
        }

        /// <summary>Closes the sheet if it is showing; true when it did.</summary>
        public static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            instance.gameObject.SetActive(false);
            return true;
        }

        private void Update()
        {
            int minutes = SleepTimer.ChosenMinutes;
            if (minutes != shownMinutes) RefreshAll();
            if (timerLabel != null)
                timerLabel.text = SleepTimer.Running ? "ends in " + SleepTimer.Format(SleepTimer.Remaining) : "";
        }

        // Leaving the app opens the pause menu; the sheet must not cover it.
        private void OnApplicationPause(bool paused)
        {
            if (paused) gameObject.SetActive(false);
        }

        private void RefreshAll()
        {
            shownMinutes = SleepTimer.ChosenMinutes;
            foreach (ChipGroup group in groups) group.Refresh();
        }

        private static CalmPanel Build(Transform parent, Font font)
        {
            var root = Panel("Calm Screen", parent, Vector2.zero, Vector2.one, Veil, 0f);
            // The veil keeps taps off the tree while the sheet is open.
            root.GetComponent<RoundedPanel>().raycastTarget = true;

            var panel = root.gameObject.AddComponent<CalmPanel>();
            panel.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            panel.weather = FindFirstObjectByType<WeatherController>();
            // The card itself catches taps so they never fall through to the veil.
            var card = Panel("Card", root, new Vector2(.05f, .035f), new Vector2(.95f, .665f), Color.white, 56f)
                .GetComponent<RoundedPanel>();
            card.raycastTarget = true;
            UiStyle.PaintCard(card);
            Text title = panel.Label("Title", root, "", 60, UiStyle.Title, TextAnchor.MiddleCenter,
                new Vector2(.12f, .6f), new Vector2(.88f, .65f));
            UiStyle.StyleTitle(title, "Calm", 64);
            UiSkin.Decorate(title);

            if (panel.weather != null)
            {
                panel.Heading(root, "WEATHER", .565f);
                WeatherController w = panel.weather;
                var weatherGroup = panel.Group(() => WeatherController.PrefFromChoice(w.Chosen));
                panel.ChipRow(root, weatherGroup, .51f, new[] { "AUTO", "CLEAR", "MIST" }, new[] { -1, 0, 1 },
                    value => w.Choose(WeatherController.ChoiceFromPref(value)));
                panel.ChipRow(root, weatherGroup, .455f, new[] { "CLOUDS", "RAIN", "STORM" }, new[] { 2, 3, 4 },
                    value => w.Choose(WeatherController.ChoiceFromPref(value)));
            }

            panel.Heading(root, "TIME OF DAY", .415f);
            var timeGroup = panel.Group(() => (int)DayCycle.Chosen);
            panel.ChipRow(root, timeGroup, .36f, new[] { "CLOCK", "MORNING", "DAY", "EVENING", "NIGHT" },
                new[] { 0, 1, 2, 3, 4 }, value => DayCycle.Choose((DayCycle.TimeChoice)value), 27);

            panel.Heading(root, "SLEEP TIMER", .32f);
            panel.timerLabel = panel.Label("Timer Left", root, "", 30, UiStyle.Accent, TextAnchor.MiddleRight,
                new Vector2(.5f, .32f), new Vector2(.88f, .347f));
            var sleepGroup = panel.Group(() => SleepTimer.ChosenMinutes);
            panel.ChipRow(root, sleepGroup, .265f, new[] { "OFF", "15 MIN", "30 MIN", "60 MIN" },
                SleepTimer.Choices, SleepTimer.Set);

            panel.Heading(root, "SLOW VIEW  \u00b7  drifts round the tree when you rest", .225f);
            var driftGroup = panel.Group(() => OrbitPickingCamera.SlowView ? 1 : 0);
            panel.ChipRow(root, driftGroup, .17f, new[] { "OFF", "ON" }, new[] { 0, 1 },
                value => OrbitPickingCamera.SlowView = value == 1);

            var diary = Panel("Diary", root, new Vector2(.1f, .07f), new Vector2(.49f, .135f), Color.white, 44f);
            var diaryFace = diary.GetComponent<RoundedPanel>();
            diaryFace.raycastTarget = true;
            var diaryButton = diary.gameObject.AddComponent<Button>();
            diaryButton.targetGraphic = diaryFace;
            panel.Label("Diary Label", diary, "DIARY", 44, UiStyle.ButtonInk, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            UiStyle.StyleButton(diaryButton, ButtonLook.Cream, UiStyle.Book, 42);
            diaryButton.onClick.AddListener(() => DiaryPanel.Open(parent, panel.font, root.gameObject));

            var back = Panel("Back", root, new Vector2(.51f, .07f), new Vector2(.9f, .135f), Color.white, 44f);
            var backFace = back.GetComponent<RoundedPanel>();
            backFace.raycastTarget = true;
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.targetGraphic = backFace;
            panel.Label("Back Label", back, "BACK", 44, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            UiStyle.StyleButton(backButton, ButtonLook.Green, UiStyle.Back, 42);
            backButton.onClick.AddListener(() => CloseIfOpen());
            UiPolish.Apply(root.gameObject);
            PanelEntrance.For(root.gameObject, card.rectTransform);

            // A tap on the open sky above the sheet closes it. Added after the
            // polish so it gets no press animation of its own.
            var sky = Panel("Sky", root, new Vector2(0f, .665f), Vector2.one, Color.clear, 0f);
            sky.GetComponent<RoundedPanel>().raycastTarget = true;
            var skyButton = sky.gameObject.AddComponent<Button>();
            skyButton.transition = Selectable.Transition.None;
            skyButton.onClick.AddListener(() => CloseIfOpen());
            root.gameObject.SetActive(false);
            return panel;
        }

        private ChipGroup Group(Func<int> selected)
        {
            var group = new ChipGroup { Selected = selected };
            groups.Add(group);
            return group;
        }

        private void Heading(RectTransform root, string title, float y)
        {
            Text heading = Label(title + " Heading", root, SettingRow.Sentence(title), 32, UiStyle.Muted, TextAnchor.MiddleLeft,
                new Vector2(.12f, y), new Vector2(.88f, y + .027f));
            heading.font = UiStyle.TitleFont;
        }

        private void ChipRow(RectTransform root, ChipGroup group, float y, string[] titles, int[] values,
            Action<int> choose, int labelSize = 32)
        {
            const float left = .1f, right = .9f, gap = .014f;
            float width = (right - left - gap * (titles.Length - 1)) / titles.Length;
            for (int i = 0; i < titles.Length; i++)
            {
                float x = left + i * (width + gap);
                var chip = Panel(titles[i] + " Chip", root, new Vector2(x, y), new Vector2(x + width, y + .05f), Color.white, 34f);
                var face = chip.GetComponent<RoundedPanel>();
                face.raycastTarget = true;
                var button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                Text label = Label(titles[i] + " Label", chip, SettingRow.Sentence(titles[i]), labelSize + 2, UiStyle.ButtonInk,
                    TextAnchor.MiddleCenter, new Vector2(.06f, 0f), new Vector2(.94f, 1f));
                label.font = UiStyle.TitleFont;
                UiStyle.NeutralTints(button);
                int value = values[i];
                group.Chips.Add((value, face, label));
                button.onClick.AddListener(() =>
                {
                    choose(value);
                    RefreshAll();
                });
            }
        }

        /// <summary>A white crescent with a soft edge, tinted by the image colour.</summary>
        public static Texture2D MoonTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Moon Icon", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float edge = 1.5f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size, v = (y + .5f) / size;
                float disk = Inside(u, v, .46f, .5f, .4f, edge);
                float bite = Inside(u, v, .64f, .62f, .33f, edge);
                byte alpha = (byte)Mathf.RoundToInt(255f * disk * (1f - bite));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static float Inside(float u, float v, float cx, float cy, float radius, float edge)
        {
            float distance = Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy));
            return Mathf.Clamp01((radius - distance) / edge + .5f);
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
