using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// The observation diary, opened from the calm sheet: one page per rare
    /// moment. A page met shows its little story, the day it was first seen and
    /// how often; a page not met yet only says when to look. No totals, no
    /// rewards, nothing to finish.
    /// </summary>
    public sealed class DiaryPanel : MonoBehaviour
    {
        private static readonly Color Veil = new Color(.05f, .12f, .09f, .9f);
        private static readonly Color Card = new Color(.12f, .255f, .18f, .97f);
        private static readonly Color Page = new Color(.2f, .36f, .26f, 1f);
        private static readonly Color Unseen = new Color(.16f, .3f, .21f, 1f);
        private static readonly Color Ivory = new Color(.97f, .965f, .89f, 1f);
        private static readonly Color Fill = new Color(.97f, .86f, .61f, 1f);
        private static readonly Color Ink = new Color(.18f, .26f, .17f, 1f);
        private static readonly Color Soft = new Color(.8f, .86f, .78f, 1f);
        private static readonly Color Faint = new Color(.62f, .7f, .62f, 1f);
        private static DiaryPanel instance;

        private Font font;
        private readonly RoundedPanel[] pages = new RoundedPanel[MomentDiary.All.Length];
        private readonly Text[] titles = new Text[MomentDiary.All.Length];
        private readonly Text[] stories = new Text[MomentDiary.All.Length];
        private readonly Text[] notes = new Text[MomentDiary.All.Length];

        public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

        public static void Open(Transform parent, Font font)
        {
            if (instance == null) instance = Build(parent, font);
            instance.transform.SetAsLastSibling();
            instance.gameObject.SetActive(true);
            instance.Refresh();
        }

        /// <summary>Closes the diary if it is showing; true when it did.</summary>
        public static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            instance.gameObject.SetActive(false);
            return true;
        }

        // Leaving the app opens the pause menu; the diary must not cover it.
        private void OnApplicationPause(bool paused)
        {
            if (paused) gameObject.SetActive(false);
        }

        private void Refresh()
        {
            for (int i = 0; i < MomentDiary.All.Length; i++)
            {
                MomentKind kind = MomentDiary.All[i];
                System.DateTime? first = MomentDiary.FirstSeen(kind);
                bool seen = first.HasValue;
                pages[i].color = seen ? Page : Unseen;
                titles[i].text = seen ? MomentDiary.Title(kind) : "Not seen yet";
                titles[i].color = seen ? Ivory : Faint;
                stories[i].text = seen ? MomentDiary.Story(kind) : "Look " + MomentDiary.Hint(kind) + ".";
                stories[i].color = seen ? Soft : Faint;
                notes[i].text = seen ? MomentDiary.SeenLine(first.Value, Mathf.Max(1, MomentDiary.Count(kind))) : "";
            }
        }

        private static DiaryPanel Build(Transform parent, Font font)
        {
            var root = Panel("Diary Screen", parent, Vector2.zero, Vector2.one, Veil, 0f);
            root.GetComponent<RoundedPanel>().raycastTarget = true;
            var panel = root.gameObject.AddComponent<DiaryPanel>();
            panel.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Panel("Card", root, new Vector2(.06f, .12f), new Vector2(.94f, .86f), Card, 66f);
            panel.Label("Title", root, "DIARY", 64, Color.white, TextAnchor.MiddleCenter,
                new Vector2(.12f, .785f), new Vector2(.88f, .845f));
            panel.Label("Subtitle", root, "Small moments seen in the orchard", 30, Soft, TextAnchor.MiddleCenter,
                new Vector2(.12f, .748f), new Vector2(.88f, .78f));

            const float top = .73f, height = .108f, gap = .016f;
            for (int i = 0; i < MomentDiary.All.Length; i++)
            {
                float high = top - i * (height + gap);
                var page = Panel("Page " + MomentDiary.All[i], root, new Vector2(.1f, high - height),
                    new Vector2(.9f, high), Page, 40f);
                panel.pages[i] = page.GetComponent<RoundedPanel>();
                panel.titles[i] = panel.Label("Title", page, "", 38, Ivory, TextAnchor.MiddleLeft,
                    new Vector2(.06f, .6f), new Vector2(.94f, .92f));
                panel.stories[i] = panel.Label("Story", page, "", 28, Soft, TextAnchor.MiddleLeft,
                    new Vector2(.06f, .33f), new Vector2(.94f, .6f));
                panel.notes[i] = panel.Label("Seen", page, "", 26, Fill, TextAnchor.MiddleLeft,
                    new Vector2(.06f, .07f), new Vector2(.94f, .33f));
            }

            var back = Panel("Back", root, new Vector2(.3f, .155f), new Vector2(.7f, .22f), Ivory, 44f);
            var backFace = back.GetComponent<RoundedPanel>();
            backFace.raycastTarget = true;
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.targetGraphic = backFace;
            panel.Label("Back Label", back, "BACK", 44, Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            backButton.onClick.AddListener(() => CloseIfOpen());
            UiPolish.Apply(root.gameObject);
            root.gameObject.SetActive(false);
            return panel;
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
