using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MilkArena.MilkUi;

namespace MilkArena
{
    /// <summary>Página Ropa: cara, cuerpo, espalda, casco y peluca. La pieza elegida se prueba en el osito antes de comprarla.</summary>
    public partial class MilkMenu
    {
        WearSlot wearTab = WearSlot.Face;
        int viewWearItem;
        TextMeshProUGUI wearTitle, wearSlotLabel, wearDescription, wearPrice;
        Image wearPriceIcon;
        Button wearEquip;
        readonly GameObject[] wearStrips = new GameObject[MilkWear.Slots];
        readonly Image[] wearRowBg = new Image[MilkWear.Slots];
        readonly Image[] wearRowRing = new Image[MilkWear.Slots];
        readonly TextMeshProUGUI[] wearRowName = new TextMeshProUGUI[MilkWear.Slots];
        readonly List<(Image slot, GameObject locked, Image ring, GameObject check, TextMeshProUGUI price, Image priceIcon, WearSlot s, int item)> wearSlots
            = new List<(Image, GameObject, Image, GameObject, TextMeshProUGUI, Image, WearSlot, int)>();

        static readonly Color[] WearTints =
        {
            new Color32(0x3C, 0xC8, 0xBB, 255), new Color32(0xE9, 0x6A, 0x5A, 255), new Color32(0xE0, 0xA2, 0x2E, 255),
            new Color32(0x8E, 0x6C, 0xD8, 255), new Color32(0x6B, 0x3F, 0x2A, 255),
        };

        void BuildWearPage(Transform page)
        {
            Header(page, Page.Wear);

            Img(page, "pedestal", CC, new Vector2(-268f, -70f), new Vector2(300f, 121f));
            ShowcaseView(page, new Vector2(-268f, 26f), 400f);

            var title = Img(page, "panel_dark", CC, new Vector2(10f, 166f), new Vector2(300f, 68f));
            var tIcon = Img(title.transform, "dot", CC, new Vector2(-128f, 0f), new Vector2(78f, 78f), Cream);
            var tIn = Img(tIcon.transform, "dot", CC, Vector2.zero, new Vector2(66f, 66f), Gold);
            Icon(tIn.transform, "crown", Vector2.zero, 40f, Color.white);
            wearTitle = Text(title.transform, "", 30f, Cream, true, CC, new Vector2(30f, 2f), new Vector2(210f, 50f));
            wearTitle.enableAutoSizing = true;
            wearTitle.fontSizeMin = 16f;
            wearTitle.fontSizeMax = 30f;
            Sparkles(page, new Vector2(10f, 166f), 150f, Gold);

            var card = Panel(page, "panel", CC, new Vector2(30f, 46f), new Vector2(346f, 166f), false);
            wearSlotLabel = Pill(card.transform, "pill_cream", "", null, CC, new Vector2(0f, 68f), new Vector2(170f, 24f), Brown, 14f);
            wearDescription = Text(card.transform, "", 17f, Brown, false, CC, new Vector2(0f, 12f), new Vector2(310f, 80f));
            wearDescription.textWrappingMode = TextWrappingModes.Normal;
            var price = Img(card.transform, "pill_cream", CC, new Vector2(0f, -52f), new Vector2(170f, 36f));
            wearPriceIcon = Icon(price.transform, "coin", new Vector2(-58f, 1f), 30f, Color.white);
            wearPrice = Text(price.transform, "", 20f, Brown, true, CC, new Vector2(14f, 2f), new Vector2(120f, 30f));

            wearEquip = Button(page, "teal", "Poner", "check", CC, new Vector2(38f, -62f), new Vector2(232f, 60f), EquipViewWear, 28f);
            Sparkles(page, new Vector2(38f, -62f), 116f, new Color(1f, 0.96f, 0.86f, 0.95f));

            // Lo que llevas puesto: cada fila es una pestaña
            var vp = Panel(page, "panel", CC, new Vector2(330f, 52f), new Vector2(250f, 290f), false);
            Pill(vp.transform, "pill_cream", "Tu ropa", "star", CC, new Vector2(-40f, 138f), new Vector2(140f, 34f), Brown, 17f);
            for (int i = 0; i < MilkWear.Slots; i++)
            {
                var slot = (WearSlot)i;
                var row = Panel(vp.transform, "slot", CC, new Vector2(0f, 96f - i * 49f), new Vector2(226f, 44f), false);
                var b = row.gameObject.AddComponent<Button>();
                b.targetGraphic = row;
                b.onClick.AddListener(() => SetWearTab(slot));
                row.gameObject.AddComponent<MilkPress>();
                var dot = Img(row.transform, "dot", CC, new Vector2(-88f, 0f), new Vector2(34f, 34f), WearTints[i]);
                Icon(dot.transform, MilkWear.SlotIcons[i], Vector2.zero, 20f, Color.white);
                Text(row.transform, MilkWear.SlotNames[i], 12f, BrownSoft, false, CC, new Vector2(24f, 9f), new Vector2(150f, 14f), TextAlignmentOptions.Left);
                wearRowName[i] = Text(row.transform, "", 15f, Brown, true, CC, new Vector2(24f, -7f), new Vector2(150f, 20f), TextAlignmentOptions.Left);
                wearRowName[i].enableAutoSizing = true;
                wearRowName[i].fontSizeMin = 10f;
                wearRowName[i].fontSizeMax = 15f;
                wearRowRing[i] = Img(row.transform, "ring_teal", CC, Vector2.zero, new Vector2(240f, 56f));
                wearRowBg[i] = row;
            }

            wearSlots.Clear();
            for (int s = 0; s < MilkWear.Slots; s++)
            {
                var strip = Panel(page, "panel_glass", BC, new Vector2(0f, 104f), new Vector2(1019f, 186f), false);
                strip.name = "Ropa " + MilkWear.SlotNames[s];
                wearStrips[s] = strip.gameObject;
                var shown = new System.Collections.Generic.List<int>();
                for (int i = 0; i < MilkWear.Items[s].Length; i++) if (!MilkWear.Retired((WearSlot)s, i)) shown.Add(i);
                int n = shown.Count;
                float w = Mathf.Min(150f, (1019f - 24f - (n - 1) * 8f) / n);
                float total = n * w + (n - 1) * 8f;
                for (int k = 0; k < n; k++) BuildWearSlot(strip.transform, (WearSlot)s, shown[k], new Vector2(-total * 0.5f + w * 0.5f + k * (w + 8f), 2f), new Vector2(w, 160f));
            }
        }

