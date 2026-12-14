using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static MilkArena.MilkUi;

namespace MilkArena
{
    /// <summary>
    /// Menú v2 al estilo de las láminas del Word (U04-U10): inicio con el osito 3D en su pedestal y los mapas a la derecha,
    /// y pantallas de Héroes, Armas y Perfil con la barra de arriba. Ventanas: salas públicas, ajustes, compra y cuenta.
    /// </summary>
    public partial class MilkMenu : MonoBehaviour
    {
        const string NameKey = "milk.name";

        enum Page { Home, Heroes, Weapons, Profile, Wear }

        MilkArt art;
        GameObject root;
        RectTransform canvasRect;
        Image background;
        GameObject homePage, heroesPage, weaponsPage, profilePage, wearPage;
        Page page = Page.Home;
        TextMeshProUGUI status, roomsStatus;
        bool busy;

        void Awake()
        {
            art = MilkArt.I;
            Build();
        }

        void Start()
        {
            MilkNetwork.I.StatusChanged += OnStatus;
            MilkLoadout.Changed += RefreshAll;
            RefreshAll();
            BootAccount();
            TryShowStoryFirstTime();
        }

        void OnDestroy()
        {
            if (MilkNetwork.I != null) MilkNetwork.I.StatusChanged -= OnStatus;
            MilkLoadout.Changed -= RefreshAll;
            MilkAccount.Changed -= OnAccountChanged;
        }

        void OnStatus(string text)
        {
            busy = false;
            SetStatus(text);
        }

        void SetStatus(string text)
        {
            if (status != null) status.text = text;
            if (roomsStatus != null) roomsStatus.text = text;
        }

        public void Show(string message)
        {
            root.SetActive(true);
            ShowPage(Page.Home);
            RefreshTutorialButton();
            RefreshAll();
            SetStatus(message);
            busy = false;
        }

        public void Hide()
        {
            CancelSearch();
            root.SetActive(false);
        }

        // ------------------------------------------------------------ armado

        void Build()
        {
            var go = new GameObject("Menú", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            root = go;
            canvasRect = go.GetComponent<RectTransform>();
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1234f, 588f);
            scaler.matchWidthOrHeight = 1f;

            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            // Fondo: cielo cálido de la granja (cubre todo, sin deformarse)
            background = Img(go.transform, "bg_menu", CC, Vector2.zero, new Vector2(1672f, 941f) * 0.625f, null, true);
            background.preserveAspect = false;
            var fit = background.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1672f / 941f;

            homePage = Page_(go.transform, "Inicio");
            heroesPage = Page_(go.transform, "Héroes");
            weaponsPage = Page_(go.transform, "Armas");
            profilePage = Page_(go.transform, "Perfil");
            wearPage = Page_(go.transform, "Ropa");

            BuildHome(homePage.transform);
            BuildHeroes(heroesPage.transform);
            BuildWeapons(weaponsPage.transform);
            BuildProfilePage(profilePage.transform);
            BuildWearPage(wearPage.transform);
            BuildRooms(go.transform);
            BuildSettings(go.transform);
            BuildAccountUi(go.transform);
            BuildStory(go.transform);
            // Todo botón tiene que recibir el clic: algunos se armaban sobre paneles sin raycast
            // (filas de "Tu ropa", medallas) y no respondían al mouse
            foreach (var b in go.GetComponentsInChildren<Button>(true))
                if (b.targetGraphic != null) b.targetGraphic.raycastTarget = true;
            ShowPage(Page.Home);
        }

        GameObject Page_(Transform parent, string name)
        {
            var r = Fill(Rect(parent, name, CC, Vector2.zero, Vector2.zero));
            return r.gameObject;
        }

        /// <summary>Cantidades cortas para que quepan en la barra: 12.500 → 12,5 mil; 1.000.049 → 1 M.</summary>
        static string Short(long n)
        {
            if (n >= 1000000) return (n / 1000000f).ToString(n >= 10000000 ? "0" : "0.#", System.Globalization.CultureInfo.GetCultureInfo("es-ES")) + " M";
            if (n >= 10000) return (n / 1000f).ToString(n >= 100000 ? "0" : "0.#", System.Globalization.CultureInfo.GetCultureInfo("es-ES")) + " mil";
            return n.ToString();
        }

