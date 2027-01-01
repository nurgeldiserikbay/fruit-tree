using UnityEngine;
using UnityEngine.Rendering;

namespace FruitTree
{
    /// <summary>
    /// The sky mirrored in the fruit, the leaves, the bark and the lawn. A
    /// realtime reflection probe that sees only the sky sphere (on its own
    /// layer, so the tree it stands in never blocks it) and is rendered again
    /// only when the sky has changed: another hour's photograph, the weather,
    /// the theme's far land, or the sun's turn. Six small faces of the sky
    /// shader, spread over a few frames, at most every 1.5 seconds.
    /// </summary>
    public sealed class SkyReflection : MonoBehaviour
    {
        /// <summary>An unnamed layer for the sky sphere alone; the main camera draws every layer.</summary>
        public const int SkyLayer = 30;
        public const float Size = 400f;
        public const float MinSeconds = 1.5f;

        /// <summary>What the sky looks like, as far as the reflection can tell.</summary>
        public struct Look
        {
            public int HourA, HourB, Theme;
            public float Blend, Overcast, Mist, Lift, Turn;

            public bool DiffersFrom(Look other)
            {
                return HourA != other.HourA || HourB != other.HourB || Theme != other.Theme ||
                    Mathf.Abs(Blend - other.Blend) > .03f || Mathf.Abs(Overcast - other.Overcast) > .03f ||
                    Mathf.Abs(Mist - other.Mist) > .03f ||
                    Mathf.Abs(Lift - other.Lift) > .05f * Mathf.Max(Lift, other.Lift) ||
                    Mathf.Abs(Mathf.DeltaAngle(Turn * 360f, other.Turn * 360f)) > 2f;
            }
        }

        private ReflectionProbe probe;
        private Look wanted, shown;
        private bool anyShown;
        private float nextAt;
        private int renderId = -1;

        public ReflectionProbe Probe => probe;
        /// <summary>How many times the sky has been mirrored (for tests and previews).</summary>
        public int Renders { get; private set; }

        /// <summary>Faces of the mirrored sky: finer on HIGH, where the fruit shows it most.</summary>
        public static int ResolutionFor(bool high) => high ? 128 : 64;

        public static SkyReflection Create(Transform parent, Renderer sky)
        {
            if (sky != null) sky.gameObject.layer = SkyLayer;
            // Realtime probes are off in the lower quality levels by default; this one costs little.
            QualitySettings.realtimeReflectionProbes = true;
            var holder = new GameObject("Sky Reflection");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var reflection = holder.AddComponent<SkyReflection>();
            var probe = holder.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.cullingMask = 1 << SkyLayer;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = Color.black;
            probe.size = Vector3.one * Size;
            probe.boxProjection = false;
            probe.importance = 100;
            probe.hdr = true;
            probe.nearClipPlane = .1f;
            probe.farClipPlane = 150f;
            probe.shadowDistance = 0f;
            probe.resolution = ResolutionFor(GraphicsQuality.High);
            reflection.probe = probe;
            return reflection;
        }

        /// <summary>The sky now; the probe follows when it has changed enough.</summary>
        public void Want(Look look) => wanted = look;

        private void LateUpdate()
        {
            if (probe == null || Time.unscaledTime < nextAt) return;
            if (renderId >= 0 && !probe.IsFinishedRendering(renderId)) return;
            if (anyShown && !wanted.DiffersFrom(shown)) return;
            probe.resolution = ResolutionFor(GraphicsQuality.High);
            renderId = probe.RenderProbe();
            // The first sky at once; later ones a face per frame, so no frame pays for all six.
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            shown = wanted;
            anyShown = true;
            Renders++;
            nextAt = Time.unscaledTime + MinSeconds;
        }
    }
}
