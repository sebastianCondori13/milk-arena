using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Salas públicas con Unity Lobby. La partida sigue yendo por Relay como siempre;
    /// el Lobby solo sirve de cartelera: el anfitrión publica su sala con el código de Relay,
    /// el mapa y cuántos hay, y los demás la ven en el menú y entran con un clic.
    /// </summary>
    public class MilkRooms : MonoBehaviour
    {
        public struct Room
        {
            public string name;
            public string code;
            public int map;
            public int players;
            public int max;
        }

        const string PublicKey = "milk.publicRoom";
        // Las salas expiran sin latido a los 30 s: se manda cada 15
        const float HeartbeatEvery = 15f;
        const float CountEvery = 3f;

        public static MilkRooms I { get; private set; }

        /// <summary>Crear la sala como pública (aparece en la lista) o privada (solo con código).</summary>
        public static bool Public
        {
            get => TestPublic ?? PlayerPrefs.GetInt(PublicKey, 1) == 1;
            set => PlayerPrefs.SetInt(PublicKey, value ? 1 : 0);
        }

        /// <summary>Solo para pruebas automáticas: no toca la preferencia guardada del jugador.</summary>
        public static bool? TestPublic;

        public bool Published => lobbyId != null;

        string lobbyId;
        float nextHeartbeat, nextCount;
        int shownCount = -1;
        bool updating;

        void Awake() => I = this;

        static string Version => Application.version;

        /// <summary>El anfitrión publica su sala. Si falla, la partida sigue igual por código.</summary>
        public async Task Publish(string hostName, string code, int map)
        {
            await Unpublish();
            try
            {
                var options = new CreateLobbyOptions
                {
                    IsPrivate = false,
                    Data = new Dictionary<string, DataObject>
                    {
                        { "code", new DataObject(DataObject.VisibilityOptions.Public, code) },
                        { "map", new DataObject(DataObject.VisibilityOptions.Public, map.ToString()) },
                        { "n", new DataObject(DataObject.VisibilityOptions.Public, "1") },
                        // Solo se listan salas de la misma versión del juego: con otra versión no se podría jugar
                        { "v", new DataObject(DataObject.VisibilityOptions.Public, Version, DataObject.IndexOptions.S1) },
                    },
                };
                Lobby lobby = await LobbyService.Instance.CreateLobbyAsync("Sala de " + hostName, MilkNetwork.MaxPlayers, options);
                lobbyId = lobby.Id;
                shownCount = 1;
                nextHeartbeat = Time.unscaledTime + HeartbeatEvery;
                nextCount = Time.unscaledTime + CountEvery;
                Debug.Log("[Milk Arena] Sala pública publicada: " + lobby.Name);
            }
            catch (Exception e)
            {
                lobbyId = null;
                Debug.LogWarning("[Milk Arena] No se pudo publicar la sala: " + e.Message);
            }
        }

        /// <summary>Quita la sala de la lista (al salir de la partida o cerrar el juego).</summary>
        public async Task Unpublish()
        {
            string id = lobbyId;
            lobbyId = null;
            if (id == null) return;
            try { await LobbyService.Instance.DeleteLobbyAsync(id); }
            catch (Exception e) { Debug.LogWarning("[Milk Arena] No se pudo quitar la sala: " + e.Message); }
        }

        async void Update()
        {
            if (lobbyId == null || updating) return;
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                _ = Unpublish();
                return;
            }

            float now = Time.unscaledTime;
            int count = manager.ConnectedClientsIds.Count;
            bool beat = now >= nextHeartbeat;
            bool recount = count != shownCount && now >= nextCount;
            if (!beat && !recount) return;

            updating = true;
            string id = lobbyId;
            try
            {
                if (recount)
                {
                    nextCount = now + CountEvery;
                    await LobbyService.Instance.UpdateLobbyAsync(id, new UpdateLobbyOptions
                    {
                        Data = new Dictionary<string, DataObject> { { "n", new DataObject(DataObject.VisibilityOptions.Public, count.ToString()) } },
                    });
                    shownCount = count;
                    // Actualizar la sala también cuenta como latido
                    nextHeartbeat = now + HeartbeatEvery;
                }
                else
                {
                    nextHeartbeat = now + HeartbeatEvery;
                    await LobbyService.Instance.SendHeartbeatPingAsync(id);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Milk Arena] Sala pública: " + e.Message);
            }
            finally
            {
                updating = false;
            }
        }

        /// <summary>Salas públicas abiertas de esta versión del juego, las más nuevas primero.</summary>
        public async Task<List<Room>> Query()
        {
            var rooms = new List<Room>();
            await MilkNetwork.SignInForServices();
            var response = await LobbyService.Instance.QueryLobbiesAsync(new QueryLobbiesOptions
            {
                Count = 12,
                Filters = new List<QueryFilter>
                {
                    new QueryFilter(QueryFilter.FieldOptions.S1, Version, QueryFilter.OpOptions.EQ),
                },
                Order = new List<QueryOrder> { new QueryOrder(false, QueryOrder.FieldOptions.Created) },
            });
            foreach (var lobby in response.Results)
            {
                if (lobby.Data == null || !lobby.Data.TryGetValue("code", out var code) || string.IsNullOrEmpty(code.Value)) continue;
                var room = new Room { name = lobby.Name, code = code.Value, max = lobby.MaxPlayers, players = 1 };
                if (lobby.Data.TryGetValue("map", out var map)) int.TryParse(map.Value, out room.map);
                if (lobby.Data.TryGetValue("n", out var n)) int.TryParse(n.Value, out room.players);
                if (room.players >= room.max) continue;
                rooms.Add(room);
            }
            return rooms;
        }

        void OnApplicationQuit()
        {
            // Lo más rápido posible: si no alcanza, la sala desaparece sola a los 30 s sin latido
            if (lobbyId != null) _ = Unpublish();
        }
    }
}
