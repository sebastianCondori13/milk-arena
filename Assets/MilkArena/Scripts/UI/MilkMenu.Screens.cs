using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MilkArena.MilkUi;

namespace MilkArena
{
    /// <summary>Pantallas Héroes (U06), Armas y Perfil (U10), con la barra marrón de arriba.</summary>
    public partial class MilkMenu
    {
        HeroId viewHero;
        Team viewTeam = Team.Milk;
        WeaponId viewWeapon;
        readonly List<TextMeshProUGUI> goldLabels = new List<TextMeshProUGUI>();
        readonly List<TextMeshProUGUI> gemLabels = new List<TextMeshProUGUI>();

        // ------------------------------------------------------------ barra de arriba

        void Header(Transform page, Page active, string bigTitle = null)
        {
            var band = Img(page, "panel_dark", TC, Vector2.zero, Vector2.zero, null, true);
            band.name = "Barra";
            band.rectTransform.anchorMin = new Vector2(0f, 1f);
            band.rectTransform.anchorMax = new Vector2(1f, 1f);
            band.rectTransform.pivot = new Vector2(0.5f, 1f);
            band.rectTransform.offsetMin = new Vector2(-24f, -66f);
            band.rectTransform.offsetMax = new Vector2(24f, 24f);

            Img(page, "logo", TL, new Vector2(88f, -38f), new Vector2(150f, 75f)).name = "Logo";

            if (bigTitle == null)
            {
                string[] labels = { "INICIO", "HÉROES", "ARMAS", "ROPA", "PERFIL", "AJUSTES" };
                string[] icons = { "house", "bear", "gun", "crown", "person", "gear" };
                Page[] pages = { Page.Home, Page.Heroes, Page.Weapons, Page.Wear, Page.Profile, Page.Home };
                for (int i = 0; i < labels.Length; i++)
                {
                    int k = i;
                    UnityEngine.Events.UnityAction a = k == 5 ? OpenSettings : (UnityEngine.Events.UnityAction)(() => ShowPage(pages[k]));
                    bool on = k < 5 && pages[k] == active;
                    Button(page, on ? "teal" : "brown", labels[i], icons[i], TL, new Vector2(224f + i * 96f, -33f), new Vector2(92f, 42f), a, 13f);
                }
            }
            else
            {
                var t = Text(page, bigTitle, 46f, Cream, true, TC, new Vector2(0f, -32f), new Vector2(400f, 56f));
                t.fontSharedMaterial = art.fontBoldOutline;
                Img(page, "pill_teal", TC, new Vector2(-150f, -34f), new Vector2(46f, 8f));
                Img(page, "pill_teal", TC, new Vector2(150f, -34f), new Vector2(46f, 8f));
                Button(page, "cream", "VOLVER", "back", TL, new Vector2(84f, -98f), new Vector2(136f, 42f), () => ShowPage(Page.Home), 18f);
            }

            // Oro y diamantes
            var gold = Img(page, "btn_brown", TR, new Vector2(-206f, -33f), new Vector2(150f, 42f));
            Icon(gold.transform, "coin", new Vector2(-58f, 2f), 36f, Color.white);
            var gl = Text(gold.transform, "ORO 0", 15f, Cream, true, CC, new Vector2(16f, 3f), new Vector2(110f, 34f));
            gl.enableAutoSizing = true; gl.fontSizeMin = 9f; gl.fontSizeMax = 15f;
            goldLabels.Add(gl);
            var gems = Img(page, "btn_brown", TR, new Vector2(-70f, -33f), new Vector2(112f, 42f));
            Icon(gems.transform, "gem", new Vector2(-36f, 2f), 30f, Color.white);
            var ml = Text(gems.transform, "0", 15f, Cream, true, CC, new Vector2(14f, 3f), new Vector2(70f, 34f));
            ml.enableAutoSizing = true; ml.fontSizeMin = 9f; ml.fontSizeMax = 15f;
            gemLabels.Add(ml);
        }

        // ------------------------------------------------------------ héroes (U06)

        TextMeshProUGUI heroTitle, heroAbility, heroDesc, heroHp, heroSpeed, heroCooldown;
        Image heroTitleIcon, heroAbilityIcon;
        Button heroEquip;
        readonly List<(Image slot, Image icon, GameObject locked, Image ring, GameObject check, TextMeshProUGUI price, HeroId id)> heroSlots
            = new List<(Image, Image, GameObject, Image, GameObject, TextMeshProUGUI, HeroId)>();
        (Image ring, GameObject check) variantMilk, variantChoco;

