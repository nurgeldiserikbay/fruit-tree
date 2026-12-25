using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// What a pick feels like besides its sound: a light tick under the finger
    /// and the branch springing up once it is free of the fruit's weight.
    /// Also adds the VIBRATION switch to Settings.
    /// </summary>
    public sealed class PickFeel : MonoBehaviour
    {
        public const int Springs = 4;
        public const float SpringSeconds = 1.6f;
        private static readonly int SpringsId = Shader.PropertyToID("_PickSprings");
        private static readonly int ActiveId = Shader.PropertyToID("_PickSpringActive");
        private readonly Vector4[] springs = new Vector4[Springs];
        private int next;
        private bool anyActive = true;
        private TreeGenerator tree;
        private FruitTreeScreenFlow flow;
        private Text vibrationLabel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            var scenery = FindFirstObjectByType<EnvironmentController>();
            var orchard = FindFirstObjectByType<OrchardGameController>();
            if (scenery == null || scenery.skyRenderer == null || orchard == null || orchard.tree == null) return;
            var feel = new GameObject("Pick Feel").AddComponent<PickFeel>();
            feel.tree = orchard.tree;
            feel.flow = FindFirstObjectByType<FruitTreeScreenFlow>();
        }

        private void Start()
        {
            for (int i = 0; i < springs.Length; i++) springs[i] = new Vector4(0f, -100f, 0f, 99f);
            if (tree != null) tree.FruitPicked += OnPicked;
            AddVibrationSetting();
        }

        private void OnDestroy()
        {
            if (tree != null) tree.FruitPicked -= OnPicked;
            Shader.SetGlobalFloat(ActiveId, 0f);
        }

        private void OnPicked(Apple fruit)
        {
            if (fruit == null) return;
            Haptics.Tick();
            if (tree.ReducedMotion) return;
            Vector3 at = fruit.transform.position;
            springs[next] = new Vector4(at.x, at.y, at.z, 0f);
            next = (next + 1) % springs.Length;
            anyActive = true;
        }

        private void Update()
        {
            if (!anyActive) return;
            bool live = false;
            for (int i = 0; i < springs.Length; i++)
            {
                if (springs[i].w >= SpringSeconds) continue;
                springs[i].w += Time.deltaTime;
                live |= springs[i].w < SpringSeconds;
            }
            Shader.SetGlobalVectorArray(SpringsId, springs);
            Shader.SetGlobalFloat(ActiveId, live ? 1f : 0f);
            anyActive = live;
        }

        // ---------- Settings ----------

        public static string VibrationText(bool on) => on ? "VIBRATION: ON" : "VIBRATION: OFF";

        private void AddVibrationSetting()
        {
            if (flow == null || flow.settingsPanel == null) return;
            Transform panel = flow.settingsPanel.transform;
            Transform motion = panel.Find("Settings Motion");
            if (motion == null || panel.Find("Settings Vibration") != null) return;
            GameObject copy = Instantiate(motion.gameObject, panel);
            copy.name = "Settings Vibration";
            copy.transform.SetSiblingIndex(motion.GetSiblingIndex() + 1);
            var button = copy.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(ToggleVibration);
            vibrationLabel = copy.GetComponentInChildren<Text>(true);
            if (vibrationLabel != null) vibrationLabel.text = VibrationText(Haptics.Enabled);
            // One layout for every settings row, whichever bootstrap adds its row first.
            UiPolish.RelayoutSettings(panel);
        }

        private void ToggleVibration()
        {
            Haptics.SetEnabled(!Haptics.Enabled);
            if (vibrationLabel != null) vibrationLabel.text = VibrationText(Haptics.Enabled);
        }
    }
}
