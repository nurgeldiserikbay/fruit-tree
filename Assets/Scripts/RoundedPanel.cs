using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Rounded backgrounds without any external sprites or textures, all drawn in
    /// one mesh (no extra objects): an optional soft drop shadow, a darker rim
    /// below the face that makes a button look raised, an outline, a top-to-bottom
    /// colour fade and a soft gloss on the upper half.
    /// </summary>
    [AddComponentMenu("UI/Fruit Tree/Rounded Panel")]
    public sealed class RoundedPanel : MaskableGraphic
    {
        private const int CornerSteps = 7;
        [SerializeField, Range(0f, 100f)] private float cornerRadius = 36f;
        [SerializeField] private Color shadowColor = Color.clear;
        [SerializeField] private Vector2 shadowOffset = new Vector2(0f, -6f);
        [SerializeField] private Color bottomColor = Color.clear;
        [SerializeField] private Color lipColor = Color.clear;
        [SerializeField] private float lipDepth;
        [SerializeField] private Color outlineColor = Color.clear;
        [SerializeField] private float outlineWidth;
        [SerializeField, Range(0f, 1f)] private float gloss;

        public float CornerRadius
        {
            get => cornerRadius;
            set { cornerRadius = Mathf.Max(0f, value); SetVerticesDirty(); }
        }

        /// <summary>A transparent colour (the default) draws no shadow.</summary>
        public Color ShadowColor
        {
            get => shadowColor;
            set { shadowColor = value; SetVerticesDirty(); }
        }

        public Vector2 ShadowOffset
        {
            get => shadowOffset;
            set { shadowOffset = value; SetVerticesDirty(); }
        }

        /// <summary>The face fades from <see cref="Graphic.color"/> at the top to this at the bottom. Transparent: one flat colour.</summary>
        public Color BottomColor
        {
            get => bottomColor;
            set { bottomColor = value; SetVerticesDirty(); }
        }

        public Color LipColor => lipColor;
        public float LipDepth => lipDepth;
        public Color OutlineColor => outlineColor;
        public float OutlineWidth => outlineWidth;

        /// <summary>Strength of the white sheen on the upper half of the face, 0 for none.</summary>
        public float Gloss
        {
            get => gloss;
            set { gloss = Mathf.Clamp01(value); SetVerticesDirty(); }
        }

        /// <summary>A rim of <paramref name="tint"/> showing <paramref name="depth"/> units below the face.</summary>
        public void SetLip(Color tint, float depth)
        {
            lipColor = tint;
            lipDepth = Mathf.Max(0f, depth);
            SetVerticesDirty();
        }

        public void SetOutline(Color tint, float width)
        {
            outlineColor = tint;
            outlineWidth = Mathf.Max(0f, width);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) return;
            float radius = Mathf.Min(cornerRadius, rect.width * .5f, rect.height * .5f);
            float lip = lipColor.a > .001f ? lipDepth : 0f;
            float rim = outlineColor.a > .001f ? outlineWidth : 0f;
            // Everything the shadow falls from: the face, its rim below and its outline.
            Rect body = Grow(rect, rim);
            body.yMin -= lip;
            if (shadowColor.a > .001f)
            {
                // Two layers: a wider faint halo and a tighter darker core read as soft.
                Color halo = shadowColor;
                halo.a *= .45f;
                Rect wide = body;
                wide.position += shadowOffset;
                wide.xMin -= 3f; wide.xMax += 3f; wide.yMin -= 4f;
                AddShape(helper, wide, radius + rim + 3f, halo, halo);
                Rect core = body;
                core.position += shadowOffset * .6f;
                AddShape(helper, core, radius + rim, shadowColor, shadowColor);
            }
            if (lip > 0f)
            {
                Rect under = Grow(rect, rim);
                under.y -= lip;
                AddShape(helper, under, radius + rim, lipColor, lipColor);
            }
            if (rim > 0f) AddShape(helper, Grow(rect, rim), radius + rim, outlineColor, outlineColor);
            Color top = color;
            Color bottom = bottomColor.a > .001f ? bottomColor : top;
            bottom.a *= top.a;
            AddShape(helper, rect, radius, top, bottom);
            if (gloss > .001f)
            {
                // A sheen across the upper part, fading out towards the middle.
                float inset = Mathf.Min(radius * .45f, rect.width * .1f) + 2f;
                var sheen = new Rect(rect.xMin + inset, rect.yMax - rect.height * .46f - 3f,
                    rect.width - inset * 2f, rect.height * .46f);
                if (sheen.width > 2f && sheen.height > 2f)
                {
                    float sheenRadius = Mathf.Min(radius * .8f, sheen.height * .5f, sheen.width * .5f);
                    AddShape(helper, sheen, sheenRadius, new Color(1f, 1f, 1f, gloss * top.a),
                        new Color(1f, 1f, 1f, 0f));
                }
            }
        }

        private static Rect Grow(Rect rect, float by)
        {
            return new Rect(rect.xMin - by, rect.yMin - by, rect.width + by * 2f, rect.height + by * 2f);
        }

        private static void AddShape(VertexHelper helper, Rect rect, float radius, Color top, Color bottom)
        {
            int first = helper.currentVertCount;
            var mid = UIVertex.simpleVert;
            mid.color = Color.Lerp(bottom, top, .5f);
            mid.position = rect.center;
            helper.AddVert(mid);
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 pivot;
                switch (corner)
                {
                    case 0: pivot = new Vector2(rect.xMax - radius, rect.yMin + radius); break;
                    case 1: pivot = new Vector2(rect.xMax - radius, rect.yMax - radius); break;
                    case 2: pivot = new Vector2(rect.xMin + radius, rect.yMax - radius); break;
                    default: pivot = new Vector2(rect.xMin + radius, rect.yMin + radius); break;
                }
                for (int step = 0; step <= CornerSteps; step++)
                {
                    float radians = (corner * 90f - 90f + step * (90f / CornerSteps)) * Mathf.Deg2Rad;
                    var vertex = UIVertex.simpleVert;
                    Vector2 position = pivot + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * radius;
                    vertex.position = position;
                    vertex.color = Color.Lerp(bottom, top, (position.y - rect.yMin) / rect.height);
                    helper.AddVert(vertex);
                }
            }
            int perimeter = 4 * (CornerSteps + 1);
            for (int i = 1; i <= perimeter; i++)
                helper.AddTriangle(first, first + i, first + i % perimeter + 1);
        }
    }
}