        void BuildHeroes(Transform page)
        {
            Header(page, Page.Heroes);

            Img(page, "soft_shadow", CC, new Vector2(-268f, -86f), new Vector2(230f, 64f));
            ShowcaseView(page, new Vector2(-268f, 44f), 470f);

            // Nombre con su ícono
            var title = Img(page, "panel_dark", CC, new Vector2(10f, 166f), new Vector2(300f, 68f));
            var tIcon = Img(title.transform, "dot", CC, new Vector2(-128f, 0f), new Vector2(78f, 78f), Cream);
            var tIn = Img(tIcon.transform, "dot", CC, Vector2.zero, new Vector2(66f, 66f), Teal);
            heroTitleIcon = Icon(tIn.transform, "plus", Vector2.zero, 38f, Color.white);
            heroTitle = Text(title.transform, "", 34f, Cream, true, CC, new Vector2(30f, 2f), new Vector2(210f, 50f));
            heroTitle.enableAutoSizing = true;
            heroTitle.fontSizeMin = 20f;
            heroTitle.fontSizeMax = 34f;
            Sparkles(page, new Vector2(10f, 166f), 150f, Teal);

            // Tarjeta de la habilidad
            var card = Panel(page, "panel", CC, new Vector2(34f, 66f), new Vector2(300f, 122f), false);
            var sq = Img(card.transform, "btn_teal", CC, new Vector2(-92f, 0f), new Vector2(92f, 92f));
            heroAbilityIcon = Icon(sq.transform, "plus", new Vector2(0f, 3f), 52f, Color.white);
            Pill(card.transform, "pill_cream", "Habilidad", null, CC, new Vector2(4f, 36f), new Vector2(92f, 22f), Brown, 13f);
            heroAbility = Text(card.transform, "", 28f, Brown, true, CC, new Vector2(52f, 6f), new Vector2(186f, 34f), TextAlignmentOptions.Left);
            heroAbility.enableAutoSizing = true;
            heroAbility.fontSizeMin = 16f;
            heroAbility.fontSizeMax = 28f;
            heroDesc = Text(card.transform, "", 13.5f, BrownSoft, false, CC, new Vector2(52f, -30f), new Vector2(186f, 40f), TextAlignmentOptions.TopLeft);
            heroDesc.textWrappingMode = TextWrappingModes.Normal;
            heroDesc.overflowMode = TextOverflowModes.Ellipsis;

            // Datos rápidos
            heroCooldown = Pill(page, "pill_cream", "", "star", CC, new Vector2(38f, -12f), new Vector2(150f, 28f), Brown, 14f);

            heroEquip = Button(page, "teal", "Equipar", "check", CC, new Vector2(38f, -62f), new Vector2(232f, 60f), EquipViewHero, 28f);
            Sparkles(page, new Vector2(38f, -62f), 116f, new Color(1f, 0.96f, 0.86f, 0.95f));

            // Ficha del héroe, como la del original: seis datos con barra
            var sp = Panel(page, "panel", CC, new Vector2(330f, 60f), new Vector2(250f, 216f), false);
            Pill(sp.transform, "pill_cream", "Datos", "star", CC, new Vector2(-60f, 106f), new Vector2(112f, 32f), Brown, 18f);
            heroStats.Clear();
            for (int i = 0; i < HeroStatNames.Length; i++)
            {
                float y = 70f - i * 31f;
                Icon(sp.transform, HeroStatIcons[i], new Vector2(-104f, y - 4f), 18f, Teal);
                Text(sp.transform, HeroStatNames[i], 13f, Brown, true, CC, new Vector2(-40f, y + 3f), new Vector2(100f, 16f), TextAlignmentOptions.Left);
                var v = Text(sp.transform, "", 13f, BrownSoft, true, CC, new Vector2(70f, y + 3f), new Vector2(80f, 16f), TextAlignmentOptions.Right);
                var fill = Bar(sp.transform, CC, new Vector2(14f, y - 11f), new Vector2(HeroStatBar, 12f));
                heroStats.Add((fill, v));
            }

            // Variantes: leche o chocolate (solo cambia la vista; en partida te toca el color de tu equipo)
            var vp = Rect(page, "Variantes", CC, new Vector2(-452f, 64f), new Vector2(120f, 200f));
            vp.localScale = new Vector3(0.6f, 0.6f, 1f);
            variantMilk = VariantTile(vp, "badge_milk", "Leche", new Vector2(0f, 76f), Team.Milk);
            variantChoco = VariantTile(vp, "badge_choco", "Chocolate", new Vector2(0f, -76f), Team.Choco);

            // Fila de héroes
            var strip = Panel(page, "panel_glass", BC, new Vector2(0f, 104f), new Vector2(1019f, 186f), false);
            strip.name = "Lista de héroes";
            int n = MilkCatalog.Heroes.Length;
            float w = (1019f - 24f - (n - 1) * 6f) / n;
            for (int i = 0; i < n; i++) BuildHeroSlot(strip.transform, MilkCatalog.Heroes[i], i, new Vector2(-1019f * 0.5f + 12f + w * 0.5f + i * (w + 6f), 2f), new Vector2(w, 160f));
        }

        (Image, GameObject) VariantTile(Transform parent, string badge, string label, Vector2 pos, Team team)
        {
            var slot = Panel(parent, "slot", CC, pos, new Vector2(106f, 126f));
            var b = slot.gameObject.AddComponent<Button>();
            b.targetGraphic = slot;
            b.onClick.AddListener(() => { viewTeam = team; RefreshAll(); });
            slot.gameObject.AddComponent<MilkPress>();
            Img(slot.transform, badge, CC, new Vector2(0f, 10f), new Vector2(84f, 100f));
            Pill(slot.transform, "pill_dark", label, null, CC, new Vector2(0f, -56f), new Vector2(98f, 26f), Cream, 15f);
            var ring = Img(slot.transform, "ring_teal", CC, Vector2.zero, new Vector2(120f, 140f));
            var check = CheckBadge(slot.transform, new Vector2(42f, 54f));
            return (ring, check);
        }

        GameObject CheckBadge(Transform parent, Vector2 pos)
        {
            var back = Img(parent, "dot", CC, pos, new Vector2(34f, 34f), Cream);
            var dot = Img(back.transform, "dot", CC, Vector2.zero, new Vector2(28f, 28f), Teal);
            Icon(dot.transform, "check", Vector2.zero, 17f, Color.white);
            return back.gameObject;
        }

        void BuildHeroSlot(Transform strip, HeroId id, int index, Vector2 pos, Vector2 size)
        {
            var slot = Panel(strip, "slot", CC, pos, size);
            slot.name = "Héroe " + id;
            var b = slot.gameObject.AddComponent<Button>();
            b.targetGraphic = slot;
            b.onClick.AddListener(() => { viewHero = id; RefreshAll(); });
            slot.gameObject.AddComponent<MilkPress>();
            Sprite sprite = art.Portraits != null && art.Portraits.Length > index ? art.Portraits[index] : null;
            var icon = Rect(slot.transform, "Foto", CC, new Vector2(0f, 16f), new Vector2(size.x - 8f, size.x - 8f)).gameObject.AddComponent<Image>();
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Pill(slot.transform, "pill_dark", MilkTuning.I.Hero(id).displayName, null, CC, new Vector2(0f, -58f), new Vector2(size.x - 10f, 28f), Cream, 15f)
                .enableAutoSizing = true;

            var locked = Rect(slot.transform, "Candado", CC, new Vector2(0f, 10f), new Vector2(size.x, 80f)).gameObject;
            Icon(locked.transform, "lock", new Vector2(0f, 12f), 30f, Color.white);
            var price = Pill(locked.transform, "pill_cream", "0", "coin", CC, new Vector2(0f, -22f), new Vector2(size.x - 14f, 24f), Brown, 13f);
            var ring = Img(slot.transform, "ring_teal", CC, Vector2.zero, size + new Vector2(14f, 14f));
            var check = CheckBadge(slot.transform, new Vector2(size.x * 0.5f - 12f, size.y * 0.5f - 12f));
            heroSlots.Add((slot, icon, locked, ring, check, price, id));
        }

