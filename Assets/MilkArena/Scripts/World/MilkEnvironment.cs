using UnityEngine;

namespace MilkArena
{
    /// <summary>Paleta de luz, cielo y niebla. Se aplica también en el Editor para ver el mapa igual que en el juego.</summary>
    [ExecuteAlways]
    public class MilkEnvironment : MonoBehaviour
    {
        [Header("Cielo")]
        public Color zenith = new Color32(0x7A, 0xC4, 0xE8, 255);
        public Color horizon = new Color32(0xC4, 0xEA, 0xF3, 255);
        public Color below = new Color32(0x2F, 0xA8, 0x60, 255);

        [Header("Luz de personajes (el mapa usa la luz horneada)")]
        public Color ambientTop = new Color(0.9f, 0.9f, 0.9f);
        public Color ambientBottom = new Color(0.66f, 0.63f, 0.64f);
        public Color sun = new Color(0.16f, 0.15f, 0.13f);
        public Transform sunTransform;
        [Tooltip("Brillo de la luz horneada. Se puede ajustar sin volver a hornear.")]
        public float lightmapGain = 1f;

        [Header("Niebla lejana")]
        public float fogStart = 80f;
        public float fogDensity = 0.002f;

        [Header("Neblina baja, cerca del lago")]
        public Color hazeColor = new Color32(0xD3, 0xE2, 0xF2, 255);
        public float hazeTop = -300f;
        public float hazeBottom = -320f;

        void OnEnable() => Apply();
        void OnValidate() => Apply();

#if UNITY_EDITOR
        void Update()
        {
            if (!Application.isPlaying) Apply();
        }
#endif

        public void Apply()
        {
            SetColor("_MilkSkyZenith", zenith);
            SetColor("_MilkSkyHorizon", horizon);
            SetColor("_MilkSkyBelow", below);
            SetColor("_MilkHazeColor", hazeColor);
            SetColor("_MilkAmbientTop", ambientTop);
            SetColor("_MilkAmbientBottom", ambientBottom);
            SetColor("_MilkSunColor", sun);
            Vector3 toSun = sunTransform != null ? -sunTransform.forward : new Vector3(0.4f, 0.8f, -0.4f).normalized;
            Shader.SetGlobalVector("_MilkSunDir", toSun);
            Shader.SetGlobalFloat("_MilkLightmapGain", lightmapGain);
            Shader.SetGlobalFloat("_MilkFogStart", fogStart);
            Shader.SetGlobalFloat("_MilkFogDensity", fogDensity);
            Shader.SetGlobalFloat("_MilkHazeTop", hazeTop);
            Shader.SetGlobalFloat("_MilkHazeBottom", hazeBottom);
        }

        static void SetColor(string name, Color c)
        {
            Color v = QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
            Shader.SetGlobalVector(name, new Vector4(v.r, v.g, v.b, 1f));
        }
    }
}
