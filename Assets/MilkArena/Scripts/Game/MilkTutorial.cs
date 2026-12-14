using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MilkArena
{
    /// <summary>
    /// Partida de enseñanza (etapa H): práctica en la Granja con el muñeco y una tarjeta arriba que va paso a paso
    /// (moverse, saltar, mirar, disparar, apuntar, recargar, habilidad, granada y cambiar de arma).
    /// Cada paso se cumple al hacerlo de verdad. Al terminar se marca <c>tutorialDone</c> en tu cuenta.
    /// </summary>
    public class MilkTutorial : MonoBehaviour
    {
        const string DoneKey = "milk.tutorialDone";

        static MilkTutorial instance;

        /// <summary>Verdadero si ya hiciste la enseñanza (en tu cuenta o en esta PC).</summary>
        public static bool Done =>
            PlayerPrefs.GetInt(DoneKey, 0) == 1 || (MilkAccount.Profile != null && MilkAccount.Profile.tutorialDone);

        public static bool Running => instance != null;

        struct Step
        {
            public string title, text;
            public Step(string title, string text) { this.title = title; this.text = text; }
        }

        static readonly Step[] Steps =
        {
            new Step("Muévete", "Camina con <b>W A S D</b>"),
            new Step("Salta", "Pulsa <b>ESPACIO</b> para saltar"),
            new Step("Mira alrededor", "Mueve el <b>ratón</b> para girar la cámara"),
            new Step("Dispara", "Mantén <b>CLIC IZQUIERDO</b> para disparar al muñeco"),
            new Step("Apunta", "Mantén <b>CLIC DERECHO</b> para apuntar con más precisión"),
            new Step("Recarga", "Pulsa <b>R</b> para recargar"),
            new Step("Habilidad", "Pulsa <b>Q</b> para usar la habilidad de tu héroe"),
            new Step("Granada", "Pulsa <b>G</b> para lanzar una granada"),
            new Step("Cambia de arma", "Pulsa <b>1</b> o <b>2</b> (o la rueda del ratón)"),
        };

        int step;
        float progress, doneAt = -1f, finishedAt = -1f;
        Vector3 lastPos;
        bool hasLastPos;
        float lastYaw;

        GameObject card;
        Image cardBg, bar;
        TextMeshProUGUI stepLabel, title, body;

        static readonly Color Cream = new Color32(0xFF, 0xF4, 0xE2, 245);
        static readonly Color Brown = new Color32(0x6B, 0x44, 0x30, 255);
        static readonly Color Teal = new Color32(0x2B, 0xA6, 0xA0, 255);
        static readonly Color Green = new Color32(0x4C, 0xB8, 0x5A, 255);

        /// <summary>Abre la Granja en práctica (sin bots, con el muñeco) y empieza la enseñanza.</summary>
        public static void Begin(string playerName)
        {
            if (MilkNetwork.I == null || MilkNetwork.I.Busy) return;
            if (instance == null) instance = new GameObject("Enseñanza").AddComponent<MilkTutorial>();
            MilkLoadout.Map = 0;
            MilkNetwork.WithBots = false;
            MilkNetwork.I.StartPractice(playerName);
        }

        void Start()
        {
            Build();
            card.SetActive(false);
            ShowStep();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            var p = MilkGame.Player;
            // Esperar a que cargue el mapa y aparezca tu osito
            if (p == null || p.WaitingForMap)
            {
                card.SetActive(false);
                // Si volviste al menú antes de terminar, se cancela
                if (startedPlaying && p == null) Destroy(gameObject);
                return;
            }
            startedPlaying = true;
            card.SetActive(!MilkInput.Blocked || finishedAt > 0f);

            if (finishedAt > 0f)
            {
                if (Time.unscaledTime - finishedAt > 7f) Destroy(gameObject);
                return;
            }
            if (doneAt > 0f)
            {
                // "¡Bien!" en verde un momento y luego el siguiente paso
                if (Time.unscaledTime - doneAt > 0.9f)
                {
                    doneAt = -1f;
                    step++;
                    progress = 0f;
                    if (step >= Steps.Length) Finish();
                    else ShowStep();
                }
                return;
            }
            if (MilkInput.Blocked) return;

            Track(p);
            bar.fillAmount = Mathf.Clamp01(progress);
            if (progress >= 1f) Complete();
        }

        bool startedPlaying;

        void Track(PlayerController p)
        {
            float dt = Time.deltaTime;
            switch (step)
            {
                case 0: // moverse 5 m
                {
                    Vector3 pos = p.transform.position;
                    if (hasLastPos)
                    {
                        Vector3 d = pos - lastPos;
                        d.y = 0f;
                        if (d.magnitude < 2f) progress += d.magnitude / 5f;
                    }
                    lastPos = pos;
                    hasLastPos = true;
                    break;
                }
                case 1:
                    if (!p.Grounded && p.Velocity.y > 1f) progress = 1f;
                    break;
                case 2: // girar 120°
                    progress += Mathf.Abs(Mathf.DeltaAngle(lastYaw, p.Yaw)) / 120f;
                    break;
                case 3:
                    if (Input.GetMouseButton(0)) progress += dt / 1.2f;
                    break;
                case 4:
                    if (Input.GetMouseButton(1)) progress += dt / 0.8f;
                    break;
                case 5:
                    if (Input.GetKeyDown(KeyCode.R)) progress = 1f;
                    break;
                case 6:
                    if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E)) progress = 1f;
                    break;
                case 7:
                    if (Input.GetKeyDown(KeyCode.G)) progress = 1f;
                    break;
                case 8:
                    if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Alpha2) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) progress = 1f;
                    break;
            }
            lastYaw = p.Yaw;
        }

        /// <summary>Para las pruebas automáticas: cumple el paso actual.</summary>
        public static void SkipStep()
        {
            if (instance != null && instance.doneAt < 0f && instance.finishedAt < 0f) instance.progress = 1f;
        }

        public static int CurrentStep => instance != null ? instance.step : -1;

        void Complete()
        {
            doneAt = Time.unscaledTime;
            bar.fillAmount = 1f;
            cardBg.color = Green;
            title.text = "¡Bien!";
            Sfx.Play2D(Sfx.Id.Swap, 0.8f);
        }

        void ShowStep()
        {
            var s = Steps[step];
            cardBg.color = Cream;
            stepLabel.text = "ENSEÑANZA · PASO " + (step + 1) + " DE " + Steps.Length;
            title.text = s.title;
            body.text = s.text;
            bar.fillAmount = 0f;
            hasLastPos = false;
            if (MilkGame.Player != null) lastYaw = MilkGame.Player.Yaw;
        }

        void Finish()
        {
            finishedAt = Time.unscaledTime;
            PlayerPrefs.SetInt(DoneKey, 1);
            if (MilkAccount.Profile != null && !MilkAccount.Profile.tutorialDone)
            {
                MilkAccount.Profile.tutorialDone = true;
                MilkAccount.Save();
            }
            MilkAchievements.Check();
            cardBg.color = Teal;
            stepLabel.text = "ENSEÑANZA COMPLETA";
            title.text = "¡Ya sabes jugar!";
            body.text = "Gana partidas para conseguir oro y desbloquear héroes y armas. Pulsa <b>ESC</b> para volver al menú.";
            bar.fillAmount = 1f;
            Sfx.Play2D(Sfx.Id.Kill, 0.9f);
            Debug.Log("[PRUEBA] enseñanza completa");
        }

        // ------------------------------------------------------------ tarjeta

        void Build()
        {
            var art = MilkArt.I;
            var canvasGo = new GameObject("Enseñanza", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1234f, 588f);
            scaler.matchWidthOrHeight = 1f;

            card = new GameObject("Tarjeta", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(canvasGo.transform, false);
            var r = card.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -96f);
            r.sizeDelta = new Vector2(430f, 104f);
            cardBg = card.GetComponent<Image>();
            cardBg.sprite = art.panel;
            cardBg.type = Image.Type.Sliced;
            cardBg.raycastTarget = false;

            stepLabel = Text(card.transform, 12f, true, new Vector2(0f, -14f), new Vector2(400f, 18f), Teal);
            title = Text(card.transform, 26f, true, new Vector2(0f, -38f), new Vector2(400f, 32f), Brown);
            body = Text(card.transform, 15f, false, new Vector2(0f, -68f), new Vector2(410f, 34f), Brown);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.verticalAlignment = VerticalAlignmentOptions.Middle;

            var back = new GameObject("Barra", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(card.transform, false);
            var br = back.GetComponent<RectTransform>();
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 1f);
            br.anchoredPosition = new Vector2(0f, -92f);
            br.sizeDelta = new Vector2(380f, 8f);
            var backImg = back.GetComponent<Image>();
            backImg.sprite = art.panel;
            backImg.type = Image.Type.Sliced;
            backImg.color = new Color32(0xE6, 0xD2, 0xB4, 255);
            backImg.raycastTarget = false;

            var fill = new GameObject("Avance", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(back.transform, false);
            var fr = fill.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = Vector2.one;
            fr.offsetMin = fr.offsetMax = Vector2.zero;
            bar = fill.GetComponent<Image>();
            bar.sprite = art.panel;
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.color = Teal;
            bar.raycastTarget = false;
        }

        static TextMeshProUGUI Text(Transform parent, float size, bool bold, Vector2 pos, Vector2 box, Color color)
        {
            var art = MilkArt.I;
            var go = new GameObject("Texto", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.sizeDelta = box;
            r.anchoredPosition = pos;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = bold ? art.fontBold : art.fontPlain;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