        void RefreshHeroesPage()
        {
            if (heroTitle == null) return;
            var def = MilkTuning.I.Hero(viewHero);
            heroTitle.text = def.displayName.ToUpperInvariant();
            heroTitleIcon.sprite = S("i_" + AbilityIcon(def.ability));
            heroAbilityIcon.sprite = heroTitleIcon.sprite;
            heroAbility.text = def.abilityName;
            heroDesc.text = def.description;
            heroCooldown.text = "Habilidad: tecla Q";
            for (int k = 0; k < heroStats.Count; k++)
            {
                float max = 0.001f, min = float.MaxValue;
                foreach (var h in MilkCatalog.Heroes) { float hv = HeroStat(h, k); max = Mathf.Max(max, hv); min = Mathf.Min(min, hv); }
                float v = HeroStat(viewHero, k);
                // El enfriamiento es mejor cuanto más corto
                float frac = k == 4 ? min / Mathf.Max(0.01f, v) : v / max;
                SetBar(heroStats[k].fill, Mathf.Max(0.08f, frac), HeroStatBar);
                heroStats[k].value.text = k switch
                {
                    0 => Mathf.RoundToInt(v).ToString(),
                    4 => v.ToString("0.#") + " s",
                    _ => Mathf.RoundToInt(v) + "%",
                };
            }

            bool owned = MilkAccount.Owns(viewHero);
            bool equipped = owned && MilkLoadout.Hero == viewHero;
            SetStyle(heroEquip, owned ? (equipped ? "cream" : "teal") : "gold");
            SetLabel(heroEquip, owned ? (equipped ? "Equipado" : "Equipar") : "Comprar " + MilkEconomy.Price(viewHero));
            var ic = heroEquip.transform.Find("Ícono");
            if (ic != null) ic.GetComponent<Image>().sprite = S(owned ? "i_check" : "i_lock");

            foreach (var s in heroSlots)
            {
                bool own = MilkAccount.Owns(s.id);
                s.slot.sprite = S(own ? "slot" : "slot_locked");
                s.icon.color = own ? Color.white : new Color(0.55f, 0.45f, 0.4f, 0.9f);
                s.locked.SetActive(!own);
                s.price.text = MilkEconomy.Price(s.id).ToString();
                s.ring.gameObject.SetActive(s.id == viewHero);
                s.check.SetActive(own && s.id == MilkLoadout.Hero);
            }
            variantMilk.ring.gameObject.SetActive(viewTeam == Team.Milk);
            variantMilk.check.SetActive(viewTeam == Team.Milk);
            variantChoco.ring.gameObject.SetActive(viewTeam == Team.Choco);
            variantChoco.check.SetActive(viewTeam == Team.Choco);
        }

        static readonly string[] HeroStatNames = { "Vida", "Velocidad", "Salto", "Granada", "Enfriamiento", "Defensa al rodar" };
        static readonly string[] HeroStatIcons = { "plus", "bolt", "rocket", "bomb", "star", "shield" };
        const float HeroStatBar = 196f;
        readonly List<(RectTransform fill, TextMeshProUGUI value)> heroStats = new List<(RectTransform, TextMeshProUGUI)>();

        static float HeroStat(HeroId id, int which)
        {
            var h = MilkTuning.I.Hero(id);
            return which switch
            {
                0 => h.maxHp,
                1 => h.speedMultiplier * 100f,
                2 => h.jumpMultiplier * 100f,
                3 => h.grenadeMultiplier * 100f,
                4 => h.abilityCooldown,
                _ => h.ability == AbilityKind.Roll ? (1f - MilkTuning.I.rollDamageTaken) * 100f
                    : h.ability == AbilityKind.FrontShield ? 100f
                    : h.ability == AbilityKind.Armor ? 50f : 0f,
            };
        }

        void EquipViewHero()
        {
            if (MilkAccount.Owns(viewHero)) { MilkLoadout.Hero = viewHero; Sfx.Play2D(Sfx.Id.Pickup, 0.6f); RefreshAll(); return; }
            SelectHero(viewHero);
        }

        // ------------------------------------------------------------ armas

        TextMeshProUGUI weaponTitle, weaponFamily;
        Button weaponEquip;
        readonly List<(RectTransform fill, TextMeshProUGUI value)> weaponBars = new List<(RectTransform, TextMeshProUGUI)>();
        const float WeaponBarWidth = 102f;
        static readonly string[] WeaponStatNames = { "Distancia", "Daño", "Cabeza", "Cargador", "Intervalo", "Precisión", "Recarga", "Movimiento", "Retroceso" };
        // Los que son mejores cuanto más bajos: intervalo, dispersión, recarga y retroceso
        static bool LowerIsBetter(int k) => k == 4 || k == 5 || k == 6 || k == 8;
        readonly List<(Image slot, Image icon, GameObject locked, Image ring, GameObject check, TextMeshProUGUI price, WeaponId id)> weaponSlots
            = new List<(Image, Image, GameObject, Image, GameObject, TextMeshProUGUI, WeaponId)>();

        // ------------------------------------------------------------ casillero: principal, secundaria y granada

        static readonly string[] GrenadeStatNames = { "Daño", "Radio", "Efecto" };
        int lockerTab;
        GrenadeKind viewGrenade;
        readonly GameObject[] lockerStrips = new GameObject[3];
        readonly Image[] lockerRowRings = new Image[3];
        readonly Image[] lockerRowBg = new Image[3];
        readonly List<TextMeshProUGUI> weaponLabels = new List<TextMeshProUGUI>();
        readonly List<GameObject> weaponCells = new List<GameObject>();
        readonly List<(Image icon, TextMeshProUGUI name)> loadoutRows = new List<(Image, TextMeshProUGUI)>();
        readonly List<(Image slot, Image icon, GameObject locked, Image ring, GameObject check, TextMeshProUGUI price, GrenadeKind id)> grenadeSlots
            = new List<(Image, Image, GameObject, Image, GameObject, TextMeshProUGUI, GrenadeKind)>();
        GameObject weaponShowcase, grenadeArt;
        Image grenadeArtIcon, grenadeArtKind;
        TextMeshProUGUI grenadeInfo;

