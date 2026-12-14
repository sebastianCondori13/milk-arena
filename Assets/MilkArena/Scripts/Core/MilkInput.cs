using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Todo lo que el jugador pide en un cuadro. Está separado de la lectura del teclado
    /// para poder mandarlo por red cuando agreguemos el multijugador.
    /// </summary>
    public struct InputFrame
    {
        public Vector2 move;
        public Vector2 look;
        public bool fire;
        public bool aim;
        public bool reloadDown;
        public bool jumpDown;
        public bool weapon1Down;
        public bool weapon2Down;
        public bool swapDown;
        /// <summary>Habilidad del héroe (Q, o E por costumbre)</summary>
        public bool abilityDown;
        public bool abilityHeld;
        public bool grenadeDown;
    }

    public static class MilkInput
    {
        public static bool Blocked;

        // Permite conducir al personaje desde pruebas automáticas.
        public static bool TestMode;
        public static InputFrame TestFrame;

        const string SensKey = "milk.sensitivity";
        const string InvertKey = "milk.invertY";
        const string VolumeKey = "milk.volume";
        const string VSyncKey = "milk.vsync";
        const string AutoFireKey = "milk.autofire2";
        const string CrossColorKey = "milk.crosscolor";
        const string CrossSizeKey = "milk.crosssize";

        public static readonly string[] CrosshairColorNames = { "Verde", "Blanco", "Celeste", "Rosa", "Amarillo" };
        public static readonly Color[] CrosshairColors =
        {
            new Color32(0x9C, 0xEE, 0x34, 255), new Color32(0xFF, 0xFF, 0xFF, 255), new Color32(0x5C, 0xE1, 0xF2, 255),
            new Color32(0xFF, 0x7A, 0xC8, 255), new Color32(0xFF, 0xDD, 0x3C, 255),
        };

        /// <summary>Color de la mira, como en los ajustes del original.</summary>
        public static int CrosshairColor
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(CrossColorKey, 0), 0, CrosshairColors.Length - 1);
            set => PlayerPrefs.SetInt(CrossColorKey, ((value % CrosshairColors.Length) + CrosshairColors.Length) % CrosshairColors.Length);
        }

        /// <summary>Tamaño de la mira (0,6 a 1,6).</summary>
        public static float CrosshairSize
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(CrossSizeKey, 1f), 0.6f, 1.6f);
            set => PlayerPrefs.SetFloat(CrossSizeKey, Mathf.Clamp(Mathf.Round(value * 10f) / 10f, 0.6f, 1.6f));
        }

        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat(SensKey, 1.5f);
            set => PlayerPrefs.SetFloat(SensKey, Mathf.Clamp(value, 0.1f, 10f));
        }

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt(InvertKey, 0) == 1;
            set => PlayerPrefs.SetInt(InvertKey, value ? 1 : 0);
        }

        /// <summary>Dispara solo mientras la mira está sobre un rival, como en el juego móvil. T lo cambia.</summary>
        public static bool AutoFire
        {
            get => PlayerPrefs.GetInt(AutoFireKey, 0) == 1;
            set => PlayerPrefs.SetInt(AutoFireKey, value ? 1 : 0);
        }

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, 1) == 1;
            set => PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, v);
                AudioListener.volume = v;
            }
        }

        public static InputFrame Read()
        {
            if (TestMode) return TestFrame;
            var f = new InputFrame();
            if (Blocked) return f;

            float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            f.move = new Vector2(x, y);
            float invert = InvertY ? -1f : 1f;
            f.look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y") * invert) * Sensitivity;
            f.fire = Input.GetMouseButton(0);
            f.aim = Input.GetMouseButton(1);
            f.reloadDown = Input.GetKeyDown(KeyCode.R);
            f.jumpDown = Input.GetKeyDown(KeyCode.Space);
            f.weapon1Down = Input.GetKeyDown(KeyCode.Alpha1);
            f.weapon2Down = Input.GetKeyDown(KeyCode.Alpha2);
            f.swapDown = Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f;
            f.abilityDown = Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E);
            f.abilityHeld = Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.E);
            f.grenadeDown = Input.GetKeyDown(KeyCode.G);
            return f;
        }
    }
}