        void ShowPage(Page p)
        {
            CancelSearch();
            page = p;
            homePage.SetActive(p == Page.Home);
            heroesPage.SetActive(p == Page.Heroes);
            weaponsPage.SetActive(p == Page.Weapons);
            profilePage.SetActive(p == Page.Profile);
            wearPage.SetActive(p == Page.Wear);
            if (p == Page.Wear) viewWearItem = MilkWear.Pick(MilkLoadout.Wear, wearTab);
            background.sprite = S(p == Page.Home ? "bg_menu" : "bg_soft");
            if (p == Page.Heroes) { viewHero = MilkLoadout.Hero; viewTeam = Team.Milk; }
            if (p == Page.Weapons) viewWeapon = MilkLoadout.Primary;
            if (p == Page.Profile) RefreshProfilePage();
            RefreshAll();
        }

        // ------------------------------------------------------------ inicio (U05)

        TextMeshProUGUI barName, barLevel, barGold, barGems;
        Image barBadge;
        Button tutorialButton, storyButton;
        readonly List<(Image card, Image ring, GameObject check, int map)> mapCards = new List<(Image, Image, GameObject, int)>();

        void BuildHome(Transform page)
        {
            // Logo arriba a la izquierda
            var logo = Img(page, "logo", TL, new Vector2(152f, -74f), new Vector2(262f, 131f));
            logo.name = "Logo";

            // Columna de botones
            string[] labels = { "Jugar", "Héroes", "Armas", "Ropa", "Perfil", "Ajustes" };
            string[] icons = { "play", "bear", "gun", "crown", "person", "gear" };
            UnityEngine.Events.UnityAction[] actions =
            {
                () => ShowPage(Page.Home), () => ShowPage(Page.Heroes), () => ShowPage(Page.Weapons), () => ShowPage(Page.Wear), () => ShowPage(Page.Profile), OpenSettings,
            };
            for (int i = 0; i < labels.Length; i++)
            {
                Button(page, i == 0 ? "teal" : "brown", labels[i], icons[i], TL, new Vector2(112f, -172f - i * 56f), new Vector2(186f, 50f), actions[i], 23f);
            }

            // Osito 3D en su pedestal
            Img(page, "pedestal", CC, new Vector2(-118f, -150f), new Vector2(340f, 137f));
            ShowcaseView(page, new Vector2(-118f, 26f), 520f);

            // Enseñanza (si todavía no la hiciste se ve dorada)
            tutorialButton = Button(page, "gold", "¿Primera vez? ¡Aprende a jugar!", "star", CC, new Vector2(-118f, 214f), new Vector2(286f, 40f), StartTutorial, 17f);
            storyButton = Button(page, "cream", "Ver historia", "star", CC, new Vector2(-118f, 214f), new Vector2(166f, 40f), OpenStory, 17f);

            // Barra de tu cuenta arriba a la derecha
            var bar = Img(page, "topbar", TR, new Vector2(-253f, -50f), new Vector2(478f, 76f), null, true);
            bar.name = "Tu cuenta";
            var ring = Img(bar.transform, "avatar_ring", CC, new Vector2(-206f, 0f), new Vector2(86f, 86f));
            barBadge = Img(ring.transform, "badge_milk", CC, new Vector2(0f, -2f), new Vector2(60f, 74f));
            var avatarBtn = ring.gameObject.AddComponent<Button>();
            ring.raycastTarget = true;
            avatarBtn.onClick.AddListener(() => ShowPage(Page.Profile));
            barName = Text(bar.transform, "", 24f, Cream, true, CC, new Vector2(-88f, 12f), new Vector2(140f, 30f), TextAlignmentOptions.Left);
            barName.overflowMode = TextOverflowModes.Ellipsis;
            barLevel = Pill(bar.transform, "pill_teal", "Nivel 1", null, CC, new Vector2(-112f, -16f), new Vector2(96f, 26f), Cream, 15f);
            Img(bar.transform, "dot", CC, new Vector2(2f, 0f), new Vector2(3f, 40f), new Color(1f, 0.92f, 0.82f, 0.45f)).preserveAspect = false;
            Icon(bar.transform, "coin", new Vector2(34f, 1f), 38f, Color.white);
            barGold = Text(bar.transform, "0", 26f, Cream, true, CC, new Vector2(94f, 2f), new Vector2(76f, 32f), TextAlignmentOptions.Left);
            barGold.enableAutoSizing = true; barGold.fontSizeMin = 12f; barGold.fontSizeMax = 26f;
            Img(bar.transform, "dot", CC, new Vector2(138f, 0f), new Vector2(3f, 40f), new Color(1f, 0.92f, 0.82f, 0.45f)).preserveAspect = false;
            Icon(bar.transform, "gem", new Vector2(164f, 1f), 32f, Color.white);
            barGems = Text(bar.transform, "0", 26f, Cream, true, CC, new Vector2(212f, 2f), new Vector2(60f, 32f), TextAlignmentOptions.Left);
            barGems.enableAutoSizing = true; barGems.fontSizeMin = 12f; barGems.fontSizeMax = 26f;

            // Selección de mapa
            var panel = Panel(page, "panel_glass", TR, new Vector2(-230f, -290f), new Vector2(432f, 372f));
            panel.name = "Mapas";
            Img(panel.transform, "pill_teal", CC, new Vector2(-188f, 186f), new Vector2(30f, 8f));
            Img(panel.transform, "pill_teal", CC, new Vector2(188f, 186f), new Vector2(30f, 8f));
            Pill(panel.transform, "pill_dark", "SELECCIONA UN MAPA", "pin", CC, new Vector2(0f, 186f), new Vector2(300f, 42f), Cream, 19f);
            for (int i = 0; i < MilkCatalog.Maps.Length; i++) BuildMapCard(panel.transform, i, new Vector2(0f, 122f - i * 80f));

            // Abajo: salas públicas y JUGAR
            Button(page, "cream", "Salas públicas", "users", BC, new Vector2(-150f, 50f), new Vector2(262f, 62f), OpenRooms, 23f);

            // ¿Con quién juegas? Equipos parejos (lo normal), elegir Leche o Chocolate, o todos contra todos
            Text(page, "¿Con quién juegas?", 13f, Brown, true, BL, new Vector2(137f, 92f), new Vector2(220f, 18f));
            teamButton = Button(page, "brown", "", "users", BL, new Vector2(137f, 54f), new Vector2(230f, 54f), CycleTeamPref, 17f);
            RefreshTeamButton();
            var playWrap = Rect(page, "JUGAR", BR, new Vector2(-345f, 54f), new Vector2(300f, 82f));
            playWrap.gameObject.AddComponent<MilkPulse>();
            Button(playWrap, "teal", "JUGAR", "play", CC, Vector2.zero, new Vector2(300f, 82f), QuickPlay, 42f);
            var sp = Rect(page, "Brillos", BR, new Vector2(-345f, 58f), new Vector2(10f, 10f));
            Sparkles(sp, Vector2.zero, 150f, new Color(1f, 0.96f, 0.86f, 0.95f));

            status = Text(page, "", 15f, Brown, true, BR, new Vector2(-345f, 116f), new Vector2(430f, 24f));
            status.textWrappingMode = TextWrappingModes.Normal;
            status.overflowMode = TextOverflowModes.Ellipsis;
        }

