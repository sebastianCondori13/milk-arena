using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MilkArena
{
    /// <summary>
    /// Piezas de la interfaz v2 (estilo de las láminas U04-U10): paneles crema, botones turquesa, marrón y dorado,
    /// píldoras, íconos blancos y textos marrones. Los sprites salen de Resources/UI/v2 (Tools/ui/build_ui_kit.py).
    /// </summary>
    public static class MilkUi
    {
        public static readonly Color Brown = new Color32(0x6B, 0x44, 0x30, 255);
        public static readonly Color BrownSoft = new Color32(0x9A, 0x74, 0x5E, 255);
        public static readonly Color Cream = new Color32(0xFF, 0xF4, 0xE2, 255);
        public static readonly Color Teal = new Color32(0x2B, 0xB3, 0xA8, 255);
        public static readonly Color TealDark = new Color32(0x1E, 0x8C, 0x84, 255);
        public static readonly Color Gold = new Color32(0xF2, 0xB8, 0x3A, 255);
        public static readonly Color Coral = new Color32(0xE8, 0x66, 0x50, 255);
        public static readonly Color Grey = new Color32(0xA8, 0x93, 0x84, 255);

        public static readonly Vector2 TL = new Vector2(0f, 1f), TC = new Vector2(0.5f, 1f), TR = new Vector2(1f, 1f);
        public static readonly Vector2 ML = new Vector2(0f, 0.5f), CC = new Vector2(0.5f, 0.5f), MR = new Vector2(1f, 0.5f);
        public static readonly Vector2 BL = new Vector2(0f, 0f), BC = new Vector2(0.5f, 0f), BR = new Vector2(1f, 0f);

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>Sprite del kit v2 por nombre (por ejemplo "btn_teal" o "i_play").</summary>
        public static Sprite S(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (cache.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("UI/v2/" + name);
            if (s == null && name == "coin") s = Resources.Load<Sprite>("UI/coin");
            if (s == null && name == "gem") s = Resources.Load<Sprite>("UI/gem");
            if (s == null && name == "logo") s = Resources.Load<Sprite>("UI/logo");
            cache[name] = s;
            return s;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = CC;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        /// <summary>Estira el rectángulo a todo su padre (con márgenes opcionales).</summary>
        public static RectTransform Fill(RectTransform r, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom);
            r.offsetMax = new Vector2(-right, -top);
            return r;
        }

        public static Image Img(Transform parent, string sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color? color = null, bool raycast = false)
        {
            var r = Rect(parent, sprite ?? "Imagen", anchor, pos, size);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = S(sprite);
            img.color = color ?? Color.white;
            img.raycastTarget = raycast;
            if (img.sprite != null && img.sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            else img.preserveAspect = true;
            if (img.sprite == null && sprite != null && !sprite.StartsWith("i_")) img.color = color ?? new Color(1f, 1f, 1f, 0.2f);
            return img;
        }

        public static Image Icon(Transform parent, string icon, Vector2 pos, float size, Color color)
        {
            var img = Img(parent, icon.StartsWith("i_") || icon == "coin" || icon == "gem" ? icon : "i_" + icon, CC, pos, new Vector2(size, size), color);
            img.preserveAspect = true;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, bool bold, Vector2 anchor, Vector2 pos, Vector2 box,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool outline = false)
        {
            var art = MilkArt.I;
            var r = Rect(parent, "Texto", anchor, pos, box);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = bold ? art.fontBold : art.fontPlain;
            if (outline) t.fontSharedMaterial = bold ? art.fontBoldOutline : art.fontPlainOutline;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            // Si alguien activa enableAutoSizing, que pueda achicarse hasta la mitad (el mínimo de TMP es 18)
            t.fontSizeMin = Mathf.Max(7f, size * 0.5f);
            t.fontSizeMax = size;
            return t;
        }

        /// <summary>
        /// Botón del kit: estilo "teal", "brown", "gold", "coral", "cream" o "grey". Con ícono opcional a la izquierda.
        /// En los botones crema el texto va marrón; en los demás, crema.
        /// </summary>
        public static Button Button(Transform parent, string style, string label, string icon, Vector2 anchor, Vector2 pos, Vector2 size,
            UnityAction action, float fontSize = 0f)
        {
            var img = Img(parent, "btn_" + style, anchor, pos, size, null, true);
            img.name = "Botón " + label;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.7f);
            b.colors = colors;
            if (action != null) b.onClick.AddListener(action);
            b.onClick.AddListener(() => Sfx.PlayOr("Ui_Click", Sfx.Id.Swap, 0.45f));
            img.gameObject.AddComponent<MilkPress>();

            Color ink = style == "cream" ? Brown : Cream;
            float fs = fontSize > 0f ? fontSize : Mathf.Clamp(size.y * 0.42f, 14f, 30f);
            float lift = 3f; // el relieve de abajo: el texto va un poquito más arriba
            if (!string.IsNullOrEmpty(icon))
            {
                float isz = fs * 1.25f;
                var t = Text(img.transform, label, fs, ink, true, CC, new Vector2(isz * 0.5f + 2f, lift), new Vector2(size.x - isz - 16f, size.y));
                t.name = "Texto";
                // ícono pegado a la izquierda del texto, centrado el conjunto
                t.ForceMeshUpdate();
                float w = Mathf.Min(t.preferredWidth, size.x - isz - 24f);
                float total = isz + 8f + w;
                Icon(img.transform, icon, new Vector2(-total * 0.5f + isz * 0.5f, lift), isz, ink).name = "Ícono";
                t.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + isz + 8f + w * 0.5f, lift);
                t.rectTransform.sizeDelta = new Vector2(w + 4f, size.y);
            }
            else if (!string.IsNullOrEmpty(label))
            {
                Text(img.transform, label, fs, ink, true, CC, new Vector2(0f, lift), size - new Vector2(16f, 0f)).name = "Texto";
            }
            return b;
        }

        public static TextMeshProUGUI Label(Button b) => b.transform.Find("Texto")?.GetComponent<TextMeshProUGUI>();

        /// <summary>Cambia el texto de un botón y vuelve a centrar el ícono con el texto.</summary>
        public static void SetLabel(Button b, string text)
        {
            var t = Label(b);
            if (t == null) return;
            t.text = text;
            var ic = b.transform.Find("Ícono") as RectTransform;
            if (ic == null) return;
            var size = ((RectTransform)b.transform).sizeDelta;
            float isz = ic.sizeDelta.x;
            t.rectTransform.sizeDelta = new Vector2(size.x - isz - 16f, size.y);
            t.ForceMeshUpdate();
            float w = Mathf.Min(t.preferredWidth, size.x - isz - 24f);
            float total = isz + 8f + w;
            float lift = ic.anchoredPosition.y;
            ic.anchoredPosition = new Vector2(-total * 0.5f + isz * 0.5f, lift);
            t.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + isz + 8f + w * 0.5f, lift);
            t.rectTransform.sizeDelta = new Vector2(w + 4f, size.y);
        }

        public static void SetStyle(Button b, string style)
        {
            var img = b.targetGraphic as Image;
            if (img == null) return;
            img.sprite = S("btn_" + style);
            Color ink = style == "cream" ? Brown : Cream;
            foreach (var t in b.GetComponentsInChildren<TextMeshProUGUI>(true)) t.color = ink;
            var ic = b.transform.Find("Ícono");
            if (ic != null) ic.GetComponent<Image>().color = ink;
        }

        /// <summary>Panel crema (o "panel_glass", "panel_dark", "slot"...) con bordes redondeados.</summary>
        public static Image Panel(Transform parent, string sprite, Vector2 anchor, Vector2 pos, Vector2 size, bool raycast = true)
            => Img(parent, sprite, anchor, pos, size, null, raycast);

        /// <summary>Píldora de color con texto (y un ícono opcional pegado a la izquierda).</summary>
        public static TextMeshProUGUI Pill(Transform parent, string sprite, string text, string icon, Vector2 anchor, Vector2 pos, Vector2 size, Color ink, float fontSize)
        {
            var img = Img(parent, sprite, anchor, pos, size);
            img.name = "Píldora " + text;
            if (string.IsNullOrEmpty(icon))
                return Text(img.transform, text, fontSize, ink, true, CC, new Vector2(0f, 1f), size - new Vector2(12f, 0f));
            float iconW = Mathf.Min(fontSize * 1.35f, size.y + 4f);
            float left = -size.x * 0.5f + Mathf.Max(8f, size.y * 0.3f);
            var ic = Icon(img.transform, icon, new Vector2(left + iconW * 0.5f, 1f), iconW, icon == "coin" || icon == "gem" ? Color.white : ink);
            ic.name = "Ícono";
            float textLeft = left + iconW + 4f, textRight = size.x * 0.5f - 8f;
            var t = Text(img.transform, text, fontSize, ink, true, CC, new Vector2((textLeft + textRight) * 0.5f, 1f), new Vector2(textRight - textLeft, size.y));
            return t;
        }

        /// <summary>Rayitas de brillo a los costados de un botón importante (como en JUGAR o Entrar).</summary>
        public static void Sparkles(Transform parent, Vector2 center, float halfWidth, Color color)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int k = -1; k <= 1; k++)
                {
                    var r = Img(parent, "dot", CC, center + new Vector2(side * (halfWidth + 18f + Mathf.Abs(k) * 2f), k * 15f), new Vector2(18f, 5f), color).rectTransform;
                    r.localRotation = Quaternion.Euler(0f, 0f, -side * k * 28f);
                    r.GetComponent<Image>().preserveAspect = false;
                }
        }

        /// <summary>Barra horizontal (fondo marrón y relleno turquesa). Devuelve el relleno para cambiarle el ancho.</summary>
        public static RectTransform Bar(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string fill = "bar_fill")
        {
            var bg = Img(parent, "bar_bg", anchor, pos, size);
            bg.name = "Barra";
            var f = Img(bg.transform, fill, ML, Vector2.zero, new Vector2(size.x, size.y - 6f));
            f.rectTransform.pivot = new Vector2(0f, 0.5f);
            f.rectTransform.anchoredPosition = new Vector2(3f, 0f);
            return f.rectTransform;
        }

        public static void SetBar(RectTransform fill, float value01, float fullWidth)
        {
            float w = Mathf.Lerp(fill.sizeDelta.y + 4f, fullWidth - 6f, Mathf.Clamp01(value01));
            fill.sizeDelta = new Vector2(value01 <= 0.001f ? 0f : w, fill.sizeDelta.y);
            fill.gameObject.SetActive(value01 > 0.001f);
        }

        public static string AbilityIcon(AbilityKind k) => k switch
        {
            AbilityKind.Heal => "plus",
            AbilityKind.Mortar => "bomb",
            AbilityKind.Teleport => "ghost",
            AbilityKind.FrontShield => "shield",
            AbilityKind.GrenadeVolley => "bomb",
            AbilityKind.Radar => "radar",
            AbilityKind.RocketJump => "rocket",
            AbilityKind.Cloak => "eye",
            AbilityKind.Armor => "shield",
            AbilityKind.Overcharge => "bolt",
            AbilityKind.Trap => "pin",
            _ => "bolt",
        };

        public static string ModeIcon(GameMode m) => m switch
        {
            GameMode.CaptureMilk => "flag",
            GameMode.Escort => "truck",
            GameMode.Pump => "drop",
            _ => "swords",
        };

        public static Color ModeColor(GameMode m) => m == GameMode.Escort ? Teal : Coral;
    }

    /// <summary>Botón que se agranda un poquito con el ratón encima y se aplasta al apretarlo.</summary>
    public class MilkPress : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        float target = 1f, scale = 1f;
        bool over;

        public void OnPointerEnter(PointerEventData e) { over = true; target = 1.04f; }
        public void OnPointerExit(PointerEventData e) { over = false; target = 1f; }
        public void OnPointerDown(PointerEventData e) { target = 0.95f; }
        public void OnPointerUp(PointerEventData e) { target = over ? 1.04f : 1f; }

        void OnDisable() { scale = target = 1f; transform.localScale = Vector3.one; }

        void Update()
        {
            if (Mathf.Abs(scale - target) < 0.0005f) return;
            scale = Mathf.Lerp(scale, target, Time.unscaledDeltaTime * 16f);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    /// <summary>Late suave (para el botón JUGAR).</summary>
    public class MilkPulse : MonoBehaviour
    {
        public float amount = 0.035f, speed = 2.4f;

        void Update()
        {
            float s = 1f + Mathf.Sin(Time.unscaledTime * speed) * amount;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
