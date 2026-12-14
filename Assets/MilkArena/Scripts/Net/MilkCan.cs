using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Lechera del modo de juego. Cada equipo tiene 4 en fila al fondo de la base rival y las lleva a su frasco.
    /// La que se entrega ya no vuelve (4 lecheras = 4 puntos). Si matan a quien la lleva, queda tirada:
    /// su equipo puede recogerla y el rival devolverla tocándola.
    /// </summary>
    public class MilkCan : NetworkBehaviour
    {
        public static readonly List<MilkCan> All = new List<MilkCan>();

        public const float PickupRadius = 2.2f;
        public const float DeliveryRadius = 3.3f;
        public const float DropReturnSeconds = 18f;
        public const float HomeRespawnSeconds = 4f;

        public MeshRenderer visual;

        public readonly NetworkVariable<byte> netTeam = new NetworkVariable<byte>();
        public readonly NetworkVariable<ulong> netCarrier = new NetworkVariable<ulong>(ulong.MaxValue);
        public readonly NetworkVariable<Vector3> netPosition = new NetworkVariable<Vector3>();
        public readonly NetworkVariable<bool> netHidden = new NetworkVariable<bool>();

        public Team team => (Team)netTeam.Value;
        public bool Carried => netCarrier.Value != ulong.MaxValue;
        public bool Hidden => netHidden.Value;

        Vector3 home;
        float returnAt = -1f;
        float showAt = -1f;
        Team setupTeam;
        Vector3 setupHome;
        Team? appliedTeam;

        /// <summary>Se llama antes de hacer Spawn.</summary>
        public void ServerSetup(Team canTeam, Vector3 homePosition)
        {
            setupTeam = canTeam;
            setupHome = homePosition;
        }

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
            if (!IsServer) return;
            home = setupHome;
            netTeam.Value = (byte)setupTeam;
            netPosition.Value = home;
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
        }

        public static bool IsCarrying(Combatant c)
        {
            if (c == null || !c.IsSpawned) return false;
            for (int i = 0; i < All.Count; i++)
                if (All[i].netCarrier.Value == c.NetworkObjectId) return true;
            return false;
        }

        void Update()
        {
            if (!IsSpawned) return;
            ApplyColor();
            UpdatePose();
            if (IsServer && (MilkMatch.I == null || !MilkMatch.I.ResultsOpen)) ServerTick();
        }

        void ApplyColor()
        {
            if (appliedTeam == team || visual == null) return;
            appliedTeam = team;
            var art = MilkArt.I;
            visual.sharedMaterial = team == Team.Milk ? art.canMilkMaterial : art.canChocoMaterial;
        }

        /// <summary>Arte v2: carrito lechero (P15) que se ve mientras alguien lleva la leche.</summary>
        public GameObject cartVisual;
        ChibiRig pushingRig;

        void SetPusher(ChibiRig rig)
        {
            if (pushingRig == rig) return;
            if (pushingRig != null) pushingRig.pushingCart = false;
            pushingRig = rig;
            if (rig != null) rig.pushingCart = true;
        }

        void UpdatePose()
        {
            // Arte v2: al llevarla, se ve el carrito empujado (la lechera va arriba del carrito)
            bool show = !Hidden && (!Carried || cartVisual == null);
            if (cartVisual != null && cartVisual.activeSelf != (Carried && !Hidden)) cartVisual.SetActive(Carried && !Hidden);
            if (visual != null && visual.enabled != show) visual.enabled = show;

            if (Carried)
            {
                var carrier = Combatant.Find(netCarrier.Value);
                if (carrier != null)
                {
                    SetPusher(carrier.rig);
                    if (cartVisual != null)
                    {
                        // Carrito en el piso delante del osito, como empujándolo
                        transform.SetPositionAndRotation(carrier.transform.position + carrier.transform.rotation * new Vector3(-0.62f, 0f, 0.95f), carrier.transform.rotation);
                        transform.localScale = Vector3.one;
                    }
                    else
                    {
                        float bob = Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.05f;
                        transform.SetPositionAndRotation(
                            carrier.transform.position + carrier.transform.rotation * new Vector3(0f, 0.5f + bob, -0.4f),
                            carrier.transform.rotation * Quaternion.Euler(-6f, 180f, 0f));
                        transform.localScale = Vector3.one * 0.62f;
                    }
                    return;
                }
            }
            SetPusher(null);
            transform.SetPositionAndRotation(netPosition.Value, Quaternion.identity);
            transform.localScale = Vector3.one;
        }

        void ServerTick()
        {
            if (showAt > 0f && Time.time >= showAt)
            {
                showAt = -1f;
                netHidden.Value = false;
            }
            if (Hidden) return;

            if (Carried)
            {
                var carrier = Combatant.Find(netCarrier.Value);
                if (carrier == null)
                {
                    // Quien la llevaba salió de la partida
                    netCarrier.Value = ulong.MaxValue;
                    GoHome(false);
                    return;
                }
                if (carrier.Dead)
                {
                    // Por si la muerte no pasó por ServerOnCarrierDeath: queda tirada igual
                    Drop(GroundUnder(carrier.transform.position), false);
                    return;
                }
                if (MapInfo.I.JarOf(team, out Vector3 jar) && Flat(carrier.transform.position - jar) < DeliveryRadius)
                {
                    netCarrier.Value = ulong.MaxValue;
                    GoHome(true);
                    carrier.netDelivered.Value++;
                    carrier.ServerAddScore(300f);
                    MilkMatch.I.ServerDelivered(team);
                }
                return;
            }

            if (returnAt > 0f && Time.time >= returnAt)
            {
                GoHome(false);
                ReturnedRpc(ulong.MaxValue);
            }

            bool dropped = returnAt > 0f;
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var c = Combatant.All[i];
                if (c.Dead || c.objective || !c.CanCarryMilk) continue;
                if ((c.transform.position - netPosition.Value).sqrMagnitude > PickupRadius * PickupRadius) continue;

                if (c.team == team)
                {
                    // Su equipo la agarra (de la base rival o del piso donde cayó un compañero)
                    if (IsCarrying(c)) continue;
                    netCarrier.Value = c.NetworkObjectId;
                    returnAt = -1f;
                    PickedRpc(c.NetworkObjectId, dropped);
                    break;
                }
                if (dropped)
                {
                    // El equipo dueño de la base la toca tirada en el piso: vuelve a su lugar al instante
                    GoHome(false);
                    ReturnedRpc(c.NetworkObjectId);
                    break;
                }
            }
        }

        static float Flat(Vector3 v)
        {
            v.y *= 0.3f;
            return v.magnitude;
        }

        void GoHome(bool afterDelivery)
        {
            returnAt = -1f;
            netPosition.Value = home;
            if (!afterDelivery) return;
            // Entregada: desaparece de la base rival hasta la siguiente ronda
            netHidden.Value = true;
            showAt = -1f;
        }

        void Drop(Vector3 where, bool lost)
        {
            netCarrier.Value = ulong.MaxValue;
            if (lost)
            {
                GoHome(false);
                return;
            }
            netPosition.Value = where;
            returnAt = Time.time + MilkTuning.I.droppedCanSeconds;
            DroppedRpc();
        }

        /// <summary>
        /// Si matan a quien la lleva, la lechera queda tirada donde cayó: su equipo puede recogerla y seguir,
        /// y el equipo rival puede devolverla tocándola. Si nadie la toca, vuelve sola a los 10 s.
        /// Si quien la llevaba cayó al vacío, vuelve a su lugar al instante.
        /// </summary>
        public static void ServerOnCarrierDeath(Combatant victim, bool fell)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].netCarrier.Value == victim.NetworkObjectId)
                    All[i].Drop(GroundUnder(victim.transform.position), fell);
        }

        static Vector3 GroundUnder(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out RaycastHit hit, 6f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * 0.05f;
            return p + Vector3.up * 0.05f;
        }

        public static void ServerResetAll()
        {
            for (int i = 0; i < All.Count; i++)
            {
                All[i].netCarrier.Value = ulong.MaxValue;
                All[i].netHidden.Value = false;
                All[i].showAt = -1f;
                All[i].GoHome(false);
            }
        }

        static string TeamName(Team t) => t == Team.Milk ? "Leche" : "Choco";

        [Rpc(SendTo.Everyone)]
        void PickedRpc(ulong carrierId, bool fromGround)
        {
            Sfx.Play3D(Sfx.Id.Pickup, transform.position, 0.9f);
            var local = MilkGame.Player;
            var hud = MilkGame.Instance != null ? MilkGame.Instance.hud : null;
            if (local == null || hud == null) return;
            var carrier = Combatant.Find(carrierId);
            if (local.Combatant.NetworkObjectId == carrierId)
                hud.ShowNotice(fromGround ? "¡Recogiste la lechera! Llévala a tu frasco" : "¡Robaste una lechera! ¡Corre a tu frasco!");
            else if (local.Combatant.team != team)
                hud.ShowMessage("¡" + (carrier != null ? carrier.displayName : "Alguien") + " se está robando tu leche!");
        }

        [Rpc(SendTo.Everyone)]
        void DroppedRpc()
        {
            Sfx.Play3D(Sfx.Id.Splat, transform.position, 0.6f);
            var hud = MilkGame.Instance != null ? MilkGame.Instance.hud : null;
            if (hud != null && MilkGame.Player != null)
                hud.ShowNotice(MilkGame.Player.Combatant.team == team ? "¡Se cayó tu lechera! Recógela antes de que vuelva" : "¡Se le cayó la lechera! Tócala para devolverla");
        }

        [Rpc(SendTo.Everyone)]
        void ReturnedRpc(ulong byId)
        {
            Sfx.Play3D(Sfx.Id.Deliver, transform.position, 0.5f);
            var hud = MilkGame.Instance != null ? MilkGame.Instance.hud : null;
            if (hud == null || MilkGame.Player == null) return;
            var by = Combatant.Find(byId);
            if (by != null && by == MilkGame.Player.Combatant) hud.ShowNotice("¡Devolviste la lechera a su lugar!");
            else if (by != null) hud.ShowNotice("¡" + by.displayName + " devolvió una lechera del equipo " + TeamName(team) + "!");
        }
    }
}
