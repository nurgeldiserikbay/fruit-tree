using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// A gentle way in for a window: it fades in while its card settles from a
    /// little smaller to full size, and listed items (the home buttons) follow
    /// one after another. With MOTION: MINIMAL it only fades. Runs on unscaled
    /// time, so it also plays while the game is paused.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PanelEntrance : MonoBehaviour
    {
        public const float Duration = .28f, Stagger = .05f;
        [SerializeField] private RectTransform card;
        [SerializeField] private List<RectTransform> items = new List<RectTransform>();
        private readonly List<CanvasGroup> itemGroups = new List<CanvasGroup>();
        private CanvasGroup group;
        private float started;
        private bool running, reduced, covered;
        private float shown = 1f;

        /// <summary>
        /// Hides this window while another one sits on top of it, so its card's
        /// edges do not show round the upper card; uncovered, it fades back.
        /// </summary>
        public void SetCovered(bool on)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            covered = on;
            group.blocksRaycasts = !on;
            if (on)
            {
                shown = 0f;
                group.alpha = 0f;
            }
        }

        public bool IsCovered => covered;

        /// <summary>Adds (or finds) the entrance on a window root; <paramref name="surface"/> is the card that grows in.</summary>
        public static PanelEntrance For(GameObject root, RectTransform surface = null)
        {
            if (root == null) return null;
            var entrance = root.GetComponent<PanelEntrance>();
            if (entrance == null) entrance = root.AddComponent<PanelEntrance>();
            if (surface != null) entrance.card = surface;
            return entrance;
        }

        public void SetItems(IEnumerable<RectTransform> list)
        {
            items.Clear();
            itemGroups.Clear();
            foreach (RectTransform item in list) if (item != null) items.Add(item);
        }

        /// <summary>0 → 1 with a soft finish and the slightest overshoot.</summary>
        public static float Settle(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = .9f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private void OnEnable()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            reduced = PlayerPrefs.GetInt("FruitTree.ReducedMotion", 0) == 1;
            started = Time.unscaledTime;
            running = true;
            Apply(0f);
        }

        private void OnDisable()
        {
            running = false;
            Apply(10f);
        }

        private void LateUpdate()
        {
            if (!covered && shown < 1f)
            {
                shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime / .2f);
                if (!running && group != null) group.alpha = shown;
            }
            if (!running) return;
            float t = Time.unscaledTime - started;
            Apply(t);
            if (t > Duration + Stagger * (items.Count + 1)) running = false;
        }

        private void Apply(float t)
        {
            float fade = Mathf.Clamp01(t / (reduced ? .18f : Duration * .8f));
            if (group != null) group.alpha = covered ? 0f : Mathf.Min(fade, shown);
            float k = reduced ? 1f : Settle(t / Duration);
            if (card != null) card.localScale = Vector3.one * Mathf.LerpUnclamped(.95f, 1f, k);
            while (itemGroups.Count < items.Count) itemGroups.Add(null);
            for (int i = 0; i < items.Count; i++)
            {
                RectTransform item = items[i];
                if (item == null) continue;
                float local = t - Stagger * (i + 1);
                float s = reduced ? 1f : Settle(local / Duration);
                item.localScale = Vector3.one * Mathf.LerpUnclamped(.88f, 1f, s);
                if (itemGroups[i] == null)
                {
                    itemGroups[i] = item.GetComponent<CanvasGroup>();
                    if (itemGroups[i] == null) itemGroups[i] = item.gameObject.AddComponent<CanvasGroup>();
                }
                itemGroups[i].alpha = reduced ? 1f : Mathf.Clamp01(local / (Duration * .7f));
            }
        }
    }
}
