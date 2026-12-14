using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MilkArena
{
    /// <summary>
    /// Logros (etapa L): metas de por vida que dan diamantes una sola vez. Se revisan al terminar una partida,
    /// al comprar y al completar la enseñanza. Los conseguidos se guardan en <see cref="MilkProfile.achievements"/>.
    /// </summary>
    public static class MilkAchievements
    {
        public struct Def
        {
            public string id, name, description;
            public int diamonds;
            public Func<MilkProfile, int> value;
            public int goal;
        }

        static int Owned(MilkProfile p, bool heroes)
        {
            int n = 0;
            if (heroes) { foreach (var h in MilkCatalog.Heroes) if (p.Owns(h)) n++; }
            else { foreach (var w in MilkCatalog.Primaries) if (p.Owns(w)) n++; }
            return n;
        }

        public static readonly Def[] All =
        {
            new Def { id = "first_match", name = "Primer sorbo", description = "Juega tu primera partida", diamonds = 5, goal = 1, value = p => p.matches },
            new Def { id = "tutorial", name = "Aprendiz", description = "Completa la enseñanza", diamonds = 5, goal = 1, value = p => p.tutorialDone ? 1 : 0 },
            new Def { id = "first_win", name = "Primera victoria", description = "Gana una partida", diamonds = 10, goal = 1, value = p => p.wins },
            new Def { id = "wins_10", name = "Racha láctea", description = "Gana 10 partidas", diamonds = 25, goal = 10, value = p => p.wins },
            new Def { id = "mvp", name = "Crema de la crema", description = "Termina primero en una partida", diamonds = 10, goal = 1, value = p => p.firstPlaces },
            new Def { id = "kills_50", name = "Cazador", description = "Consigue 50 bajas", diamonds = 10, goal = 50, value = p => p.kills },
            new Def { id = "kills_500", name = "Leyenda de la leche", description = "Consigue 500 bajas", diamonds = 40, goal = 500, value = p => p.kills },
            new Def { id = "milk_5", name = "Repartidor", description = "Entrega 5 lecheras", diamonds = 10, goal = 5, value = p => p.milkDelivered },
            new Def { id = "milk_50", name = "Lechero mayor", description = "Entrega 50 lecheras", diamonds = 30, goal = 50, value = p => p.milkDelivered },
            new Def { id = "maps", name = "Trotamundos", description = "Juega en todos los mapas", diamonds = 15, goal = MilkCatalog.Maps.Length, value = p => p.mapsPlayed.Count },
            new Def { id = "flavors", name = "Todos los sabores", description = "Juega con 5 héroes distintos", diamonds = 15, goal = 5, value = p => p.heroesPlayed.Count },
            new Def { id = "heroes_5", name = "Coleccionista", description = "Ten 5 héroes", diamonds = 20, goal = 5, value = p => Owned(p, true) },
            new Def { id = "weapons_all", name = "Armería llena", description = "Ten todas las armas principales", diamonds = 30, goal = MilkCatalog.Primaries.Length, value = p => Owned(p, false) },
            new Def { id = "level_10", name = "Veterano", description = "Llega al nivel 10", diamonds = 30, goal = 10, value = p => p.level },
        };

        public static bool Has(MilkProfile p, string id) => p != null && p.achievements.Contains(id);

        /// <summary>Progreso de 0 a 1 de un logro.</summary>
        public static float Progress(MilkProfile p, Def d) => p == null ? 0f : Mathf.Clamp01((float)d.value(p) / d.goal);

        /// <summary>Anota mapa y héroe de una partida terminada (para Trotamundos y Todos los sabores).</summary>
        public static void RecordMatch(int map, HeroId hero)
        {
            var p = MilkAccount.Profile;
            if (p == null) return;
            if (map >= 0 && !p.mapsPlayed.Contains(map)) p.mapsPlayed.Add(map);
            if (!p.heroesPlayed.Contains((int)hero)) p.heroesPlayed.Add((int)hero);
        }

        /// <summary>Revisa todos los logros; los nuevos dan sus diamantes, se guardan y salen en un aviso.</summary>
        public static List<Def> Check()
        {
            var got = new List<Def>();
            var p = MilkAccount.Profile;
            if (p == null || MilkAccount.TestUnlockAll) return got;
            foreach (var d in All)
            {
                if (p.achievements.Contains(d.id) || d.value(p) < d.goal) continue;
                p.achievements.Add(d.id);
                p.diamonds += d.diamonds;
                got.Add(d);
                MilkToast.Show("¡Logro: " + d.name + "!", d.description + "  ·  +" + d.diamonds + " diamantes");
                Debug.Log("[PRUEBA] logro " + d.id + " +" + d.diamonds + " diamantes");
            }
            if (got.Count > 0) MilkAccount.Save();
            return got;
        }
    }

    /// <summary>Avisos que bajan arriba a la derecha (logros) uno tras otro, por encima de todo.</summary>
    public class MilkToast : MonoBehaviour
    {
        static MilkToast instance;
        readonly Queue<(string title, string body)> queue = new Queue<(string, string)>();
        RectTransform card;
        TextMeshProUGUI title, body;
        float shownAt = -10f;
        bool showing;
        const float Duration = 3.6f;

        public static void Show(string title, string body)
        {
            if (MilkArt.I == null) return;
            if (instance == null)
            {
                var go = new GameObject("Avisos");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<MilkToast>();
                instance.Build();
            }
            instance.queue.Enqueue((title, body));
        }

        void Update()
        {
            float t = Time.unscaledTime - shownAt;
            if (!showing && queue.Count > 0)
            {
                var (a, b) = queue.Dequeue();
                title.text = a;
                body.text = b;
                shownAt = Time.unscaledTime;
                showing = true;
                card.gameObject.SetActive(true);
                Sfx.Play2D(Sfx.Id.Pickup, 0.9f);
                t = 0f;
            }
            if (!showing) return;
            if (t > Duration)
            {
                showing = false;
                card.gameObject.SetActive(false);
                return;
            }
            // Entra deslizando desde arriba y sale igual
            float k = Mathf.Min(Mathf.Clamp01(t / 0.25f), Mathf.Clamp01((Duration - t) / 0.25f));
            k = k * k * (3f - 2f * k);
            card.anchoredPosition = new Vector2(-16f, Mathf.Lerp(90f, -16f, k));
        }

        void Build()
        {
            var art = MilkArt.I;
            var canvasGo = new GameObject("Avisos", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1234f, 588f);
            scaler.matchWidthOrHeight = 1f;

            var go = new GameObject("Aviso", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasGo.transform, false);
            card = go.GetComponent<RectTransform>();
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(1f, 1f);
            card.sizeDelta = new Vector2(330f, 66f);
            var img = go.GetComponent<Image>();
            img.sprite = art.panel;
            img.type = Image.Type.Sliced;
            img.color = new Color32(0xFF, 0xF4, 0xE2, 250);
            img.raycastTarget = false;

            var strip = new GameObject("Franja", typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(go.transform, false);
            var sr = strip.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(0f, 1f);
            sr.pivot = new Vector2(0f, 0.5f);
            sr.sizeDelta = new Vector2(10f, -10f);
            sr.anchoredPosition = new Vector2(6f, 0f);
            var si = strip.GetComponent<Image>();
            si.sprite = art.panel;
            si.type = Image.Type.Sliced;
            si.color = new Color32(0xF2, 0xB8, 0x3A, 255);
            si.raycastTarget = false;

            title = Text(go.transform, art.fontBold, 19f, new Vector2(12f, -10f), new Color32(0x6B, 0x44, 0x30, 255));
            body = Text(go.transform, art.fontPlain, 13f, new Vector2(12f, -38f), new Color32(0x2B, 0x86, 0x82, 255));
            go.SetActive(false);
        }

        static TextMeshProUGUI Text(Transform parent, TMP_FontAsset font, float size, Vector2 pos, Color color)
        {
            var go = new GameObject("Texto", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = new Vector2(296f, 24f);
            r.anchoredPosition = pos;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Left;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }
    }
}
