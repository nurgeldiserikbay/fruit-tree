using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Carries a full-screen veil past the safe area. Menus live inside the safe
    /// area, so their veil used to stop below the camera cutout and leave a bright
    /// band across the top of the screen. This draws only the strips outside the
    /// safe area, in the veil's own colour and fade, so the veil reaches every
    /// edge while its buttons and text stay where they can be read and tapped.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CutoutTint : MaskableGraphic
    {
        private static readonly Vector3[] Corners = new Vector3[4];
        private static readonly List<Rect> StripBuffer = new List<Rect>(4);
        private Graphic source;
        private Rect drawnScreen;

        /// <summary>The veil whose colour these strips follow.</summary>
        public Graphic Source => source;

        /// <summary>Adds the strips under a veil; a veil that already has them keeps its own.</summary>
        public static CutoutTint Under(Graphic veil)
        {
            CutoutTint existing = Of(veil);
            if (existing != null) return existing;
            var go = new GameObject("Cutout Tint", typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)go.transform;
            rect.SetParent(veil.transform, false);
            // First child: drawn straight after the veil, before anything on it.
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var tint = go.AddComponent<CutoutTint>();
            tint.source = veil;
            tint.raycastTarget = false;
            tint.color = veil.color;
            tint.canvasRenderer.cullTransparentMesh = true;
            return tint;
        }

        /// <summary>The strips already laid under this veil, if any.</summary>
        public static CutoutTint Of(Graphic veil)
        {
            Transform owner = veil.transform;
            for (int i = 0; i < owner.childCount; i++)
                if (owner.GetChild(i).TryGetComponent(out CutoutTint tint)) return tint;
            return null;
        }

        private void LateUpdate()
        {
            if (source == null) return;
            if (source.color != color) color = source.color;
            float alpha = source.canvasRenderer.GetAlpha();
            if (!Mathf.Approximately(alpha, canvasRenderer.GetAlpha())) canvasRenderer.SetAlpha(alpha);
            bool hidden = !source.enabled;
            if (canvasRenderer.cull != hidden) canvasRenderer.cull = hidden;
            if (ScreenRect() != drawnScreen) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            drawnScreen = ScreenRect();
            Strips(drawnScreen, rectTransform.rect, StripBuffer);
            Color32 tint = color;
            foreach (Rect strip in StripBuffer)
            {
                int first = vh.currentVertCount;
                vh.AddVert(new Vector3(strip.xMin, strip.yMin), tint, Vector2.zero);
                vh.AddVert(new Vector3(strip.xMin, strip.yMax), tint, Vector2.zero);
                vh.AddVert(new Vector3(strip.xMax, strip.yMax), tint, Vector2.zero);
                vh.AddVert(new Vector3(strip.xMax, strip.yMin), tint, Vector2.zero);
                vh.AddTriangle(first, first + 1, first + 2);
                vh.AddTriangle(first + 2, first + 3, first);
            }
        }

        /// <summary>The whole screen in this rectangle's own units.</summary>
        private Rect ScreenRect()
        {
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            if (root == null) return rectTransform.rect;
            ((RectTransform)root.transform).GetWorldCorners(Corners);
            Vector2 min = rectTransform.InverseTransformPoint(Corners[0]);
            Vector2 max = rectTransform.InverseTransformPoint(Corners[2]);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y),
                Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        /// <summary>
        /// The parts of the screen the safe area leaves uncovered: the full-width
        /// bands above and below it, then the sides between them. Bands thinner
        /// than a hundredth of a unit are left out.
        /// </summary>
        public static void Strips(Rect screen, Rect safe, List<Rect> into)
        {
            into.Clear();
            float top = Mathf.Clamp(safe.yMax, screen.yMin, screen.yMax);
            float bottom = Mathf.Clamp(safe.yMin, screen.yMin, screen.yMax);
            float left = Mathf.Clamp(safe.xMin, screen.xMin, screen.xMax);
            float right = Mathf.Clamp(safe.xMax, screen.xMin, screen.xMax);
            Add(into, Rect.MinMaxRect(screen.xMin, top, screen.xMax, screen.yMax));
            Add(into, Rect.MinMaxRect(screen.xMin, screen.yMin, screen.xMax, bottom));
            Add(into, Rect.MinMaxRect(screen.xMin, bottom, left, top));
            Add(into, Rect.MinMaxRect(right, bottom, screen.xMax, top));
        }

        private static void Add(List<Rect> into, Rect strip)
        {
            if (strip.width > .01f && strip.height > .01f) into.Add(strip);
        }
    }
}
