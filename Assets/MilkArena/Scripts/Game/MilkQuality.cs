using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MilkArena
{
    /// <summary>
    /// Calidad gráfica para que el juego vaya fluido también en laptops que se calientan.
    /// Automático (por defecto): si durante la partida baja de ~55 FPS, reduce un escalón el suavizado y la resolución interna.
    /// Solo baja, nunca vuelve a subir en la misma sesión, para que no esté cambiando a cada rato.
    /// </summary>
    public class MilkQuality : MonoBehaviour
    {
        public enum Mode { Automatico = 0, Alta = 1, Fluida = 2 }

        const string Key = "milk.quality";
        const int MaxLevel = 2;

        // Escalones: 0 = alta (como siempre), 1 = fluida, 2 = muy fluida (solo lo usa el automático).
        static readonly int[] Msaa = { 4, 2, 1 };
        static readonly float[] Scale = { 1f, 0.85f, 0.72f };

        public static MilkQuality I { get; private set; }
        public static int Level { get; private set; }

        public static Mode Current
        {
            get => (Mode)Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, 2);
            set
            {
                PlayerPrefs.SetInt(Key, (int)value);
                autoLevel = 0;
                ApplyMode();
            }
        }

        public static string Label => Current switch
        {
            Mode.Alta => "Gráficos: alta",
            Mode.Fluida => "Gráficos: fluida",
            _ => Level == 0 ? "Gráficos: automático" : "Gráficos: automático (" + (Level == 1 ? "fluida" : "muy fluida") + ")",
        };

        static int autoLevel;
        static int originalMsaa = -1;
        static float originalScale;
        static UpscalingFilterSelection originalFilter;

        float windowTime;
        int windowFrames;
        float calmUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (I != null) return;
            var go = new GameObject("Calidad");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            I = go.AddComponent<MilkQuality>();
            autoLevel = 0;
            ApplyMode();
        }

        static UniversalRenderPipelineAsset Pipeline => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        static void ApplyMode()
        {
            switch (Current)
            {
                case Mode.Alta: Apply(0); break;
                case Mode.Fluida: Apply(1); break;
                default: Apply(autoLevel); break;
            }
        }

        static void Apply(int level)
        {
            var urp = Pipeline;
            if (urp == null) return;
            if (originalMsaa < 0)
            {
                originalMsaa = urp.msaaSampleCount;
                originalScale = urp.renderScale;
                originalFilter = urp.upscalingFilter;
            }
            Level = Mathf.Clamp(level, 0, MaxLevel);
            urp.msaaSampleCount = Msaa[Level];
            urp.renderScale = Scale[Level];
            // FSR reescala con nitidez: menos borroso que estirar la imagen sin más.
            urp.upscalingFilter = Level == 0 ? originalFilter : UpscalingFilterSelection.FSR;
            if (I != null) I.calmUntil = Time.unscaledTime + 3f;
        }

        void Update()
        {
            if (Current != Mode.Automatico || Level >= MaxLevel) return;
            // Solo se mide jugando: el menú, la pausa y las cargas de mapa no cuentan.
            bool playing = MilkGame.Player != null && MilkGame.Instance != null && !MilkGame.Instance.Paused;
            float dt = Time.unscaledDeltaTime;
            if (!playing || dt > 0.25f || Time.unscaledTime < calmUntil)
            {
                windowTime = 0f;
                windowFrames = 0;
                return;
            }
            windowTime += dt;
            windowFrames++;
            if (windowTime < 4f) return;

            float fps = windowFrames / windowTime;
            windowTime = 0f;
            windowFrames = 0;
            if (fps >= 55f) return;

            autoLevel = Level + 1;
            Debug.Log("[CALIDAD] " + fps.ToString("0") + " FPS: baja al escalón " + autoLevel);
            Apply(autoLevel);
        }

        /// <summary>En el Editor los cambios se guardarían en el asset de URP: al salir de Play se deja como estaba.</summary>
        void OnApplicationQuit() => Restore();
        void OnDestroy() => Restore();

        static void Restore()
        {
            var urp = Pipeline;
            if (urp == null || originalMsaa < 0) return;
            urp.msaaSampleCount = originalMsaa;
            urp.renderScale = originalScale;
            urp.upscalingFilter = originalFilter;
        }
    }
}
