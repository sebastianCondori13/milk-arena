using System;
using Unity.Netcode;
using UnityEngine;

namespace MilkArena
{
    /// <summary>Lo que los demás necesitan saber de un personaje para animarlo, en muy pocos bytes.</summary>
    public struct CharState : INetworkSerializable, IEquatable<CharState>
    {
        public short pitch;
        public byte weapon;
        public byte reload;
        public byte roll;
        public bool grounded;
        public bool mortar;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref pitch);
            s.SerializeValue(ref weapon);
            s.SerializeValue(ref reload);
            s.SerializeValue(ref roll);
            s.SerializeValue(ref grounded);
            s.SerializeValue(ref mortar);
        }

        public bool Equals(CharState o) => pitch == o.pitch && weapon == o.weapon && reload == o.reload && roll == o.roll && grounded == o.grounded && mortar == o.mortar;
    }

    /// <summary>
    /// Sincroniza la animación y repite en las demás PC los efectos de cada personaje:
    /// disparos, granadas, mortero, rodada y salto. Los efectos no pasan por el host para decidir nada.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public class CharacterSync : NetworkBehaviour
    {
        const float SendInterval = 1f / 30f;

        public readonly NetworkVariable<CharState> state = new NetworkVariable<CharState>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        Combatant self;
        ChibiRig rig;
        Vector3 lastPosition;
        Vector3 smoothVelocity;
        float sendTimer;

        void Awake()
        {
            self = GetComponent<Combatant>();
            rig = GetComponent<ChibiRig>();
        }

        public override void OnNetworkSpawn()
        {
            lastPosition = transform.position;

            var player = GetComponent<PlayerController>();
            if (player != null)
            {
                player.enabled = IsOwner;
                if (IsOwner)
                {
                    player.OnLocalSpawn();
                    if (MilkGame.Instance != null) MilkGame.Instance.BindLocal(player);
                }
            }

            var bot = GetComponent<DummyBot>();
            if (bot != null) bot.enabled = IsServer;
        }

        /// <summary>Hasta cuándo sale fuego de la mochila cohete (Saltarín). Lo ven todos.</summary>
        [System.NonSerialized] public float rocketUntil;

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) SendState();
            else ReceiveState();
            UpdateCloak();
            if (Time.time < rocketUntil && !rig.grounded && Fx.I != null)
            {
                Vector3 vel = IsOwner ? rig.worldVelocity : smoothVelocity;
                Fx.I.RocketTrail(transform.position + Vector3.up * 0.75f - transform.forward * 0.38f, vel);
            }
        }

        /// <summary>Empieza la estela de la mochila cohete aquí y en las demás PCs.</summary>
        public void StartRocket(float seconds)
        {
            rocketUntil = Time.time + seconds;
            RocketFxRpc(seconds);
        }

        [Rpc(SendTo.NotMe)]
        void RocketFxRpc(float seconds)
        {
            rocketUntil = Time.time + seconds;
            if (rig) rig.Cue();
            Sfx.PlayOr3D("Ab_Rocket",Sfx.Id.Pad,transform.position,.55f);
        }

        // ------------------------------------------------------------ camuflaje del Invisible

        /// <summary>Se camufla aquí y en las demás PCs.</summary>
        public void Cloak(float seconds)
        {
            self.cloakUntil = Time.time + seconds;
            if (Fx.I != null) Fx.I.CloakPuff(transform.position);
            CloakRpc(seconds);
        }

        /// <summary>Se le cae el camuflaje (disparó).</summary>
        public void Uncloak()
        {
            self.cloakUntil = 0f;
            if (Fx.I != null) Fx.I.CloakPuff(transform.position);
            CloakRpc(0f);
        }

        [Rpc(SendTo.NotMe)]
        void CloakRpc(float seconds)
        {
            self.cloakUntil = seconds > 0f ? Time.time + seconds : 0f;
            if (Fx.I != null) Fx.I.CloakPuff(transform.position);
            Sfx.Play3D(Sfx.Id.Swap, transform.position, 0.5f);
        }

        float shimmerAt;

        /// <summary>Los rivales no ven al camuflado (solo un brillito al moverse); tú y tu equipo lo ven brillar.</summary>
        void UpdateCloak()
        {
            bool cloaked = self.Cloaked;
            var local = MilkGame.Player != null ? MilkGame.Player.GetComponent<Combatant>() : null;
            bool enemyOfMe = local != null && !Combatant.Allies(local, self);
            rig.cloakHidden = cloaked && enemyOfMe;
            rig.cloakGlow = cloaked && !enemyOfMe;
            if (rig.cloakHidden && Fx.I != null && Time.time >= shimmerAt && rig.worldVelocity.sqrMagnitude > 1f)
            {
                shimmerAt = Time.time + 0.22f;
                Fx.I.CloakShimmer(transform.position + Vector3.up * UnityEngine.Random.Range(0.3f, 1.1f));
            }
        }

        /// <summary>Onda del radar aquí y en las demás PCs.</summary>
        public void RadarPulse()
        {
            if (Fx.I != null) Fx.I.RadarPulse(transform.position);
            RadarFxRpc();
        }

        [Rpc(SendTo.NotMe)]
        void RadarFxRpc()
        {
            if (Fx.I != null) Fx.I.RadarPulse(transform.position);
            if (rig) rig.Cue();
            Sfx.PlayOr3D("Ab_Radar",Sfx.Id.Swap,transform.position,.57f);
        }

        void SendState()
        {
            sendTimer -= Time.deltaTime;
            if (sendTimer > 0f) return;
            sendTimer = SendInterval;
            var s = new CharState
            {
                pitch = (short)Mathf.RoundToInt(rig.aimPitch * 10f),
                weapon = (byte)rig.weaponIndex,
                reload = rig.reload01 < 0f ? (byte)255 : (byte)Mathf.RoundToInt(Mathf.Clamp01(rig.reload01) * 254f),
                roll = rig.roll01 < 0f ? (byte)255 : (byte)Mathf.RoundToInt(Mathf.Clamp01(rig.roll01) * 254f),
                grounded = rig.grounded,
                mortar = rig.mortarOut,
            };
            if (!s.Equals(state.Value)) state.Value = s;
        }

        void ReceiveState()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // La velocidad para animar sale del movimiento interpolado
            Vector3 v = (transform.position - lastPosition) / dt;
            lastPosition = transform.position;
            smoothVelocity = Vector3.Lerp(smoothVelocity, v, 1f - Mathf.Exp(-dt * 12f));
            rig.worldVelocity = smoothVelocity;

            CharState s = state.Value;
            rig.aimPitch = s.pitch * 0.1f;
            rig.grounded = s.grounded;
            rig.reload01 = s.reload == 255 ? -1f : s.reload / 254f;
            rig.roll01 = s.roll == 255 ? -1f : s.roll / 254f;
            rig.mortarOut = s.mortar;
            if (rig.weaponIndex != s.weapon) rig.SetWeapon(s.weapon);

            if (rig.roll01 >= 0f && Fx.I != null) Fx.I.RollBall(transform.position + Vector3.up * 0.72f, rig.roll01);
        }

        // ------------------------------------------------------------ efectos para los demás

        [Rpc(SendTo.NotMe)]
        public void ShotFxRpc(Vector3 end, byte slot, byte weaponId)
        {
            if (rig.weaponIndex != slot) rig.SetWeapon(slot);
            var id = (WeaponId)weaponId;
            if (id == WeaponId.Cucharon)
            {
                rig.SetSecondaryModel(id);
                rig.Throw();
                Sfx.Play3D(Sfx.Id.Throw, transform.position, 0.8f);
                return;
            }
            bool shotgun = id == WeaponId.SB18;
            rig.AimForShot();
            Transform muzzle = rig.Muzzle;
            Fx.I.MuzzleFlash(muzzle.position, muzzle.forward, shotgun ? 1.35f : slot == 0 ? 1f : 0.85f);
            Fx.I.Tracer(muzzle.position, end);
            if (shotgun)
            {
                // Los demás perdigones solo se dibujan, abiertos alrededor del primero
                Vector3 dir = (end - muzzle.position).normalized;
                float dist = Vector3.Distance(end, muzzle.position);
                for (int i = 0; i < 3; i++)
                    Fx.I.Tracer(muzzle.position, muzzle.position + (dir + UnityEngine.Random.insideUnitSphere * 0.06f).normalized * dist);
                Invoke(nameof(RemotePump), 0.28f);
            }
            else
            {
                Transform eject = rig.Eject;
                Fx.I.Casing(eject.position, eject.up * UnityEngine.Random.Range(1.6f, 3.2f) + eject.right * UnityEngine.Random.Range(0.8f, 2.6f));
            }
            rig.Fire(shotgun ? 2.2f : slot == 0 ? 1f : 1.6f);
            Sfx.PlayGun(id, muzzle.position, shotgun ? 0.75f : slot == 0 ? 0.8f : 0.75f);
        }

        void RemotePump()
        {
            rig.Pump();
            Sfx.Play3D(Sfx.Id.Pump, transform.position, 0.7f);
            Transform eject = rig.Eject;
            Fx.I.Shell(eject.position, eject.up * UnityEngine.Random.Range(1.4f, 2.4f) + eject.right * UnityEngine.Random.Range(1.2f, 2.4f));
        }

        [Rpc(SendTo.NotMe)]
        public void ImpactFxRpc(Vector3 point, Vector3 normal)
        {
            Fx.I.ImpactWorld(point, normal);
        }

        [Rpc(SendTo.NotMe)]
        public void JumpFxRpc(bool pad)
        {
            if (pad) Fx.I.PadBurst(transform.position);
            else Fx.I.JumpPuff(transform.position, self.team);
            Sfx.Play3D(pad ? Sfx.Id.Pad : Sfx.Id.Jump, transform.position, pad ? 0.9f : 0.45f);
        }

        [Rpc(SendTo.NotMe)]
        public void RollFxRpc()
        {
            Fx.I.RollBurst(transform.position);
            Sfx.Play3D(Sfx.Id.Roll, transform.position, 0.8f);
        }

        [Rpc(SendTo.NotMe)]
        public void RollHitFxRpc(Vector3 center)
        {
            Fx.I.RollHit(center);
        }

        [Rpc(SendTo.NotMe)]
        public void GrenadeFxRpc(Vector3 start, Vector3 velocity, byte kind)
        {
            rig.Throw();
            Sfx.Play3D(Sfx.Id.Throw, start, 0.8f);
            var go = Instantiate(MilkArt.I.grenadePrefab, start, UnityEngine.Random.rotation);
            // Copia solo visual: el daño lo calcula quien la lanzó
            go.AddComponent<GrenadeProjectile>().Launch(velocity, null, self, (GrenadeKind)kind);
        }

        [Rpc(SendTo.NotMe)]
        public void MortarFxRpc(Vector3 target, float delay)
        {
            Sfx.Play3D(Sfx.Id.MortarFire, transform.position, 1f);
            MilkGame.RunMortarVisual(target, delay);
        }
    }
}