        void BuildWeapons(Transform page)
        {
            Header(page, Page.Weapons);

            Img(page, "pedestal", CC, new Vector2(-268f, -70f), new Vector2(300f, 121f));
            weaponShowcase = ShowcaseView(page, new Vector2(-268f, 26f), 400f).gameObject;
            // La granada no tiene vitrina 3D: un dibujo grande con su color
            grenadeArt = Rect(page, "Granada grande", CC, new Vector2(-268f, 20f), new Vector2(240f, 240f)).gameObject;
            Img(grenadeArt.transform, "dot", CC, Vector2.zero, new Vector2(220f, 220f), new Color(1f, 0.97f, 0.9f, 0.55f));
            grenadeArtIcon = Rect(grenadeArt.transform, "Dibujo", CC, new Vector2(0f, 6f), new Vector2(170f, 170f)).gameObject.AddComponent<Image>();
            grenadeArtIcon.sprite = art.iconGrenade;
            grenadeArtIcon.preserveAspect = true;
            grenadeArtIcon.raycastTarget = false;
            var kindDot = Img(grenadeArt.transform, "dot", CC, new Vector2(78f, -70f), new Vector2(64f, 64f), Brown);
            grenadeArtKind = Icon(kindDot.transform, "bomb", Vector2.zero, 38f, Color.white);

            var title = Img(page, "panel_dark", CC, new Vector2(10f, 166f), new Vector2(300f, 68f));
            var tIcon = Img(title.transform, "dot", CC, new Vector2(-128f, 0f), new Vector2(78f, 78f), Cream);
            var tIn = Img(tIcon.transform, "dot", CC, Vector2.zero, new Vector2(66f, 66f), Coral);
            Icon(tIn.transform, "gun", Vector2.zero, 40f, Color.white);
            weaponTitle = Text(title.transform, "", 30f, Cream, true, CC, new Vector2(30f, 2f), new Vector2(210f, 50f));
            weaponTitle.enableAutoSizing = true;
            weaponTitle.fontSizeMin = 18f;
            weaponTitle.fontSizeMax = 30f;
            Sparkles(page, new Vector2(10f, 166f), 150f, Teal);

            // Ficha como la del original: nueve datos en una cuadrícula de 3 x 3 (la granada usa tres)
            var card = Panel(page, "panel", CC, new Vector2(30f, 46f), new Vector2(346f, 166f), false);
            weaponFamily = Pill(card.transform, "pill_cream", "", null, CC, new Vector2(0f, 68f), new Vector2(170f, 24f), Brown, 14f);
            weaponBars.Clear();
            weaponLabels.Clear();
            weaponCells.Clear();
            for (int i = 0; i < WeaponStatNames.Length; i++)
            {
                float x = -110f + (i % 3) * 110f, y = 32f - (i / 3) * 40f;
                var cell = Rect(card.transform, "Dato " + i, CC, Vector2.zero, Vector2.zero).gameObject;
                weaponLabels.Add(Text(cell.transform, WeaponStatNames[i], 11f, Brown, true, CC, new Vector2(x - 10f, y + 6f), new Vector2(84f, 14f), TextAlignmentOptions.Left));
                var v = Text(cell.transform, "", 11f, Teal, true, CC, new Vector2(x + 18f, y + 6f), new Vector2(66f, 14f), TextAlignmentOptions.Right);
                var fill = Bar(cell.transform, CC, new Vector2(x, y - 9f), new Vector2(WeaponBarWidth, 12f));
                weaponBars.Add((fill, v));
                weaponCells.Add(cell);
            }
            grenadeInfo = Text(card.transform, "", 13f, BrownSoft, false, CC, new Vector2(0f, -38f), new Vector2(320f, 64f));
            grenadeInfo.textWrappingMode = TextWrappingModes.Normal;

            weaponEquip = Button(page, "teal", "Equipar", "check", CC, new Vector2(38f, -62f), new Vector2(232f, 60f), EquipViewWeapon, 28f);
            Sparkles(page, new Vector2(38f, -62f), 116f, new Color(1f, 0.96f, 0.86f, 0.95f));

            // Lo que llevas puesto: principal, secundaria y granada
            var vp = Panel(page, "panel", CC, new Vector2(330f, 60f), new Vector2(250f, 236f), false);
            Pill(vp.transform, "pill_cream", "Tu equipo", "star", CC, new Vector2(-34f, 116f), new Vector2(150f, 34f), Brown, 17f);
            loadoutRows.Clear();
            string[] keys = { "Tecla 1", "Tecla 2", "Tecla G" };
            for (int i = 0; i < 3; i++)
            {
                int tab = i;
                var row = Panel(vp.transform, "slot", CC, new Vector2(0f, 64f - i * 58f), new Vector2(226f, 52f), false);
                var b = row.gameObject.AddComponent<Button>();
                b.targetGraphic = row;
                b.onClick.AddListener(() => SetLockerTab(tab));
                row.gameObject.AddComponent<MilkPress>();
                var ic = Rect(row.transform, "Ícono", CC, new Vector2(-62f, 0f), new Vector2(84f, 40f)).gameObject.AddComponent<Image>();
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                var nm = Text(row.transform, "", 17f, Brown, true, CC, new Vector2(44f, 8f), new Vector2(116f, 22f), TextAlignmentOptions.Left);
                nm.enableAutoSizing = true;
                nm.fontSizeMin = 11f;
                nm.fontSizeMax = 17f;
                Text(row.transform, keys[i], 12f, BrownSoft, false, CC, new Vector2(44f, -12f), new Vector2(116f, 16f), TextAlignmentOptions.Left);
                loadoutRows.Add((ic, nm));
                lockerRowRings[i] = Img(row.transform, "ring_teal", CC, Vector2.zero, new Vector2(240f, 64f));
                lockerRowBg[i] = row;
            }

            Text(vp.transform, "Toca una para cambiarla", 12f, BrownSoft, false, CC, new Vector2(0f, -112f), new Vector2(230f, 16f));

            weaponSlots.Clear();
            grenadeSlots.Clear();
            lockerStrips[0] = BuildWeaponStrip(page, MilkCatalog.Primaries, "Armas principales");
            lockerStrips[1] = BuildWeaponStrip(page, MilkCatalog.Secondaries, "Armas secundarias");
            var strip = Panel(page, "panel_glass", BC, new Vector2(0f, 104f), new Vector2(1019f, 186f), false);
            strip.name = "Granadas";
            lockerStrips[2] = strip.gameObject;
            int n = MilkCatalog.Grenades.Length;
            float w = (1019f - 24f - (n - 1) * 8f) / n;
            for (int i = 0; i < n; i++) BuildGrenadeSlot(strip.transform, MilkCatalog.Grenades[i], new Vector2(-1019f * 0.5f + 12f + w * 0.5f + i * (w + 8f), 2f), new Vector2(w, 160f));
            viewWeapon = MilkLoadout.Primary;
            viewGrenade = MilkLoadout.Grenade;
        }

