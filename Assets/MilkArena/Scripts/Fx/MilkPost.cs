using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MilkArena
{
    /// <summary>
    /// Pulido gráfico (etapa M): posproceso URP armado por código, con un ajuste propio por mapa.
    /// - Granja: cálido y soleado.
    /// - Bosque nocturno: frío y azulado.
    /// - La Lechería: cremoso.
    /// - Base Lunar: lila con más brillo en las luces.
    /// Además, un borde rojo cuando te dañan y uno suave constante con poca vida.
    /// En calidad "Fluida" se apaga el bloom para no cargar a las laptops.
    /// </summary>
    public class MilkPost : MonoBehaviour
    {
        static MilkPost instance;

        struct Preset
        {
            public float bloom, threshold, saturation, contrast, exposure, vignette, temperature, tint;
            public Color filter, bloomTint;
        }

        static readonly Preset Menu = new Preset
        {
            bloom = 0.35f, threshold = 1f, saturation = 8f, contrast = 6f, exposure = 0f, vignette = 0.22f,
            filter = Color.white, bloomTint = Color.white,
        };

        static readonly Preset[] Maps =
        {
            // Granja: sol de tarde, verdes vivos
            new Preset { bloom = 0.26f, threshold = 1.04f, saturation = 12f, contrast = 10f, exposure = 0.01f, vignette = 0.17f, temperature = 5f, tint = 2f,
                filter = new Color(1f, 0.98f, 0.94f), bloomTint = new Color(1f, 0.92f, 0.8f) },
            // Bosque nocturno: frío, más contraste y más viñeta
            new Preset { bloom = 0.37f, threshold = 0.98f, saturation = 8f, contrast = 8f, exposure = 0.15f, vignette = 0.19f, temperature = -11f, tint = 4f,
                filter = new Color(0.92f, 0.95f, 1f), bloomTint = new Color(0.75f, 0.85f, 1f) },
            // La Lechería: cremoso, suave
            new Preset { bloom = 0.29f, threshold = 1.02f, saturation = 8f, contrast = 8f, exposure = 0.05f, vignette = 0.2f, temperature = 5f, tint = 0f,
                filter = new Color(1f, 0.98f, 0.95f), bloomTint = new Color(1f, 0.95f, 0.88f) },
            // Base Lunar: lila y turquesa, las luces brillan más
            new Preset { bloom = 0.46f, threshold = 0.97f, saturation = 11f, contrast = 9f, exposure = 0.05f, vignette = 0.18f, temperature = -6f, tint = 8f,
                filter = new Color(0.97f, 0.95f, 1f), bloomTint = new Color(0.7f, 0.95f, 1f) },
        };

        Volume volume;
        Bloom bloom;
        ColorAdjustments color;
        Vignette vignette;
        Tonemapping tonemap;
        WhiteBalance white;
        int appliedMap = -2;
        int appliedQuality = -1;
        Preset current = Menu;
        float hurt;

        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("Posproceso");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MilkPost>();
        }

        /// <summary>Destello rojo en los bordes al recibir daño (más fuerte con más daño).</summary>
        public static void Hurt(float amount)
        {
            if (instance != null) instance.hurt = Mathf.Clamp01(instance.hurt + 0.25f + amount / 150f);
        }

        void Awake()
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Milk Arena (código)";
            volume.sharedProfile = profile;

            tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.Neutral);
            bloom = profile.Add<Bloom>(true);
            bloom.scatter.Override(0.65f);
            bloom.highQualityFiltering.Override(false);
            color = profile.Add<ColorAdjustments>(true);
            white = profile.Add<WhiteBalance>(true);
            vignette = profile.Add<Vignette>(true);
            vignette.smoothness.Override(0.45f);
            vignette.rounded.Override(false);
        }

        void OnDestroy()
        {
            if (volume != null && volume.sharedProfile != null) Destroy(volume.sharedProfile);
            if (instance == this) instance = null;
        }

        void LateUpdate()
        {
            // La cámara tiene que tener el posproceso encendido
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null && !data.renderPostProcessing) data.renderPostProcessing = true;
            }

            int map = MilkGame.Player != null ? MilkGame.LoadedMap : -1;
            if (map != appliedMap || MilkQuality.Level != appliedQuality)
            {
                appliedMap = map;
                appliedQuality = MilkQuality.Level;
                current = map >= 0 && map < Maps.Length ? Maps[map] : Menu;
                ApplyPreset(current);
            }

            // Borde rojo: golpe reciente o poca vida
            hurt = Mathf.MoveTowards(hurt, 0f, Time.deltaTime * 1.6f);
            float low = 0f;
            var me = MilkGame.Player != null ? MilkGame.Player.Combatant : null;
            if (me != null && !me.Dead && me.MaxHp > 0f)
            {
                float hp01 = me.Hp / me.MaxHp;
                if (hp01 < 0.35f) low = (0.35f - hp01) / 0.35f * (0.55f + 0.45f * Mathf.Sin(Time.time * 5f));
            }
            float red = Mathf.Max(hurt, low * 0.7f);
            vignette.color.Override(Color.Lerp(Color.black, new Color(0.75f, 0.05f, 0.05f), red));
            vignette.intensity.Override(Mathf.Lerp(current.vignette, 0.48f, red));
        }

        void ApplyPreset(Preset p)
        {
            bool cheap = MilkQuality.Level >= 2;
            bloom.active = !cheap;
            bloom.intensity.Override(p.bloom);
            bloom.threshold.Override(p.threshold);
            bloom.tint.Override(p.bloomTint);
            color.postExposure.Override(p.exposure);
            color.contrast.Override(p.contrast);
            color.saturation.Override(p.saturation);
            color.colorFilter.Override(p.filter);
            white.temperature.Override(p.temperature);
            white.tint.Override(p.tint);
            vignette.intensity.Override(p.vignette);
        }
    }
}
