using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Put on a window that opens over another one (Sound Levels over Settings,
    /// the diary over the calm sheet). While it is open the windows under it are
    /// hidden, so their cards' edges and buttons do not peek out round its own
    /// card; when it closes they fade back. Only alpha and taps change: the
    /// windows stay active, so the screen flow and the Back key see them as before.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoverBelow : MonoBehaviour
    {
        [SerializeField] private List<GameObject> below = new List<GameObject>();
        private readonly List<PanelEntrance> hidden = new List<PanelEntrance>();

        /// <summary>Adds (or finds) the cover on <paramref name="window"/> and lists <paramref name="under"/> as windows it hides.</summary>
        public static CoverBelow On(GameObject window, params GameObject[] under)
        {
            if (window == null) return null;
            var cover = window.GetComponent<CoverBelow>();
            if (cover == null) cover = window.AddComponent<CoverBelow>();
            foreach (GameObject target in under)
                if (target != null && target != window && !cover.below.Contains(target)) cover.below.Add(target);
            if (cover.isActiveAndEnabled) cover.Cover();
            return cover;
        }

        private void OnEnable()
        {
            Cover();
        }

        private void OnDisable()
        {
            foreach (PanelEntrance entrance in hidden)
                if (entrance != null) entrance.SetCovered(false);
            hidden.Clear();
        }

        private void Cover()
        {
            foreach (GameObject target in below)
            {
                if (target == null || !target.activeInHierarchy) continue;
                PanelEntrance entrance = PanelEntrance.For(target);
                if (hidden.Contains(entrance)) continue;
                entrance.SetCovered(true);
                hidden.Add(entrance);
            }
        }
    }
}