        void BuildMapCard(Transform panel, int index, Vector2 pos)
        {
            var map = MilkCatalog.Maps[index];
            var card = Panel(panel, "slot", CC, pos, new Vector2(404f, 74f));
            card.name = "Mapa " + map.displayName;
            var b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = card;
            int value = index;
            b.onClick.AddListener(() => SelectMap(value));
            card.gameObject.AddComponent<MilkPress>();

            // Foto del mapa recortada (sin deformar)
            var clip = Rect(card.transform, "Foto", CC, new Vector2(-112f, 0f), new Vector2(164f, 60f));
            clip.gameObject.AddComponent<RectMask2D>();
            Sprite thumb = art.mapThumbs != null && art.mapThumbs.Length > index ? art.mapThumbs[index] : null;
            var pic = Rect(clip, "Imagen", CC, Vector2.zero, new Vector2(164f, 60f)).gameObject.AddComponent<Image>();
            pic.sprite = thumb;
            pic.raycastTarget = false;
            if (thumb != null)
            {
                var f = pic.gameObject.AddComponent<AspectRatioFitter>();
                f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                f.aspectRatio = thumb.rect.width / thumb.rect.height;
            }

            Text(card.transform, map.displayName, 23f, Brown, true, CC, new Vector2(84f, 13f), new Vector2(200f, 30f), TextAlignmentOptions.Left);
            var chip = Img(card.transform, "pill_cream", CC, new Vector2(58f, -15f), new Vector2(148f, 24f));
            var dot = Img(chip.transform, "dot", CC, new Vector2(-62f, 0f), new Vector2(24f, 24f), ModeColor(map.mode));
            Icon(dot.transform, ModeIcon(map.mode), Vector2.zero, 14f, Color.white);
            var t = Text(chip.transform, map.modeName, 13.5f, Brown, true, CC, new Vector2(10f, 0f), new Vector2(120f, 22f));
            t.overflowMode = TextOverflowModes.Ellipsis;

            var ring = Img(card.transform, "ring_white", CC, Vector2.zero, new Vector2(418f, 88f), Gold);
            var check = CheckBadge(card.transform, new Vector2(194f, 28f));
            mapCards.Add((card, ring, check, index));
        }