        GameObject BuildWeaponStrip(Transform page, WeaponId[] list, string name)
        {
            var strip = Panel(page, "panel_glass", BC, new Vector2(0f, 104f), new Vector2(1019f, 186f), false);
            strip.name = name;
            int n = list.Length;
            float w = Mathf.Min(220f, (1019f - 24f - (n - 1) * 8f) / n);
            float total = n * w + (n - 1) * 8f;
            for (int i = 0; i < n; i++) BuildWeaponSlot(strip.transform, list[i], new Vector2(-total * 0.5f + w * 0.5f + i * (w + 8f), 2f), new Vector2(w, 160f));
            return strip.gameObject;
        }

        void SetLockerTab(int tab)
        {
            lockerTab = Mathf.Clamp(tab, 0, 2);
            if (lockerTab == 0 && !MilkCatalog.IsPrimary(viewWeapon)) viewWeapon = MilkLoadout.Primary;
            if (lockerTab == 1 && !MilkCatalog.IsSecondary(viewWeapon)) viewWeapon = MilkLoadout.Secondary;
            Sfx.Play2D(Sfx.Id.Swap, 0.5f);
            RefreshAll();
        }

        void BuildWeaponSlot(Transform strip, WeaponId id, Vector2 pos, Vector2 size)
        {
            var slot = Panel(strip, "slot", CC, pos, size);
            slot.name = "Arma " + id;
            var b = slot.gameObject.AddComponent<Button>();
            b.targetGraphic = slot;
            b.onClick.AddListener(() => { viewWeapon = id; RefreshAll(); });
            slot.gameObject.AddComponent<MilkPress>();
            var icon = Rect(slot.transform, "Foto", CC, new Vector2(0f, 24f), new Vector2(Mathf.Min(size.x - 20f, 150f), 74f)).gameObject.AddComponent<Image>();
            icon.sprite = art.GunIcon(id);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var def = MilkTuning.I.Weapon(id);
            Text(slot.transform, MilkCatalog.Family(id), 12f, BrownSoft, false, CC, new Vector2(0f, -30f), new Vector2(size.x - 10f, 16f));
            Pill(slot.transform, "pill_dark", def.displayName, null, CC, new Vector2(0f, -58f), new Vector2(size.x - 12f, 28f), Cream, 15f).enableAutoSizing = true;
            var locked = Rect(slot.transform, "Candado", CC, new Vector2(0f, 12f), new Vector2(size.x, 80f)).gameObject;
            Icon(locked.transform, "lock", new Vector2(0f, 14f), 30f, Color.white);
            var price = Pill(locked.transform, "pill_cream", "0", "coin", CC, new Vector2(0f, -18f), new Vector2(110f, 24f), Brown, 13f);
            var ring = Img(slot.transform, "ring_teal", CC, Vector2.zero, size + new Vector2(14f, 14f));
            var check = CheckBadge(slot.transform, new Vector2(size.x * 0.5f - 12f, size.y * 0.5f - 12f));
            weaponSlots.Add((slot, icon, locked, ring, check, price, id));
        }

        void BuildGrenadeSlot(Transform strip, GrenadeKind id, Vector2 pos, Vector2 size)
        {
            var slot = Panel(strip, "slot", CC, pos, size);
            slot.name = "Granada " + id;
            var b = slot.gameObject.AddComponent<Button>();
            b.targetGraphic = slot;
            b.onClick.AddListener(() => { viewGrenade = id; RefreshAll(); });
            slot.gameObject.AddComponent<MilkPress>();
            var icon = Rect(slot.transform, "Foto", CC, new Vector2(-14f, 26f), new Vector2(76f, 70f)).gameObject.AddComponent<Image>();
            icon.sprite = art.iconGrenade;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var kd = Img(slot.transform, "dot", CC, new Vector2(38f, 12f), new Vector2(38f, 38f), Brown);
            Icon(kd.transform, MilkCatalog.GrenadeIcon(id), Vector2.zero, 22f, Color.white);
            var stats = MilkCatalog.GrenadeStats(id);
            Text(slot.transform, stats.damage > 0f ? Mathf.RoundToInt(stats.damage) + " de daño" : "sin daño", 12f, BrownSoft, false, CC, new Vector2(0f, -30f), new Vector2(size.x - 10f, 16f));
            Pill(slot.transform, "pill_dark", MilkCatalog.GrenadeName(id), null, CC, new Vector2(0f, -58f), new Vector2(size.x - 12f, 28f), Cream, 15f).enableAutoSizing = true;
            var locked = Rect(slot.transform, "Candado", CC, new Vector2(0f, 12f), new Vector2(size.x, 80f)).gameObject;
            Icon(locked.transform, "lock", new Vector2(0f, 14f), 30f, Color.white);
            var price = Pill(locked.transform, "pill_cream", "0", "coin", CC, new Vector2(0f, -18f), new Vector2(110f, 24f), Brown, 13f);
            var ring = Img(slot.transform, "ring_teal", CC, Vector2.zero, size + new Vector2(14f, 14f));
            var check = CheckBadge(slot.transform, new Vector2(size.x * 0.5f - 12f, size.y * 0.5f - 12f));
            grenadeSlots.Add((slot, icon, locked, ring, check, price, id));
        }

        static float Stat(WeaponId id, int which)
        {
            var d = MilkTuning.I.Weapon(id);
            return which switch
            {
                0 => d.effectiveRange,
                1 => d.damageMax * Mathf.Max(1, d.pellets),
                2 => d.headMultiplier * 100f,
                3 => d.magazine,
                4 => d.fireInterval,
                5 => Mathf.Max(0.02f, d.spreadStill + d.spreadPerShot * 0.5f),
                6 => d.shellReload ? d.shellTime * d.magazine : d.reloadTime,
                7 => d.moveMultiplier * 100f,
                _ => d.recoilPitch,
            };
        }

        static float GrenadeStat(GrenadeKind g, int k)
        {
            var s = MilkCatalog.GrenadeStats(g);
            return k == 0 ? s.damage : k == 1 ? s.radius : s.seconds;
        }

