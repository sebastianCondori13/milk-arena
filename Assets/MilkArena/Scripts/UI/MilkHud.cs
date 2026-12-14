using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MilkArena
{
    /// <summary>
    /// HUD medido sobre los videos: frascos de marcador, cara con vida, barra con tramo cian de regeneración,
    /// armas arriba a la derecha, killfeed, mira verde con metros, números de daño fijos arriba al centro,
    /// aro verde de recarga y salpicaduras en los bordes al recibir daño.
    /// Quita los controles táctiles y deja botones con la tecla de PC.
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public class MilkHud : MonoBehaviour
    {
        static readonly Vector2 TL = new Vector2(0f, 1f);
        static readonly Vector2 TC = new Vector2(0.5f, 1f);
        static readonly Vector2 TR = new Vector2(1f, 1f);
        static readonly Vector2 CC = new Vector2(0.5f, 0.5f);
        static readonly Vector2 BR = new Vector2(1f, 0f);
        static readonly Vector2 BL = new Vector2(0f, 0f);

        static readonly Color CrosshairGreen = new Color32(0x9C, 0xEE, 0x34, 255);
        static readonly Color CrosshairRed = new Color32(0xFF, 0x3A, 0x30, 255);
        static readonly Color HpDark = new Color32(0x3C, 0xC8, 0xBB, 255);
        static readonly Color HpCyan = new Color32(0xB4, 0xF2, 0xEA, 255);
        static readonly Color HpEmpty = new Color32(0x4A, 0x2E, 0x22, 255);
        static readonly Color Border = new Color32(0x3B, 0x2B, 0x28, 255);
        static readonly Color DamageRed = new Color32(0xE8, 0x1E, 0x24, 255);
        static readonly Color DamageYellow = new Color32(0xFF, 0xE2, 0x1E, 255);
        static readonly Color ReadyGreen = new Color(0.27f, 0.82f, 0.33f, 0.58f);
        static readonly Color Cooling = new Color(1f, 1f, 1f, 0.26f);
        static readonly Color CoolRed = new Color(0.9f, 0.26f, 0.26f, 0.72f);
        static readonly Color DamageCyan = new Color32(0x62, 0xD6, 0xF6, 255);
        static readonly Color HealGreen = new Color32(0x7C, 0xF0, 0x8C, 255);
        static readonly Color HealBlue = new Color32(0x4C, 0xB8, 0xFF, 255);
        static readonly Color AbilityBlue = new Color(0.25f, 0.62f, 1f, 0.75f);

        public bool PointerOverPanel => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        PlayerController player;
        MilkArt art;
        RectTransform canvasRect;

        // Vida y cara
        Image face;
        TextMeshProUGUI hpText;
        RectTransform hpDark, hpCyan;
        float hurtFaceUntil;
        const float HpWidth = 176f;
        const float HpHeight = 12f;

        // Marcador
        TextMeshProUGUI timerText, milkText, chocoText, milkGoal, chocoGoal;
        Image milkCart, chocoCart;
        Image milkFill, chocoFill;
        Canvas canvas;
        TextMeshProUGUI codeText;
        readonly List<MessageSlot> messages = new List<MessageSlot>();
        const int MaxMessages = 1;
        readonly Dictionary<MilkCan, Pin> pins = new Dictionary<MilkCan, Pin>();
        readonly List<MilkCan> staleCans = new List<MilkCan>();
        readonly List<Combatant> stalePlates = new List<Combatant>();

        // Armas
        WeaponPanel[] weaponPanels;

        // Mira
        RectTransform crossUp, crossDown, crossLeft, crossRight;
        Image[] crossImages;
        Image crossDot;

        TextMeshProUGUI distanceText;
        Image hitmarker;
        float hitmarkerT;
        Image reloadRing;
        GameObject reloadRoot;

        // Daño, muerte y avisos
        readonly List<DamageNumber> damageNumbers = new List<DamageNumber>();
        Image splatCream, splatDark, flashWhite;
        RectTransform crossRoot;
        RectTransform splatCreamRect, splatDarkRect;
        float hurtLevel, splatPop;
        TextMeshProUGUI respawnText, bannerText, noticeText, fpsText, killText, streakText;
        float killT = -1f, lastKillTime = -10f;
        int killStreak;
        Image deathDim;
        float noticeUntil, bannerUntil, fpsTimer;
        int fpsFrames;

        // Botones
        SkillButton btnAbility, btnJump, btnGrenade;
        HeroId shownHero = (HeroId)255;

        // Elegir héroe y arma al morir
        GameObject loadoutRoot;
        readonly List<LoadoutCardView> heroCards = new List<LoadoutCardView>();
        readonly List<LoadoutCardView> weaponCards = new List<LoadoutCardView>();
        TextMeshProUGUI loadoutInfo;

        // Killfeed
        RectTransform feedRoot;
        readonly List<FeedLine> feed = new List<FeedLine>();

        // Nombres sobre los personajes
        readonly Dictionary<Combatant, Plate> plates = new Dictionary<Combatant, Plate>();
        readonly List<GhostLabel> ghosts = new List<GhostLabel>();

        // Menús
        GameObject helpRoot, pauseRoot;
        TextMeshProUGUI pauseSens, pauseVolume, pauseSync, pauseAuto, pauseQuality, pauseCode;
        float helpAutoHide;

        class WeaponPanel
        {
            public Image panel, icon, bullet;
            public TextMeshProUGUI ammo;
        }

        class SkillButton
        {
            public Image background, fill, icon;
            public TextMeshProUGUI seconds;
            public int last = -1;
            public RectTransform root;
        }

        class DamageNumber
        {
            public RectTransform rect;
            public TextMeshProUGUI text;
            public float age = 10f;
        }

        class FeedLine
        {
            public RectTransform rect;
            public CanvasGroup group;
            public float age;
        }

        const float PlateAllyRange = 45f, PlateEnemyRange = 32f, PlateFade = 4f;
        static readonly Color32 ChocoName = new Color32(0x7A, 0x3E, 0x1D, 255);
        static readonly Color32 HpMilk = new Color32(0xFF, 0xFF, 0xFF, 255);
        static readonly Color32 HpChoco = new Color32(0x9A, 0x55, 0x2C, 255);

        class Plate
        {
            public RectTransform root;
            public CanvasGroup group;
            public TextMeshProUGUI name;
            public RectTransform fill;
            public Image fillImage;
            public Image classIcon, bodyIcon;
            public Image badge, badgeIcon;
            public int badgeShown = -2;
            public RectTransform flag;
            public int flagShown = -1, colorShown = -1;
        }

        class Pin
        {
            public RectTransform root;
            public Image background;
            public Image icon;
        }

        /// <summary>Un aviso de la partida. Si llegan dos a la vez se ven los dos, uno debajo del otro, como en el original.</summary>
        class MessageSlot
        {
            public Image bar;
            public TextMeshProUGUI text;
            public float until = -1f;
            public float shownAt;
        }

        class GhostLabel
        {
            public RectTransform rect;
            public TextMeshProUGUI text;
            public Vector3 world;
            public float age;
        }

        void Awake()
        {
            art = MilkArt.I;
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1234f, 588f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            canvasRect = go.GetComponent<RectTransform>();

            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            BuildSplats();
            BuildCrosshair();
            BuildScore();
            BuildReturnPin();
            BuildHealth();
            BuildWeapons();
            BuildFeed();
            BuildButtons();
            BuildPumpBar();
            BuildDamageNumbers();
            BuildCenterTexts();
            BuildMessage();
            BuildHelp();
            BuildPause();
            BuildLoadoutBar();
            helpRoot.SetActive(false);
            helpAutoHide = -1f;
            MilkLoadout.Changed += RefreshLoadoutBar;
        }

        void OnDestroy()
        {
            MilkLoadout.Changed -= RefreshLoadoutBar;
        }

        public void Bind(PlayerController target)
        {
            player = target;
            lastClock = -1;
            lastHint = null;
            wasExtra = false;
            if (guideBar) guideBar.SetActive(false);
            if (returnPin) returnPin.gameObject.SetActive(false);
            if (!deathDim) return;
            // El Canvas vive entre salas; ningún contador sobrevive al jugador.
            HideRespawn();
            foreach (var m in messages)
            {
                m.until = -1f;
                m.text.text = "";
                m.bar.enabled = false;
            }
            noticeUntil = bannerUntil = -1f;
            noticeText.text = bannerText.text = "";
            hurtFaceUntil = -1f;
            sight01 = splatPop = 0f;
        }

        public void SetVisible(bool value)
        {
            if (canvas != null) canvas.enabled = value;
        }

        public void ShowMessage(string text)
        {
            if (bannerUntil > Time.time || (player && player.Combatant && player.Combatant.Dead)) return;
            Debug.Log("[Milk Arena] Aviso: " + text);
            // El mismo aviso repetido solo se alarga
            foreach (var m in messages)
                if (m.until > 0f && m.text.text == text)
                {
                    m.until = Time.time + 2.55f;
                    return;
                }
            MessageSlot slot = null;
            foreach (var m in messages)
                if (m.until < 0f) { slot = m; break; }
            if (slot == null)
            {
                // Todos ocupados: se reemplaza el más viejo
                slot = messages[0];
                foreach (var m in messages)
                    if (m.shownAt < slot.shownAt) slot = m;
            }
            slot.text.text = text;
            slot.until = Time.time + 2.55f;
            slot.shownAt = Time.time + messages.IndexOf(slot) * 0.0001f;
            slot.bar.enabled = true;
            LayoutMessages();
        }

        void LayoutMessages()
        {
            var shown = new List<MessageSlot>();
            foreach (var m in messages)
                if (m.until > 0f) shown.Add(m);
            shown.Sort((a, b) => a.shownAt.CompareTo(b.shownAt));
            float y = -130f;
            foreach (var m in shown)
            {
                // Los textos largos ocupan dos líneas
                float h = m.text.GetPreferredValues(m.text.text, 600f, 200f).y > 34f ? 70f : 48f;
                m.bar.rectTransform.sizeDelta = new Vector2(620f, h);
                m.text.rectTransform.sizeDelta = new Vector2(600f, h - 4f);
                Vector2 pos = new Vector2(0f, y - h * 0.5f + 24f);
                m.bar.rectTransform.anchoredPosition = pos;
                m.text.rectTransform.anchoredPosition = pos;
                y -= h + 6f;
            }
        }

        public void SetJoinCode(string code)
        {
            codeText.text = string.IsNullOrEmpty(code) ? "" : "Código: " + code;
            joinCode = code;
        }

        string joinCode = "";

        // ------------------------------------------------------------ fábrica de UI

        RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        Image Img(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool sliced = false)
        {
            var r = Rect(parent, name, anchor, pivot, pos, size);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced) img.type = Image.Type.Sliced;
            return img;
        }

        TextMeshProUGUI Txt(Transform parent, string name, string value, bool bold, float size, Color color, TextAlignmentOptions align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box)
        {
            var r = Rect(parent, name, anchor, pivot, pos, box);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = bold ? art.fontBold : art.fontPlain;
            t.fontSharedMaterial = bold ? art.fontBoldOutline : art.fontPlainOutline;
            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------ construcción

        void BuildSplats()
        {
            splatDark = Img(canvasRect, "Salpicadura oscura", art.splatDark, new Color(1f, 1f, 1f, 0f), CC, CC, Vector2.zero, Vector2.zero);
            splatCream = Img(canvasRect, "Salpicadura de leche", art.splatCream, new Color(1f, 1f, 1f, 0f), CC, CC, Vector2.zero, Vector2.zero);
            splatDarkRect = splatDark.rectTransform;
            splatCreamRect = splatCream.rectTransform;
            Stretch(splatDarkRect);
            Stretch(splatCreamRect);
            // Destello: pantalla blanca que se va apagando
            flashWhite = Img(canvasRect, "Destello", null, new Color(1f, 1f, 0.97f, 0f), CC, CC, Vector2.zero, Vector2.zero);
            Stretch(flashWhite.rectTransform);
        }

        CanvasGroup scopeGroup;
        RectTransform scopeLeft, scopeRight, scopeLens;
        Image scopeLensImg;
        float sight01, reticleGap = 6f;

        /// <summary>Mira telescópica de los francos: círculo negro con cruz fina y bandas negras a los costados.</summary>
        void BuildScope()
        {
            var go = new GameObject("Mira telescópica", typeof(RectTransform), typeof(CanvasGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvasRect, false);
            Stretch(rt);
            scopeGroup = go.GetComponent<CanvasGroup>();
            scopeGroup.alpha = 0f;
            scopeGroup.blocksRaycasts = false;
            scopeGroup.interactable = false;
            var lens = Img(rt, "Lente", ScopeSprite(false), Color.white, CC, CC, Vector2.zero, new Vector2(600f, 600f));
            scopeLens = lens.rectTransform;
            scopeLensImg = lens;

            var left = Img(rt, "Banda izquierda", null, Color.black, CC, CC, Vector2.zero, Vector2.zero);
            scopeLeft = left.rectTransform;
            scopeLeft.anchorMin = new Vector2(0f, 0f); scopeLeft.anchorMax = new Vector2(0.5f, 1f);
            var right = Img(rt, "Banda derecha", null, Color.black, CC, CC, Vector2.zero, Vector2.zero);
            scopeRight = right.rectTransform;
            scopeRight.anchorMin = new Vector2(0.5f, 0f); scopeRight.anchorMax = new Vector2(1f, 1f);
            go.SetActive(false);
        }

        static Sprite scopeSprite, scopeSpriteDmr;
        static Sprite ScopeSprite(bool dmr)
        {
            if (!dmr && scopeSprite != null) return scopeSprite;
            if (dmr && scopeSpriteDmr != null) return scopeSpriteDmr;
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / c;
                    // Afuera del lente: negro. Adentro: un oscurecido suave hacia el borde
                    float a = Mathf.Clamp01((r - 0.965f) / 0.02f);
                    a = Mathf.Max(a, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.965f, r)) * 0.55f);
                    // Cruz: fina al centro y gruesa hacia los bordes, con un hueco en el medio
                    float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
                    var col = new Color32(0, 0, 0, 0);
                    if (!dmr)
                    {
                        // Franco: cruz fina con puntos de distancia (mil-dot) y gruesa hacia los bordes
                        float thick = r > 0.55f ? 3.2f : 0.9f;
                        bool line = (ax < thick && ay > 6f) || (ay < thick && ax > 6f);
                        bool dot = r < 0.5f && ((ax < 2.6f && Mathf.Abs(Mathf.Repeat(ay, 26f) - 13f) > 10.4f && ay > 14f) || (ay < 2.6f && Mathf.Abs(Mathf.Repeat(ax, 26f) - 13f) > 10.4f && ax > 14f));
                        if ((line || dot) && r < 0.97f) a = 1f;
                        col = new Color32(0, 0, 0, (byte)(a * 255f));
                        if (r * c < 2.2f) col = new Color32(255, 58, 48, 255);
                    }
                    else
                    {
                        // Catalejo: chevrón iluminado y líneas solo a los lados y abajo, más abierto para media distancia
                        bool side = ay < 1.6f && ax > 40f;
                        bool below = ax < 1.6f && dy < -40f;
                        float cx = ax, cy = -dy;
                        bool chevron = cy >= -1f && cy < 18f && Mathf.Abs(cy - cx * 1.1f) < 2.2f && cx < 16f;
                        bool ring = Mathf.Abs(r * c - 70f) < 1.3f;
                        if ((side || below || ring) && r < 0.97f) a = Mathf.Max(a, 0.9f);
                        col = new Color32(0, 0, 0, (byte)(a * 255f));
                        if (chevron) col = new Color32(255, 110, 40, 255);
                    }
                    px[y * n + x] = col;
                }
            tex.SetPixels32(px);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            if (dmr) scopeSpriteDmr = sp; else scopeSprite = sp;
            return sp;
        }


        void UpdateScope()
        {
            if (scopeGroup == null) return;
            float s = player.cam != null ? player.cam.Scope01 : 0f;
            bool on = s > 0.02f;
            if (scopeGroup.gameObject.activeSelf != on) scopeGroup.gameObject.SetActive(on);
            if (!on) return;
            scopeGroup.alpha = Mathf.SmoothStep(0f, 1f, s);
            bool dmrLens = player.Weapons != null && player.Weapons.IdOf(player.Weapons.Current) == WeaponId.Catalejo;
            var want = ScopeSprite(dmrLens);
            if (scopeLensImg.sprite != want) scopeLensImg.sprite = want;
            float h = canvasRect.rect.height;
            scopeLens.sizeDelta = new Vector2(h, h);
            scopeLeft.offsetMin = Vector2.zero; scopeLeft.offsetMax = new Vector2(-h * 0.5f + 1f, 0f);
            scopeRight.offsetMin = new Vector2(h * 0.5f - 1f, 0f); scopeRight.offsetMax = Vector2.zero;
        }


        // Un centro estable para todas las clases. Solo las marcas exteriores se abren.
        void LayoutReticle(WeaponController w, bool alive, float dt)
        {
            bool aiming = alive && MilkInput.Read().aim && !w.Reloading && !player.Rolling;
            sight01 = Mathf.MoveTowards(sight01, aiming ? 1f : 0f, dt * 10f);
            var id = w.IdOf(w.Current);
            bool wide = w.CurrentDef.category == WeaponCategory.Shotgun;
            float spread = Mathf.Clamp(w.SpreadDegrees * 3.25f, 0f, 19f);
            float gap = Mathf.Lerp(wide ? 10f : 5f, wide ? 7f : 3.5f, sight01) + spread;
            reticleGap = Mathf.Lerp(reticleGap, gap, 1f - Mathf.Exp(-24f * dt));
            float reach = Mathf.Lerp(1f, 0.57f, sight01);
            if (MilkTuning.HasScope(id)) reach *= .75f;
            float r = reticleGap + 5f * reach;
            crossUp.anchoredPosition = Vector2.up * r;
            crossDown.anchoredPosition = Vector2.down * r;
            crossLeft.anchoredPosition = Vector2.left * r;
            crossRight.anchoredPosition = Vector2.right * r;
            var size = new Vector3(1f,reach,1f);
            crossLeft.localScale = crossRight.localScale = crossUp.localScale = crossDown.localScale = size;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> hipSprites = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>
        /// Piezas de la mira dibujadas aquí mismo: blancas (se tiñen con el color elegido) con borde negro suave,
        /// así se leen igual sobre el pasto, el cielo o la leche. Se muestran a la mitad del tamaño del dibujo.
        /// </summary>
        static Sprite HipSprite(string kind)
        {
            if (hipSprites.TryGetValue(kind, out var cached)) return cached;
            const int n = 64;
            const float c = 31.5f, outline = 2f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int yy = 0; yy < n; yy++)
                for (int xx = 0; xx < n; xx++)
                {
                    float x = xx - c, y = yy - c, sdf;
                float ry = kind == "bar" ? Mathf.Max(0f, Mathf.Abs(y)-8f) : y;
                sdf = Mathf.Sqrt(x*x + ry*ry) - (kind == "bar" ? 1.95f : 2.85f);
                    float fill = Mathf.Clamp01(0.5f - sdf);
                    float edge = Mathf.Clamp01(0.5f - (sdf - outline));
                    float a = Mathf.Max(fill, edge * 0.6f);
                    byte v = (byte)(255f * (edge > 0f ? fill / Mathf.Max(edge, 1e-4f) : 0f));
                    px[yy * n + xx] = new Color32(v, v, v, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            hipSprites[kind] = sp;
            return sp;
        }

        void BuildCrosshair()
        {
            BuildScope();
            var root = Rect(canvasRect, "Mira", CC, CC, Vector2.zero, Vector2.zero);
            crossRoot = root;
            Image Piece(string name, string kind)
            {
                var sp = HipSprite(kind);
                var img = Img(root, name, sp, CrosshairGreen, CC, CC, Vector2.zero, sp.rect.size * 0.5f);
                img.raycastTarget = false;
                return img;
            }
            crossUp = Piece("Arriba", "bar").rectTransform;
            crossDown = Piece("Abajo", "bar").rectTransform;
            crossLeft = Piece("Izquierda", "bar").rectTransform;
            crossRight = Piece("Derecha", "bar").rectTransform;
            crossDot = Piece("Punto", "dot");
            crossLeft.localRotation = crossRight.localRotation = Quaternion.Euler(0f,0f,90f);
            crossImages = new[] { crossUp.GetComponent<Image>(), crossDown.GetComponent<Image>(),
                crossLeft.GetComponent<Image>(), crossRight.GetComponent<Image>(), crossDot };
            distanceText = Txt(root, "Metros", "0m", true, 15f, CrosshairGreen, TextAlignmentOptions.MidlineLeft, CC, new Vector2(0f, 0.5f), new Vector2(45f, 0f), new Vector2(60f, 20f));
            hitmarker = Img(root, "Hitmarker", art.hitX, new Color(1f, 1f, 1f, 0f), CC, CC, Vector2.zero, new Vector2(32f, 32f));

            reloadRoot = Rect(root, "Recarga", CC, CC, new Vector2(-48f, -24f), new Vector2(34f, 34f)).gameObject;
            Img(reloadRoot.transform, "Fondo", art.circle, new Color(0f, 0f, 0f, 0.3f), CC, CC, Vector2.zero, new Vector2(32f, 32f));
            reloadRing = Img(reloadRoot.transform, "Aro", art.ring, CrosshairGreen, CC, CC, Vector2.zero, new Vector2(34f, 34f));
            reloadRing.type = Image.Type.Filled;
            reloadRing.fillMethod = Image.FillMethod.Radial360;
            reloadRing.fillOrigin = (int)Image.Origin360.Top;
            reloadRing.fillClockwise = true;
            Img(reloadRoot.transform, "Bala", art.iconBullet, Color.white, CC, CC, Vector2.zero, new Vector2(26f, 13f));
            reloadRoot.SetActive(false);
        }

        static readonly Color UiCream = new Color32(0xFF, 0xF4, 0xE2, 255);
        static readonly Color UiBrown = new Color32(0x6B, 0x44, 0x30, 255);

        /// <summary>Marcador al estilo U08: "Leche 4 | 3:20 | Chocolate 3" en píldoras arriba al centro, y el logo chico.</summary>
        void BuildScore()
        {
            var logo = Img(canvasRect, "Logo", MilkUi.S("logo"), Color.white, TL, CC, new Vector2(78f, -40f), new Vector2(132f, 66f));
            logo.preserveAspect = true;
            BuildTeamPill("Marcador Leche", -158f, "btn_teal", "Leche", true, out milkFill, out milkText, out milkGoal);
            BuildTeamPill("Marcador Choco", 158f, "btn_coral", "Chocolate", false, out chocoFill, out chocoText, out chocoGoal);
            var clock = Img(canvasRect, "Reloj", MilkUi.S("pill_dark"), Color.white, TC, CC, new Vector2(0f, -30f), new Vector2(106f, 44f), true);
            timerText = Txt(clock.transform, "Tiempo", "6:00", true, 26f, UiCream, TextAlignmentOptions.Center, CC, CC, new Vector2(0f, 2f), new Vector2(100f, 36f));
            timerText.fontSharedMaterial = art.fontBold.material;
            timerText.enableAutoSizing = true;
            timerText.fontSizeMin = 18;
            guideBar = Img(canvasRect, "Consigna", MilkUi.S("pill_dark"), new Color(1,1,1,.91f), TC, CC,
                new Vector2(0,-71), new Vector2(268,29), true).gameObject;
            guideText = Txt(guideBar.transform,"Objetivo","",true,15f,UiCream,TextAlignmentOptions.Center,CC,CC,
                new Vector2(0,1),new Vector2(254,24));
            guideBar.SetActive(false);
            for (int side = -1; side <= 1; side += 2)
                Img(canvasRect, "Rayita", MilkUi.S("pill_cream"), new Color(1f, 0.96f, 0.9f, 0.9f), TC, CC, new Vector2(side * 296f, -30f), new Vector2(44f, 7f), true);

            milkCart = Img(canvasRect, "Carrito Leche", art.cartMilk, Color.white, TC, CC, new Vector2(-158f, -72f), new Vector2(34f, 34f));
            chocoCart = Img(canvasRect, "Carrito Choco", art.cartChoco, Color.white, TC, CC, new Vector2(158f, -72f), new Vector2(34f, 34f));
            milkCart.preserveAspect = chocoCart.preserveAspect = true;
        }

        TextMeshProUGUI milkLabel, chocoLabel;

        /// <summary>Todos contra todos: el marcador muestra "Tú" y "Líder" en vez de los equipos, sin carritos.</summary>
        public void SetFreeForAll(bool ffa)
        {
            if (milkLabel == null) return;
            milkLabel.text = ffa ? "Tú" : "Leche";
            chocoLabel.text = ffa ? "Líder" : "Chocolate";
            milkCart.enabled = chocoCart.enabled = !ffa;
        }

        void BuildTeamPill(string name, float x, string sprite, string label, bool milk, out Image fillImage, out TextMeshProUGUI score, out TextMeshProUGUI goal)
        {
            var pill = Img(canvasRect, name, MilkUi.S(sprite), Color.white, TC, CC, new Vector2(x, -30f), new Vector2(204f, 48f), true);
            var drop = Img(pill.transform, "Gota", MilkUi.S("i_drop"), UiCream, CC, CC, new Vector2(milk ? -80f : 82f, 3f), new Vector2(22f, 22f));
            drop.preserveAspect = true;
            var team = Txt(pill.transform, "Equipo", label, true, 19f, UiCream, TextAlignmentOptions.MidlineLeft, CC, CC,
                new Vector2(milk ? -30f : -42f, 3f), new Vector2(milk ? 64f : 92f, 30f));
            team.fontSharedMaterial = art.fontBold.material;
            if (milk) milkLabel = team; else chocoLabel = team;
            score = Txt(pill.transform, "Puntos", "0", true, 25f, UiCream, TextAlignmentOptions.MidlineRight, CC, CC,
                new Vector2(milk ? 38f : 30f, 4f), new Vector2(44f, 32f));
            score.fontSharedMaterial = art.fontBold.material;
            goal = Txt(pill.transform, "Meta", "30", true, 13f, new Color(1f, 0.96f, 0.9f, 0.8f), TextAlignmentOptions.MidlineLeft, CC, CC,
                new Vector2(milk ? 76f : 68f, 1f), new Vector2(40f, 20f));
            goal.fontSharedMaterial = art.fontBold.material;
            // Avance hacia la meta: una rayita clara abajo de la píldora
            var track = Img(pill.transform, "Avance fondo", null, new Color(0f, 0f, 0f, 0.18f), CC, CC, new Vector2(0f, -15f), new Vector2(150f, 4f));
            fillImage = Img(track.transform, "Avance", null, new Color(1f, 1f, 1f, 0.85f), CC, CC, Vector2.zero, new Vector2(150f, 4f));
            fillImage.sprite = art.panel;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = milk ? 0 : 1;
            fillImage.fillAmount = 0f;
        }

        /// <summary>Vida al estilo U08: abajo a la izquierda, la carita en un círculo y la barra turquesa.</summary>
        void BuildHealth()
        {
            var panel = Img(canvasRect, "Vida panel", MilkUi.S("topbar"), Color.white, BL, CC, new Vector2(176f, 48f), new Vector2(262f, 62f), true);
            var ring = Img(canvasRect, "Cara marco", MilkUi.S("avatar_ring"), Color.white, BL, CC, new Vector2(50f, 52f), new Vector2(86f, 86f));
            face = Img(ring.transform, "Cara", art.faceNormal, Color.white, CC, CC, new Vector2(0f, 0f), new Vector2(66f, 66f));
            face.preserveAspect = true;
            var label = Txt(panel.transform, "Texto vida", "Vida", true, 18f, UiCream, TextAlignmentOptions.MidlineLeft, CC, CC, new Vector2(-38f, 11f), new Vector2(60f, 24f));
            label.fontSharedMaterial = art.fontBold.material;
            hpText = Txt(panel.transform, "Vida", "320", true, 23f, UiCream, TextAlignmentOptions.MidlineLeft, CC, CC, new Vector2(40f, 12f), new Vector2(90f, 28f));
            hpText.fontSharedMaterial = art.fontBold.material;

            var frame = Img(panel.transform, "Barra", MilkUi.S("bar_bg"), Color.white, CC, CC, new Vector2(24f, -12f), new Vector2(HpWidth + 8f, HpHeight + 8f), true);
            var inside = Img(frame.transform, "Vacío", null, HpEmpty, TL, TL, new Vector2(4f, -4f), new Vector2(HpWidth, HpHeight));
            hpDark = Img(inside.transform, "Vida actual", null, HpDark, TL, TL, Vector2.zero, new Vector2(HpWidth, HpHeight)).rectTransform;
            hpCyan = Img(inside.transform, "Regeneración", null, HpCyan, TL, TL, Vector2.zero, new Vector2(0f, HpHeight)).rectTransform;
        }

        void BuildWeapons()
        {
            weaponPanels = new WeaponPanel[2];
            weaponPanels[1] = BuildWeaponPanel("Revólver", new Vector2(-108f, 114f), art.iconRevolver);
            weaponPanels[0] = BuildWeaponPanel("AK", new Vector2(-108f, 48f), art.iconRifle);
        }

        /// <summary>Arma en una tarjeta crema abajo a la derecha (U08): el dibujo y las balas.</summary>
        WeaponPanel BuildWeaponPanel(string name, Vector2 pos, Sprite icon)
        {
            var p = new WeaponPanel();
            p.panel = Img(canvasRect, name, MilkUi.S("panel"), Color.white, BR, CC, pos, new Vector2(196f, 62f), true);
            p.icon = Img(p.panel.transform, "Arma", icon, Color.white, CC, CC, new Vector2(-40f, 2f), new Vector2(96f, 46f));
            p.icon.preserveAspect = true;
            p.bullet = Img(p.panel.transform, "Bala", art.iconBullet, Color.white, CC, CC, new Vector2(20f, 1f), new Vector2(18f, 9f));
            p.bullet.preserveAspect = true;
            p.ammo = Txt(p.panel.transform, "Balas", "30/∞", true, 22f, UiBrown, TextAlignmentOptions.MidlineLeft, CC, CC, new Vector2(64f, 2f), new Vector2(76f, 28f));
            p.ammo.fontSharedMaterial = art.fontBold.material;
            return p;
        }

        void BuildFeed()
        {
            feedRoot = Rect(canvasRect, "Killfeed", TR, TR, new Vector2(-12f, -158f), new Vector2(300f, 220f));
            var hint = Img(canvasRect, "Ayuda", art.circle, new Color(1f, 1f, 1f, 0.82f), TR, CC, new Vector2(-90f, -140f), new Vector2(56f, 56f));
            var hintKey = Txt(hint.transform, "Tecla", "H", true, 30f, new Color32(0x4A, 0x38, 0x34, 255), TextAlignmentOptions.Center, CC, CC, Vector2.zero, new Vector2(50f, 40f));
            hintKey.fontSharedMaterial = art.fontBold.material;
        }

        // ------------------------------------------------------------ botella de Bombear leche

        GameObject pumpRoot;
        Image pumpFillImage, pumpFrame;
        TextMeshProUGUI pumpLabel;

        /// <summary>Barra de la botella gigante, debajo de la vida: cuánto le falta y de qué equipo es la leche.</summary>
        void BuildPumpBar()
        {
            var root = Rect(canvasRect, "Botella", TC, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(300f, 30f));
            pumpRoot = root.gameObject;
            pumpFrame = Img(root, "Marco", MilkUi.S("pill_cream"), Color.white, CC, CC, Vector2.zero, new Vector2(300f, 30f), true);
            var inside = Img(pumpFrame.transform, "Vacío", null, new Color32(0x5A, 0x38, 0x28, 255), CC, CC, new Vector2(0f, 0f), new Vector2(270f, 12f));
            pumpFillImage = Img(inside.transform, "Leche", null, Color.white, CC, CC, Vector2.zero, new Vector2(270f, 12f));
            pumpFillImage.type = Image.Type.Filled;
            pumpFillImage.fillMethod = Image.FillMethod.Horizontal;
            pumpFillImage.fillAmount = 0f;
            pumpLabel = Txt(root, "Texto", "", true, 14f, Color.white, TextAlignmentOptions.Center, CC, CC, new Vector2(0f, -24f), new Vector2(300f, 18f));
            pumpRoot.SetActive(false);
        }

        float pumpShown;

        public void SetPump(bool visible, float fill, byte team, byte state)
        {
            if (pumpRoot == null) return;
            if (pumpRoot.activeSelf != visible) pumpRoot.SetActive(visible);
            if (!visible) return;
            pumpShown = Mathf.MoveTowards(pumpShown, fill, Time.deltaTime * 0.8f);
            pumpFillImage.fillAmount = pumpShown;
            pumpFillImage.color = team == (byte)Team.Choco ? new Color32(0xE8, 0x66, 0x50, 255) : new Color32(0x3C, 0xC8, 0xBB, 255);
            bool contested = state == MilkMatch.PumpContested;
            pumpFrame.color = contested ? Color.Lerp(Color.white, new Color(1f, 0.45f, 0.4f), 0.5f + 0.5f * Mathf.Sin(Time.time * 12f)) : Color.white;
            pumpLabel.text = contested ? "¡Pelea en la botella!"
                : state == MilkMatch.PumpMilk ? "Leche bombea la botella"
                : state == MilkMatch.PumpChoco ? "Choco bombea la botella"
                : "Botella gigante";
        }

        void BuildButtons()
        {
            btnJump = BuildSkill("Salto", "ESP", new Vector2(-438f, 50f), art.iconJump, 62f);
            btnAbility = BuildSkill("Habilidad", "Q", new Vector2(-356f, 56f), MilkUi.S("i_bolt"), 80f);
            btnGrenade = BuildSkill("Granada", "G", new Vector2(-270f, 52f), art.GrenadeIcon(MilkLoadout.Grenade), 70f);
            btnJump.icon.color = UiBrown;
            btnAbility.icon.color = UiBrown;
            Img(canvasRect, "Separador", MilkUi.S("dot"), new Color(1f, 1f, 1f, 0.6f), BR, CC, new Vector2(-222f, 52f), new Vector2(4f, 46f));
        }

        /// <summary>Botón redondo crema con aro marrón (U08); el aro turquesa muestra lo que falta para usarlo.</summary>
        SkillButton BuildSkill(string name, string key, Vector2 pos, Sprite icon, float size)
        {
            var s = new SkillButton();
            s.background = Img(canvasRect, name, MilkUi.S("round_btn"), Color.white, BR, CC, pos, new Vector2(size, size));
            s.root = s.background.rectTransform;
            s.fill = Img(s.root, "Enfriamiento", art.ring, new Color32(0x3C, 0xD0, 0xC2, 255), CC, CC, Vector2.zero, new Vector2(size + 8f, size + 8f));
            s.fill.type = Image.Type.Filled;
            s.fill.fillMethod = Image.FillMethod.Radial360;
            s.fill.fillOrigin = (int)Image.Origin360.Top;
            s.fill.fillClockwise = false;
            s.fill.fillAmount = 0f;
            s.icon = Img(s.root, "Ícono", icon, Color.white, CC, CC, new Vector2(0f, 3f), new Vector2(size * 0.55f, size * 0.55f));
            s.icon.preserveAspect = true;
            if (key != "ESP")
            {
                s.seconds = Txt(s.root, "Segundos", "", true, 20f, UiBrown, TextAlignmentOptions.Center, CC, CC, new Vector2(0,3), new Vector2(size,30f));
                s.seconds.raycastTarget = false;
            }
            var keyPill = Img(s.root, "Tecla fondo", MilkUi.S("pill_dark"), Color.white, CC, CC, new Vector2(0f, -size * 0.5f + 2f), new Vector2(key.Length > 1 ? 40f : 26f, 20f), true);
            var t = Txt(keyPill.transform, "Tecla", key, true, 13f, UiCream, TextAlignmentOptions.Center, CC, CC, new Vector2(0f, 1f), new Vector2(40f, 18f));
            t.fontSharedMaterial = art.fontBold.material;
            return s;
        }

        void BuildDamageNumbers()
        {
            for (int i = 0; i < 6; i++)
            {
                var n = new DamageNumber();
                n.text = Txt(canvasRect, "Daño" + i, "", true, 46f, DamageRed, TextAlignmentOptions.Center, TC, CC, new Vector2(0f, -120f), new Vector2(160f, 60f));
                n.rect = n.text.rectTransform;
                n.text.enabled = false;
                damageNumbers.Add(n);
            }
        }

        void BuildCenterTexts()
        {
            deathDim = Img(canvasRect, "Atenuar", null, new Color(0.05f, 0.03f, 0.09f, 0f), CC, CC, Vector2.zero, Vector2.zero);
            Stretch(deathDim.rectTransform);
            respawnText = Txt(canvasRect, "Reaparición", "", true, 74f, Color.white, TextAlignmentOptions.Center, TC, CC, new Vector2(0f, -150f), new Vector2(200f, 90f));
            bannerText = Txt(canvasRect, "Cartel", "", true, 56f, new Color32(0xFF, 0xD5, 0x3E, 255), TextAlignmentOptions.Center, CC, CC, new Vector2(0f, 120f), new Vector2(900f, 120f));
            bannerText.enableAutoSizing = true;
            bannerText.fontSizeMin = 22;
            noticeText = Txt(canvasRect, "Aviso", "", false, 19f, Color.white, TextAlignmentOptions.Center, TC, CC, new Vector2(0f, -180f), new Vector2(600f, 28f));
            // Debajo de la mira: "¡Derretiste a Beto!" y la racha
            killText = Txt(canvasRect, "Baja", "", true, 34f, Color.white, TextAlignmentOptions.Center, CC, CC, new Vector2(0f, -96f), new Vector2(900f, 48f));
            streakText = Txt(canvasRect, "Racha", "", true, 26f, new Color32(0xFF, 0xD5, 0x3E, 255), TextAlignmentOptions.Center, CC, CC, new Vector2(0f, -136f), new Vector2(600f, 36f));
            fpsText = Txt(canvasRect, "FPS", "", false, 13f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(160f, 18f));
        }

        void BuildMessage()
        {
            for (int i = 0; i < MaxMessages; i++)
            {
                var m = new MessageSlot();
                m.bar = Img(canvasRect, "Barra de mensaje", art.messageBar, new Color(0f, 0f, 0f, 0.62f), TC, CC, new Vector2(0f, -130f), new Vector2(620f, 48f));
                m.bar.enabled = false;
                m.text = Txt(canvasRect, "Mensaje", "", false, 21f, Color.white, TextAlignmentOptions.Center, TC, CC, new Vector2(0f, -130f), new Vector2(600f, 44f));
                m.text.textWrappingMode = TextWrappingModes.Normal;
                messages.Add(m);
            }
            codeText = Txt(canvasRect, "Código", "", true, 16f, new Color32(0xFF, 0xE2, 0x7A, 255), TextAlignmentOptions.MidlineLeft, TL, TL, new Vector2(18f, -112f), new Vector2(240f, 24f));
        }

        void BuildHelp()
        {
            var panel = Img(canvasRect, "Controles", art.panel, new Color(0.1f, 0.07f, 0.07f, 0.62f), BL, BL, new Vector2(14f, 93f), new Vector2(236f, 252f), true);
            helpRoot = panel.gameObject;
            string text =
                "<b>CONTROLES</b>\n" +
                "WASD  moverse\n" +
                "Mouse  apuntar\n" +
                "Clic izq.  disparar\n" +
                "Clic der.  acercar mira\n" +
                "Espacio  saltar\n" +
                "R  recargar   T  auto disparo\n" +
                "1, 2 o rueda  cambiar arma\n" +
                "Q  habilidad del héroe\n" +
                "   Asalto rueda, Médico cura.\n" +
                "   Artillero: mantén Q y suelta\n" +
                "G  granada   F  pedir apoyo\n" +
                "Al morir: elige héroe y arma\n" +
                "F1 / F2  muñeco se mueve / dispara\n" +
                "F3  más rivales   B  cambiar equipo\n" +
                "+ / −  sensibilidad   F11  ventana\n" +
                "H  ocultar   Esc  pausa";
            Txt(panel.transform, "Texto", text, false, 11f, Color.white, TextAlignmentOptions.TopLeft, TL, TL, new Vector2(10f, -8f), new Vector2(220f, 236f));
        }

        /// <summary>
        /// v3.5: al morir, panel grande abajo con todos los héroes y todas las armas principales. Lo que no compraste
        /// sale con candado y su precio. El cambio vale al reaparecer. Cualquier héroe puede usar cualquier arma comprada.
        /// </summary>
        void BuildLoadoutBar()
        {
            var bar = MilkUi.Panel(canvasRect, "panel", new Vector2(0.5f, 0f), new Vector2(0f, 136f), new Vector2(1024f, 262f));
            bar.name = "Elegir equipo";
            loadoutRoot = bar.gameObject;
            var t = bar.transform;
            MilkUi.Pill(t, "pill_teal", "ELIGE TU HÉROE", "bear", MilkUi.TL, new Vector2(110f, -22f), new Vector2(196f, 32f), MilkUi.Cream, 16f);
            MilkUi.Pill(t, "pill_teal", "ELIGE TU ARMA", "gun", MilkUi.TL, new Vector2(104f, -150f), new Vector2(184f, 32f), MilkUi.Cream, 16f);
            loadoutInfo = MilkUi.Text(t, "", 15f, MilkUi.Brown, true, MilkUi.TR, new Vector2(-250f, -22f), new Vector2(470f, 28f), TextAlignmentOptions.Right);
            MilkUi.Text(t, "Cambia al reaparecer · Con candado: se compra en la Tienda", 13f, MilkUi.BrownSoft, false, MilkUi.TR, new Vector2(-250f, -150f), new Vector2(470f, 28f), TextAlignmentOptions.Right);

            int nh = MilkCatalog.Heroes.Length;
            float hw = 78f, hgap = 4f, hx0 = -(nh - 1) * (hw + hgap) * 0.5f;
            for (int i = 0; i < nh; i++)
            {
                HeroId hero = MilkCatalog.Heroes[i];
                Sprite icon = art.Portraits != null && art.Portraits.Length > i ? art.Portraits[i] : null;
                var c = LoadoutCard(t, MilkTuning.I.Hero(hero).displayName, icon, new Vector2(hx0 + i * (hw + hgap), 42f), new Vector2(hw, 92f),
                    () => !MilkAccount.Owns(hero), () => MilkEconomy.Price(hero), () =>
                    {
                        if (!MilkAccount.Owns(hero)) { ShowNotice(MilkTuning.I.Hero(hero).displayName + " está bloqueado: cómpralo en la Tienda"); return; }
                        MilkLoadout.Hero = hero;
                        SendLoadout();
                    });
                c.hero = hero;
                heroCards.Add(c);
            }
            int nw = MilkCatalog.Primaries.Length;
            float ww = 94f, wgap = 4f, wx0 = -(nw - 1) * (ww + wgap) * 0.5f;
            for (int i = 0; i < nw; i++)
            {
                WeaponId weapon = MilkCatalog.Primaries[i];
                var c = LoadoutCard(t, MilkTuning.I.Weapon(weapon).displayName, art.GunIcon(weapon), new Vector2(wx0 + i * (ww + wgap), -86f), new Vector2(ww, 72f),
                    () => !MilkAccount.Owns(weapon), () => MilkEconomy.Price(weapon), () =>
                    {
                        if (!MilkAccount.Owns(weapon)) { ShowNotice(MilkTuning.I.Weapon(weapon).displayName + " está bloqueada: cómprala en la Tienda"); return; }
                        MilkLoadout.Primary = weapon;
                        SendLoadout();
                    });
                c.weapon = weapon;
                weaponCards.Add(c);
            }
            RefreshLoadoutBar();
            loadoutRoot.SetActive(false);
        }

        class LoadoutCardView
        {
            public Image back, pic, lockIcon, coin;
            public TextMeshProUGUI name, price;
            public HeroId hero;
            public WeaponId weapon;
            public System.Func<bool> locked;
            public System.Func<int> cost;
        }

        LoadoutCardView LoadoutCard(Transform parent, string label, Sprite icon, Vector2 pos, Vector2 size, System.Func<bool> locked, System.Func<int> cost, UnityEngine.Events.UnityAction onClick)
        {
            var v = new LoadoutCardView { locked = locked, cost = cost };
            v.back = MilkUi.Panel(parent, "slot", MilkUi.CC, pos, size);
            v.back.name = label;
            var b = v.back.gameObject.AddComponent<Button>();
            b.targetGraphic = v.back;
            b.onClick.AddListener(onClick);
            b.onClick.AddListener(() => Sfx.Play2D(Sfx.Id.Swap, 0.35f));
            v.back.gameObject.AddComponent<MilkPress>();
            v.pic = MilkUi.Img(v.back.transform, null, MilkUi.CC, new Vector2(0f, 9f), size - new Vector2(14f, 32f));
            v.pic.sprite = icon;
            v.pic.color = Color.white;
            v.pic.preserveAspect = true;
            v.name = MilkUi.Text(v.back.transform, label, 13f, MilkUi.Brown, true, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(size.x - 6f, 18f));
            v.name.enableAutoSizing = true;
            v.lockIcon = MilkUi.Icon(v.back.transform, "lock", new Vector2(size.x * 0.5f - 13f, size.y * 0.5f - 14f), 16f, MilkUi.Brown);
            // Precio arriba a la izquierda (el candado va a la derecha), sin tapar al héroe o al arma
            v.coin = MilkUi.Icon(v.back.transform, "coin", new Vector2(-size.x * 0.5f + 13f, size.y * 0.5f - 14f), 13f, Color.white);
            v.price = MilkUi.Text(v.back.transform, "", 11f, MilkUi.Brown, true, MilkUi.CC, new Vector2(4f, size.y * 0.5f - 14f), new Vector2(size.x - 40f, 16f), TextAlignmentOptions.Left);
            v.price.enableAutoSizing = true;
            return v;
        }

        void SendLoadout()
        {
            if (player != null) player.Combatant.RequestLoadout(MilkLoadout.Hero, MilkLoadout.Primary);
            RefreshLoadoutBar();
        }

        void PaintCard(LoadoutCardView c, bool selected)
        {
            bool locked = c.locked();
            c.back.sprite = MilkUi.S(locked ? "slot_locked" : "slot");
            c.back.color = selected ? (Color)MilkUi.Gold : locked ? new Color(0.82f, 0.78f, 0.75f, 1f) : Color.white;
            c.pic.color = locked ? new Color(0.62f, 0.56f, 0.53f, 0.75f) : Color.white;
            c.lockIcon.gameObject.SetActive(locked);
            c.coin.gameObject.SetActive(locked);
            c.price.text = locked ? c.cost().ToString("N0", new System.Globalization.CultureInfo("es-ES")) : "";
            c.back.transform.localScale = Vector3.one;
            c.name.color = selected ? MilkUi.Cream : MilkUi.Brown;
        }

        void RefreshLoadoutBar()
        {
            foreach (var c in heroCards) if (c.back != null) PaintCard(c, c.hero == MilkLoadout.Hero);
            foreach (var c in weaponCards) if (c.back != null) PaintCard(c, c.weapon == MilkLoadout.Primary);
            if (loadoutInfo != null)
            {
                var h = MilkTuning.I.Hero(MilkLoadout.Hero);
                var w = MilkTuning.I.Weapon(MilkLoadout.Primary);
                loadoutInfo.text = "<color=#2BB3A8>" + h.displayName + "</color> · " + h.abilityName + "   +   <color=#2BB3A8>" + w.displayName + "</color> · " + MilkCatalog.Family(MilkLoadout.Primary);
            }
        }

        bool loadoutWanted;

        public void SetLoadoutBarVisible(bool value)
        {
            if (loadoutRoot == null) return;
            loadoutWanted = value;
            if (value)
            {
                RefreshLoadoutBar();
                // Pantallas 16:10 o 4:3 (laptops): el lienzo es más angosto que el panel; se achica para que entre entero
                float room = canvasRect != null ? canvasRect.rect.width - 16f : 1040f;
                float k = Mathf.Clamp(room / 1024f, 0.6f, 1f);
                var lr = (RectTransform)loadoutRoot.transform;
                lr.localScale = new Vector3(k, k, 1f);
                lr.anchoredPosition = new Vector2(0f, 136f * k);
            }
            loadoutRoot.SetActive(value && !(pauseRoot != null && pauseRoot.activeSelf));
        }

        /// <summary>Pausa con el estilo del menú v2: panel crema, filas con − / + y botones grandes.</summary>
        void BuildPause()
        {
            var dim = Img(canvasRect, "Pausa", null, new Color(0.12f, 0.07f, 0.05f, 0.6f), CC, CC, Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            pauseRoot = dim.gameObject;

            var box = MilkUi.Panel(dim.transform, "panel", MilkUi.CC, new Vector2(0f, -4f), new Vector2(470f, 540f));
            var b = box.transform;
            MilkUi.Pill(b, "pill_teal", "PAUSA", "gear", MilkUi.TC, new Vector2(0f, -4f), new Vector2(200f, 46f), MilkUi.Cream, 26f);

            float y = -72f;
            pauseSens = PauseRow(b, "crosshair", ref y, () => { MilkInput.Sensitivity -= 0.1f; RefreshPause(); }, () => { MilkInput.Sensitivity += 0.1f; RefreshPause(); });
            pauseVolume = PauseRow(b, "sound", ref y, () => { MilkInput.Volume -= 0.1f; RefreshPause(); }, () => { MilkInput.Volume += 0.1f; RefreshPause(); });
            pauseSync = PauseRow(b, "monitor", ref y, null, () => { MilkInput.VSync = !MilkInput.VSync; MilkGame.ApplyFrameSync(); RefreshPause(); });
            pauseAuto = PauseRow(b, "gun", ref y, null, () => { MilkInput.AutoFire = !MilkInput.AutoFire; RefreshPause(); });
            pauseQuality = PauseRow(b, "star", ref y, null, () => { MilkQuality.Current = (MilkQuality.Mode)(((int)MilkQuality.Current + 1) % 3); RefreshPause(); });

            MilkUi.Button(b, "teal", "Reanudar", "play", MilkUi.TC, new Vector2(-104f, y - 34f), new Vector2(196f, 54f), () => MilkGame.Instance.SetPaused(false), 20f);
            MilkUi.Button(b, "cream", "Otro equipo", "users", MilkUi.TC, new Vector2(104f, y - 34f), new Vector2(196f, 54f), () => { MilkGame.Instance.SetPaused(false); MilkGame.Instance.SwitchTeam(); }, 18f);
            MilkUi.Button(b, "coral", "Salir al menú", "power", MilkUi.TC, new Vector2(0f, y - 96f), new Vector2(300f, 52f), () => MilkGame.Instance.LeaveMatch(), 20f);
            pauseCode = MilkUi.Text(b, "", 16f, MilkUi.TealDark, true, MilkUi.BC, new Vector2(0f, 18f), new Vector2(440f, 24f));
            MilkUi.Text(b, "Esc  volver al juego", 12f, MilkUi.BrownSoft, false, MilkUi.BC, new Vector2(0f, 0f), new Vector2(440f, 20f)).rectTransform.anchoredPosition = new Vector2(0f, 38f);
            foreach (var bt in pauseRoot.GetComponentsInChildren<Button>(true)) if (bt.targetGraphic != null) bt.targetGraphic.raycastTarget = true;
            pauseRoot.SetActive(false);
        }

        /// <summary>Fila de ajuste: ícono, texto y botones (− y +, o uno solo para alternar).</summary>
        TextMeshProUGUI PauseRow(Transform parent, string icon, ref float y, UnityEngine.Events.UnityAction minus, UnityEngine.Events.UnityAction plus)
        {
            var row = MilkUi.Panel(parent, "slot", MilkUi.TC, new Vector2(0f, y), new Vector2(420f, 52f), false);
            MilkUi.Icon(row.transform, icon, new Vector2(-180f, 0f), 26f, MilkUi.Teal);
            var label = MilkUi.Text(row.transform, "", 18f, MilkUi.Brown, true, MilkUi.CC, new Vector2(-40f, 1f), new Vector2(240f, 40f), TextAlignmentOptions.Left);
            label.enableAutoSizing = true;
            if (minus != null)
            {
                MilkUi.Button(row.transform, "brown", "−", null, MilkUi.CC, new Vector2(118f, 0f), new Vector2(46f, 40f), minus, 24f);
                MilkUi.Button(row.transform, "teal", "+", null, MilkUi.CC, new Vector2(172f, 0f), new Vector2(46f, 40f), plus, 24f);
            }
            else MilkUi.Button(row.transform, "teal", "Cambiar", null, MilkUi.CC, new Vector2(146f, 0f), new Vector2(100f, 40f), plus, 15f);
            y -= 60f;
            return label;
        }

        void Btn(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var img = Img(parent, label, art.panel, new Color32(0x6B, 0x8E, 0x2A, 255), TC, CC, pos, size, true);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            Txt(img.transform, "Texto", label, true, 24f, Color.white, TextAlignmentOptions.Center, CC, CC, Vector2.zero, size);
        }

        void RefreshPause()
        {
            pauseSens.text = "Sensibilidad  <color=#1E8C84>" + MilkInput.Sensitivity.ToString("0.0") + "</color>";
            pauseVolume.text = "Volumen  <color=#1E8C84>" + Mathf.RoundToInt(MilkInput.Volume * 100f) + "%</color>";
            pauseSync.text = "V-Sync: " + (MilkInput.VSync ? "activado" : "apagado");
            pauseAuto.text = "Auto disparo: " + (MilkInput.AutoFire ? "activado" : "apagado");
            pauseQuality.text = MilkQuality.Label;
            pauseCode.text = string.IsNullOrEmpty(joinCode) ? "" : "Código para tu amigo: " + joinCode;
        }

        // ------------------------------------------------------------ API para el juego

        public void SetPauseVisible(bool value)
        {
            if (pauseRoot == null) return;
            pauseRoot.SetActive(value);
            if (value) RefreshPause();
            // Muerto y en pausa: la pausa tapa al panel de equipo (vuelve al quitar la pausa)
            if (loadoutRoot != null) loadoutRoot.SetActive(loadoutWanted && !value);
            if (respawnText != null) respawnText.gameObject.SetActive(!value);
        }

        public void ToggleHelp()
        {
            helpRoot.SetActive(!helpRoot.activeSelf);
            helpAutoHide = -1f;
        }

        public void ShowNotice(string message)
        {
            noticeText.text = message;
            noticeUntil = Time.time + 2f;
        }

        void ClearAlerts()
        {
            foreach (var m in messages)
            {
                m.bar.enabled=false;
                m.until=-1f;
                m.text.text="";
            }
            noticeText.text="";
            noticeUntil=-1f;
        }

        public void ShowBanner(string message)
        {
            ClearAlerts();
            bannerText.text = message;
            bannerUntil = Time.time + 3.4f;
        }

        GameObject guideBar;
        TextMeshProUGUI guideText;
        bool wasExtra;
        int lastClock = -1;
        string lastHint;

        public void Guide(MilkMatch match, Combatant me)
        {
            if (!me || !guideBar) return;
            bool extra = match.InExtraTime;
            if (extra && !wasExtra)
            {
                ClearAlerts();
                ShowMessage(match.Mode == GameMode.Escort ? "Caracoles nuevos. Gana quien sume más en 30 s." : "30 segundos. El primero en tomar ventaja gana.");
                Sfx.Play2D(Sfx.Id.Pickup,.62f);
            }
            wasExtra = extra;
            string hint = null;
            if (match.Mode == GameMode.CaptureMilk)
            {
                bool ours = false, theirs = false;
                foreach (var can in MilkCan.All)
                    if (can && can.Carried) { if (can.team == me.team) ours = true; else theirs = true; }
                hint = MilkCan.IsCarrying(me) ? "¡Vuelve a tu frasco!" : ours && theirs ? "Ambas lecheras en camino"
                    : theirs ? "Intercepta al rival" : ours ? "Protege a tu portador" : "Busca la lechera de tu color";
            }
            else if (match.Mode == GameMode.Escort)
                hint = "Protege a tu caracol";
            else if (match.Mode == GameMode.Deathmatch)
                hint = match.freeForAll.Value ? "Todos contra todos" : "Batalla por equipos";
            if (extra && hint != null) hint = match.Mode == GameMode.Escort ? "Prórroga de escolta" : "Prórroga · Punto de oro";
            if (match.ResultsOpen || me.Dead) hint = null;
            guideText.rectTransform.localScale = Vector3.one * (extra ? 1+.035f*Mathf.Sin(Time.unscaledTime*5f) : 1);
            if (hint != lastHint)
            {
                lastHint = hint;
                guideBar.SetActive(hint != null);
                guideText.text = hint ?? "";
                guideText.color = extra ? new Color32(255,208,94,255) : UiCream;
            }
        }

        public void SetTimer(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            if (lastClock != s)
            {
                if (s > 0 && s <= 5 && lastClock == s+1 && !MilkMatch.I.ResultsOpen)
                    Sfx.Play2D(Sfx.Id.Tink, .23f);
                lastClock = s;
                timerText.SetText("{0}:{1:00}", s / 60, s % 60);
            }
            bool overtime = MilkMatch.I && MilkMatch.I.InExtraTime;
            timerText.color = s <= 10 ? new Color32(255,157,123,255) : overtime ? new Color32(255,214,99,255) : UiCream;
            timerText.rectTransform.localScale = Vector3.one * (s > 0 && s <= 10 ? 1.05f+.05f*Mathf.Sin(Time.unscaledTime*6.28f) : 1f);
        }

        public void SetScore(int milk, int choco, int goal)
        {
            milkText.SetText("{0}", milk);
            chocoText.SetText("{0}", choco);
            milkGoal.SetText("/{0}", goal);
            chocoGoal.SetText("/{0}", goal);
            milkText.fontSize = chocoText.fontSize = goal >= 100 ? 21f : 25f;
            milkFill.fillAmount = Mathf.Clamp01(milk / (float)Mathf.Max(1, goal));
            chocoFill.fillAmount = Mathf.Clamp01(choco / (float)Mathf.Max(1, goal));
        }

        /// <summary>En Escolta los carritos de lechera se cambian por caracolitos, más chicos para no tapar el 100.</summary>
        public void SetModeIcons(GameMode mode)
        {
            bool escort = mode == GameMode.Escort && art.iconSnail != null;
            milkCart.sprite = escort ? art.iconSnail : art.cartMilk;
            chocoCart.sprite = escort ? art.iconSnail : art.cartChoco;
            chocoCart.color = escort ? new Color(0.62f, 0.42f, 0.32f) : Color.white;
            Vector2 size = escort ? new Vector2(28f, 28f) : new Vector2(34f, 34f);
            milkCart.rectTransform.sizeDelta = chocoCart.rectTransform.sizeDelta = size;
            milkCart.rectTransform.anchoredPosition = new Vector2(-158f, -72f);
            chocoCart.rectTransform.anchoredPosition = new Vector2(158f, -72f);
        }

        /// <summary>Número verde al curar a un aliado, como el de daño.</summary>
        public void ShowHeal(float amount, bool snail)
        {
            DamageNumber pick = damageNumbers[0];
            foreach (var n in damageNumbers)
                if (n.age > pick.age) pick = n;
            pick.age = 0f;
            pick.text.enabled = true;
            pick.text.text = "+" + Mathf.RoundToInt(amount);
            pick.text.color = HealGreen;
            pick.rect.SetAsLastSibling();
            ShowNotice(snail ? "Curaste a tu caracol" : "Curaste a un aliado");
        }

        public void ShowDamage(float amount, bool head, bool longRange)
        {
            DamageNumber pick = damageNumbers[0];
            foreach (var n in damageNumbers)
                if (n.age > pick.age) pick = n;
            pick.age = 0f;
            pick.text.enabled = true;
            pick.text.text = Mathf.RoundToInt(amount).ToString();
            pick.text.color = head ? DamageCyan : longRange ? DamageYellow : DamageRed;
            pick.rect.SetAsLastSibling();
        }

        static readonly string[] MilkKillVerbs = { "¡Derramaste a {0}!", "¡Le cortaste la leche a {0}!", "¡{0} se hizo yogur!" };
        static readonly string[] ChocoKillVerbs = { "¡Derretiste a {0}!", "¡Hiciste chispas a {0}!", "¡{0} quedó como fondue!" };
        static readonly string[] StreakNames = { "", "", "¡Doble!", "¡Triple!", "¡Cuádruple!", "¡Imparable!" };

        /// <summary>Al tumbar a alguien: mensaje chistoso que salta debajo de la mira, y la racha si caen seguidos.</summary>
        public void ShowKill(string victim, Team victimTeam)
        {
            killStreak = Time.time - lastKillTime < 4.5f ? killStreak + 1 : 1;
            lastKillTime = Time.time;
            string[] verbs = victimTeam == Team.Milk ? MilkKillVerbs : ChocoKillVerbs;
            killText.text = string.Format(verbs[UnityEngine.Random.Range(0, verbs.Length)], victim);
            killText.color = victimTeam == Team.Milk ? new Color32(0xFF, 0xFF, 0xFF, 255) : new Color32(0xF2, 0xB0, 0x7A, 255);
            streakText.text = StreakNames[Mathf.Min(killStreak, StreakNames.Length - 1)];
            killT = 0f;
        }

        void AnimateKill(float dt)
        {
            if (killT < 0f) return;
            killT += dt;
            // Salta grande, rebota a su tamaño y se desvanece a los 2 s
            float pop = killT < 0.12f ? Mathf.Lerp(0.4f, 1.25f, killT / 0.12f) : 1f + 0.25f * Mathf.Exp(-(killT - 0.12f) * 9f) * Mathf.Cos((killT - 0.12f) * 22f);
            float alpha = Mathf.Clamp01((2.2f - killT) / 0.5f);
            killText.rectTransform.localScale = new Vector3(pop, pop, 1f);
            streakText.rectTransform.localScale = new Vector3(pop * 1.05f, pop * 1.05f, 1f);
            killText.alpha = alpha;
            streakText.alpha = alpha;
            if (killT > 2.2f)
            {
                killT = -1f;
                killText.text = "";
                streakText.text = "";
            }
        }

        public void ShowHitmarker(bool kill)
        {
            hitmarkerT = 1f;
            hitmarker.color = kill ? new Color(1f, 0.25f, 0.2f, 1f) : Color.white;
        }

        public void OnPlayerHurt(float amount)
        {
            hurtFaceUntil = Time.time + 0.5f;
            float maxHp = player != null ? player.Combatant.MaxHp : 260f;
            hurtLevel = Mathf.Min(1.25f, hurtLevel + 0.22f + amount / maxHp * 2f);
            splatPop = 1f;
        }

        public void ShowRespawn(float seconds)
        {
            ClearAlerts();
            int s = Mathf.Max(1, Mathf.CeilToInt(seconds));
            respawnText.SetText("{0}", s);
            var c = deathDim.color;
            c.a = Mathf.MoveTowards(c.a, 0.42f, Time.deltaTime * 2f);
            deathDim.color = c;
        }

        public void HideRespawn()
        {
            respawnText.text = "";
            var c = deathDim.color;
            c.a = 0f;
            deathDim.color = c;
            hurtLevel = 0f;
        }

        public void AddKill(string killer, int weaponIndex, DamageKind kind, string victim, Team killerTeam)
        {
            var rect = Rect(feedRoot, "Línea", TR, TR, Vector2.zero, new Vector2(300f, 26f));
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            Sprite gun = kind == DamageKind.Explosion ? art.iconGrenade
                : kind == DamageKind.Roll ? art.rollIcon
                : art.GunIcon((WeaponId)weaponIndex);

            Txt(rect, "Víctima", victim, false, 16f, Color.white, TextAlignmentOptions.MidlineRight, TR, new Vector2(1f, 0.5f), new Vector2(0f, -13f), new Vector2(90f, 24f));
            Img(rect, "Calavera", art.skull, Color.white, TR, new Vector2(1f, 0.5f), new Vector2(-92f, -13f), new Vector2(26f, 26f));
            var icon = Img(rect, "Arma", gun, Color.white, TR, new Vector2(1f, 0.5f), new Vector2(-116f, -13f), new Vector2(54f, 24f));
            icon.preserveAspect = true;
            Txt(rect, "Autor", killer, false, 16f, Color.white, TextAlignmentOptions.MidlineRight, TR, new Vector2(1f, 0.5f), new Vector2(-174f, -13f), new Vector2(110f, 24f));

            feed.Add(new FeedLine { rect = rect, group = group });
            if (feed.Count > 7)
            {
                Destroy(feed[0].rect.gameObject);
                feed.RemoveAt(0);
            }
        }

        public void AddGhostLabel(string name, Vector3 world)
        {
            var t = Txt(canvasRect, "Nombre del fantasma", name, false, 18f, Color.white, TextAlignmentOptions.Center, CC, CC, Vector2.zero, new Vector2(200f, 24f));
            ghosts.Add(new GhostLabel { rect = t.rectTransform, text = t, world = world });
        }

        // ------------------------------------------------------------ actualización

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool changed = false;
            foreach (var m in messages)
            {
                if (m.until < 0f || Time.time < m.until) continue;
                m.until = -1f;
                m.text.text = "";
                m.bar.enabled = false;
                changed = true;
            }
            if (changed) LayoutMessages();
            if (player == null) return;
            UpdatePins();
            UpdateHealth();
            UpdateWeapons();
            UpdateCrosshair(dt);
            UpdateButtons();
            UpdateDamageNumbers(dt);
            UpdateSplats(dt);
            UpdateFeed(dt);
            UpdatePlates();
            UpdateGhosts(dt);
            UpdateMessages(dt);
        }

        void UpdateHealth()
        {
            var c = player.Combatant;
            hpText.SetText("{0}", Mathf.CeilToInt(c.Hp));
            float solid = Mathf.Clamp01((c.Hp - c.RegenPortion) / c.MaxHp);
            float regen = Mathf.Clamp01(c.RegenPortion / c.MaxHp);
            hpDark.sizeDelta = new Vector2(HpWidth * solid, HpHeight);
            hpCyan.anchoredPosition = new Vector2(HpWidth * solid, 0f);
            hpCyan.sizeDelta = new Vector2(HpWidth * regen, HpHeight);

            Sprite wanted = c.Dead ? art.faceDead : Time.time < hurtFaceUntil ? art.faceHurt : art.faceNormal;
            if (face.sprite != wanted) face.sprite = wanted;
        }

        void UpdateWeapons()
        {
            var w = player.Weapons;
            for (int i = 0; i < weaponPanels.Length; i++)
            {
                var p = weaponPanels[i];
                bool selected = w.Current == i;
                p.panel.color = selected ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                p.icon.color = new Color(1f, 1f, 1f, selected ? 1f : 0.5f);
                p.bullet.color = new Color(1f, 1f, 1f, selected ? 1f : 0.5f);
                p.ammo.color = new Color(UiBrown.r, UiBrown.g, UiBrown.b, selected ? 1f : 0.55f);
                float sc = selected ? 1f : 0.86f;
                p.panel.rectTransform.localScale = new Vector3(sc, sc, 1f);
                if (w.Def(i).category == WeaponCategory.Melee) { if (p.ammo.text != "Golpe") p.ammo.text = "Golpe"; }
                else p.ammo.SetText("{0}/∞", w.Ammo(i));
                if (i == 0)
                {
                    Sprite icon = art.GunIcon(w.Primary);
                    if (p.icon.sprite != icon) p.icon.sprite = icon;
                }
            }
        }

        void UpdateCrosshair(float dt)
        {
            var w = player.Weapons;
            bool alive = !player.Combatant.Dead;
            LayoutReticle(w, alive, dt);

            // En el video la mira siempre es verde; los metros se ponen rojos fuera del alcance efectivo.
            // Medic con la curación lista: la mira se pone azul
            bool healing = player.Abilities.HealArmed;
            Color mine = MilkInput.CrosshairColors[MilkInput.CrosshairColor];
            float crossScale = MilkInput.CrosshairSize;
            if (crossRoot.localScale.x != crossScale) crossRoot.localScale = new Vector3(crossScale, crossScale, 1f);
            Color col = healing ? HealBlue : mine;
            col.a = alive ? 1f : 0f;
            // Con la mira telescópica la cruz es la del lente
            UpdateScope();
            if (player.cam != null) col.a *= 1f - Mathf.SmoothStep(0f,1f, player.cam.Scope01);
            for(int i=0; i<crossImages.Length; i++)
            {
                var ink = col;
                if (crossImages[i] != crossDot) ink.a *= 1f - .3f * sight01;
                crossImages[i].color = ink;
            }
            // Los metros son los del original (los mismos números que en sus videos y en la tienda)
            float meters = MilkTuning.ToShopMeters(w.AimDistance);
            Color label = healing ? HealBlue : meters > w.CurrentDef.effectiveRange + 0.5f ? CrosshairRed : mine;
            label.a = col.a * (0.8f - .55f * sight01);
            distanceText.color = label;
            if (w.AimDistance >= w.CurrentDef.range - 1f) distanceText.text = "";
            else distanceText.SetText("{0}m", Mathf.RoundToInt(meters));

            bool reloading = alive && w.Reloading;
            if (reloadRoot.activeSelf != reloading) reloadRoot.SetActive(reloading);
            if (reloading) reloadRing.fillAmount = w.Reload01;

            if (hitmarkerT > 0f)
            {
                hitmarkerT = Mathf.Max(0f, hitmarkerT - dt * 5f);
                var c = hitmarker.color;
                c.a = hitmarkerT;
                hitmarker.color = c;
                float s = Mathf.Lerp(1f, 1.35f, hitmarkerT);
                hitmarker.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }

        void UpdateButtons()
        {
            var abilities = player.Abilities;
            if (abilities.HeroId != shownHero)
            {
                shownHero = abilities.HeroId;
                AbilityKind kind = abilities.Hero.ability;
                btnAbility.icon.sprite = MilkUi.S("i_" + MilkUi.AbilityIcon(kind));
            }
            SetSkill(btnAbility, abilities.Cooldown01, abilities.SkillSeconds, abilities.Active);
            if (abilities.Active) btnAbility.background.color = AbilityBlue;
            SetSkill(btnGrenade, abilities.GrenadeCooldown01, abilities.ThrowSeconds, false);
            float jumpPop = player.Grounded ? 1f : 0.82f;
            btnJump.root.localScale = new Vector3(jumpPop, jumpPop, 1f);
        }

        void SetSkill(SkillButton b, float cooldown, float seconds, bool active)
        {
            bool ready = cooldown <= 0f;
            int n = active || ready ? 0 : Mathf.CeilToInt(seconds);
            if (n != b.last)
            {
                b.last = n;
                if (b.seconds) b.seconds.text = n == 0 ? "" : n.ToString();
                var c = b.icon.color;
                c.a = n == 0 ? 1f : .23f;
                b.icon.color = c;
            }
            b.background.color = ready ? Color.white : new Color(0.82f, 0.76f, 0.72f, 1f);
            b.fill.fillAmount = cooldown;
            float pulse = ready ? 1f + Mathf.Sin(Time.time * 3f) * 0.015f : 1f;
            b.root.localScale = new Vector3(pulse, pulse, 1f);
        }

        void UpdateDamageNumbers(float dt)
        {
            foreach (var n in damageNumbers)
            {
                if (!n.text.enabled) continue;
                n.age += dt;
                const float Life = 0.85f;
                if (n.age >= Life)
                {
                    n.text.enabled = false;
                    continue;
                }
                float t = n.age / Life;
                float pop = n.age < 0.09f ? Mathf.Lerp(1.75f, 1f, n.age / 0.09f) : 1f;
                n.rect.localScale = new Vector3(pop, pop, 1f);
                n.rect.anchoredPosition = new Vector2(0f, -120f + t * 44f);
                var c = n.text.color;
                c.a = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
                n.text.color = c;
            }
        }

        void UpdateSplats(float dt)
        {
            var c = player.Combatant;
            float low = c.Dead ? 0.6f : Mathf.Clamp01(1f - c.Hp / (c.MaxHp * 0.45f)) * 0.5f;
            hurtLevel = Mathf.MoveTowards(hurtLevel, low, dt * 0.42f);
            splatPop = Mathf.MoveTowards(splatPop, 0f, dt * 5f);

            float cream = Mathf.Clamp01(hurtLevel * 1.15f);
            float dark = Mathf.Clamp01((hurtLevel - 0.22f) * 1.15f);
            splatCream.color = new Color(1f, 1f, 1f, cream);
            splatDark.color = new Color(1f, 1f, 1f, dark);
            float s = 1f + splatPop * 0.035f;
            splatCreamRect.localScale = new Vector3(s, s, 1f);
            splatDarkRect.localScale = new Vector3(s, s, 1f);
            float blind = c.Dead ? 0f : GrenadeStatus.Blind01;
            flashWhite.color = new Color(1f, 1f, 0.97f, blind);
            if (blind > 0f && flashWhite.transform.GetSiblingIndex() != flashWhite.transform.parent.childCount - 1) flashWhite.transform.SetAsLastSibling();
        }

        void UpdateFeed(float dt)
        {
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                feed[i].age += dt;
                feed[i].group.alpha = Mathf.Clamp01((8f - feed[i].age) / 0.7f);
                if (feed[i].age > 8f)
                {
                    Destroy(feed[i].rect.gameObject);
                    feed.RemoveAt(i);
                }
            }
            for (int i = 0; i < feed.Count; i++)
                feed[i].rect.anchoredPosition = new Vector2(0f, -i * 28f);
        }

        RectTransform returnPin;
        TextMeshProUGUI returnDistance;
        Image returnBadge, returnIcon;
        void BuildReturnPin()
        {
            returnBadge = Img(canvasRect,"Entrega",MilkUi.S("btn_teal"),Color.white,CC,CC,Vector2.zero,new Vector2(145,35),true);
            returnPin = returnBadge.rectTransform;
            returnIcon = Img(returnPin,"Lechera",art.canWhite,Color.white,CC,CC,new Vector2(-51,2),new Vector2(23,27));
            returnIcon.preserveAspect = true;
            returnDistance = Txt(returnPin,"Distancia","",true,15,UiCream,TextAlignmentOptions.Center,CC,CC,
                new Vector2(13,2),new Vector2(105,27));
            returnPin.gameObject.SetActive(false);
        }

        bool UpdateReturnPin(Camera cam,Team mine)
        {
            var c = player.Combatant;
            var map = MapInfo.I;
            if (!map || !MilkMatch.I || MilkMatch.I.ResultsOpen || c.Dead || !MilkCan.IsCarrying(c) || !map.JarOf(mine,out var jar))
            {
                if(returnPin.gameObject.activeSelf) returnPin.gameObject.SetActive(false);
                return false;
            }
            if(!returnPin.gameObject.activeSelf)
            {
                returnPin.gameObject.SetActive(true);
                returnBadge.sprite = MilkUi.S(mine==Team.Milk ? "btn_teal" : "btn_coral");
                returnIcon.sprite = mine==Team.Milk ? art.canWhite : art.canBrown;
            }
            Vector3 sp = cam.WorldToViewportPoint(jar+Vector3.up*3.6f);
            Vector2 size = canvasRect.rect.size;
            float bound = Mathf.Max(100,size.x*.5f-86);
            float x = sp.z>0f ? (sp.x-.5f)*size.x : (sp.x>.5f ? -bound : bound);
            float y = sp.z>0f ? Mathf.Clamp((sp.y-.5f)*size.y,55,size.y*.5f-166) : 55;
            returnPin.anchoredPosition = new Vector2(Mathf.Clamp(x,-bound,bound),y+3*Mathf.Sin(Time.time*4));
            int d = Mathf.RoundToInt(Vector3.Distance(c.transform.position,jar));
            returnDistance.SetText(x<=-bound ? "<  BASE  {0} m" : x>=bound ? "BASE  {0} m  >" : "BASE  {0} m", d);
            return true;
        }

        void UpdatePins()
        {
            var cam = player.cam.Cam;
            Team mine = player.Combatant.team;
            bool headingHome = UpdateReturnPin(cam,mine);
            foreach (var pair in pins)
                if (pair.Key == null || !MilkCan.All.Contains(pair.Key)) staleCans.Add(pair.Key);
            foreach (var key in staleCans)
            {
                if (pins[key].root != null) Destroy(pins[key].root.gameObject);
                pins.Remove(key);
            }
            staleCans.Clear();

            for (int i = 0; i < MilkCan.All.Count; i++)
            {
                MilkCan can = MilkCan.All[i];
                if (!pins.TryGetValue(can, out Pin pin))
                {
                    pin = new Pin();
                    pin.background = Img(canvasRect, "Marcador", art.pinLight, Color.white, CC, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(70f, 92f));
                    pin.root = pin.background.rectTransform;
                    pin.root.SetSiblingIndex(2);
                    pin.icon = Img(pin.root, "Lechera", art.canWhite, Color.white, TC, CC, new Vector2(0f, -33f), new Vector2(36f, 44f));
                    pin.icon.preserveAspect = true;
                    pins[can] = pin;
                }

                bool milk = can.team == Team.Milk;
                pin.icon.sprite = milk ? art.canWhite : art.canBrown;
                pin.background.sprite = can.team == mine ? art.pinLight : art.pinDark;

                Vector3 world = can.transform.position + Vector3.up * (can.Carried ? 1.9f : 1.25f);
                Vector3 sp = cam.WorldToScreenPoint(world);
                bool show = !can.Hidden && sp.z > 0.1f && (!headingHome || (can.Carried && can.team != mine));
                if (pin.root.gameObject.activeSelf != show) pin.root.gameObject.SetActive(show);
                if (!show) continue;

                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
                pin.root.anchoredPosition = local;
                float d = Vector3.Distance(cam.transform.position, world);
                float scale = Mathf.Lerp(1.05f, 0.26f, Mathf.InverseLerp(5f, 42f, d));
                pin.root.localScale = new Vector3(scale, scale, 1f);
                float alpha = can.team == mine ? 0.95f : 0.72f;
                pin.background.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        void UpdatePlates()
        {
            var cam = player.cam.Cam;
            foreach (var pair in plates)
                if (pair.Key == null || !Combatant.All.Contains(pair.Key)) stalePlates.Add(pair.Key);
            foreach (var key in stalePlates)
            {
                if (plates[key].root != null) Destroy(plates[key].root.gameObject);
                plates.Remove(key);
            }
            stalePlates.Clear();
            for (int i = Combatant.All.Count - 1; i >= 0; i--)
            {
                var c = Combatant.All[i];
                if (c == player.Combatant) continue;
                if (!plates.TryGetValue(c, out Plate plate))
                {
                    plate = BuildPlate(c);
                    plates[c] = plate;
                }

                bool body = c.HasBody;
                bool show = !c.Dead || body;
                // Camuflado (Invisible): su cartel no aparece para los rivales
                if (c.Cloaked && !Combatant.Allies(c, player.Combatant)) show = false;
                Vector3 world = c.transform.position + Vector3.up * (body ? 0.95f : c.PlateHeight);
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0.1f) show = false;
                // El caracol siempre se ve, como objetivo del modo
                Vector3 seeAt = body ? c.transform.position + Vector3.up * 0.45f : c.HeadPoint;
                // Radar del Explorador: los rivales vivos se ven a través de las paredes
                bool radar = Time.time < AbilityController.RadarUntil && !c.Dead && !Combatant.Allies(c, player.Combatant);
                if (show && !c.objective && !radar && !Combatant.Allies(c, player.Combatant) && SmokeCloud.Blocks(cam.transform.position, seeAt)) show = false;
                // v3.7: se mira desde la cabeza de tu osito (no desde la cámara), así una vaca, un árbol o una caja
                // tapan el nombre aunque sean de los que se transparentan cuando la cámara pasa cerca
                if (show && !c.objective && !radar)
                {
                    Vector3 eye = player.Combatant != null && !player.Combatant.Dead ? player.Combatant.HeadPoint : cam.transform.position;
                    if (Physics.Linecast(eye, seeAt, out RaycastHit hit, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore)
                        && (hit.collider.GetComponentInParent<FadeBlock>() == null || Vector3.Distance(hit.point, eye) > 1.2f))
                        show = false;
                }

                // Los nombres solo se leen de cerca: los aliados hasta PlateAllyRange y los rivales hasta PlateEnemyRange,
                // con un desvanecido en los últimos metros (de lejos hay que reconocer al rival por su color)
                float alpha = 1f;
                if (show && !c.objective && !radar)
                {
                    float range = Combatant.Allies(c, player.Combatant) ? PlateAllyRange : PlateEnemyRange;
                    float dist = Vector3.Distance(cam.transform.position, seeAt);
                    alpha = Mathf.Clamp01((range - dist) / PlateFade);
                    if (alpha <= 0f) show = false;
                }

                if (plate.group.gameObject.activeSelf != show) plate.group.gameObject.SetActive(show);
                if (!show) continue;
                plate.group.alpha = alpha;

                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
                plate.root.anchoredPosition = local;
                float scale = Mathf.Clamp(11f / Mathf.Max(sp.z, 1f), c.objective ? 0.62f : 0.4f, 1.15f);
                bool calling = !body && Time.time < c.CallUntil && Combatant.Allies(c,player.Combatant);
            if (calling) scale *= 1.18f+.075f*Mathf.Sin(Time.time*9);
            plate.root.localScale = new Vector3(scale, scale, 1f);
                plate.fill.sizeDelta = new Vector2(78f * Mathf.Clamp01(body ? c.BodyHp01 : c.Hp / c.MaxHp), 8f);
                // Vida por equipo: Leche blanca, Chocolate color chocolate (para distinguirlos de lejos)
                var hpCol = c.team == Team.Choco ? (Color)HpChoco : (Color)HpMilk;
                if (plate.fillImage.color != hpCol) plate.fillImage.color = hpCol;
                if (plate.bodyIcon.enabled != body) plate.bodyIcon.enabled = body;
                int flag = c.objective ? 0 : c.Flag;
                if (flag != plate.flagShown)
                {
                    plate.flagShown = flag;
                    MilkFlags.Draw(plate.flag, flag);
                    plate.flag.parent.gameObject.SetActive(flag > 0 && flag < MilkFlags.Count);
                }
                // Color por equipo: Leche en blanco, Chocolate en café (con borde claro para que se lea)
                int nameColor = calling ? 3 : c.objective ? 2 : c.team == Team.Choco ? 1 : 0;
                if (nameColor != plate.colorShown)
                {
                    plate.colorShown = nameColor;
                    plate.name.color = calling ? new Color32(255,207,62,255) : nameColor == 1 ? ChocoName : Color.white;
                    plate.name.outlineWidth = 0.22f;
                    plate.name.outlineColor = nameColor == 1 ? new Color32(0xFF, 0xF1, 0xDC, 255) : new Color32(0x3A, 0x22, 0x14, 255);
                }
                int badge = body || c.objective ? -1 : c.Badge;
                if (badge != plate.badgeShown)
                {
                    plate.badgeShown = badge;
                    plate.badge.gameObject.SetActive(badge >= 0 && badge < MilkAchievements.All.Length);
                    if (badge >= 0 && badge < MilkAchievements.All.Length) plate.badgeIcon.sprite = MilkUi.S("i_" + MilkMenu.MedalIcon(MilkAchievements.All[badge].id));
                }
                if (plate.classIcon.enabled == body) plate.classIcon.enabled = !body;
                if (body)
                {
                    bool ally = Combatant.Allies(c, player.Combatant);
                    Sprite icon = ally ? art.iconBodyAlly : art.iconBodyEnemy;
                    if (plate.bodyIcon.sprite != icon) plate.bodyIcon.sprite = icon;
                }
            }
        }

        Plate BuildPlate(Combatant c)
        {
            var p = new Plate();
            p.root = Rect(canvasRect, "Nombre " + c.displayName, CC, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(170f, 44f));
            p.root.SetSiblingIndex(2);
            p.group = p.root.gameObject.AddComponent<CanvasGroup>();
            p.group.blocksRaycasts = false;
            p.group.interactable = false;
            p.name = Txt(p.root, "Texto", c.displayName, false, 20f, Color.white, TextAlignmentOptions.Bottom, TC, TC, new Vector2(4f, 0f), new Vector2(160f, 26f));
            var bar = Img(p.root, "Barra", null, new Color32(0x2A, 0x18, 0x10, 215), TC, TC, new Vector2(4f, -28f), new Vector2(82f, 12f));
            p.fillImage = Img(bar.transform, "Vida", null, c.team == Team.Choco ? (Color)HpChoco : (Color)HpMilk, TL, TL, new Vector2(2f, -2f), new Vector2(78f, 8f));
            p.fill = p.fillImage.rectTransform;
            p.classIcon = Img(p.root, "Clase", art.classDiamond, Color.white, TC, CC, new Vector2(-50f, -33f), new Vector2(24f, 24f));
            p.bodyIcon = Img(p.root, "Cuerpo", art.iconBodyAlly, Color.white, TC, CC, new Vector2(-54f, -32f), new Vector2(30f, 30f));
            p.bodyIcon.preserveAspect = true;
            p.bodyIcon.enabled = false;
            // Insignia: la medalla que eligió en su perfil
            p.badge = Img(p.root, "Insignia", MilkUi.S("dot"), new Color32(0xE0, 0xA2, 0x2E, 255), TC, CC, new Vector2(56f, -33f), new Vector2(24f, 24f));
            p.badgeIcon = Img(p.badge.transform, "Ícono", null, Color.white, CC, CC, Vector2.zero, new Vector2(15f, 15f));
            p.badgeIcon.preserveAspect = true;
            p.badge.gameObject.SetActive(false);
            // Bandera a la izquierda del nombre
            var frame = Img(p.root, "Marco bandera", null, new Color(0.17f, 0.1f, 0.08f, 0.9f), TC, CC, new Vector2(-70f, -12f), new Vector2(26f, 18f));
            p.flag = Img(frame.transform, "Bandera", null, Color.white, CC, CC, Vector2.zero, new Vector2(22f, 14f)).rectTransform;
            Object.Destroy(p.flag.GetComponent<Image>());
            frame.gameObject.SetActive(false);
            return p;
        }

        void UpdateGhosts(float dt)
        {
            var cam = player.cam.Cam;
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var g = ghosts[i];
                g.age += dt;
                if (g.age > 2.7f)
                {
                    Destroy(g.rect.gameObject);
                    ghosts.RemoveAt(i);
                    continue;
                }
                Vector3 world = g.world + Vector3.up * (0.1f + g.age * 1.15f);
                Vector3 sp = cam.WorldToScreenPoint(world);
                bool show = sp.z > 0.1f;
                g.text.enabled = show;
                if (!show) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
                g.rect.anchoredPosition = local;
                var c = g.text.color;
                c.a = Mathf.Clamp01((2.7f - g.age) / 0.8f);
                g.text.color = c;
            }
        }

        void UpdateMessages(float dt)
        {
            AnimateKill(dt);
            if (noticeUntil > 0f && Time.time >= noticeUntil)
            {
                noticeUntil = -1f;
                noticeText.text = "";
            }
            if (bannerUntil > 0f && Time.time >= bannerUntil)
            {
                bannerUntil = -1f;
                bannerText.text = "";
            }
            if (helpAutoHide > 0f && Time.time >= helpAutoHide)
            {
                helpAutoHide = -1f;
                helpRoot.SetActive(false);
            }

            fpsFrames++;
            fpsTimer += dt;
            if (fpsTimer >= 0.5f)
            {
                fpsText.SetText("{0} FPS", Mathf.RoundToInt(fpsFrames / fpsTimer));
                fpsFrames = 0;
                fpsTimer = 0f;
            }
        }
    }
}