        void SelectMap(int value)
        {
            MilkLoadout.Map = value;
            // El mapa de fondo se precarga para que la partida empiece rápido
            if (MilkGame.Instance != null && !MilkNetwork.I.Busy) MilkGame.Instance.LoadMap(value, null);
            RefreshAll();
        }

        MilkShowcaseView ShowcaseView(Transform parent, Vector2 pos, float size)
        {
            var r = Rect(parent, "Vitrina", CC, pos, new Vector2(size, size));
            var v = r.gameObject.AddComponent<MilkShowcaseView>();
            v.raycastTarget = true;
            return v;
        }

        Button teamButton;
        static readonly string[] TeamPrefIcons = { "users", "drop", "drop", "swords" };
        static readonly string[] TeamPrefStyles = { "brown", "teal", "coral", "gold" };

        void CycleTeamPref()
        {
            MilkLoadout.TeamPref = (MilkLoadout.TeamPref + 1) % 4;
            RefreshTeamButton();
            string[] tips =
            {
                "Equipos parejos: el juego reparte a todos.",
                "Entras al equipo Leche (si hay lugar).",
                "Entras al equipo Chocolate (si hay lugar).",
                "Todos contra todos: la partida que crees será cada uno por su cuenta.",
            };
            SetStatus(tips[MilkLoadout.TeamPref]);
        }

        void RefreshTeamButton()
        {
            if (teamButton == null) return;
            int pref = MilkLoadout.TeamPref;
            SetStyle(teamButton, TeamPrefStyles[pref]);
            SetLabel(teamButton, MilkLoadout.TeamPrefNames[pref]);
            var ic = teamButton.transform.Find("Ícono");
            if (ic != null) ic.GetComponent<Image>().sprite = S("i_" + TeamPrefIcons[pref]);
        }

        void RefreshAll()
        {
            if (root == null) return;
            foreach (var c in mapCards)
            {
                bool on = c.map == MilkLoadout.Map;
                c.ring.gameObject.SetActive(on);
                c.check.SetActive(on);
                c.card.color = on ? Color.white : new Color(0.97f, 0.95f, 0.93f, 1f);
            }
            RefreshShowcase();
            RefreshHeroesPage();
            RefreshWeaponsPage();
            RefreshWearPage();
            RefreshAccountBar();
        }

        void RefreshShowcase()
        {
            var s = MilkShowcase.Ensure();
            s.FacingOffset = page == Page.Wear && wearTab == WearSlot.Back ? 180f : 0f;
            if (page == Page.Weapons) s.ShowWeapon(viewWeapon);
            else if (page == Page.Heroes) s.ShowHero(viewHero, viewTeam, MilkLoadout.Primary);
            else s.ShowHero(MilkLoadout.Hero, Team.Milk, MilkLoadout.Primary);
            // En la página Ropa se prueba la pieza elegida aunque no esté comprada
            s.SetWear(page == Page.Wear ? MilkWear.With(MilkLoadout.Wear, wearTab, viewWearItem) : MilkLoadout.Wear);
        }