        void RefreshWeaponsPage()
        {
            if (weaponTitle == null) return;
            bool grenades = lockerTab == 2;
            if (page == Page.Weapons)
            {
                weaponShowcase.SetActive(!grenades);
                grenadeArt.SetActive(grenades);
            }
            for (int i = 0; i < 3; i++)
            {
                lockerStrips[i].SetActive(i == lockerTab);
                lockerRowRings[i].gameObject.SetActive(i == lockerTab);
                lockerRowBg[i].color = i == lockerTab ? new Color(0.86f, 1f, 0.97f) : Color.white;
            }

            // Tu equipo
            var prim = MilkTuning.I.Weapon(MilkLoadout.Primary);
            var sec = MilkTuning.I.Weapon(MilkLoadout.Secondary);
            loadoutRows[0].icon.sprite = art.GunIcon(MilkLoadout.Primary);
            loadoutRows[0].name.text = prim.displayName;
            loadoutRows[1].icon.sprite = art.GunIcon(MilkLoadout.Secondary);
            loadoutRows[1].name.text = sec.displayName;
            loadoutRows[2].icon.sprite = art.GrenadeIcon(MilkLoadout.Grenade);
            loadoutRows[2].icon.color = art.GrenadeHasIcon(MilkLoadout.Grenade) ? Color.white : MilkCatalog.GrenadeTint(MilkLoadout.Grenade);
            loadoutRows[2].name.text = MilkCatalog.GrenadeName(MilkLoadout.Grenade);

            grenadeInfo.gameObject.SetActive(grenades);
            for (int k = 0; k < weaponCells.Count; k++) weaponCells[k].SetActive(!grenades || k < 3);

            bool owned, equipped;
            int price;
            if (grenades)
            {
                var g = viewGrenade;
                weaponTitle.text = MilkCatalog.GrenadeName(g).ToUpperInvariant();
                weaponFamily.text = "Granada · tecla G";
                grenadeArtIcon.sprite = art.GrenadeIcon(g);
                grenadeArtIcon.color = art.GrenadeHasIcon(g) ? Color.white : MilkCatalog.GrenadeTint(g);
                grenadeArtKind.sprite = S("i_" + MilkCatalog.GrenadeIcon(g));
                grenadeInfo.text = MilkCatalog.GrenadeDescription(g);
                for (int k = 0; k < 3; k++)
                {
                    float max = 0.001f;
                    foreach (var o in MilkCatalog.Grenades) max = Mathf.Max(max, GrenadeStat(o, k));
                    float v = GrenadeStat(g, k);
                    weaponLabels[k].text = GrenadeStatNames[k];
                    SetBar(weaponBars[k].fill, Mathf.Max(0.08f, v / max), WeaponBarWidth);
                    weaponBars[k].value.text = k == 0 ? Mathf.RoundToInt(v).ToString() : k == 1 ? v.ToString("0.#") + " m" : v > 0f ? v.ToString("0") + " s" : "—";
                }
                owned = MilkAccount.Owns(g);
                equipped = owned && MilkLoadout.Grenade == g;
                price = MilkEconomy.Price(g);
            }
            else
            {
                var def = MilkTuning.I.Weapon(viewWeapon);
                weaponTitle.text = def.displayName.ToUpperInvariant();
                string fam = MilkCatalog.Family(viewWeapon);
                weaponFamily.text = (fam.Length > 0 ? char.ToUpper(fam[0]) + fam.Substring(1) : fam) + (lockerTab == 1 ? " · tecla 2" : " · tecla 1");
                var list = lockerTab == 1 ? MilkCatalog.Secondaries : MilkCatalog.Primaries;
                for (int k = 0; k < weaponBars.Count; k++)
                {
                    float max = 0.001f, min = float.MaxValue;
                    foreach (var w in list) { float wv = Stat(w, k); max = Mathf.Max(max, wv); min = Mathf.Min(min, wv); }
                    float v = Stat(viewWeapon, k);
                    float frac = LowerIsBetter(k) ? min / Mathf.Max(0.001f, v) : v / max;
                    weaponLabels[k].text = WeaponStatNames[k];
                    SetBar(weaponBars[k].fill, Mathf.Max(0.08f, frac), WeaponBarWidth);
                    weaponBars[k].value.text = k switch
                    {
                        0 => Mathf.RoundToInt(def.effectiveMin) + "~" + Mathf.RoundToInt(v) + " m",
                        1 => def.pellets > 1 ? Mathf.RoundToInt(def.damageMax) + "×" + def.pellets : Mathf.RoundToInt(v).ToString(),
                        2 or 7 => Mathf.RoundToInt(v) + "%",
                        3 => Mathf.RoundToInt(v).ToString(),
                        4 or 6 => v.ToString("0.00") + " s",
                        _ => v.ToString("0.00"),
                    };
                }
                owned = MilkAccount.Owns(viewWeapon);
                equipped = owned && (lockerTab == 1 ? MilkLoadout.Secondary : MilkLoadout.Primary) == viewWeapon;
                price = MilkEconomy.Price(viewWeapon);
            }

            SetStyle(weaponEquip, owned ? (equipped ? "cream" : "teal") : "gold");
            SetLabel(weaponEquip, owned ? (equipped ? (grenades ? "Equipada" : "Equipada") : "Equipar") : "Comprar " + price);
            var ic = weaponEquip.transform.Find("Ícono");
            if (ic != null) ic.GetComponent<Image>().sprite = S(owned ? "i_check" : "i_lock");

            foreach (var s in weaponSlots)
            {
                bool own = MilkAccount.Owns(s.id);
                s.slot.sprite = S(own ? "slot" : "slot_locked");
                s.icon.color = own ? Color.white : new Color(0.55f, 0.45f, 0.4f, 0.9f);
                s.locked.SetActive(!own);
                s.price.text = MilkEconomy.Price(s.id).ToString();
                s.ring.gameObject.SetActive(s.id == viewWeapon);
                s.check.SetActive(own && (s.id == MilkLoadout.Primary || s.id == MilkLoadout.Secondary));
            }
            foreach (var s in grenadeSlots)
            {
                bool own = MilkAccount.Owns(s.id);
                s.slot.sprite = S(own ? "slot" : "slot_locked");
                s.icon.sprite = art.GrenadeIcon(s.id);
                s.icon.color = own ? (art.GrenadeHasIcon(s.id) ? Color.white : MilkCatalog.GrenadeTint(s.id)) : new Color(0.55f, 0.45f, 0.4f, 0.9f);
                s.locked.SetActive(!own);
                s.price.text = MilkEconomy.Price(s.id).ToString();
                s.ring.gameObject.SetActive(s.id == viewGrenade);
                s.check.SetActive(own && s.id == MilkLoadout.Grenade);
            }
        }

