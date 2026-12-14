using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Crear y entrar a partidas. Por código con Unity Relay (para jugar por internet sin abrir puertos),
    /// o directo por IP (para red local o VPN). La práctica es un host sin nadie más.
    /// </summary>
    public class MilkNetwork : MonoBehaviour
    {
        public const int MaxPlayers = 10;
        public const ushort Port = 7777;

        const string FullMessage = "La partida está llena.";

        public static MilkNetwork I { get; private set; }

        public string JoinCode { get; private set; } = "";
        public bool IsPractice { get; private set; }
        /// <summary>Llenar los equipos con bots (práctica con bots y salas). Lo elige el menú.</summary>
        public static bool WithBots;
        public const int BotTeamSize = 4;
        public event Action<string> StatusChanged;

        /// <summary>Buscando sala o ya conectado: otro clic no debe abrir una segunda conexión.</summary>
        public bool Busy => relayBusy || (manager != null && manager.IsListening);

        /// <summary>Mapa de la partida que este jugador crea. Quien se une recibe el del anfitrión.</summary>
        public int MatchMap { get; private set; }

        struct PlayerInfo
        {
            public string name;
            public HeroId hero;
            public WeaponId primary;
            public int teamPref;
            public byte gear;
            public int badge;
            public uint wear;
            public ushort style;
        }

        /// <summary>La partida que este jugador crea es de todos contra todos (lo eligió en "¿Con quién juegas?").</summary>
        public bool MatchFreeForAll { get; private set; }

        static readonly Dictionary<ulong, PlayerInfo> Players = new Dictionary<ulong, PlayerInfo>();

        NetworkManager manager;
        UnityTransport transport;
        bool prefabsRegistered;
        bool leaving;
        bool relayBusy;
        int generation;
        bool Cancelled(int ticket) => this == null || leaving || generation != ticket;

        void Awake()
        {
            I = this;
            if (GetComponent<MilkRooms>() == null) gameObject.AddComponent<MilkRooms>();
        }

        void Start()
        {
            manager = NetworkManager.Singleton;
            manager.NetworkConfig.ProtocolVersion = 401; // incluye fase de ronda y prórroga
            transport = manager.GetComponent<UnityTransport>();
            transport.MaxConnectAttempts = 12; // Una IP equivocada avisa en 12 segundos, no en un minuto
            // Con 128 la cola del anfitrión se llenaba al crear la sala ("send queue full" en el registro del 10 nov)
            transport.MaxPacketQueueSize = 1024;
            RegisterPrefabs();
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnServerStarted += OnServerStarted;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        void OnDestroy()
        {
            if (manager == null) return;
            manager.ConnectionApprovalCallback = null;
            manager.OnServerStarted -= OnServerStarted;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        void RegisterPrefabs()
        {
            if (prefabsRegistered) return;
            prefabsRegistered = true;
            var art = MilkArt.I;
            manager.NetworkConfig.PlayerPrefab = art.playerPrefab;
            foreach (var prefab in new[] { art.botPrefab, art.canPrefab, art.matchPrefab, art.snailPrefab })
                if (prefab != null) manager.AddNetworkPrefab(prefab);
        }

        void Say(string text)
        {
            Debug.Log("[Milk Arena] " + text);
            StatusChanged?.Invoke(text);
        }

        void SetPayload(string playerName)
        {
            leaving = false;
            ++generation;
            // Nombre, héroe y arma viajan juntos al conectarse
            string payload = CleanName(playerName) + "\n" + (int)MilkLoadout.Hero + "\n" + (int)MilkLoadout.Primary + "\n" + MilkLoadout.TeamPref + "\n" + MilkLoadout.Gear + "\n" + MilkLoadout.Badge + "\n" + MilkLoadout.Wear + "\n" + MilkLoadout.Style;
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(payload);
        }

        static PlayerInfo ParsePayload(byte[] data)
        {
            var info = new PlayerInfo { name = "Player", hero = HeroId.Assault, primary = WeaponId.AT43 };
            if (data == null || data.Length == 0) return info;
            string[] parts = Encoding.UTF8.GetString(data).Split('\n');
            info.name = CleanName(parts[0]);
            if (parts.Length > 1 && int.TryParse(parts[1], out int hero)) info.hero = (HeroId)Mathf.Clamp(hero, 0, MilkCatalog.Heroes.Length - 1);
            if (parts.Length > 2 && int.TryParse(parts[2], out int primary)) info.primary = MilkCatalog.ValidPrimary(primary);
            if (parts.Length > 3 && int.TryParse(parts[3], out int pref)) info.teamPref = Mathf.Clamp(pref, 0, 3);
            info.badge = -1;
            if (parts.Length > 4 && int.TryParse(parts[4], out int gear)) info.gear = (byte)Mathf.Clamp(gear, 0, 255);
            if (parts.Length > 5 && int.TryParse(parts[5], out int badge)) info.badge = Mathf.Clamp(badge, -1, 63);
            if (parts.Length > 6 && uint.TryParse(parts[6], out uint wear)) info.wear = wear & 0x1FFFFFFu;
            if (parts.Length > 7 && ushort.TryParse(parts[7], out ushort style)) info.style = style;
            return info;
        }

        /// <summary>El anfitrión carga primero el mapa elegido y luego abre la partida.</summary>
        System.Collections.IEnumerator HostAfterMap(Func<bool> start, string failMessage)
        {
            relayBusy = true;
            MatchMap = MilkLoadout.Map;
            MatchFreeForAll = MilkLoadout.TeamPref == MilkLoadout.TeamFreeForAll;
            bool ready = false;
            MilkGame.Instance.LoadMap(MatchMap, () => ready = true);
            int ticket = generation;
            while (!ready && !Cancelled(ticket)) yield return null;
            if (Cancelled(ticket)) yield break;
            relayBusy = false;
            if (!start()) Say(failMessage);
        }

        Task WaitForMap(int index)
        {
            var done = new TaskCompletionSource<bool>();
            MilkGame.Instance.LoadMap(index, () => done.TrySetResult(true));
            return done.Task;
        }

        static string CleanName(string value)
        {
            value = string.IsNullOrWhiteSpace(value) ? "Player" : value.Trim();
            return value.Length > 14 ? value.Substring(0, 14) : value;
        }

        // ------------------------------------------------------------ iniciar

        public void StartPractice(string playerName)
        {
            if (Busy) return;
            IsPractice = true;
            JoinCode = "";
            SetPayload(playerName);
            transport.SetConnectionData("127.0.0.1", Port, "127.0.0.1");
            StartCoroutine(HostAfterMap(manager.StartHost, "No se pudo iniciar la práctica. ¿Ya hay otro juego abierto en esta PC?"));
        }

        public void StartIpHost(string playerName)
        {
            if (Busy) return;
            IsPractice = false;
            JoinCode = "";
            SetPayload(playerName);
            transport.SetConnectionData("0.0.0.0", Port, "0.0.0.0");
            StartCoroutine(HostAfterMap(manager.StartHost, "No se pudo crear la partida en el puerto " + Port + "."));
        }

        public void StartIpClient(string playerName, string ip)
        {
            if (Busy) return;
            IsPractice = false;
            JoinCode = "";
            SetPayload(playerName);
            transport.SetConnectionData(string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim(), Port);
            Say("Conectando...");
            if (!manager.StartClient()) Say("No se pudo conectar.");
        }

        public async void StartRelayHost(string playerName)
        {
            if (Busy) return;
            IsPractice = false;
            SetPayload(playerName);
            int ticket = generation;
            relayBusy = true;
            try
            {
                Say("Creando la sala...");
                MatchMap = MilkLoadout.Map;
                MatchFreeForAll = MilkLoadout.TeamPref == MilkLoadout.TeamFreeForAll;
                await WaitForMap(MatchMap);
                if (Cancelled(ticket)) return;
                await SignIn();
                if (Cancelled(ticket)) return;
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
                if (Cancelled(ticket)) return;
                string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                if (Cancelled(ticket)) return;
                JoinCode = code;
                transport.SetRelayServerData(allocation.ToRelayServerData("dtls"));
                if (!manager.StartHost()) Say("No se pudo crear la partida.");
                else if (MilkRooms.Public) await MilkRooms.I.Publish(CleanName(playerName), JoinCode, MatchMap);
            }
            catch (Exception e)
            {
                if (Cancelled(ticket)) return;
                Debug.LogWarning("[Milk Arena] Relay: " + e);
                Say(ExplainRelayError(e, false));
            }
            finally
            {
                if (ticket == generation) relayBusy = false;
            }
        }

        public async void StartRelayClient(string playerName, string code)
        {
            if (Busy) return;
            IsPractice = false;
            SetPayload(playerName);
            if (string.IsNullOrWhiteSpace(code))
            {
                Say("Escribe el código que te pasó tu amigo.");
                return;
            }
            int ticket = generation;
            relayBusy = true;
            try
            {
                Say("Buscando la sala...");
                await SignIn();
                if (Cancelled(ticket)) return;
                JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code.Trim().ToUpperInvariant());
                if (Cancelled(ticket)) return;
                JoinCode = code.Trim().ToUpperInvariant();
                transport.SetRelayServerData(allocation.ToRelayServerData("dtls"));
                Say("Conectando...");
                if (!manager.StartClient()) Say("No se pudo conectar.");
            }
            catch (Exception e)
            {
                if (Cancelled(ticket)) return;
                Debug.LogWarning("[Milk Arena] Relay: " + e);
                Say(ExplainRelayError(e, true));
            }
            finally
            {
                if (ticket == generation) relayBusy = false;
            }
        }

        public static Task SignInForServices() => SignIn();

        static Task signInTask;

        /// <summary>
        /// Un solo inicio de sesión compartido. La lista de salas del menú y "Crear sala" lo pedían a la vez
        /// y el segundo fallaba con "The player is already signing in".
        /// </summary>
        static Task SignIn()
        {
            // Si la cuenta cerró la sesión (salir, cambiar de cuenta), se vuelve a entrar
            bool lost = signInTask != null && signInTask.IsCompletedSuccessfully &&
                        UnityServices.State == ServicesInitializationState.Initialized && !AuthenticationService.Instance.IsSignedIn;
            if (signInTask == null || signInTask.IsFaulted || signInTask.IsCanceled || lost) signInTask = DoSignIn();
            return signInTask;
        }

        static async Task DoSignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // Un perfil por ejecución permite abrir dos juegos en la misma PC
                var options = new InitializationOptions();
                options.SetProfile("p" + UnityEngine.Random.Range(0, 1000000));
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        static string ExplainRelayError(Exception e, bool joining)
        {
            if (joining && e is RelayServiceException relay)
            {
                switch (relay.Reason)
                {
                    case RelayExceptionReason.JoinCodeNotFound:
                    case RelayExceptionReason.AllocationNotFound:
                    case RelayExceptionReason.EntityNotFound:
                    case RelayExceptionReason.InvalidRequest:
                    case RelayExceptionReason.InvalidArgument:
                        return "Ese código no existe o la partida ya terminó.";
                }
            }
            string text = e.ToString();
            if (text.Contains("project ID") || text.Contains("Unauthorized") || text.Contains("Forbidden"))
                return "Falta vincular el proyecto a Unity Cloud y activar Relay. Mientras tanto puedes jugar por IP.";
            return "No se pudo conectar con el servicio. Revisa tu internet o prueba por IP.";
        }

        public void Leave()
        {
            leaving = true;
            ++generation;
            relayBusy = false;
            if (MilkRooms.I != null) _ = MilkRooms.I.Unpublish();
            if (manager != null && manager.IsListening) manager.Shutdown();
            JoinCode = "";
        }

        // ------------------------------------------------------------ servidor

        void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            if (manager.ConnectedClientsIds.Count >= MaxPlayers)
            {
                response.Approved = false;
                response.Reason = FullMessage;
                return;
            }
            Players[request.ClientNetworkId] = ParsePayload(request.Payload);
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Position = new Vector3(0f, 30f, 0f);
            response.Rotation = Quaternion.identity;
            response.Pending = false;
        }

        void OnServerStarted()
        {
            var match = Instantiate(MilkArt.I.matchPrefab);
            match.GetComponent<NetworkObject>().Spawn();
        }

        void OnClientDisconnected(ulong clientId)
        {
            // En el host esto avisa de cada jugador que se va; aquí solo importa cuando esta PC se queda sin partida
            if (manager.IsServer && clientId != NetworkManager.ServerClientId) return;
            if (leaving || MilkGame.Instance == null) return;
            MilkGame.Instance.OnLeftMatch(ExplainDisconnect(manager.DisconnectReason));
        }

        // El texto de Netcode es técnico y en inglés; solo se muestra tal cual el motivo que pone este juego
        static string ExplainDisconnect(string reason)
        {
            if (reason == FullMessage) return reason;
            return MilkGame.Player != null ? "La partida terminó: se perdió la conexión con el anfitrión." : "No se pudo conectar con esa partida.";
        }

        public static string NameOf(ulong clientId)
        {
            return Players.TryGetValue(clientId, out PlayerInfo info) ? info.name : "Player";
        }

        public static void LoadoutOf(ulong clientId, out HeroId hero, out WeaponId primary)
        {
            hero = HeroId.Assault;
            primary = WeaponId.AT43;
            if (!Players.TryGetValue(clientId, out PlayerInfo info)) return;
            hero = info.hero;
            primary = info.primary;
        }

        public static void WearOf(ulong clientId, out uint wear, out ushort style)
        {
            wear = 0;
            style = 0;
            if (!Players.TryGetValue(clientId, out PlayerInfo info)) return;
            wear = info.wear;
            style = info.style;
        }

        public static void GearOf(ulong clientId, out byte gear, out int badge)
        {
            gear = 0;
            badge = -1;
            if (!Players.TryGetValue(clientId, out PlayerInfo info)) return;
            gear = info.gear;
            badge = info.badge;
        }

        public static int TeamPrefOf(ulong clientId) => Players.TryGetValue(clientId, out PlayerInfo info) ? info.teamPref : MilkLoadout.TeamAuto;

        /// <summary>Personas (sin bots) en un equipo.</summary>
        public static int HumansIn(Team team, Combatant except = null)
        {
            int n = 0;
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var c = Combatant.All[i];
                if (c != null && c != except && c.IsPlayer && !c.objective && c.team == team) n++;
            }
            return n;
        }

        /// <summary>
        /// El equipo que pidió el jugador (si ahí hay lugar: hasta la mitad de la sala);
        /// si no pidió ninguno, el equipo con menos personas (los bots no cuentan porque se van solos).
        /// </summary>
        public static Team ChooseTeam(Combatant joining)
        {
            int pref = joining != null && joining.IsPlayer ? TeamPrefOf(joining.OwnerClientId) : MilkLoadout.TeamAuto;
            bool ffa = MilkMatch.FreeForAll;
            if (!ffa && (pref == MilkLoadout.TeamMilk || pref == MilkLoadout.TeamChoco))
            {
                Team want = pref == MilkLoadout.TeamMilk ? Team.Milk : Team.Choco;
                Team other = want == Team.Milk ? Team.Choco : Team.Milk;
                int count = HumansIn(want, joining);
                if (count < MaxPlayers / 2 && (WithBots || count <= HumansIn(other, joining))) return want;
            }
            int milk = HumansIn(Team.Milk, joining), choco = HumansIn(Team.Choco, joining);
            return choco < milk ? Team.Choco : Team.Milk;
        }
    }
}
