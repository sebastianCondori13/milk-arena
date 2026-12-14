using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MilkArena
{
    /// <summary>Puente local entre la partida, los efectos, el HUD y el menú. Cada PC tiene el suyo.</summary>
    [DefaultExecutionOrder(-100)]
    public class MilkGame : MonoBehaviour
    {
        public static MilkGame Instance { get; private set; }
        public static PlayerController Player { get; private set; }

        /// <summary>Mapa cargado ahora mismo (-1 mientras carga). Cada mapa es una escena aparte con su luz y su fondo.</summary>
        public static int LoadedMap { get; private set; } = -1;
        static bool loadingMap;

        public static bool MapReady(int index) => !loadingMap && LoadedMap == index && MapInfo.I != null;

        public MilkHud hud;
        public MilkMenu menu;

        public bool Paused { get; private set; }

        int shownMilk = -1, shownChoco = -1;
        GameMode? shownMode;
        float localDeadAt = -1f;

        void Awake()
        {
            Instance = this;
            Player = null;
            MilkGame.ApplyFrameSync();
            UseNativeResolution();
            DummyBot.Moves = false;
            DummyBot.Shoots = false;
            MilkInput.Blocked = true;
            MilkInput.TestMode = false;
            Sfx.Prepare();
        }

        void Start()
        {
            // Si el mapa ya está abierto en el Editor, se usa ese
            for (int i = 0; i < MilkCatalog.Maps.Length; i++)
            {
                var open = SceneManager.GetSceneByName(MilkCatalog.Maps[i].sceneName);
                if (!open.isLoaded) continue;
                LoadedMap = i;
                RememberMapRoots(open);
            }
            ShowMenu("");
            LoadMap(MilkLoadout.Map, null);
        }

        void OnEnable()
        {
            MilkPost.Ensure();
            Combatant.AnyDamaged += OnDamaged;
            Combatant.AnyDied += OnDied;
            Combatant.AnyRevived += OnRevived;
            Combatant.AnyHealed += OnHealed;
            Combatant.AnyBodyHit += OnBodyHit;
            Combatant.AnyBodyDestroyed += OnBodyDestroyed;
        }

        void OnDisable()
        {
            Combatant.AnyDamaged -= OnDamaged;
            Combatant.AnyDied -= OnDied;
            Combatant.AnyRevived -= OnRevived;
            Combatant.AnyHealed -= OnHealed;
            Combatant.AnyBodyHit -= OnBodyHit;
            Combatant.AnyBodyDestroyed -= OnBodyDestroyed;
        }

        // ------------------------------------------------------------ mapas

        /// <summary>Carga un mapa (y descarga el anterior). Llama a done cuando ya se puede jugar en él.</summary>
        public void LoadMap(int index, Action done)
        {
            StartCoroutine(LoadMapRoutine(Mathf.Clamp(index, 0, MilkCatalog.Maps.Length - 1), done));
        }

        IEnumerator LoadMapRoutine(int index, Action done)
        {
            while (loadingMap) yield return null;
            if (LoadedMap == index && MapInfo.I != null)
            {
                done?.Invoke();
                yield break;
            }
            loadingMap = true;
            var core = gameObject.scene;
            // Lo que se cree mientras cambia el mapa va a la escena principal, no a la que se está borrando
            SceneManager.SetActiveScene(core);
            if (LoadedMap >= 0)
            {
                var old = SceneManager.GetSceneByName(MilkCatalog.Maps[LoadedMap].sceneName);
                if (old.isLoaded)
                {
                    // Los jugadores, la partida y los efectos se crearon dentro del mapa (era la escena activa).
                    // Se rescatan antes de descargarlo: si no, quien se une desde otro mapa queda flotando sin partida.
                    foreach (var root in old.GetRootGameObjects())
                        if (!mapRoots.Contains(root)) SceneManager.MoveGameObjectToScene(root, core);
                    yield return SceneManager.UnloadSceneAsync(old);
                }
            }
            LoadedMap = -1;
            string sceneName = MilkCatalog.Maps[index].sceneName;
            yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName(sceneName);
            RememberMapRoots(scene);
            // La escena activa decide el cielo
            if (scene.IsValid()) SceneManager.SetActiveScene(scene);
            LoadedMap = index;
            loadingMap = false;
            Debug.Log("[Milk Arena] Mapa listo: " + MilkCatalog.Maps[index].displayName);
            done?.Invoke();
        }

        /// <summary>Lo que trae el archivo del mapa. Todo lo demás que esté en su escena se creó jugando.</summary>
        static readonly System.Collections.Generic.HashSet<GameObject> mapRoots = new System.Collections.Generic.HashSet<GameObject>();

        static void RememberMapRoots(Scene scene)
        {
            mapRoots.Clear();
            if (scene.IsValid() && scene.isLoaded)
                foreach (var root in scene.GetRootGameObjects()) mapRoots.Add(root);
        }

        /// <summary>Sincronizar con la pantalla evita los tirones y cortes de imagen en un monitor de 60 Hz.</summary>
        public static void ApplyFrameSync()
        {
            QualitySettings.vSyncCount = MilkInput.VSync ? 1 : 0;
            Application.targetFrameRate = MilkInput.VSync ? -1 : 240;
            QualitySettings.maxQueuedFrames = 1;
        }

        /// <summary>Siempre a la resolución real de la pantalla: una resolución menor es lo que se ve pixelado.</summary>
        static void UseNativeResolution()
        {
#if !UNITY_EDITOR
            foreach (string arg in System.Environment.GetCommandLineArgs())
                if (arg == "-screen-width" || arg == "-screen-fullscreen") return;
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
#endif
        }

        static void ToggleFullscreen()
        {
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else
                Screen.SetResolution(Display.main.systemWidth * 3 / 4, Display.main.systemHeight * 3 / 4, FullScreenMode.Windowed);
        }

        // ------------------------------------------------------------ entrar y salir

        public void BindLocal(PlayerController player)
        {
            Player = player;
            var cam = MilkCamera.Instance;
            player.cam = cam;
            cam.target = player;
            hud.Bind(player);
            hud.SetVisible(true);
            menu.Hide();
            SetPaused(false);
            localDeadAt = -1f;
            shownMilk = -1;
            // El mensaje y los íconos del modo se ponen en Update: la partida puede aparecer después que el jugador
            shownMode = null;
            hud.SetLoadoutBarVisible(false);
            string code = MilkNetwork.I != null ? MilkNetwork.I.JoinCode : "";
            hud.SetJoinCode(code);
            if (!string.IsNullOrEmpty(code) && player.Combatant.IsHost)
            {
                // Listo para pegarlo en el chat con tu amigo
                GUIUtility.systemCopyBuffer = code;
                hud.ShowMessage("Código copiado: " + code + ". Pégaselo a tu amigo.");
            }
        }

        public void OnLeftMatch(string reason)
        {
            Debug.Log("[Milk Arena] De vuelta al menú. " + reason);
            ShowMenu(reason);
        }

        public void ShowMenu(string message)
        {
            Player = null;
            localDeadAt = -1f;
            GrenadeStatus.BlindUntil = GrenadeStatus.SlowUntil = AbilityController.RadarUntil = -10f;
            if (MilkCamera.Instance != null) MilkCamera.Instance.target = null;
            MilkResults.ClearRound();
            hud.Bind(null);
            hud.SetVisible(false);
            hud.SetPauseVisible(false);
            hud.SetLoadoutBarVisible(false);
            Paused = false;
            MilkInput.Blocked = true;
            SetCursor(false);
            menu.Show(message);
        }

        public void LeaveMatch()
        {
            MilkNetwork.I.Leave();
            ShowMenu("");
        }

        // ------------------------------------------------------------ cada cuadro

        void Update()
        {
            var match = MilkMatch.I;
            if (Player == null || match == null) return;

            HandleKeys();

            bool ffa = MilkMatch.FreeForAll;
            if (shownMode != match.Mode || shownFfa != ffa)
            {
                shownMode = match.Mode;
                shownFfa = ffa;
                hud.SetModeIcons(match.Mode);
                hud.SetFreeForAll(ffa);
                if (ffa)
                    hud.ShowMessage("Todos contra todos  ·  Primero en lograr " + MilkMatch.FreeForAllWinKills + " bajas");
                else if (string.IsNullOrEmpty(MilkNetwork.I != null ? MilkNetwork.I.JoinCode : ""))
                    hud.ShowMessage(match.Mode == GameMode.Escort ? "Protege tu caracol y frena al rival  ·  F pide apoyo"
                        : match.Mode == GameMode.Pump ? "Mantén el centro para bombear  ·  F pide apoyo"
                        : match.Mode == GameMode.Deathmatch ? "Gravedad baja  ·  30 bajas para ganar  ·  F pide apoyo"
                        : "Lleva 4 lecheras a tu base  ·  F pide apoyo");
            }

            int milk = match.milkScore.Value, choco = match.chocoScore.Value;
            if (ffa)
            {
                // Píldora izquierda: tus bajas. Derecha: las del que va primero (sin contarte)
                var me = Player.Combatant;
                var leader = MilkMatch.FreeForAllLeader(me);
                milk = me.netKills.Value;
                choco = leader != null ? leader.netKills.Value : 0;
            }
            if (milk != shownMilk || choco != shownChoco)
            {
                shownMilk = milk;
                shownChoco = choco;
                hud.SetScore(milk, choco, match.WinScore);
            }
            hud.SetTimer(match.timeLeft.Value);
            hud.Guide(match, Player.Combatant);
            hud.SetPump(match.Mode == GameMode.Pump, match.pumpFill.Value, match.pumpTeam.Value, match.pumpState.Value);
            if (MapInfo.I != null && match.Mode == GameMode.CaptureMilk) MapInfo.I.UpdateJarLevels(milk, choco, Time.deltaTime);

            // En quien se une, el aviso de muerte (RPC) puede llegar antes que netDead: se espera un momento antes
            // de darlo por revivido. Y si el aviso se perdió, igual se abre el panel al ver netDead.
            bool dead = Player.Combatant.Dead;
            if (localDeadAt < 0f && dead) EnterDead();
            if (localDeadAt >= 0f && !dead && Time.time - localDeadAt > 0.8f) OnRevived(Player.Combatant);
            if (localDeadAt >= 0f)
            {
                hud.ShowRespawn(localDeadAt + MilkTuning.I.respawnSeconds - Time.time);
                if (dead && !Paused && Cursor.lockState == CursorLockMode.Locked) SetCursor(false);
            }
        }

        void EnterDead()
        {
            localDeadAt = Time.time;
            hud.SetLoadoutBarVisible(true);
            if (!Paused) SetCursor(false);
        }

        bool shownFfa;

        /// <summary>Pasarse al otro equipo (tecla B o el botón de la pausa).</summary>
        public void SwitchTeam()
        {
            if (Player == null || Player.Combatant == null) return;
            if (MilkMatch.FreeForAll) { hud.ShowMessage("En todos contra todos no hay equipos."); return; }
            Player.Combatant.RequestSwitchTeam();
        }

        void HandleKeys()
        {
            if (Input.GetKeyDown(KeyCode.F11)) ToggleFullscreen();
            if (Input.GetKeyDown(KeyCode.Escape)) SetPaused(!Paused);
            if (Paused) return;

            // Muerto se usa el ratón para elegir héroe y arma en la barra de abajo
            bool dead = Player.Combatant.Dead;
            if (!dead && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0) && !hud.PointerOverPanel) SetCursor(true);
            if (Input.GetKeyDown(KeyCode.H)) hud.ToggleHelp();
            if (!dead && Input.GetKeyDown(KeyCode.F) && !MilkInput.TestMode) Player.Combatant.CallForHelp();
            if (Input.GetKeyDown(KeyCode.T)) ToggleAutoFire();
            if (Input.GetKeyDown(KeyCode.B)) SwitchTeam();
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) ChangeSensitivity(0.1f);
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) ChangeSensitivity(-0.1f);

            // Herramientas de prueba, solo para quien creó la partida
            var match = MilkMatch.I;
            if (match == null || !match.IsServer) return;
            if (Input.GetKeyDown(KeyCode.F1))
            {
                DummyBot.Moves = !DummyBot.Moves;
                hud.ShowNotice(DummyBot.Moves ? "Muñecos: se mueven" : "Muñecos: quietos");
            }
            if (Input.GetKeyDown(KeyCode.F2))
            {
                DummyBot.Shoots = !DummyBot.Shoots;
                hud.ShowNotice(DummyBot.Shoots ? "Muñecos: disparan" : "Muñecos: no disparan");
            }
            if (Input.GetKeyDown(KeyCode.F3))
            {
                match.ServerAddTestBots();
                hud.ShowNotice("Más rivales en el mapa");
            }
        }

        public void ToggleAutoFire()
        {
            MilkInput.AutoFire = !MilkInput.AutoFire;
            hud.ShowNotice(MilkInput.AutoFire ? "Disparo automático: activado" : "Disparo automático: apagado (solo manual)");
        }

        void ChangeSensitivity(float delta)
        {
            MilkInput.Sensitivity += delta;
            hud.ShowNotice("Sensibilidad: " + MilkInput.Sensitivity.ToString("0.0"));
        }

        public void SetPaused(bool value)
        {
            Paused = value;
            MilkInput.Blocked = value;
            hud.SetPauseVisible(value);
            SetCursor(!value && !(Player != null && Player.Combatant.Dead));
        }

        static void SetCursor(bool locked)
        {
            if (MilkInput.TestMode) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus && !Paused && Player != null && !Player.Combatant.Dead && Application.isPlaying) SetCursor(true);
        }

        // ------------------------------------------------------------ eventos de combate

        void OnDamaged(Combatant victim, DamageInfo info)
        {
            if (info.kind != DamageKind.Fall) Fx.I.HitCharacter(info.point, info.direction, victim.team);
            if (victim.rig != null) victim.rig.Flash();
            if (Player == null) return;

            if (info.attacker == Player.Combatant && victim != Player.Combatant)
            {
                bool head = info.zone == HitZone.Head;
                hud.ShowDamage(info.amount, head, info.longRange);
                hud.ShowHitmarker(victim.Hp <= 0f);
                Sfx.Play2D(head ? Sfx.Id.HitHead : Sfx.Id.HitBody, head ? 0.7f : 0.55f);
            }

            if (victim == Player.Combatant && info.kind != DamageKind.Fall)
            {
                hud.OnPlayerHurt(info.amount);
                MilkPost.Hurt(info.amount);
                Sfx.Play2D(Sfx.Id.Hurt, 0.8f);
                if (info.attacker != null && info.attacker != victim) Fx.I.ShowDamageArrow(Player.transform, info.attacker.transform.position);
                Player.cam.Shake(0.16f);
            }
        }

        void OnDied(Combatant victim, DamageInfo info)
        {
            if (victim.objective) Fx.I.SnailPop(victim.Center, victim.team);
            else Fx.I.Death(victim.Center, victim.team);
            Sfx.Play3D(Sfx.Id.Splat, victim.Center, 1f);
            // El caracol desaparece; los jugadores dejan su cuerpo en el piso (lo maneja Combatant)
            if (victim.rig != null && victim.objective) victim.rig.SetVisible(false);

            string killer = info.attacker != null ? info.attacker.displayName : "?";
            if (info.kind != DamageKind.Fall)
                hud.AddKill(killer, info.weaponIndex, info.kind, victim.displayName, info.attacker != null ? info.attacker.team : Team.Milk);

            if (Player == null) return;
            if (info.attacker == Player.Combatant && victim != Player.Combatant)
            {
                Sfx.Play2D(Sfx.Id.Kill, 0.65f);
                if (!victim.objective)
                {
                    hud.ShowKill(victim.displayName, victim.team);
                    // Golpecito de cámara: un zoom rápido que vuelve solo
                    Player.cam.Cam.fieldOfView -= 6f;
                    Player.cam.Shake(0.12f);
                }
            }
            if (victim == Player.Combatant) EnterDead();
            else if (!victim.objective && info.kind == DamageKind.Fall) hud.AddGhostLabel(victim.displayName, victim.Center);
        }

        void OnBodyHit(Combatant body, DamageInfo info)
        {
            Fx.I.HitCharacter(info.point, info.direction, body.team);
            if (body.rig != null) body.rig.Flash();
            if (Player != null && info.attacker == Player.Combatant)
            {
                hud.ShowDamage(info.amount, false, info.longRange);
                hud.ShowHitmarker(false);
                Sfx.Play2D(Sfx.Id.HitBody, 0.7f);
            }
        }

        void OnBodyDestroyed(Combatant body)
        {
            Vector3 at = body.transform.position + Vector3.up * 0.35f;
            Fx.I.Death(at, body.team);
            // La tumbita revienta como burbuja
            Sfx.Play3D(Sfx.Id.BubblePop, at, 1f);
            Sfx.Play3D(Sfx.Id.Splat, at, 0.45f);
            hud.AddGhostLabel(body.displayName, at);
            if (Player != null && body == Player.Combatant) hud.ShowNotice("Destruyeron tu cuerpo: ya no te pueden revivir");
        }

        void OnRevived(Combatant who)
        {
            if (Player != null && who == Player.Combatant)
            {
                localDeadAt = -1f;
                hud.HideRespawn();
                hud.SetLoadoutBarVisible(false);
                if (!Paused) SetCursor(true);
            }
        }

        void OnHealed(Combatant target, Combatant healer, float amount)
        {
            if (Player == null) return;
            if (healer == Player.Combatant) hud.ShowHeal(amount, target.objective);
            else if (target == Player.Combatant) hud.ShowNotice(localDeadAt > 0f ? "¡Te revivió " + (healer != null ? healer.displayName : "un médico") + "!" : "+" + Mathf.RoundToInt(amount) + " de vida");
        }

        // ------------------------------------------------------------ mortero de otros jugadores

        public static void RunMortarVisual(Vector3 target, float delay)
        {
            if (Instance != null) Instance.StartCoroutine(Instance.MortarVisual(target, delay));
        }

        IEnumerator MortarVisual(Vector3 target, float delay)
        {
            float left = delay;
            var t = MilkTuning.I;
            while (left > 0f)
            {
                Fx.I.Ground(target, Vector3.up, t.mortarRadius * 2f, Fx.Cell.Target, new Color(1f, 1f, 1f, 0.8f));
                left -= Time.deltaTime;
                yield return null;
            }
            Fx.I.Explosion(target, t.mortarRadius);
            Sfx.Play3D(Sfx.Id.Explosion, target, 1f);
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