        void BuildWearSlot(Transform strip, WearSlot s, int item, Vector2 pos, Vector2 size)
        {
            var it = MilkWear.Items[(int)s][item];
            var slot = Panel(strip, "slot", CC, pos, size);
            slot.name = "Pieza " + it.name;
            var b = slot.gameObject.AddComponent<Button>();
            b.targetGraphic = slot;
            b.onClick.AddListener(() => { viewWearItem = item; Sfx.Play2D(Sfx.Id.Swap, 0.4f); RefreshAll(); });
            slot.gameObject.AddComponent<MilkPress>();
            var dot = Img(slot.transform, "dot", CC, new Vector2(0f, 30f), new Vector2(70f, 70f), item == 0 ? new Color(0.78f, 0.71f, 0.65f) : WearTints[(int)s]);
            // Ropa v2: miniatura del modelo de Rodin (si la pieza no tiene, el ícono de la parte)
            int model = item > 0 ? MilkWear.ModelIndex(s, item) : -1;
            var art = MilkArt.I;
            Sprite thumb = model >= 0 && art.wearIcons != null && model < art.wearIcons.Length ? art.wearIcons[model] : null;
            if (thumb != null)
            {
                var pic = new GameObject("Miniatura", typeof(RectTransform), typeof(Image));
                pic.transform.SetParent(dot.transform, false);
                var prt = (RectTransform)pic.transform;
                prt.sizeDelta = new Vector2(Mathf.Min(96f, size.x - 6f), Mathf.Min(96f, size.x - 6f));
                var im = pic.GetComponent<Image>();
                im.sprite = thumb;
                im.preserveAspect = true;
                im.raycastTarget = false;
            }
            else Icon(dot.transform, item == 0 ? "bear" : MilkWear.SlotIcons[(int)s], Vector2.zero, 38f, Color.white);
            var nameTxt = Pill(slot.transform, "pill_dark", it.name, null, CC, new Vector2(0f, -58f), new Vector2(size.x - 12f, 28f), Cream, 14f);
            nameTxt.enableAutoSizing = true;
            nameTxt.fontSizeMin = 8f;
            nameTxt.fontSizeMax = 14f;
            var locked = Rect(slot.transform, "Candado", CC, new Vector2(0f, -24f), new Vector2(size.x, 30f)).gameObject;
            var price = Pill(locked.transform, "pill_cream", "0", it.gems > 0 ? "gem" : "coin", CC, Vector2.zero, new Vector2(Mathf.Min(110f, size.x - 14f), 24f), Brown, 13f);
            var lockIcon = Icon(dot.transform, "lock", new Vector2(24f, -24f), 22f, Color.white);
            lockIcon.transform.SetParent(locked.transform, true);
            var ring = Img(slot.transform, "ring_teal", CC, Vector2.zero, size + new Vector2(14f, 14f));
            var check = CheckBadge(slot.transform, new Vector2(size.x * 0.5f - 12f, size.y * 0.5f - 12f));
            wearSlots.Add((slot, locked, ring, check, price, null, s, item));
        }

        void SetWearTab(WearSlot s)
        {
            wearTab = s;
            viewWearItem = MilkWear.Pick(MilkLoadout.Wear, s);
            Sfx.Play2D(Sfx.Id.Swap, 0.5f);
            RefreshAll();
        }