        void EquipViewWeapon()
        {
            if (lockerTab == 2)
            {
                var g = viewGrenade;
                if (MilkAccount.Owns(g)) { MilkLoadout.Grenade = g; Sfx.Play2D(Sfx.Id.Pickup, 0.6f); RefreshAll(); return; }
                AskBuy("¿Comprar <b>" + MilkCatalog.GrenadeName(g) + "</b>?", MilkCatalog.GrenadeDescription(g), MilkEconomy.Price(g),
                    () => MilkAccount.Buy(g), () => MilkLoadout.Grenade = g);
                return;
            }
            var w = viewWeapon;
            bool secondary = MilkCatalog.IsSecondary(w);
            if (MilkAccount.Owns(w))
            {
                if (secondary) MilkLoadout.Secondary = w; else MilkLoadout.Primary = w;
                Sfx.Play2D(Sfx.Id.Pickup, 0.6f);
                RefreshAll();
                return;
            }
            var def = MilkTuning.I.Weapon(w);
            AskBuy("¿Comprar <b>" + def.displayName + "</b>?", MilkCatalog.Family(w), MilkEconomy.Price(w),
                () => MilkAccount.Buy(w), () => { if (secondary) MilkLoadout.Secondary = w; else MilkLoadout.Primary = w; });
        }

        // ------------------------------------------------------------ perfil (U10)

        TextMeshProUGUI profName, profLevel, profXp, profKind, profExtra, medalsCount;
        RectTransform profXpFill;
        const float XpBarWidth = 440f;
        readonly List<TextMeshProUGUI> statNumbers = new List<TextMeshProUGUI>();
        RectTransform medalsContent;
        readonly List<(Image outer, Image inner, Image icon, TextMeshProUGUI name, TextMeshProUGUI desc, TextMeshProUGUI progress)> medalRows
            = new List<(Image, Image, Image, TextMeshProUGUI, TextMeshProUGUI, TextMeshProUGUI)>();

