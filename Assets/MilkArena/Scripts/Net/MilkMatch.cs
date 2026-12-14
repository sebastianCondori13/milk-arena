using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Reglas de la partida. Corre en el host y se replica a todos.
    /// - Captura la leche (Granja): cada equipo lleva su lechera desde la isla rival a su frasco. Gana quien llena 4.
    /// - Escolta (Bosque nocturno): sale un caracol por equipo cada minuto, 5 en total. Dañar el caracol rival da puntos,
    ///   hasta 25 por caracol. Gana quien llega a 100 o quien tenga más al acabar el tiempo.
    /// - Bombear leche (La Lechería): quien se queda junto a la botella gigante la llena con su leche.
    ///   Si están los dos equipos, nadie avanza; si tiene leche del rival, primero se vacía. Botella llena = 1 punto.
    /// </summary>
    public class MilkMatch : NetworkBehaviour
    {
        public const int CaptureWinScore = 4;
        public const float CaptureRoundSeconds = 360f;
        public const int BattleWinScore = 30;
        public const float BattleRoundSeconds = 300f;

        public static MilkMatch I { get; private set; }

        public readonly NetworkVariable<byte> mapIndex = new NetworkVariable<byte>();
        public readonly NetworkVariable<int> milkScore = new NetworkVariable<int>();
        public readonly NetworkVariable<int> chocoScore = new NetworkVariable<int>();
        public readonly NetworkVariable<float> timeLeft = new NetworkVariable<float>(CaptureRoundSeconds);

        // Bombear leche: cuánto tiene la botella (0 a 1), de qué equipo es la leche y quién bombea ahora
        public const byte NoTeam = 255;
        public const byte PumpIdle = 0, PumpMilk = 1, PumpChoco = 2, PumpContested = 3;
        public readonly NetworkVariable<float> pumpFill = new NetworkVariable<float>();
        public readonly NetworkVariable<byte> pumpTeam = new NetworkVariable<byte>(NoTeam);
        public readonly NetworkVariable<byte> pumpState = new NetworkVariable<byte>();
        // Cajas rompibles: un bit por caja, 1 = rota
        public readonly NetworkVariable<ulong> brokenCrates = new NetworkVariable<ulong>();

        /// <summary>Todos contra todos: cada uno juega solo y gana quien llegue primero a <see cref="FreeForAllWinKills"/> bajas.</summary>
        public readonly NetworkVariable<bool> freeForAll = new NetworkVariable<bool>();
        public const int FreeForAllWinKills = 15;
        public static bool FreeForAll => I != null && I.IsSpawned && I.freeForAll.Value;

        public MapDef Map => MilkCatalog.Map(mapIndex.Value);
        // En todos contra todos cualquier mapa se juega como batalla: sin lecheras, caracoles ni botella
        public GameMode Mode => freeForAll.Value ? GameMode.Deathmatch : Map.mode;
        public int WinScore => freeForAll.Value ? FreeForAllWinKills : Mode == GameMode.Escort ? MilkTuning.I.escortWinScore : Mode == GameMode.Pump ? MilkTuning.I.pumpWinScore : Mode == GameMode.Deathmatch ? BattleWinScore : CaptureWinScore;
        float RoundSeconds => Mode == GameMode.Escort ? MilkTuning.I.escortRoundSeconds : Mode == GameMode.Pump ? MilkTuning.I.pumpRoundSeconds : Mode == GameMode.Deathmatch ? BattleRoundSeconds : CaptureRoundSeconds;

        readonly List<(Combatant who, float at)> respawns = new List<(Combatant, float)>();
        // Fase replicada: también se reconstruye para quien entra con la prórroga en curso.
        public const float ExtraSeconds = 30f;
        public readonly NetworkVariable<byte> phase = new NetworkVariable<byte>();
        public bool InExtraTime => phase.Value == 1;
        public bool ResultsOpen => phase.Value == 2;
        float resetAt = -1f;
        float localTime = CaptureRoundSeconds;
        float syncTimer;
        int botCounter;
        float botCheckAt;
        static readonly string[] BotNames = { "Lechín", "Cremita", "Choquito", "Natilla", "Cacao", "Bombón", "Malteada", "Frappé", "Yogur", "Nata", "Mokita", "Merengue" };

        // Escolta
        float milkPoints, chocoPoints;
        int snailsSent;

        // Bombear leche (el valor exacto vive aquí; la variable de red se actualiza 10 veces por segundo)
        float fill;
        byte fillTeam = NoTeam, lastState;
        float pumpSyncTimer;
        readonly float[] crateHp = new float[64];
        readonly float[] crateBackAt = new float[64];

        public override void OnNetworkSpawn()
        {
            I = this;
            if (!IsServer)
            {
                // Quien se une carga el mismo mapa que el anfitrión
                if (MilkGame.Instance != null) MilkGame.Instance.LoadMap(mapIndex.Value, null);
                return;
            }

            mapIndex.Value = (byte)(MilkNetwork.I != null ? MilkNetwork.I.MatchMap : 0);
            freeForAll.Value = MilkNetwork.I != null && MilkNetwork.I.MatchFreeForAll;
            localTime = RoundSeconds;
            timeLeft.Value = RoundSeconds;
            if (Mode == GameMode.CaptureMilk) SpawnCans();
            if (MilkNetwork.I != null && MilkNetwork.I.IsPractice && !MilkNetwork.WithBots) AddPracticeBot();
            botCheckAt = Time.time + 1f;
        }

        public override void OnNetworkDespawn()
        {
            if (I == this) I = null;
        }

        void AddPracticeBot()
        {
            var spot = MapInfo.I != null ? MapInfo.I.practiceBot : null;
            Vector3 pos = spot != null ? spot.position : new Vector3(1.4f, 0.06f, -22f);
            float yaw = spot != null ? spot.eulerAngles.y : 180f;
            ServerAddBot(pos, yaw, "Muñeco");
        }

        void SpawnCans()
        {
            var map = MapInfo.I;
            foreach (var t in map.milkCanHomes) SpawnCan(Team.Milk, t.position);
            foreach (var t in map.chocoCanHomes) SpawnCan(Team.Choco, t.position);
        }

        void SpawnCan(Team team, Vector3 home)
        {
            var go = Instantiate(MilkArt.I.canPrefab, home, Quaternion.identity);
            go.GetComponent<MilkCan>().ServerSetup(team, home);
            go.GetComponent<NetworkObject>().Spawn();
        }

        public void ServerAddBot(Vector3 position, float yaw, string botName, Team team = Team.Choco, bool smart = false)
        {
            if (!IsServer) return;
            var go = Instantiate(MilkArt.I.botPrefab, position, Quaternion.Euler(0f, yaw, 0f));
            var combatant = go.GetComponent<Combatant>();
            combatant.setupTeam = team;
            combatant.setupName = botName;
            combatant.smartBot = smart;
            if (smart)
            {
                // Héroe al azar para que se vea variado
                combatant.setupHero = MilkCatalog.Heroes[Random.Range(0, MilkCatalog.Heroes.Length)];
                go.GetComponent<DummyBot>().Smart = true;
            }
            go.GetComponent<NetworkObject>().Spawn(true);
        }

        /// <summary>
        /// Bots que llenan los equipos hasta <see cref="MilkNetwork.BotTeamSize"/> por lado.
        /// Cuando entra una persona, sale un bot de su equipo.
        /// </summary>
        void BalanceBots()
        {
            if (!MilkNetwork.WithBots || MapInfo.I == null || MilkArt.I.botPrefab == null) return;
            foreach (Team team in new[] { Team.Milk, Team.Choco })
            {
                int humans = 0;
                Combatant lastBot = null;
                int bots = 0;
                for (int i = 0; i < Combatant.All.Count; i++)
                {
                    var c = Combatant.All[i];
                    if (c == null || c.objective || c.team != team) continue; // contar también a quienes reaparecen
                    if (c.IsPlayer) humans++;
                    else if (c.smartBot)
                    {
                        bots++;
                        // Al entrar un compañero, preservar primero al que lleva leche.
                        if (lastBot == null || (!MilkCan.IsCarrying(c) &&
                            (MilkCan.IsCarrying(lastBot) || c.Dead))) lastBot = c;
                    }
                }
                int want = Mathf.Max(0, MilkNetwork.BotTeamSize - humans);
                if (bots < want)
                {
                    Vector3 p; float yaw;
                    if (freeForAll.Value) MapInfo.I.PickSpawnAny(null, out p, out yaw);
                    else MapInfo.I.PickSpawn(team, out p, out yaw);
                    string botName = BotNames[botCounter++ % BotNames.Length] + " (bot)";
                    ServerAddBot(p, yaw, botName, team, true);
                }
                else if (bots > want && lastBot != null)
                {
                    MilkCan.ServerOnCarrierDeath(lastBot, true);
                    lastBot.NetworkObject.Despawn(true);
                }
            }
        }

        /// <summary>Agrega dos rivales más para probar (F3, solo el host).</summary>
        public void ServerAddTestBots()
        {
            if (!IsServer) return;
            var spawns = MapInfo.I != null ? MapInfo.I.chocoSpawns : null;
            for (int i = 0; i < 2; i++)
            {
                botCounter++;
                Vector3 p = spawns != null && spawns.Length > 0 ? spawns[(botCounter - 1) % spawns.Length].position : new Vector3(0f, 0.06f, 20f);
                ServerAddBot(p + Vector3.right * 1.5f * i, 180f, "Rival " + botCounter);
            }
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;

            if (ResultsOpen)
            {
                if (Time.time >= resetAt) ResetRound();
                return;
            }
            localTime -= Time.deltaTime;
            syncTimer -= Time.deltaTime;
            if (syncTimer <= 0f)
            {
                syncTimer = 0.5f;
                timeLeft.Value = Mathf.Max(0f, localTime);
            }
            if (freeForAll.Value && resetAt < 0f)
            {
                int best = 0;
                for (int i = 0; i < Combatant.All.Count; i++)
                    if (Combatant.All[i] != null && !Combatant.All[i].objective) best = Mathf.Max(best, Combatant.All[i].netKills.Value);
                if (milkScore.Value != best) milkScore.Value = best;
                if (best >= FreeForAllWinKills) FinishRound();
            }
            if (Mode == GameMode.Escort && phase.Value == 0) TickEscort();
            if (Mode == GameMode.Pump && resetAt < 0f) TickPump(Time.deltaTime);
            if (ResultsOpen) return;
            if (localTime <= 0f || (InExtraTime && Mode != GameMode.Escort))
            {
                bool level = Tied();
                if (!level || InExtraTime && localTime <= 0f) { FinishRound(); return; }
                if (!InExtraTime) BeginExtraTime();
            }
            TickCrates();
            if (Time.time >= botCheckAt)
            {
                botCheckAt = Time.time + 1.2f;
                BalanceBots();
            }

            for (int i = respawns.Count - 1; i >= 0; i--)
            {
                if (Time.time < respawns[i].at) continue;
                var who = respawns[i].who;
                respawns.RemoveAt(i);
                if (who != null && who.IsSpawned) RespawnAtBase(who);
            }

        }

        bool Tied()
        {
            if (!freeForAll.Value) return milkScore.Value == chocoScore.Value;
            var top = FreeForAllLeader(null);
            var next = FreeForAllLeader(top);
            return top && next && next.netKills.Value == top.netKills.Value;
        }

        void BeginExtraTime()
        {
            phase.Value = 1;
            localTime = timeLeft.Value = ExtraSeconds;
            syncTimer = 0f;
            // En escolta se disputa la tanda completa, con los dos caracoles a plena vida.
            if (Mode != GameMode.Escort) return;
            for (int i = MilkSnail.All.Count - 1; i >= 0; i--)
                if (MilkSnail.All[i] && MilkSnail.All[i].IsSpawned) MilkSnail.All[i].NetworkObject.Despawn(true);
            SpawnSnail(Team.Milk);
            SpawnSnail(Team.Choco);
        }

        Vector3 position0;
        float yaw0;

        /// <summary>Reaparece ya mismo en su base (al cambiar de equipo).</summary>
        public void ServerRespawnNow(Combatant who)
        {
            if (!IsServer || who == null) return;
            ServerCancelRespawn(who);
            RespawnAtBase(who);
        }

        /// <summary>Un aviso corto en la pantalla de alguien (o de todos).</summary>
        [Rpc(SendTo.SpecifiedInParams)]
        public void TellRpc(string text, RpcParams rpcParams = default)
        {
            if (MilkGame.Instance != null && MilkGame.Instance.hud != null) MilkGame.Instance.hud.ShowMessage(text);
        }

        void RespawnAtBase(Combatant who)
        {
            if (who.objective) return;
            if (freeForAll.Value) MapInfo.I.PickSpawnAny(who, out position0, out yaw0);
            else MapInfo.I.PickSpawn(who.team, out position0, out yaw0);
            Vector3 position = position0;
            float yaw = yaw0;
            if (who.GetComponent<DummyBot>() != null && !who.smartBot)
            {
                var bot = who.GetComponent<DummyBot>();
                position = bot.HomePosition;
                yaw = bot.HomeYaw;
            }
            who.ServerRevive(position, yaw);
        }

        /// <summary>Un médico revivió a este jugador: ya no reaparece en la base.</summary>
        public void ServerCancelRespawn(Combatant who)
        {
            for (int i = respawns.Count - 1; i >= 0; i--)
                if (respawns[i].who == who) respawns.RemoveAt(i);
        }

        public void ServerOnDeath(Combatant victim, NetDamage damage)
        {
            if (victim.objective)
            {
                var snail = victim.GetComponent<MilkSnail>();
                if (snail != null)
                {
                    // Lo que falte para los 25 puntos se entrega al morir
                    AddEscortPoints(Other(snail.team), MilkTuning.I.snailPoints - snail.pointsGiven);
                    snail.pointsGiven = MilkTuning.I.snailPoints;
                    snail.ServerDespawnLater(1.6f);
                    EscortMessageRpc(0, (byte)snail.team);
                }
                return;
            }
            MilkCan.ServerOnCarrierDeath(victim, damage.kind == (byte)DamageKind.Fall);
            // Batalla: cada baja (o caída) da un punto al equipo contrario
            if (freeForAll.Value)
            {
                // Se revisa en Update: la baja se suma al atacante en el mismo cuadro
            }
            else if (Mode == GameMode.Deathmatch && resetAt < 0f)
            {
                var score = victim.team == Team.Milk ? chocoScore : milkScore;
                score.Value++;
                if (score.Value >= WinScore) FinishRound();
            }
            bool bot = victim.GetComponent<DummyBot>() != null && !victim.smartBot;
            respawns.Add((victim, Time.time + (bot ? MilkTuning.I.dummyRespawnSeconds : MilkTuning.I.respawnSeconds)));
        }

        // ------------------------------------------------------------ Captura la leche

        public void ServerDelivered(Team team)
        {
            if (!IsServer || ResultsOpen || Mode != GameMode.CaptureMilk) return;
            var score = team == Team.Milk ? milkScore : chocoScore;
            score.Value++;
            FilledRpc((byte)team, score.Value);
            if (score.Value >= WinScore) FinishRound();
        }

        // ------------------------------------------------------------ Escolta

        static Team Other(Team t) => t == Team.Milk ? Team.Choco : Team.Milk;

        void TickEscort()
        {
            var t = MilkTuning.I;
            float elapsed = RoundSeconds - localTime;
            if (snailsSent >= t.snailsPerRound || elapsed < snailsSent * t.snailInterval) return;
            snailsSent++;
            foreach (Team team in new[] { Team.Milk, Team.Choco })
                if (!HasLiveSnail(team)) SpawnSnail(team);
            EscortMessageRpc(2, (byte)snailsSent);
        }

        static bool HasLiveSnail(Team team)
        {
            foreach (var s in MilkSnail.All)
                if (s != null && s.team == team && !s.Combatant.Dead) return true;
            return false;
        }

        void SpawnSnail(Team team)
        {
            var path = MapInfo.I != null ? MapInfo.I.SnailPath(team) : null;
            if (path == null || path.Length < 2 || MilkArt.I.snailPrefab == null) return;
            Vector3 dir = path[1].position - path[0].position;
            dir.y = 0f;
            var go = Instantiate(MilkArt.I.snailPrefab, path[0].position, Quaternion.LookRotation(dir.normalized));
            var combatant = go.GetComponent<Combatant>();
            combatant.setupTeam = team;
            combatant.setupName = "Caracol";
            go.GetComponent<NetworkObject>().Spawn(true);
        }

        /// <summary>El rival del caracol gana puntos según el daño, sin pasar de 25 por caracol.</summary>
        public void ServerObjectiveDamaged(Combatant victim, float applied)
        {
            if (Mode != GameMode.Escort || resetAt > 0f) return;
            var snail = victim.GetComponent<MilkSnail>();
            if (snail == null) return;
            var t = MilkTuning.I;
            float points = Mathf.Min(applied / victim.MaxHp * t.snailPoints, t.snailPoints - snail.pointsGiven);
            if (points <= 0f) return;
            snail.pointsGiven += points;
            AddEscortPoints(Other(snail.team), points);
        }

        void AddEscortPoints(Team team, float points)
        {
            if (ResultsOpen || points <= 0f) return;
            if (team == Team.Milk) milkPoints += points;
            else chocoPoints += points;
            milkScore.Value = Mathf.Min(WinScore, Mathf.FloorToInt(milkPoints + 0.001f));
            chocoScore.Value = Mathf.Min(WinScore, Mathf.FloorToInt(chocoPoints + 0.001f));
            if (milkScore.Value >= WinScore || chocoScore.Value >= WinScore) FinishRound();
        }

        public void ServerSnailArrived(MilkSnail snail)
        {
            EscortMessageRpc(1, (byte)snail.team);
        }

        // ------------------------------------------------------------ Bombear leche

        static readonly List<Combatant> pumpers = new List<Combatant>();

        void TickPump(float dt)
        {
            pumpers.Clear();
            var map = MapInfo.I;
            if (map == null || map.pumpCenter == null) return;
            var t = MilkTuning.I;
            Vector3 c = map.pumpCenter.position;
            int milk = 0, choco = 0;
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var who = Combatant.All[i];
                if (who.Dead || who.objective) continue;
                Vector3 d = who.transform.position - c;
                if (Mathf.Abs(d.y) > 3f) continue;
                d.y = 0f;
                if (d.sqrMagnitude > t.pumpRadius * t.pumpRadius) continue;
                if (who.team == Team.Milk) milk++;
                else choco++;
                pumpers.Add(who);
            }

            byte state = milk > 0 && choco > 0 ? PumpContested : milk > 0 ? PumpMilk : choco > 0 ? PumpChoco : PumpIdle;
            // Bombear sin rival da 15 puntos por segundo a cada uno de los que bombean
            if (state == PumpMilk || state == PumpChoco)
                foreach (var who in pumpers) who.ServerAddScore(15f * dt);
            pumpers.Clear();
            if (state == PumpMilk || state == PumpChoco)
            {
                byte team = state == PumpMilk ? (byte)Team.Milk : (byte)Team.Choco;
                int n = state == PumpMilk ? milk : choco;
                float rate = (1f + t.pumpExtraPlayer * Mathf.Min(2, n - 1)) / Mathf.Max(1f, t.pumpFillSeconds);
                if (fillTeam == NoTeam || fillTeam == team || fill <= 0f)
                {
                    // Llena con su leche
                    if (fillTeam != team && state != lastState) PumpMessageRpc(0, team, 0);
                    fillTeam = team;
                    fill += rate * dt;
                    if (fill >= 1f)
                    {
                        fill = 0f;
                        fillTeam = NoTeam;
                        var score = team == (byte)Team.Milk ? milkScore : chocoScore;
                        score.Value++;
                        PumpMessageRpc(1, team, score.Value);
                        if (score.Value >= WinScore) FinishRound();
                    }
                }
                else
                {
                    // Primero se vacía la leche del rival
                    fill -= rate * t.pumpDrainMultiplier * dt;
                    if (fill <= 0f)
                    {
                        fill = 0f;
                        fillTeam = team;
                    }
                }
            }
            if (state == PumpContested && lastState != PumpContested) PumpMessageRpc(2, NoTeam, 0);
            lastState = state;

            pumpSyncTimer -= dt;
            if (pumpSyncTimer <= 0f || pumpState.Value != state)
            {
                pumpSyncTimer = 0.1f;
                pumpFill.Value = fill;
                pumpTeam.Value = fillTeam;
                pumpState.Value = state;
            }
        }

        // ------------------------------------------------------------ cajas rompibles

        public bool CrateBroken(int index) => index >= 0 && index < 64 && (brokenCrates.Value & (1UL << index)) != 0;

        /// <summary>Lo pide quien disparó o lanzó la explosión; el anfitrión lleva la vida de cada caja.</summary>
        public void DamageCrate(int index, float amount)
        {
            if (index < 0 || index >= 64 || amount <= 0f) return;
            if (IsServer) ServerDamageCrate(index, amount);
            else DamageCrateRpc((byte)index, amount);
        }

        [Rpc(SendTo.Server)]
        void DamageCrateRpc(byte index, float amount) => ServerDamageCrate(index, amount);

        void ServerDamageCrate(int index, float amount)
        {
            if (CrateBroken(index)) return;
            if (crateHp[index] <= 0f) crateHp[index] = MilkTuning.I.crateHp;
            crateHp[index] -= amount;
            if (crateHp[index] > 0f) return;
            crateHp[index] = 0f;
            crateBackAt[index] = Time.time + MilkTuning.I.crateRespawnSeconds;
            brokenCrates.Value |= 1UL << index;
        }

        void TickCrates()
        {
            ulong mask = brokenCrates.Value;
            if (mask == 0) return;
            for (int i = 0; i < 64; i++)
            {
                if ((mask & (1UL << i)) == 0 || Time.time < crateBackAt[i]) continue;
                // Vuelve solo si no hay nadie parado donde aparece
                var map = MapInfo.I;
                if (map != null && map.crates != null && i < map.crates.Length && map.crates[i] != null && map.crates[i].Occupied()) continue;
                mask &= ~(1UL << i);
                crateHp[i] = MilkTuning.I.crateHp;
            }
            if (mask != brokenCrates.Value) brokenCrates.Value = mask;
        }

        /// <summary>0 = empezó a bombear, 1 = botella llena (con el total), 2 = los dos equipos en la botella.</summary>
        [Rpc(SendTo.Everyone)]
        void PumpMessageRpc(byte kind, byte team, int count)
        {
            if (MilkGame.Instance == null) return;
            string teamName = (Team)team == Team.Milk ? "Leche" : "Choco";
            var hud = MilkGame.Instance.hud;
            switch (kind)
            {
                case 0:
                    hud.ShowMessage("¡El equipo " + teamName + " está bombeando la botella!");
                    break;
                case 1:
                    hud.ShowMessage("¡" + teamName + " llenó la botella! Lleva " + count + (count == 1 ? " botella" : " botellas"));
                    Sfx.Play2D(Sfx.Id.Deliver, 0.9f);
                    break;
                default:
                    hud.ShowNotice("¡Pelea en la botella! Nadie bombea");
                    break;
            }
        }

        // ------------------------------------------------------------ fin y reinicio

        void FinishRound()
        {
            if (resetAt > 0f) return;
            byte winner = freeForAll.Value ? (Tied() ? FreeForAllDraw : FreeForAllEnd)
                : milkScore.Value == chocoScore.Value ? (byte)2 : milkScore.Value > chocoScore.Value ? (byte)Team.Milk : (byte)Team.Choco;
            phase.Value = 2;
            resetAt = Time.time + 6f;
            timeLeft.Value = Mathf.Max(0f, localTime);
            RoundEndRpc(winner);
        }

        void ResetRound()
        {
            resetAt = -1f;
            phase.Value = 0;
            syncTimer = 0f;
            localTime = RoundSeconds;
            timeLeft.Value = RoundSeconds;
            milkScore.Value = 0;
            chocoScore.Value = 0;
            milkPoints = chocoPoints = 0f;
            snailsSent = 0;
            fill = 0f;
            fillTeam = NoTeam;
            lastState = PumpIdle;
            pumpFill.Value = 0f;
            pumpTeam.Value = NoTeam;
            pumpState.Value = PumpIdle;
            brokenCrates.Value = 0;
            for (int i = MilkSnail.All.Count - 1; i >= 0; i--)
                if (MilkSnail.All[i] != null && MilkSnail.All[i].IsSpawned) MilkSnail.All[i].NetworkObject.Despawn(true);
            MilkCan.ServerResetAll();
            respawns.Clear();
            for (int i = Combatant.All.Count - 1; i >= 0; i--)
            {
                Combatant.All[i].ServerResetStats();
                RespawnAtBase(Combatant.All[i]);
            }
        }

        // ------------------------------------------------------------ avisos

        [Rpc(SendTo.Everyone)]
        void FilledRpc(byte team, int count)
        {
            string teamName = (Team)team == Team.Milk ? "Milk" : "Choco";
            if (MilkGame.Instance != null)
                MilkGame.Instance.hud.ShowMessage("¡La leche del equipo " + teamName + " se ha llenado " + count + (count == 1 ? " vez!" : " veces!"));
            Sfx.Play2D(Sfx.Id.Deliver, 0.9f);
        }

        /// <summary>0 = cayó un caracol, 1 = un caracol llegó a casa, 2 = salieron caracoles nuevos.</summary>
        [Rpc(SendTo.Everyone)]
        void EscortMessageRpc(byte kind, byte value)
        {
            if (MilkGame.Instance == null) return;
            string teamName = (Team)value == Team.Milk ? "Milk" : "Choco";
            switch (kind)
            {
                case 0:
                    MilkGame.Instance.hud.ShowMessage("¡Cayó el caracol del equipo " + teamName + "!");
                    Sfx.Play2D(Sfx.Id.Deliver, 0.9f);
                    break;
                case 1:
                    // Si llegan los dos a la vez salen los dos avisos, uno debajo del otro
                    MilkGame.Instance.hud.ShowMessage("¡El caracol del equipo " + teamName + " llegó a su casa!");
                    Sfx.Play2D(Sfx.Id.Pickup, 0.8f);
                    break;
                default:
                    MilkGame.Instance.hud.ShowMessage(value <= 1 ? "¡Salieron los caracoles! Protege el tuyo." : "¡Salieron nuevos caracoles! (" + value + " de " + MilkTuning.I.snailsPerRound + ")");
                    Sfx.Play2D(Sfx.Id.Pad, 0.6f);
                    break;
            }
        }

        /// <summary>Valor de "ganador" que marca el fin de una ronda de todos contra todos.</summary>
        public const byte FreeForAllEnd = 3, FreeForAllDraw = 4;

        /// <summary>Quien va primero en bajas (sin contar a <paramref name="except"/>).</summary>
        public static Combatant FreeForAllLeader(Combatant except)
        {
            Combatant best = null;
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var c = Combatant.All[i];
                if (c == null || c.objective || c == except) continue;
                if (best == null || c.netKills.Value > best.netKills.Value || (c.netKills.Value == best.netKills.Value && c.netScore.Value > best.netScore.Value)) best = c;
            }
            return best;
        }

        [Rpc(SendTo.Everyone)]
        void RoundEndRpc(byte winner)
        {
            if (MilkGame.Instance == null) return;
            if (winner == FreeForAllEnd)
            {
                var top = FreeForAllLeader(null);
                MilkGame.Instance.hud.ShowBanner(top == null ? "¡FIN!" : top == (MilkGame.Player != null ? MilkGame.Player.Combatant : null) ? "¡GANASTE!" : "¡GANA " + top.displayName.ToUpperInvariant() + "!");
            }
            else MilkGame.Instance.hud.ShowBanner(winner == (byte)Team.Milk ? "¡GANA LECHE!" : winner == (byte)Team.Choco ? "¡GANA CHOCOLATE!" : "¡EMPATE!");
            Sfx.Play2D(Sfx.Id.Kill, 1f);
            // Cada quien calcula su premio en su PC y lo guarda en su cuenta
            MilkResults.OnRoundEnd(winner);
        }
    }
}