        void RefreshWearPage()
        {
            if (wearTitle == null) return;
            uint worn = MilkLoadout.Wear;
            int tab = (int)wearTab;
            viewWearItem = Mathf.Clamp(viewWearItem, 0, MilkWear.Items[tab].Length - 1);
            var it = MilkWear.Items[tab][viewWearItem];
            wearTitle.text = it.name.ToUpperInvariant();
            wearSlotLabel.text = MilkWear.SlotNames[tab];
            wearDescription.text = it.description;
            bool owned = MilkAccount.Owns(wearTab, viewWearItem);
            bool equipped = MilkWear.Pick(worn, wearTab) == viewWearItem;
            wearPriceIcon.sprite = S(it.gems > 0 ? "gem" : "coin");
            wearPrice.text = owned ? (viewWearItem == 0 ? "—" : "Tuya") : (it.gems > 0 ? it.gems : it.gold).ToString("N0");
            SetStyle(wearEquip, owned ? (equipped ? "cream" : "teal") : "gold");
            SetLabel(wearEquip, owned ? (equipped ? "Puesta" : viewWearItem == 0 ? "Quitar" : "Poner") : "Comprar");
            var ic = wearEquip.transform.Find("Ícono");
            if (ic != null) ic.GetComponent<Image>().sprite = S(owned ? "i_check" : "i_lock");

            for (int i = 0; i < MilkWear.Slots; i++)
            {
                wearStrips[i].SetActive(i == tab);
                wearRowRing[i].gameObject.SetActive(i == tab);
                wearRowBg[i].color = i == tab ? new Color(0.86f, 1f, 0.97f) : Color.white;
                wearRowName[i].text = MilkWear.Items[i][MilkWear.Pick(worn, (WearSlot)i)].name;
            }
            foreach (var w in wearSlots)
            {
                if ((int)w.s != tab) continue;
                var item = MilkWear.Items[(int)w.s][w.item];
                bool own = MilkAccount.Owns(w.s, w.item);
                w.slot.sprite = S(own ? "slot" : "slot_locked");
                w.locked.SetActive(!own);
                w.price.text = (item.gems > 0 ? item.gems : item.gold).ToString();
                w.ring.gameObject.SetActive(w.item == viewWearItem);
                w.check.SetActive(own && MilkWear.Pick(worn, w.s) == w.item);
            }
        }

        void EquipViewWear()
        {
            var s = wearTab;
            int item = viewWearItem;
            if (MilkAccount.Owns(s, item))
            {
                MilkLoadout.SetWear(s, item);
                Sfx.Play2D(Sfx.Id.Pickup, 0.6f);
                RefreshAll();
                return;
            }
            var it = MilkWear.Items[(int)s][item];
            AskBuy("¿Comprar <b>" + it.name + "</b>?", it.description, it.gems > 0 ? it.gems : it.gold,
                () => MilkAccount.Buy(s, item), () => MilkLoadout.SetWear(s, item), it.gems > 0);
        }

        // ------------------------------------------------------------ bandera y color del nombre (perfil)

        TextMeshProUGUI profFlagLabel, profColorLabel;
        RectTransform profFlag;

        void BuildStyleButtons(Transform card)
        {
            var fb = Button(card, "cream", "", null, CC, new Vector2(100f, -6f), new Vector2(150f, 40f), () => { MilkLoadout.Flag++; RefreshAll(); RefreshProfilePage(); }, 14f);
            var frame = Img(fb.transform, "dot", CC, new Vector2(-50f, 0f), new Vector2(1f, 1f), new Color(0.17f, 0.1f, 0.08f, 0.9f));
            frame.sprite = null;
            frame.rectTransform.sizeDelta = new Vector2(34f, 24f);
            profFlag = Rect(frame.transform, "Bandera", CC, Vector2.zero, new Vector2(30f, 20f));
            profFlagLabel = Text(fb.transform, "", 14f, Brown, true, CC, new Vector2(18f, 1f), new Vector2(96f, 30f));
            profFlagLabel.enableAutoSizing = true;
            profFlagLabel.fontSizeMin = 9f;
            profFlagLabel.fontSizeMax = 14f;
            var cb = Button(card, "cream", "", null, CC, new Vector2(262f, -6f), new Vector2(150f, 40f), () => { MilkLoadout.NameColor++; RefreshAll(); RefreshProfilePage(); }, 14f);
            profColorLabel = Text(cb.transform, "", 14f, Brown, true, CC, new Vector2(0f, 1f), new Vector2(136f, 30f));
            // v3.6: el nombre en partida va con el color del equipo (Leche blanco, Chocolate café), ya no se elige
            cb.gameObject.SetActive(false);
        }

        void RefreshStyleButtons()
        {
            if (profFlag == null) return;
            int f = MilkLoadout.Flag;
            MilkFlags.Draw(profFlag, f);
            profFlag.gameObject.SetActive(true);
            profFlag.parent.gameObject.SetActive(f > 0);
            profFlagLabel.text = f > 0 ? MilkFlags.All[f].name : "Bandera: ninguna";
            int c = MilkLoadout.NameColor;
            profColorLabel.text = "Nombre: <color=#" + ColorUtility.ToHtmlStringRGB(MilkFlags.NameColors[c] * (c == 0 ? 0.55f : 0.8f)) + ">" + MilkFlags.NameColorNames[c] + "</color>";
            if (profName != null) profName.color = c == 0 ? Brown : Color.Lerp(MilkFlags.NameColors[c], Brown, 0.35f);
        }
    }
}