        void BuildProfilePage(Transform page)
        {
            Header(page, Page.Profile, "PERFIL");
            Button(page, "cream", "HISTORIA", "star", TL, new Vector2(236f, -98f), new Vector2(150f, 42f), OpenStory, 17f);

            // Tarjeta principal: osito, nombre, nivel y experiencia
            var card = Panel(page, "panel_glass", CC, new Vector2(-150f, 52f), new Vector2(708f, 168f), false);
            Img(page, "soft_shadow", CC, new Vector2(-414f, -20f), new Vector2(150f, 40f));
            ShowcaseView(page, new Vector2(-414f, 70f), 300f);
            var namePill = Img(card.transform, "pill_cream", CC, new Vector2(-62f, 50f), new Vector2(250f, 56f));
            profName = Text(namePill.transform, "", 36f, Brown, true, CC, new Vector2(0f, 2f), new Vector2(230f, 50f));
            profName.enableAutoSizing = true;
            profName.fontSizeMin = 18f;
            profName.fontSizeMax = 36f;
            profKind = Text(card.transform, "", 13f, BrownSoft, false, CC, new Vector2(170f, 50f), new Vector2(200f, 40f), TextAlignmentOptions.Left);
            profKind.textWrappingMode = TextWrappingModes.Normal;

            var lv = Img(card.transform, "pill_dark", CC, new Vector2(-96f, -6f), new Vector2(170f, 42f));
            Text(lv.transform, "NIVEL", 21f, Cream, true, CC, new Vector2(-30f, 1f), new Vector2(90f, 30f));
            var box = Img(lv.transform, "btn_teal", CC, new Vector2(52f, 1f), new Vector2(66f, 50f));
            profLevel = Text(box.transform, "1", 28f, Cream, true, CC, new Vector2(0f, 3f), new Vector2(60f, 40f));
            profLevel.enableAutoSizing = true;
            profLevel.fontSizeMin = 14f;
            profLevel.fontSizeMax = 28f;

            BuildStyleButtons(card.transform);
            profXpFill = Bar(card.transform, CC, new Vector2(62f, -56f), new Vector2(XpBarWidth, 32f));
            var bar = profXpFill.parent;
            Text(bar, "EXP", 18f, Cream, true, ML, new Vector2(36f, 1f), new Vector2(60f, 26f));
            profXp = Text(bar, "", 16f, Cream, true, CC, new Vector2(20f, 1f), new Vector2(260f, 26f));
            profXpFill.anchoredPosition = new Vector2(66f, 0f);

            // Números
            string[] labels = { "PARTIDAS", "VICTORIAS", "BAJAS", "MUERTES", "PRIMEROS\nPUESTOS" };
            string[] icons = { "calendar", "trophy", "crosshair", "skull", "crown" };
            Color[] colors = { Teal, Gold, Teal, BrownSoft, Gold };
            for (int i = 0; i < labels.Length; i++)
            {
                var tile = Panel(page, "slot", CC, new Vector2(-430f + i * 140f, -138f), new Vector2(134f, 150f), false);
                Icon(tile.transform, icons[i], new Vector2(0f, 42f), 48f, colors[i]);
                var pill = Pill(tile.transform, "pill_dark", labels[i], null, CC, new Vector2(0f, -4f), new Vector2(120f, i == 4 ? 40f : 28f), Cream, 14f);
                pill.lineSpacing = -22f;
                statNumbers.Add(Text(tile.transform, "0", 34f, Brown, true, CC, new Vector2(0f, -48f), new Vector2(124f, 40f)));
            }
            profExtra = Text(page, "", 15f, Brown, false, CC, new Vector2(-150f, -232f), new Vector2(700f, 24f));

            // Medallas = logros
            var medals = Panel(page, "panel_glass", CC, new Vector2(350f, -36f), new Vector2(300f, 432f), false);
            Pill(medals.transform, "pill_dark", "MEDALLAS", "medal", CC, new Vector2(0f, 186f), new Vector2(210f, 46f), Cream, 26f);
            Sparkles(medals.transform, new Vector2(0f, 186f), 106f, Teal);
            medalsCount = Pill(medals.transform, "pill_cream", "", null, CC, new Vector2(0f, 146f), new Vector2(220f, 26f), Brown, 14f);

            var viewport = Rect(medals.transform, "Lista", CC, new Vector2(0f, -38f), new Vector2(282f, 336f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var vimg = viewport.gameObject.AddComponent<Image>();
            vimg.color = new Color(1f, 1f, 1f, 0f);
            medalsContent = Rect(viewport, "Contenido", TC, Vector2.zero, new Vector2(282f, MilkAchievements.All.Length * 72f));
            medalsContent.pivot = new Vector2(0.5f, 1f);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = medalsContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
            scroll.viewport = viewport;
            for (int i = 0; i < MilkAchievements.All.Length; i++) BuildMedalRow(medalsContent, MilkAchievements.All[i], new Vector2(0f, -36f - i * 72f));
        }

        public static string MedalIcon(string id) => id switch
        {
            "first_match" => "drop",
            "tutorial" => "star",
            "first_win" => "trophy",
            "wins_10" => "trophy",
            "mvp" => "crown",
            "kills_50" => "crosshair",
            "kills_500" => "skull",
            "milk_5" => "cart",
            "milk_50" => "cart",
            "maps" => "pin",
            "flavors" => "bear",
            "heroes_5" => "users",
            "weapons_all" => "gun",
            "level_10" => "medal",
            _ => "star",
        };

        void BuildMedalRow(Transform content, MilkAchievements.Def d, Vector2 pos)
        {
            var row = Rect(content, d.id, TC, pos, new Vector2(282f, 68f));
            var outer = Img(row, "medal_ring", CC, new Vector2(-104f, 0f), new Vector2(66f, 66f));
            var inner = Img(outer.transform, "dot", CC, new Vector2(0f, 1f), new Vector2(38f, 38f), Teal);
            var icon = Icon(inner.transform, MedalIcon(d.id), Vector2.zero, 22f, Color.white);
            var name = Pill(row, "pill_dark", d.name, null, CC, new Vector2(32f, 14f), new Vector2(196f, 26f), Cream, 14f);
            name.enableAutoSizing = true;
            name.fontSizeMin = 10f;
            name.fontSizeMax = 14f;
            var desc = Text(row, d.description, 11.5f, BrownSoft, true, CC, new Vector2(32f, -12f), new Vector2(190f, 18f));
            desc.overflowMode = TextOverflowModes.Ellipsis;
            var progress = Text(row, "", 11f, Teal, true, CC, new Vector2(32f, -27f), new Vector2(190f, 14f));
            medalRows.Add((outer, inner, icon, name, desc, progress));
            // Tocar una medalla conseguida la pone como insignia junto a tu nombre en la partida
            int index = medalRows.Count - 1;
            var b = outer.gameObject.AddComponent<Button>();
            b.targetGraphic = outer;
            outer.raycastTarget = true;
            b.onClick.AddListener(() => PickBadge(index));
            outer.gameObject.AddComponent<MilkPress>();
            var tag = Pill(outer.transform, "pill_dark", "Insignia", null, CC, new Vector2(0f, -30f), new Vector2(64f, 16f), Gold, 10f);
            medalBadgeTags.Add(tag.transform.parent.gameObject);
        }

        readonly List<GameObject> medalBadgeTags = new List<GameObject>();

        void PickBadge(int index)
        {
            var p = MilkAccount.Profile;
            if (p == null) return;
            var d = MilkAchievements.All[index];
            if (!MilkAchievements.Has(p, d.id))
            {
                SetStatus("Consigue «" + d.name + "» para usarla de insignia.");
                return;
            }
            MilkLoadout.Badge = MilkLoadout.Badge == index ? -1 : index;
            SetStatus(MilkLoadout.Badge < 0 ? "Sin insignia." : "Insignia: " + d.name + ". Se verá junto a tu nombre en la partida.");
            Sfx.Play2D(Sfx.Id.Pickup, 0.6f);
            RefreshAll();
        }

        void RefreshProfilePage()
        {
            var p = MilkAccount.Profile;
            if (profName == null || p == null) return;
            profName.text = p.name;
            RefreshStyleButtons();
            profKind.text = MilkAccount.Mode == MilkAccount.Kind.Cloud ? "Cuenta en la nube" : MilkAccount.Mode == MilkAccount.Kind.Local ? "Cuenta de esta PC" : "Invitado · Arsenal completo";
            profLevel.text = p.level.ToString();
            int need = MilkEconomy.XpToNext(p.level);
            profXp.text = p.xp.ToString("N0") + " / " + need.ToString("N0");
            SetBar(profXpFill, (float)p.xp / need, XpBarWidth - 66f);
            int[] values = { p.matches, p.wins, p.kills, p.deaths, p.firstPlaces };
            for (int i = 0; i < statNumbers.Count && i < values.Length; i++) statNumbers[i].text = values[i].ToString("N0");
            int heroes = 0, weapons = 0;
            foreach (var h in MilkCatalog.Heroes) if (MilkAccount.Owns(h)) heroes++;
            foreach (var w in MilkCatalog.Primaries) if (MilkAccount.Owns(w)) weapons++;
            profExtra.text = "Lecheras <b>" + p.milkDelivered + "</b>    Mejor puntaje <b>" + p.bestScore + "</b>    Promedio <b>" + p.KillsPerDeath.ToString("0.00") +
                             "</b>    Héroes <b>" + heroes + "/" + MilkCatalog.Heroes.Length + "</b>    Armas <b>" + weapons + "/" + MilkCatalog.Primaries.Length + "</b>";

            int got = 0;
            Color[] palette = { Teal, Coral, Teal, Gold };
            for (int i = 0; i < medalRows.Count; i++)
            {
                var d = MilkAchievements.All[i];
                var r = medalRows[i];
                bool has = MilkAchievements.Has(p, d.id);
                if (has) got++;
                r.outer.color = has ? Color.white : new Color(0.62f, 0.55f, 0.5f, 1f);
                r.inner.color = has ? palette[i % palette.Length] : new Color(0.78f, 0.71f, 0.65f, 1f);
                r.icon.color = has ? Color.white : new Color(1f, 1f, 1f, 0.75f);
                int now = Mathf.Min(d.value(p), d.goal);
                r.progress.text = has ? "<color=#E0A22E>¡Conseguida!  +" + d.diamonds + " diamantes</color>" : now + " / " + d.goal + "   ·   +" + d.diamonds + " diamantes";
                r.progress.color = has ? Gold : BrownSoft;
                if (i < medalBadgeTags.Count) medalBadgeTags[i].SetActive(MilkLoadout.Badge == i);
            }
            medalsCount.text = got + " / " + MilkAchievements.All.Length + " · toca una: insignia";
        }
    }
}
