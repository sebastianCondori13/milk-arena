using UnityEngine;
using UnityEngine.UI;

namespace MilkArena
{
    /// <summary>Banderas para poner junto al nombre (como en los ajustes del original) y colores del nombre.</summary>
    public static class MilkFlags
    {
        public struct Flag
        {
            public string name;
            public Color[] stripes;
            public bool vertical;
        }

        static Color H(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.white;
        static Flag F(string name, bool vertical, params string[] hex)
        {
            var c = new Color[hex.Length];
            for (int i = 0; i < hex.Length; i++) c[i] = H(hex[i]);
            return new Flag { name = name, stripes = c, vertical = vertical };
        }

        /// <summary>Versiones simples de franjas (sin escudos).</summary>
        public static readonly Flag[] All =
        {
            F("Ninguna", false),
            F("Bolivia", false, "D52B1E", "F9E300", "007934"),
            F("Perú", true, "D91023", "FFFFFF", "D91023"),
            F("Argentina", false, "74ACDF", "FFFFFF", "74ACDF"),
            F("Chile", false, "FFFFFF", "D52B1E"),
            F("México", true, "006847", "FFFFFF", "CE1126"),
            F("Colombia", false, "FCD116", "FCD116", "003893", "CE1126"),
            F("Ecuador", false, "FFDD00", "FFDD00", "034EA2", "ED1C24"),
            F("Paraguay", false, "D52B1E", "FFFFFF", "0038A8"),
            F("Uruguay", false, "FFFFFF", "0038A8", "FFFFFF", "0038A8", "FFFFFF"),
            F("Venezuela", false, "FFCC00", "00247D", "CF142B"),
            F("España", false, "AA151B", "F1BF00", "F1BF00", "AA151B"),
            F("Brasil", false, "009C3B", "FFDF00", "009C3B"),
            F("Leche", false, "FBF7EE", "BFE6F2", "FBF7EE"),
            F("Chocolate", false, "6B3F2A", "A86B45", "6B3F2A"),
        };

        public static int Count => All.Length;

        public static readonly string[] NameColorNames = { "Blanco", "Dorado", "Celeste", "Rosa", "Lima", "Naranja" };
        public static readonly Color[] NameColors =
        {
            Color.white, H("FFD54A"), H("7FE3F5"), H("FF9ACF"), H("B6F26A"), H("FFB25C"),
        };

        /// <summary>Dibuja la bandera dentro de un rectángulo (borra lo que había).</summary>
        public static void Draw(RectTransform box, int index)
        {
            for (int i = box.childCount - 1; i >= 0; i--) Object.Destroy(box.GetChild(i).gameObject);
            if (index <= 0 || index >= All.Length) { box.gameObject.SetActive(false); return; }
            box.gameObject.SetActive(true);
            var f = All[index];
            int n = f.stripes.Length;
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Franja", typeof(RectTransform), typeof(Image));
                var r = (RectTransform)go.transform;
                r.SetParent(box, false);
                if (f.vertical)
                {
                    r.anchorMin = new Vector2((float)i / n, 0f);
                    r.anchorMax = new Vector2((float)(i + 1) / n, 1f);
                }
                else
                {
                    r.anchorMin = new Vector2(0f, 1f - (float)(i + 1) / n);
                    r.anchorMax = new Vector2(1f, 1f - (float)i / n);
                }
                r.offsetMin = r.offsetMax = Vector2.zero;
                var img = go.GetComponent<Image>();
                img.color = f.stripes[i];
                img.raycastTarget = false;
            }
        }
    }
}
