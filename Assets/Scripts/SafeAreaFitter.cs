using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Keeps the interface inside the screen's safe area, clear of the camera
    /// cutout and the system bars. Full-screen veils under it get their colour
    /// carried out to the screen edges (<see cref="CutoutTint"/>), so a menu never
    /// leaves a bright band above itself. Screens added while playing are found too.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private static readonly List<Graphic> Found = new List<Graphic>();
        private Rect lastSafeArea;
        private Vector2Int lastSize;
        private RectTransform rect;
        private int lastHierarchyCount = -1;

        private void Awake() { rect = GetComponent<RectTransform>(); }

        private void LateUpdate()
        {
            // Cheap check: the interface changes only when screens are built or removed.
            int count = transform.hierarchyCount;
            if (count != lastHierarchyCount)
            {
                ExtendVeils(transform);
                lastHierarchyCount = transform.hierarchyCount;
            }
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (safe == lastSafeArea && size == lastSize) return;
            lastSafeArea = safe; lastSize = size;
            rect.anchorMin = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
            rect.anchorMax = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Lays edge-to-edge strips under every full-screen veil inside the safe area. Returns how many were new.</summary>
        public static int ExtendVeils(Transform safeArea)
        {
            safeArea.GetComponentsInChildren(true, Found);
            int added = 0;
            foreach (Graphic graphic in Found)
                if (IsVeil(graphic, safeArea) && CutoutTint.Of(graphic) == null)
                {
                    CutoutTint.Under(graphic);
                    added++;
                }
            Found.Clear();
            return added;
        }

        /// <summary>
        /// A plain, square-cornered tint that fills the safe area exactly: every
        /// rectangle from it up to the safe area stretches edge to edge. Pictures,
        /// rounded cards and text are not veils.
        /// </summary>
        public static bool IsVeil(Graphic graphic, Transform safeArea)
        {
            if (graphic == null || graphic is CutoutTint || graphic.transform == safeArea) return false;
            bool plain = graphic is Image image ? image.sprite == null :
                graphic is RoundedPanel panel && panel.CornerRadius <= 0f;
            if (!plain) return false;
            for (Transform step = graphic.transform; step != safeArea; step = step.parent)
            {
                if (step == null || !(step is RectTransform stretch)) return false;
                if (stretch.anchorMin != Vector2.zero || stretch.anchorMax != Vector2.one ||
                    stretch.offsetMin.sqrMagnitude > 1e-4f || stretch.offsetMax.sqrMagnitude > 1e-4f ||
                    stretch.localScale != Vector3.one || stretch.localRotation != Quaternion.identity)
                    return false;
            }
            return true;
        }
    }
}