        void RefreshAccountBar()
        {
            var p = MilkAccount.Profile;
            string name = p != null ? p.name : PlayerPrefs.GetString(NameKey, "Jugador");
            int level = p != null ? p.level : 1, gold = p != null ? p.gold : 0, gems = p != null ? p.diamonds : 0;
            if (barName != null)
            {
                barName.text = name;
                barLevel.text = "Nivel " + level;
                barGold.text = Short(gold);
                barGems.text = Short(gems);
            }
            foreach (var t in goldLabels) t.text = "ORO  <size=120%>" + Short(gold) + "</size>";
            foreach (var t in gemLabels) t.text = "<size=120%>" + Short(gems) + "</size>";
        }

        void Update()
        {
            // Música del lobby: suena mientras el menú está abierto y se apaga suave al entrar a jugar
            bool inStory = storyRoot != null && storyRoot.activeInHierarchy;
            MilkMusic.Tick(root.activeSelf,inStory);
            if (inStory)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseStory();
                else if (Input.GetKeyDown(KeyCode.LeftArrow)) PreviousStory();
                else if (Input.GetKeyDown(KeyCode.RightArrow)) NextStory();
                return;
            }
            if (!root.activeSelf) return;
            // ESC: cierra la ventana abierta o vuelve al inicio
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (quickSearching) CancelSearch();
                else if (buyRoot.activeSelf) buyRoot.SetActive(false);
                else if (settingsRoot.activeSelf) settingsRoot.SetActive(false);
                else if (roomsRoot.activeSelf) roomsRoot.SetActive(false);
                else if (page != Page.Home && !loginRoot.activeSelf) ShowPage(Page.Home);
            }
            if (roomsRoot.activeSelf && !querying && Time.unscaledTime >= nextRoomsQuery && MilkNetwork.I != null && !MilkNetwork.I.Busy) RefreshRooms();
        }

        // ------------------------------------------------------------ partidas

        string PlayerName()
        {
            var p = MilkAccount.Profile;
            string n = p != null && !string.IsNullOrWhiteSpace(p.name) ? p.name : PlayerPrefs.GetString(NameKey, "Jugador");
            PlayerPrefs.SetString(NameKey, n);
            return n;
        }

        bool Begin()
        {
            if (busy || MilkNetwork.I.Busy) return false;
            CancelSearch();
            busy = true;
            return true;
        }

        /// <summary>Crear sala: con bots se llena hasta 4 contra 4 (salen a medida que entran amigos); sin bots, solo personas.</summary>
        void CreateRelay() => CreateRelay(RoomBots);

        void CreateRelay(bool bots)
        {
            MilkNetwork.WithBots = bots;
            if (Begin()) MilkNetwork.I.StartRelayHost(PlayerName());
        }

        const string RoomBotsKey = "milk_room_bots";
        static bool RoomBots
        {
            get => PlayerPrefs.GetInt(RoomBotsKey, 1) == 1;
            set { PlayerPrefs.SetInt(RoomBotsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        Button botsButton;

        void ToggleRoomBots()
        {
            RoomBots = !RoomBots;
            RefreshBotsLabel();
        }

        void RefreshBotsLabel()
        {
            if (botsButton == null) return;
            SetLabel(botsButton, RoomBots ? "Con bots" : "Sin bots");
            var ic = botsButton.transform.Find("Ícono");
            if (ic != null) ic.GetComponent<Image>().sprite = S(RoomBots ? "i_bear" : "i_users");
        }

        void JoinRelay()
        {
            if (Begin()) MilkNetwork.I.StartRelayClient(PlayerName(), codeField.text);
        }

        void Practice()
        {
            MilkNetwork.WithBots = false;
            if (Begin()) MilkNetwork.I.StartPractice(PlayerName());
        }

        /// <summary>Partida 4 contra 4 con bots, en el mapa elegido: se juega el modo completo.</summary>
        void PracticeBots()
        {
            MilkNetwork.WithBots = true;
            if (Begin()) MilkNetwork.I.StartPractice(PlayerName());
        }

        bool quickSearching;
        int searchVersion;
        void CancelSearch()
        {
            searchVersion++;
            if (quickSearching) SetStatus("");
            quickSearching = false;
        }

        /// <summary>
        /// JUGAR (partida rápida): entra a la sala pública con más jugadores (si empatan, la de tu mapa).
        /// Si no hay ninguna crea una pública con bots; sin internet juega con bots en tu PC.
        /// </summary>
        async void QuickPlay()
        {
            if (busy || MilkNetwork.I.Busy || quickSearching) return;
            var request = ++searchVersion;
            quickSearching = true;
            SetStatus("Buscando una sala con lugar...");
            List<MilkRooms.Room> rooms = null;
            bool failed = false;
            try { rooms = await MilkRooms.I.Query(); }
            catch (System.Exception e) { failed = true; Debug.LogWarning("[Milk Arena] Partida rápida: " + e.Message); }
            finally { if (request == searchVersion) quickSearching = false; }
            if (this == null || request != searchVersion || !root.activeInHierarchy || busy || MilkNetwork.I.Busy) return;

            if (rooms != null && rooms.Count > 0)
            {
                var best = rooms[0];
                foreach (var r in rooms)
                {
                    bool more = r.players > best.players;
                    bool sameButMine = r.players == best.players && r.map == MilkLoadout.Map && best.map != MilkLoadout.Map;
                    if (more || sameButMine) best = r;
                }
                Debug.Log("[PRUEBA] partida rápida: entra a " + best.name + " " + best.players + "/" + best.max);
                SetStatus("Entrando a " + best.name + "...");
                if (Begin()) MilkNetwork.I.StartRelayClient(PlayerName(), best.code);
            }
            else if (failed)
            {
                Debug.Log("[PRUEBA] partida rápida: sin internet, juega con bots");
                SetStatus("Sin conexión: juegas con bots en tu PC.");
                PracticeBots();
            }
            else
            {
                Debug.Log("[PRUEBA] partida rápida: no hay salas, crea una pública");
                SetStatus("No hay salas abiertas: creando una pública con bots...");
                MilkRooms.Public = true;
                RefreshPublicLabel();
                CreateRelay(true);
            }
        }

        void StartTutorial()
        {
            if (busy || MilkNetwork.I.Busy) return;
            busy = true;
            if (roomsRoot != null) roomsRoot.SetActive(false);
            MilkTutorial.Begin(PlayerName());
        }

        void RefreshTutorialButton()
        {
            if (tutorialButton == null) return;
            // Ya hecha: el botón se va del inicio (queda "Cómo jugar" en Salas)
            tutorialButton.gameObject.SetActive(!MilkTutorial.Done);
            if (storyButton != null)
            {
                bool done=MilkTutorial.Done;
                storyButton.gameObject.SetActive(true);
                ((RectTransform)tutorialButton.transform).anchoredPosition = new Vector2(-194,214);
                ((RectTransform)storyButton.transform).anchoredPosition = new Vector2(done ? -118 : 42,214);
            }
        }

        // ------------------------------------------------------------ salas públicas (ventana)

        const int RoomRows = 4;
        const float RoomsEvery = 5f;

        struct RoomRow
        {
            public GameObject root;
            public TextMeshProUGUI label;
            public string code;
        }

        readonly RoomRow[] roomRows = new RoomRow[RoomRows];
        GameObject roomsRoot;
        TextMeshProUGUI roomsEmpty;
        Button publicButton;
        TMP_InputField codeField;
        float nextRoomsQuery;
        bool querying;

        void BuildRooms(Transform canvas)
        {
            roomsRoot = Overlay(canvas, "Salas");
            var card = Panel(roomsRoot.transform, "panel", CC, new Vector2(0f, -4f), new Vector2(600f, 520f));
            WindowTitle(card.transform, "Salas públicas", "users", 230f);
            CloseButton(card.transform, () => roomsRoot.SetActive(false));

            for (int i = 0; i < RoomRows; i++) BuildRoomRow(card.transform, i, new Vector2(0f, 168f - i * 50f));
            roomsEmpty = Text(card.transform, "", 16f, BrownSoft, false, CC, new Vector2(0f, 120f), new Vector2(520f, 60f));
            roomsEmpty.textWrappingMode = TextWrappingModes.Normal;

            // Crear sala (pública o privada) y unirse con código
            Button(card.transform, "teal", "Crear sala", "plus", CC, new Vector2(-168f, -48f), new Vector2(210f, 52f), CreateRelay, 22f);
            publicButton = Button(card.transform, "cream", "Pública", "users", CC, new Vector2(4f, -48f), new Vector2(126f, 52f), TogglePublic, 18f);
            Text(card.transform, "Quién puede entrar", 12f, BrownSoft, false, CC, new Vector2(4f, -82f), new Vector2(150f, 16f));
            botsButton = Button(card.transform, "cream", "Con bots", "bear", CC, new Vector2(170f, -48f), new Vector2(150f, 52f), ToggleRoomBots, 18f);
            Text(card.transform, "Bots o solo amigos", 12f, BrownSoft, false, CC, new Vector2(170f, -82f), new Vector2(160f, 16f));
            codeField = Field(card.transform, "Código del amigo", "lock", new Vector2(-104f, -120f), new Vector2(330f, 46f));
            codeField.characterLimit = 12;
            Button(card.transform, "brown", "Unirse", "play", CC, new Vector2(150f, -120f), new Vector2(150f, 48f), JoinRelay, 20f);

            // Otras formas de jugar
            Button(card.transform, "gold", "Jugar con bots", "bear", CC, new Vector2(-180f, -194f), new Vector2(190f, 50f), PracticeBots, 18f);
            Button(card.transform, "brown", "Practicar solo", "crosshair", CC, new Vector2(10f, -194f), new Vector2(180f, 50f), Practice, 18f);
            Button(card.transform, "cream", "Cómo jugar", "star", CC, new Vector2(190f, -194f), new Vector2(170f, 50f), StartTutorial, 18f);

            roomsStatus = Text(card.transform, "", 14f, Brown, true, CC, new Vector2(0f, -236f), new Vector2(540f, 22f));
            roomsStatus.overflowMode = TextOverflowModes.Ellipsis;
            RefreshPublicLabel();
            RefreshBotsLabel();
            roomsRoot.SetActive(false);
        }

        void BuildRoomRow(Transform panel, int index, Vector2 pos)
        {
            var r = Panel(panel, "slot", CC, pos, new Vector2(540f, 46f), false);
            r.name = "Sala " + index;
            Icon(r.transform, "users", new Vector2(-244f, 0f), 22f, Teal);
            var label = Text(r.transform, "", 16f, Brown, false, CC, new Vector2(-60f, 1f), new Vector2(340f, 30f), TextAlignmentOptions.Left);
            label.overflowMode = TextOverflowModes.Ellipsis;
            int i = index;
            Button(r.transform, "teal", "Entrar", null, CC, new Vector2(212f, 1f), new Vector2(100f, 38f), () => JoinRoom(i), 17f);
            roomRows[index] = new RoomRow { root = r.gameObject, label = label };
            r.gameObject.SetActive(false);
        }

        void OpenRooms()
        {
            CancelSearch();
            roomsRoot.SetActive(true);
            roomsRoot.transform.SetAsLastSibling();
            nextRoomsQuery = 0f;
        }

        async void RefreshRooms()
        {
            querying = true;
            nextRoomsQuery = Time.unscaledTime + RoomsEvery;
            try
            {
                var rooms = await MilkRooms.I.Query();
                if (this == null) return;
                for (int i = 0; i < RoomRows; i++)
                {
                    bool show = i < rooms.Count;
                    roomRows[i].root.SetActive(show);
                    if (!show) continue;
                    var room = rooms[i];
                    roomRows[i].code = room.code;
                    roomRows[i].label.text = "<b>" + room.name + "</b>  ·  " + MilkCatalog.Map(room.map).displayName + "  ·  " + room.players + "/" + room.max;
                }
                roomsEmpty.text = rooms.Count == 0 ? "No hay salas públicas ahora.\n¡Crea una y aparecerá aquí para todos!" : "";
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Milk Arena] Lista de salas: " + e.Message);
                for (int i = 0; i < RoomRows; i++) roomRows[i].root.SetActive(false);
                roomsEmpty.text = "No se pudo cargar la lista de salas.\nRevisa tu internet; con código sigue funcionando.";
                nextRoomsQuery = Time.unscaledTime + 10f;
            }
            finally
            {
                querying = false;
            }
        }

        void JoinRoom(int index)
        {
            string code = roomRows[index].code;
            if (string.IsNullOrEmpty(code)) return;
            if (Begin()) MilkNetwork.I.StartRelayClient(PlayerName(), code);
        }

        void TogglePublic()
        {
            MilkRooms.Public = !MilkRooms.Public;
            RefreshPublicLabel();
        }

        void RefreshPublicLabel()
        {
            if (publicButton == null) return;
            SetLabel(publicButton, MilkRooms.Public ? "Pública" : "Privada");
            var ic = publicButton.transform.Find("Ícono");
            if (ic != null) ic.GetComponent<Image>().sprite = S(MilkRooms.Public ? "i_users" : "i_lock");
        }

        // ------------------------------------------------------------ piezas compartidas

        GameObject Overlay(Transform canvas, string name)
        {
            var r = Fill(Rect(canvas, name, CC, Vector2.zero, Vector2.zero));
            var img = r.gameObject.AddComponent<Image>();
            img.color = new Color(0.27f, 0.16f, 0.11f, 0.55f);
            img.raycastTarget = true;
            return r.gameObject;
        }

        void WindowTitle(Transform card, string title, string icon, float width)
        {
            float top = ((RectTransform)card).sizeDelta.y * 0.5f;
            Img(card, "pill_teal", CC, new Vector2(-width * 0.5f - 30f, top - 4f), new Vector2(30f, 8f));
            Img(card, "pill_teal", CC, new Vector2(width * 0.5f + 30f, top - 4f), new Vector2(30f, 8f));
            Pill(card, "pill_dark", title, icon, CC, new Vector2(0f, top - 4f), new Vector2(width, 46f), Cream, 23f);
        }

        void CloseButton(Transform card, UnityEngine.Events.UnityAction action)
        {
            var size = ((RectTransform)card).sizeDelta;
            var b = Img(card, "round_btn", CC, new Vector2(size.x * 0.5f - 14f, size.y * 0.5f - 14f), new Vector2(40f, 40f), null, true);
            var btn = b.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(action);
            b.gameObject.AddComponent<MilkPress>();
            var x = Icon(b.transform, "plus", Vector2.zero, 20f, Brown);
            x.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        /// <summary>Campo de texto con ícono a la izquierda y una rayita (como en U04).</summary>
        TMP_InputField Field(Transform parent, string hint, string icon, Vector2 pos, Vector2 size)
        {
            var img = Img(parent, "field", CC, pos, size, null, true);
            img.name = "Campo " + hint;
            float left = 14f;
            if (!string.IsNullOrEmpty(icon))
            {
                Icon(img.transform, icon, new Vector2(-size.x * 0.5f + 30f, 0f), 22f, Brown);
                Img(img.transform, "dot", CC, new Vector2(-size.x * 0.5f + 52f, 0f), new Vector2(2f, size.y * 0.5f), new Color(0.6f, 0.45f, 0.36f, 0.6f)).preserveAspect = false;
                left = 62f;
            }
            var area = Rect(img.transform, "Área", CC, Vector2.zero, Vector2.zero);
            Fill(area, left, 4f, 16f, 4f);
            area.gameObject.AddComponent<RectMask2D>();

            var placeholder = Text(area, hint, 18f, new Color(0.6f, 0.47f, 0.4f, 0.85f), false, CC, Vector2.zero, Vector2.zero, TextAlignmentOptions.MidlineLeft);
            Fill(placeholder.rectTransform);
            var content = Text(area, "", 18f, Brown, false, CC, Vector2.zero, Vector2.zero, TextAlignmentOptions.MidlineLeft);
            Fill(content.rectTransform);

            var field = img.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = img;
            field.textViewport = area;
            field.textComponent = content;
            field.placeholder = placeholder;
            field.fontAsset = art.fontPlain;
            field.pointSize = 18f;
            field.characterLimit = 20;
            field.caretColor = Brown;
            field.selectionColor = new Color(0.17f, 0.7f, 0.66f, 0.35f);
            return field;
        }
    }
}
