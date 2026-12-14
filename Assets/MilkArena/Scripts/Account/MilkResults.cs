using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MilkArena
{
    /// <summary>
    /// Pantalla de resultados al terminar la ronda, como la lámina U09 de la biblia:
    /// cinta con VICTORIA / DERROTA / EMPATE, podio del equipo ganador con el MVP al centro, lista del otro
    /// equipo a la derecha, números de la ronda y la recompensa con la barra de nivel.
    /// El premio se calcula en tu PC y se guarda en tu cuenta.
    /// </summary>
    public class MilkResults : MonoBehaviour
    {
        static MilkResults instance;

        static readonly Color Cream = new Color32(0xFF, 0xF4, 0xE2, 255);
        static readonly Color CreamDark = new Color32(0xF1, 0xDE, 0xC2, 255);
        static readonly Color Brown = new Color32(0x6B, 0x44, 0x30, 255);
        static readonly Color BrownText = new Color32(0x5A, 0x38, 0x26, 255);
        static readonly Color Teal = new Color32(0x2B, 0xA6, 0xA0, 255);
        static readonly Color Gold = new Color32(0xF2, 0xB8, 0x3A, 255);
        static readonly Color Lose = new Color32(0xB8, 0x5A, 0x48, 255);
        static readonly Color ChocoTint = new Color(0.62f, 0.44f, 0.34f, 1f);

        const int Slots = 5;

        GameObject root;
        Image ribbon;
        TextMeshProUGUI title, subtitle, countdown;
        readonly Image[] podIcon = new Image[Slots];
        readonly Image[] podBase = new Image[Slots];
        readonly TextMeshProUGUI[] podName = new TextMeshProUGUI[Slots];
        readonly TextMeshProUGUI[] podKills = new TextMeshProUGUI[Slots];
        readonly GameObject[] podSlot = new GameObject[Slots];
        GameObject mvpBadge;
        TextMeshProUGUI rivalHeader;
        readonly GameObject[] rivalRow = new GameObject[Slots];
        readonly Image[] rivalIcon = new Image[Slots];
        readonly TextMeshProUGUI[] rivalText = new TextMeshProUGUI[Slots];
        readonly TextMeshProUGUI[] statValue = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] statLabel = new TextMeshProUGUI[3];
        TextMeshProUGUI gold, xp, level, xpText, detail;
        Image xpFill;
        GameObject levelBox, barBox;
        float hideAt, revealAt;
        public static void ClearRound()
        {
            if (!instance) return;
            instance.StopAllCoroutines();
            if (instance.root) instance.root.SetActive(false);
        }

        public static MatchReward Last { get; private set; }

        public static void OnRoundEnd(byte winner)
        {
            if (MilkGame.Instance == null) return;
            if (instance == null)
            {
                var go = new GameObject("Resultados");
                instance = go.AddComponent<MilkResults>();
                instance.Build();
            }
            instance.StopAllCoroutines();
            Celebrate(winner);
            instance.StartCoroutine(instance.ShowLater(winner));
        }

        IEnumerator ShowLater(byte winner)
        {
            // Los números de la red llegan en el mismo cuadro o el siguiente que el aviso de fin
            yield return new WaitForSecondsRealtime(0.6f);
            var me = MilkGame.Player != null ? MilkGame.Player.GetComponent<Combatant>() : null;
            if (me == null) yield break;

            var players = new List<Combatant>();
            foreach (var c in Combatant.All)
                if (c != null && !c.objective) players.Add(c);
            bool shared = winner == MilkMatch.FreeForAllDraw;
            bool ffa = winner == MilkMatch.FreeForAllEnd || shared;
            if (ffa) players.Sort((a, b) => b.netKills.Value != a.netKills.Value ? b.netKills.Value.CompareTo(a.netKills.Value) : b.netScore.Value.CompareTo(a.netScore.Value));
            else players.Sort((a, b) => b.netScore.Value != a.netScore.Value ? b.netScore.Value.CompareTo(a.netScore.Value) : b.netKills.Value.CompareTo(a.netKills.Value));

            bool leading = ffa && players.Count > 0 && me.netKills.Value == players[0].netKills.Value;
            var r = new MatchReward
            {
                place = ffa ? 1 + players.FindAll(c => c.netKills.Value > me.netKills.Value).Count : players.IndexOf(me) + 1,
                players = players.Count,
                score = me.netScore.Value,
                kills = me.netKills.Value,
                deaths = me.netDeaths.Value,
                result = ffa ? (leading ? (shared ? 0 : 1) : -1) : winner == 2 ? 0 : winner == (byte)me.team ? 1 : -1,
            };
            bool practice = MilkNetwork.I != null && MilkNetwork.I.IsPractice;
            r = MilkAccount.Grant(r, practice, me.netDelivered.Value);
            if (!practice)
            {
                MilkAchievements.RecordMatch(MilkGame.LoadedMap, me.Hero);
                MilkAchievements.Check();
            }
            Last = r;
            Debug.Log("[PRUEBA] resultados lugar=" + r.place + "/" + r.players + " puntos=" + r.score + " oro=" + r.gold + " exp=" + r.xp);

            // ---- Cinta: el podio es del equipo que ganó (en empate, el tuyo)
            Team podTeam = winner == 2 || ffa ? me.team : (Team)winner;
            Team rivalTeam = podTeam == Team.Milk ? Team.Choco : Team.Milk;
            title.text = r.result > 0 ? "VICTORIA" : r.result == 0 ? "EMPATE" : "DERROTA";
            if (r.result > 0) Sfx.PlayOr("Win", Sfx.Id.Deliver, 0.8f);
            else if (r.result == 0) Sfx.Play2D(Sfx.Id.Pickup, .5f);
            else Sfx.PlayOr("Lose", Sfx.Id.Hurt, 0.7f);
            ribbon.color = r.result > 0 ? Brown : r.result == 0 ? new Color32(0x7A, 0x6A, 0x5E, 255) : Lose;
            subtitle.text = ffa ? "Todos contra todos" : TeamName(podTeam);

            // ---- Podio: el MVP al centro, luego a los lados
            // En todos contra todos el podio son los cinco con más bajas y a la derecha va el resto
            var pod = ffa ? players.GetRange(0, Mathf.Min(Slots, players.Count)) : players.FindAll(c => c.team == podTeam);
            int[] order = { 2, 1, 3, 0, 4 };
            for (int s = 0; s < Slots; s++) podSlot[s].SetActive(false);
            for (int i = 0; i < pod.Count && i < Slots; i++)
            {
                int s = order[i];
                var c = pod[i];
                podSlot[s].SetActive(true);
                SetHeroIcon(podIcon[s], c);
                podName[s].text = Short(c.displayName, 12) + (c == me ? " (tú)" : "");
                podKills[s].text = !ffa && c.netDelivered.Value > 0
                    ? "Entregas: " + c.netDelivered.Value
                    : !ffa && c.netScore.Value > 0 ? c.netScore.Value + " pts" : "Bajas: " + c.netKills.Value;
                podBase[s].color = i == 0 ? Gold : Cream;
            }
            mvpBadge.SetActive(!shared && pod.Count > 0 && pod[0].netScore.Value > 0);

            // ---- El otro equipo, a la derecha
            var rivals = ffa ? players.GetRange(Mathf.Min(Slots, players.Count), players.Count - Mathf.Min(Slots, players.Count)) : players.FindAll(c => c.team == rivalTeam);
            rivalHeader.text = ffa ? "Los demás" : TeamName(rivalTeam);
            for (int i = 0; i < Slots; i++)
            {
                bool on = i < rivals.Count;
                rivalRow[i].SetActive(on);
                if (!on) continue;
                SetHeroIcon(rivalIcon[i], rivals[i]);
                rivalText[i].text = "<b>" + Short(rivals[i].displayName, 12) + "</b>\n<size=80%>Bajas: " + rivals[i].netKills.Value + "</size>";
            }

            // ---- Números de la ronda
            var match = MilkMatch.I;
            int mine = 0, theirs = 0;
            if (match != null)
            {
                mine = me.team == Team.Milk ? match.milkScore.Value : match.chocoScore.Value;
                theirs = me.team == Team.Milk ? match.chocoScore.Value : match.milkScore.Value;
            }
            statLabel[0].text = "MARCADOR";
            statValue[0].text = mine + " - " + theirs;
            if (ffa)
            {
                statLabel[0].text = "TUS BAJAS";
                statValue[0].text = me.netKills.Value + " / " + MilkMatch.FreeForAllWinKills;
            }
            statLabel[1].text = "TU LUGAR";
            statValue[1].text = r.place + " / " + r.players;
            bool farm = !ffa && match && match.Mode == GameMode.CaptureMilk;
            statLabel[2].text = ffa ? "MUERTES" : farm ? "TUS ENTREGAS" : "TUS PUNTOS";
            statValue[2].text = (ffa ? me.netDeaths.Value : farm ? me.netDelivered.Value : me.netScore.Value).ToString();

            // ---- Recompensa y nivel
            var p = MilkAccount.Profile;
            if (practice || p == null)
            {
                gold.text = practice ? "Práctica" : "";
                xp.text = practice ? "sin premio" : "";
                level.text = "";
                xpText.text = "";
                xpFill.fillAmount = 0f;
                detail.text = "";
                levelBox.SetActive(false);
                barBox.SetActive(false);
            }
            else
            {
                levelBox.SetActive(true);
                barBox.SetActive(true);
                gold.text = "+" + r.gold + " oro";
                xp.text = "+" + r.xp + " EXP" + (r.diamonds > 0 ? "   +" + r.diamonds + " diam." : "");
                level.text = p.level.ToString();
                int need = MilkEconomy.XpToNext(p.level);
                xpText.text = p.xp + " / " + need + " EXP";
                xpFill.fillAmount = need > 0 ? Mathf.Clamp01((float)p.xp / need) : 0f;
                detail.text = r.levelsUp > 0 ? "¡Subiste al nivel " + p.level + "!" : r.breakdown ?? "";
            }
            revealAt = Time.unscaledTime;
            hideAt = revealAt + 5.4f;
            // Solo el podio durante el recuento; no dibujar el rótulo de victoria debajo.
            MilkGame.Instance.hud.SetVisible(false);
            root.SetActive(true);
            Update();
        }

        /// <summary>Los ganadores saltan y saludan; los que perdieron se ponen tristes. En empate, nadie.</summary>
        static void Celebrate(byte winner)
        {
            if (winner > 1) return;
            float until = Time.time + 6f;
            foreach (var c in Combatant.All)
            {
                if (c == null || c.objective) continue;
                var rig = c.GetComponentInChildren<ChibiRig>();
                if (rig == null) continue;
                if ((byte)c.team == winner) rig.celebrateUntil = until;
                else rig.sadUntil = until;
            }
        }

        static string TeamName(Team t) => t == Team.Milk ? "EQUIPO LECHE" : "EQUIPO CHOCOLATE";

        static string Short(string name, int max)
        {
            name = (name ?? "").Replace(" (bot)", "");
            return name.Length > max ? name.Substring(0, max) : name;
        }

        static void SetHeroIcon(Image img, Combatant c)
        {
            var icons = c.team==Team.Choco ? MilkArt.I.CocoaPortraits : MilkArt.I.Portraits;
            int h = (int)c.Hero;
            img.sprite = icons != null && h >= 0 && h < icons.Length ? icons[h] : null;
            img.enabled = img.sprite != null;
            // Los íconos son de la versión Leche: al equipo Chocolate se le da su tono cacao
            img.color = c.team == Team.Choco && icons==MilkArt.I.Portraits ? ChocoTint : Color.white;
        }

        void Update()
        {
            if (root == null || !root.activeSelf) return;
            float left = hideAt - Time.unscaledTime;
            if (left <= 0f)
            {
                root.SetActive(false);
                if (MilkGame.Instance && MilkGame.Player) MilkGame.Instance.hud.SetVisible(true);
                return;
            }
            float age = Time.unscaledTime-revealAt;
            for (int i=0;i<Slots;i++)
            {
                if(podSlot[i].activeSelf)
                {
                    float t=Mathf.Clamp01((age-.076f*Mathf.Abs(i-2))/.39f);
                    float s=1+2.56f*(t-1)*(t-1)*(t-1)+1.56f*(t-1)*(t-1);
                    podSlot[i].transform.localScale = Vector3.one * Mathf.Max(.001f,s);
                }
                if(rivalRow[i].activeSelf)
                    rivalRow[i].transform.localScale=Vector3.one*Mathf.SmoothStep(0f,1f,Mathf.Clamp01((age-.13f-.06f*i)/.24f));
            }
            float pulse=Mathf.Clamp01((age-.38f)/.38f);
            mvpBadge.transform.localScale=Vector3.one*(1f+.15f*Mathf.Sin(pulse*Mathf.PI));
            countdown.SetText("La siguiente ronda empieza en {0}",Mathf.CeilToInt(left));
        }

        // ------------------------------------------------------------ armado de la pantalla

        void Build()
        {
            var canvasGo = new GameObject("Resultados", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1234f, 588f);
            scaler.matchWidthOrHeight = 1f;

            // Fondo: velo cálido sobre todo el juego
            var veil = Box(canvasGo.transform, Vector2.zero, new Vector2(4000f, 4000f), new Color(0.3f, 0.19f, 0.12f, 0.78f), false);
            root = veil;

            // ---- Cinta con el resultado y el equipo
            ribbon = Box(veil.transform, new Vector2(-110f, 238f), new Vector2(460f, 66f), Brown).GetComponent<Image>();
            Box(veil.transform, new Vector2(-110f, 238f), new Vector2(480f, 14f), Teal).transform.SetSiblingIndex(ribbon.transform.GetSiblingIndex());
            title = Text(ribbon.transform, 48f, true, Vector2.zero, new Vector2(460f, 66f), Cream);
            var pill = Box(veil.transform, new Vector2(-110f, 196f), new Vector2(250f, 30f), Cream);
            subtitle = Text(pill.transform, 19f, true, Vector2.zero, new Vector2(250f, 30f), BrownText, false);

            // ---- Podio (5 lugares)
            float[] xs = { -410f, -260f, -110f, 40f, 190f };
            for (int s = 0; s < Slots; s++)
            {
                bool center = s == 2;
                var slot = new GameObject("Lugar", typeof(RectTransform));
                slot.transform.SetParent(veil.transform, false);
                slot.GetComponent<RectTransform>().anchoredPosition = new Vector2(xs[s], 0f);
                podSlot[s] = slot;
                float baseY = center ? 8f : -6f;
                podBase[s] = Box(slot.transform, new Vector2(0f, baseY), new Vector2(142f, center ? 58f : 46f), Cream).GetComponent<Image>();
                var iconGo = new GameObject("Héroe", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(slot.transform, false);
                var ir = iconGo.GetComponent<RectTransform>();
                float size = center ? 140f : 112f;
                ir.sizeDelta = new Vector2(size, size);
                ir.anchoredPosition = new Vector2(0f, baseY + 22f + size * 0.5f);
                podIcon[s] = iconGo.GetComponent<Image>();
                podIcon[s].preserveAspect = true;
                podIcon[s].raycastTarget = false;
                var tag = Box(slot.transform, new Vector2(0f, baseY + 6f), new Vector2(134f, 24f), Brown);
                podName[s] = Text(tag.transform, 15f, true, Vector2.zero, new Vector2(134f, 24f), Cream, false);
                podKills[s] = Text(slot.transform, 15f, true, new Vector2(0f, baseY - 16f), new Vector2(146f, 22f), BrownText, false);
                if (center)
                {
                    mvpBadge = Box(slot.transform, new Vector2(0f, baseY + 36f), new Vector2(110f, 28f), Gold);
                    Text(mvpBadge.transform, 18f, true, Vector2.zero, new Vector2(110f, 28f), Cream).text = "MVP";
                }
            }

            // ---- Números de la ronda y recompensa
            var stats = Box(veil.transform, new Vector2(-110f, -128f), new Vector2(640f, 140f), Cream);
            for (int i = 0; i < 3; i++)
            {
                float x = -212f + i * 212f;
                statLabel[i] = Text(stats.transform, 16f, true, new Vector2(x, 46f), new Vector2(204f, 22f), BrownText, false);
                statValue[i] = Text(stats.transform, 34f, true, new Vector2(x, 14f), new Vector2(204f, 40f), Teal, false);
                if (i > 0) Box(stats.transform, new Vector2(x - 106f, 30f), new Vector2(3f, 56f), CreamDark);
            }
            Box(stats.transform, new Vector2(0f, -10f), new Vector2(600f, 3f), CreamDark);
            var tagReward = Box(stats.transform, new Vector2(-248f, -40f), new Vector2(118f, 30f), Brown);
            Text(tagReward.transform, 16f, true, Vector2.zero, new Vector2(118f, 30f), Cream).text = "RECOMPENSA";
            gold = Text(stats.transform, 21f, true, new Vector2(-124f, -40f), new Vector2(120f, 30f), new Color32(0xC8, 0x8A, 0x10, 255), false);
            xp = Text(stats.transform, 21f, true, new Vector2(2f, -40f), new Vector2(130f, 30f), Teal, false);
            var lvl = Box(stats.transform, new Vector2(98f, -40f), new Vector2(46f, 30f), Brown);
            levelBox = lvl;
            level = Text(lvl.transform, 20f, true, Vector2.zero, new Vector2(46f, 30f), Cream);
            var barBack = Box(stats.transform, new Vector2(214f, -40f), new Vector2(170f, 22f), Brown);
            barBox = barBack;
            var fillGo = new GameObject("Barra", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBack.transform, false);
            var fr = fillGo.GetComponent<RectTransform>();
            fr.sizeDelta = new Vector2(164f, 16f);
            xpFill = fillGo.GetComponent<Image>();
            xpFill.sprite = MilkArt.I.panel;
            xpFill.type = Image.Type.Filled;
            xpFill.fillMethod = Image.FillMethod.Horizontal;
            xpFill.color = Teal;
            xpFill.raycastTarget = false;
            xpText = Text(barBack.transform, 13f, true, Vector2.zero, new Vector2(170f, 22f), Cream);
            detail = Text(stats.transform, 13f, false, new Vector2(0f, -62f), new Vector2(600f, 18f), BrownText, false);

            // ---- El otro equipo
            var side = Box(veil.transform, new Vector2(386f, 40f), new Vector2(232f, 380f), Cream);
            var head = Box(side.transform, new Vector2(0f, 168f), new Vector2(222f, 36f), Brown);
            rivalHeader = Text(head.transform, 17f, true, Vector2.zero, new Vector2(222f, 36f), Cream);
            for (int i = 0; i < Slots; i++)
            {
                var row = Box(side.transform, new Vector2(0f, 112f - i * 64f), new Vector2(214f, 58f), CreamDark);
                rivalRow[i] = row;
                var ic = new GameObject("Héroe", typeof(RectTransform), typeof(Image));
                ic.transform.SetParent(row.transform, false);
                var icr = ic.GetComponent<RectTransform>();
                icr.sizeDelta = new Vector2(52f, 52f);
                icr.anchoredPosition = new Vector2(-80f, 0f);
                rivalIcon[i] = ic.GetComponent<Image>();
                rivalIcon[i].preserveAspect = true;
                rivalIcon[i].raycastTarget = false;
                rivalText[i] = Text(row.transform, 16f, false, new Vector2(28f, 0f), new Vector2(150f, 52f), BrownText, false);
                rivalText[i].alignment = TextAlignmentOptions.MidlineLeft;
            }

            countdown = Text(veil.transform, 18f, true, new Vector2(-110f, -222f), new Vector2(600f, 28f), Cream);
            root.SetActive(false);
        }

        GameObject Box(Transform parent, Vector2 pos, Vector2 size, Color color, bool sliced = true)
        {
            var go = new GameObject("Caja", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.sizeDelta = size;
            r.anchoredPosition = pos;
            var img = go.GetComponent<Image>();
            if (sliced)
            {
                img.sprite = MilkArt.I.panel;
                img.type = Image.Type.Sliced;
            }
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        TextMeshProUGUI Text(Transform parent, float size, bool bold, Vector2 pos, Vector2 box, Color color, bool outline = true)
        {
            var art = MilkArt.I;
            var go = new GameObject("Texto", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.sizeDelta = box;
            r.anchoredPosition = pos;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = bold ? art.fontBold : art.fontPlain;
            if (outline) t.fontSharedMaterial = bold ? art.fontBoldOutline : art.fontPlainOutline;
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
