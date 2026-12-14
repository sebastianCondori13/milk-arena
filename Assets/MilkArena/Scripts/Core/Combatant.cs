using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MilkArena
{
    public enum Team : byte { Milk, Choco }
    public enum HitZone : byte { Body, Head }
    public enum DamageKind : byte { Bullet, Explosion, Roll, Fall }

    public struct DamageInfo
    {
        public float amount;
        public Combatant attacker;
        public Vector3 point;
        public Vector3 direction;
        public HitZone zone;
        public DamageKind kind;
        public int weaponIndex;
        public bool longRange;
    }

    /// <summary>El daño viajando por la red.</summary>
    public struct NetDamage : INetworkSerializable
    {
        public float amount;
        public ulong attacker;
        public Vector3 point;
        public Vector3 direction;
        public byte zone;
        public byte kind;
        public byte weapon;
        public bool longRange;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref amount);
            s.SerializeValue(ref attacker);
            s.SerializeValue(ref point);
            s.SerializeValue(ref direction);
            s.SerializeValue(ref zone);
            s.SerializeValue(ref kind);
            s.SerializeValue(ref weapon);
            s.SerializeValue(ref longRange);
        }
    }

    /// <summary>
    /// Vida, equipo y regeneración de cualquier personaje. El host es quien decide la vida;
    /// quien dispara detecta el impacto en su PC y se lo avisa al host, así el disparo se siente inmediato.
    /// </summary>
    public class Combatant : NetworkBehaviour
    {
        public static readonly List<Combatant> All = new List<Combatant>();
        public static event Action<Combatant, DamageInfo> AnyDamaged;
        public static event Action<Combatant, DamageInfo> AnyDied;
        public static event Action<Combatant> AnyRevived;
        public static event Action<Combatant, Combatant, float> AnyHealed;
        /// <summary>Le dispararon al cuerpo de un caído.</summary>
        public static event Action<Combatant, DamageInfo> AnyBodyHit;
        /// <summary>El cuerpo se rompió: ya no se puede revivir.</summary>
        public static event Action<Combatant> AnyBodyDestroyed;

        public ChibiRig rig;
        [Tooltip("Objetivo del modo (el caracol): no es jugador, no regenera ni reaparece")]
        public bool objective;

        // Solo para bots: se copian a la red al aparecer
        [System.NonSerialized] public Team setupTeam;
        [System.NonSerialized] public string setupName;

        public readonly NetworkVariable<float> netHp = new NetworkVariable<float>();
        public readonly NetworkVariable<float> netRegen = new NetworkVariable<float>();
        public readonly NetworkVariable<bool> netDead = new NetworkVariable<bool>();
        public readonly NetworkVariable<float> netBodyHp = new NetworkVariable<float>();
        public readonly NetworkVariable<byte> netTeam = new NetworkVariable<byte>();
        public readonly NetworkVariable<byte> netHero = new NetworkVariable<byte>();
        public readonly NetworkVariable<byte> netPrimary = new NetworkVariable<byte>();
        /// <summary>Secundaria (4 bits de abajo) y granada (4 de arriba).</summary>
        public readonly NetworkVariable<byte> netGear = new NetworkVariable<byte>();
        /// <summary>Insignia bajo el nombre: número de logro, 255 = ninguna.</summary>
        public readonly NetworkVariable<byte> netBadge = new NetworkVariable<byte>(255);
        /// <summary>Ropa puesta (MilkWear) y bandera + color del nombre (MilkLoadout.Style).</summary>
        public readonly NetworkVariable<uint> netWear = new NetworkVariable<uint>();
        public readonly NetworkVariable<ushort> netStyle = new NetworkVariable<ushort>();
        public readonly NetworkVariable<FixedString32Bytes> netName = new NetworkVariable<FixedString32Bytes>();
        // Números de la partida (los escribe el servidor): sirven para el lugar y el oro de cada uno
        public readonly NetworkVariable<int> netScore = new NetworkVariable<int>();
        public readonly NetworkVariable<int> netKills = new NetworkVariable<int>();
        public readonly NetworkVariable<int> netDeaths = new NetworkVariable<int>();
        public readonly NetworkVariable<int> netDelivered = new NetworkVariable<int>();
        float serverScoreLeft;

        /// <summary>Puntos de partida: baja 100, lechera entregada 300, daño a la carga, bombear, curar.</summary>
        public void ServerAddScore(float points)
        {
            if (!IsServer || objective || points <= 0f) return;
            serverScoreLeft += points;
            int whole = Mathf.FloorToInt(serverScoreLeft);
            if (whole <= 0) return;
            serverScoreLeft -= whole;
            netScore.Value += whole;
        }

        public void ServerResetStats()
        {
            if (!IsServer) return;
            serverScoreLeft = 0f;
            netScore.Value = 0;
            netKills.Value = 0;
            netDeaths.Value = 0;
            netDelivered.Value = 0;
        }
        public readonly NetworkVariable<bool> netInvulnerable = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public Team team => (Team)netTeam.Value;
        public HeroId Hero => (HeroId)netHero.Value;
        public WeaponId Primary => (WeaponId)netPrimary.Value;
        public WeaponId Secondary => MilkCatalog.Secondaries[Mathf.Clamp(netGear.Value & 0x0F, 0, MilkCatalog.Secondaries.Length - 1)];
        public GrenadeKind Grenade => (GrenadeKind)Mathf.Clamp(netGear.Value >> 4, 0, MilkCatalog.Grenades.Length - 1);
        public int Badge => netBadge.Value == 255 ? -1 : netBadge.Value;
        public uint Wear => netWear.Value;
        public int Flag => netStyle.Value & 31;
        public int NameColor => (netStyle.Value >> 5) & 7;
        public string displayName => netName.Value.ToString();
        public float MaxHp => objective ? MilkTuning.I.snailHp : MilkTuning.I.Hero(Hero).maxHp;
        public float Hp => netHp.Value;
        public float RegenPortion => netRegen.Value;
        public bool Dead => netDead.Value;
        /// <summary>Hasta cuándo está camuflado (Invisible). Lo ponen las RPC de CharacterSync en todas las PCs.</summary>
        [System.NonSerialized] public float cloakUntil;
        public bool Cloaked => Time.time < cloakUntil && !Dead;
        /// <summary>Murió pero su cuerpo sigue en el piso: el médico lo puede revivir y los rivales lo pueden romper.</summary>
        public bool HasBody => Dead && !objective && netBodyHp.Value > 0f;
        public float BodyHp01 => Mathf.Clamp01(netBodyHp.Value / Mathf.Max(1f, MilkTuning.I.bodyHp));
        public bool IsPlayer { get; private set; }
        /// <summary>Lo pone el servidor antes de crear el bot: héroe y si es un bot que juega de verdad.</summary>
        [System.NonSerialized] public HeroId setupHero;
        [System.NonSerialized] public bool smartBot;
        public bool CanCarryMilk => IsPlayer || smartBot;
        public float LastDamageTime { get; private set; } = -100f;

        /// <summary>Rodando (Assault): recibe solo una parte del daño (rollDamageTaken).</summary>
        public bool Invulnerable
        {
            get => netInvulnerable.Value;
            set
            {
                if (IsSpawned && IsOwner) netInvulnerable.Value = value;
            }
        }

        public readonly NetworkVariable<bool> netShield = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>Héroe Escudo: escudo frontal arriba (para las balas que vienen de adelante).</summary>
        /// <summary>Habilidad de refuerzo activa (1 = Coraza de Acero: la mitad del daño; 2 = Sobrecarga de Voltio). La escribe el dueño.</summary>
        public readonly NetworkVariable<byte> netBuff = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<bool> netFrontShield = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Escudo al reaparecer: no recibe daño. Lo pone y lo quita el dueño.</summary>
        public bool Shielded
        {
            get => netShield.Value;
            set
            {
                if (IsSpawned && IsOwner && netShield.Value != value) netShield.Value = value;
            }
        }

        // El caracol mide como un metro
        public Vector3 Center => transform.position + Vector3.up * (objective ? 0.55f : 0.7f);
        public Vector3 HeadPoint => transform.position + Vector3.up * (objective ? 0.8f : 1.05f);
        /// <summary>Altura del nombre y la barra de vida.</summary>
        public float PlateHeight => objective ? 1.45f : 1.72f;

        float serverLastDamage = -100f;
        HeroId pendingHero;
        WeaponId pendingPrimary;
        byte pendingGear, pendingBadge = 255;
        uint pendingWear;
        ushort pendingStyle;
        bool hasPending;

        // Golpes: de pie o acostado en el piso
        Transform[] hitboxes;
        Vector3[] standing;
        Quaternion[] standingRot;
        bool hitboxesLying;

        void Awake()
        {
            IsPlayer = GetComponent<PlayerController>() != null;
            var boxes = GetComponentsInChildren<Hitbox>(true);
            hitboxes = new Transform[boxes.Length];
            standing = new Vector3[boxes.Length];
            standingRot = new Quaternion[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
            {
                hitboxes[i] = boxes[i].transform;
                standing[i] = hitboxes[i].localPosition;
                standingRot[i] = hitboxes[i].localRotation;
            }
        }

        /// <summary>En cada PC: el cuerpo caído se ve acostado y sus golpes bajan al piso.</summary>
        void LateUpdate()
        {
            if (!IsSpawned || objective) return;
            bool body = HasBody;
            if (rig != null)
            {
                rig.SetBodyState(!Dead || body, body);
                rig.shielded = Shielded && !Dead;
            }
            if (body == hitboxesLying) return;
            hitboxesLying = body;
            for (int i = 0; i < hitboxes.Length; i++)
            {
                if (hitboxes[i] == null) continue;
                if (!body)
                {
                    hitboxes[i].localPosition = standing[i];
                    hitboxes[i].localRotation = standingRot[i];
                    continue;
                }
                // Cae de espaldas: lo que estaba a la altura h queda a h metros detrás de los pies
                Vector3 p = standing[i];
                hitboxes[i].localPosition = new Vector3(p.x, 0.3f, -p.y);
                hitboxes[i].localRotation = Quaternion.Euler(90f, 0f, 0f) * standingRot[i];
            }
        }

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);

            if (IsServer)
            {
                if (IsPlayer)
                {
                    MilkNetwork.LoadoutOf(OwnerClientId, out HeroId hero, out WeaponId primary);
                    netHero.Value = (byte)hero;
                    netPrimary.Value = (byte)primary;
                    MilkNetwork.GearOf(OwnerClientId, out byte gear, out int badge);
                    netGear.Value = gear;
                    netBadge.Value = badge < 0 ? (byte)255 : (byte)badge;
                    MilkNetwork.WearOf(OwnerClientId, out uint wear, out ushort style);
                    netWear.Value = wear;
                    netStyle.Value = style;
                    netTeam.Value = (byte)MilkNetwork.ChooseTeam(this);
                    netName.Value = new FixedString32Bytes(MilkNetwork.NameOf(OwnerClientId));
                }
                else
                {
                    netTeam.Value = (byte)setupTeam;
                    netHero.Value = (byte)setupHero;
                    netName.Value = new FixedString32Bytes(string.IsNullOrEmpty(setupName) ? (objective ? "Caracol" : "Muñeco") : setupName);
                    // Los bots se visten al azar
                    if (!objective) netWear.Value = MilkWear.Random((string.IsNullOrEmpty(setupName) ? "bot" : setupName).GetHashCode() ^ (int)NetworkObjectId);
                }
                netHp.Value = MaxHp;
                netRegen.Value = objective ? 0f : MaxHp * MilkTuning.I.regenCapFraction;
                netDead.Value = false;
            }

            if (rig != null)
            {
                rig.ApplyTeam(team);
                rig.ApplyHero(Hero);
                rig.SetPrimaryModel(Primary);
                if (!objective) MilkWear.Apply(rig, Wear);
            }
            netWear.OnValueChanged += OnWearChanged;
            netGear.OnValueChanged += OnGearChanged;
            if (rig != null && !objective) rig.SetSecondaryModel(Secondary);
            netTeam.OnValueChanged += OnTeamChanged;
            netHero.OnValueChanged += OnHeroChanged;
            netPrimary.OnValueChanged += OnPrimaryChanged;
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            netTeam.OnValueChanged -= OnTeamChanged;
            netHero.OnValueChanged -= OnHeroChanged;
            netWear.OnValueChanged -= OnWearChanged;
            netGear.OnValueChanged -= OnGearChanged;
            netPrimary.OnValueChanged -= OnPrimaryChanged;
        }

        void OnTeamChanged(byte previous, byte current)
        {
            if (rig != null) rig.ApplyTeam((Team)current);
        }

        void OnGearChanged(byte previous, byte current)
        {
            if (rig != null && !objective && !IsOwner) rig.SetSecondaryModel(Secondary);
        }

        void OnWearChanged(uint previous, uint current)
        {
            if (rig != null && !objective) MilkWear.Apply(rig, current);
        }

        void OnHeroChanged(byte previous, byte current)
        {
            if (rig != null) rig.ApplyHero((HeroId)current);
        }

        void OnPrimaryChanged(byte previous, byte current)
        {
            // El dueño ya cambió su arma al reaparecer; los demás solo actualizan el modelo
            if (rig != null && !IsOwner) rig.SetPrimaryModel((WeaponId)current);
        }

        // ------------------------------------------------------------ héroe y arma

        /// <summary>El jugador eligió otro héroe o arma; se aplica cuando reaparece.</summary>
        public void RequestLoadout(HeroId hero, WeaponId primary)
        {
            if (!IsSpawned) return;
            int badge = MilkLoadout.Badge;
            SetLoadoutRpc((byte)hero, (byte)primary, MilkLoadout.Gear, badge < 0 ? (byte)255 : (byte)badge, MilkLoadout.Wear, MilkLoadout.Style);
        }

        /// <summary>
        /// ¿Son del mismo bando? Uno siempre es aliado de sí mismo; en todos contra todos nadie más lo es.
        /// </summary>
        public static bool Allies(Combatant a, Combatant b)
        {
            if (a == null || b == null) return false;
            if (a == b) return true;
            return !MilkMatch.FreeForAll && a.team == b.team;
        }

        // La cuarta campanada. El servidor elige destinatarios y frase, nunca el cliente.
        float nextCall, nextSwitch;
        public float CallUntil { get; private set; }

        public void CallForHelp()
        {
            if (!IsSpawned || !IsOwner || Dead || !IsPlayer || MilkMatch.FreeForAll) return;
            RequestCallRpc();
        }

        [Rpc(SendTo.Server)]
        void RequestCallRpc(RpcParams rpc = default)
        {
            var match = MilkMatch.I;
            if (!match || match.ResultsOpen || MilkMatch.FreeForAll || rpc.Receive.SenderClientId != OwnerClientId ||
                Dead || !IsPlayer || Time.time < nextCall) return;
            nextCall = Time.time + 5;
            byte kind = MilkCan.IsCarrying(this) ? (byte)1 : Hp < MaxHp*.4f ? (byte)2 :
                match.Mode == GameMode.Pump ? (byte)3 : (byte)0;
            foreach (var ally in All)
                if (ally && ally.IsSpawned && ally.IsPlayer && ally.team == team)
                    SignalRpc(kind, RpcTarget.Single(ally.OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void SignalRpc(byte kind, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId || !MilkGame.Player ||
                MilkMatch.FreeForAll || MilkGame.Player.Combatant.team != team) return;
            CallUntil = Time.time + 3.5f;
            string msg = kind switch { 1=>"¡Cubran la entrega!", 2=>"¡Necesito curación!", 3=>"¡A la botella!", _=>"¡Apoyo aquí!" };
            MilkGame.Instance.hud.ShowMessage((IsOwner ? "Tú" : displayName) + "  ·  " + msg);
            Sfx.Play2D(Sfx.Id.Pickup,.43f);
        }

        /// <summary>Pide pasarse al otro equipo (tecla B o el menú de pausa). Reaparece en su nueva base.</summary>
        public void RequestSwitchTeam()
        {
            if (IsSpawned && IsOwner) SwitchTeamRpc();
        }

        [Rpc(SendTo.Server)]
        void SwitchTeamRpc(RpcParams request = default)
        {
            if (!IsPlayer || request.Receive.SenderClientId != OwnerClientId || objective || MilkMatch.I == null) return;
            var m = MilkMatch.I;
            if (m.ResultsOpen) return;
            if (Dead || MilkCan.IsCarrying(this) || m.InExtraTime || m.timeLeft.Value <= 30f || Time.time < nextSwitch)
            {
                m.TellRpc("Cambio no disponible: espera a estar libre y fuera del cierre.", RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
                return;
            }
            if (MilkMatch.FreeForAll) { MilkMatch.I.TellRpc("En todos contra todos no hay equipos.", RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp)); return; }
            Team other = team == Team.Milk ? Team.Choco : Team.Milk;
            if (!MilkNetwork.WithBots && !MilkNetwork.I.IsPractice && MilkNetwork.HumansIn(other) >= MilkNetwork.HumansIn(team))
            {
                m.TellRpc("El cambio dejaría los equipos desparejos.", RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
                return;
            }
            if (MilkNetwork.HumansIn(other) >= MilkNetwork.MaxPlayers / 2)
            {
                MilkMatch.I.TellRpc("Ese equipo está lleno.", RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
                return;
            }
            MilkCan.ServerOnCarrierDeath(this, true);
            nextSwitch = Time.time + 25;
            netTeam.Value = (byte)other;
            MilkMatch.I.ServerRespawnNow(this);
            MilkMatch.I.TellRpc(displayName + " se pasó al equipo " + (other == Team.Milk ? "Leche" : "Chocolate"), RpcTarget.Everyone);
        }

        [Rpc(SendTo.Server)]
        void SetLoadoutRpc(byte hero, byte primary, byte gear, byte badge, uint wear, ushort style)
        {
            pendingWear = wear & 0x1FFFFFFu;
            pendingStyle = style;
            pendingGear = gear;
            pendingBadge = badge;
            pendingHero = (HeroId)Mathf.Min(hero, (byte)(MilkCatalog.Heroes.Length - 1));
            pendingPrimary = MilkCatalog.ValidPrimary(primary);
            hasPending = true;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || Dead || objective || Hp >= MaxHp) return;
            var t = MilkTuning.I;
            if (Time.time - serverLastDamage < t.regenDelay) return;
            float cap = MaxHp * t.regenCapFraction;
            if (RegenPortion >= cap) return;
            float gain = Mathf.Min(t.regenPerSecond * Time.deltaTime, Mathf.Min(MaxHp - Hp, cap - RegenPortion));
            netHp.Value += gain;
            netRegen.Value += gain;
        }

        // ------------------------------------------------------------ daño

        public void TakeDamage(DamageInfo info)
        {
            if (!IsSpawned || info.amount <= 0f || (Dead && !HasBody)) return;
            var d = new NetDamage
            {
                amount = info.amount,
                attacker = info.attacker != null ? info.attacker.NetworkObjectId : ulong.MaxValue,
                point = info.point,
                direction = info.direction,
                zone = (byte)info.zone,
                kind = (byte)info.kind,
                weapon = (byte)info.weaponIndex,
                longRange = info.longRange,
            };
            if (IsServer) ServerApply(d);
            else RequestDamageRpc(d);
        }

        [Rpc(SendTo.Server)]
        void RequestDamageRpc(NetDamage d) => ServerApply(d);

        [Rpc(SendTo.Everyone)]
        void BlockedRpc()
        {
            if (Fx.I != null) Fx.I.Ground(transform.position + transform.forward * 0.7f + Vector3.up * 0.7f, -transform.forward, 0.6f, Fx.Cell.Target, new Color(0.6f, 0.95f, 1f, 0.8f));
            Sfx.Play3D(Sfx.Id.Tink, transform.position, 0.7f);
        }

        void ServerApply(NetDamage d)
        {
            if (MilkMatch.I != null && MilkMatch.I.ResultsOpen) return;
            if (Dead)
            {
                ServerDamageBody(d);
                return;
            }
            bool fall = d.kind == (byte)DamageKind.Fall;
            if (!fall)
            {
                if (Shielded) return;
                var t = MilkTuning.I;
                if (Invulnerable) d.amount *= t.rollDamageTaken;
                if (netBuff.Value == 1) d.amount *= 0.5f;
                if (!objective && MilkCan.IsCarrying(this)) d.amount *= t.carrierDamageTaken;
                d.amount = Mathf.Round(d.amount);
                if (d.amount <= 0f) return;
            }

            var attacker = Find(d.attacker);
            if (attacker != null && attacker != this && Allies(attacker, this)) return;
            // Escudo frontal: lo que viene de adelante no entra
            if (!fall && netFrontShield.Value && attacker != null && attacker != this)
            {
                Vector3 to = attacker.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, to.normalized) > 0.25f)
                {
                    BlockedRpc();
                    return;
                }
            }

            float applied = Mathf.Min(Hp, d.amount);
            netHp.Value = Mathf.Max(0f, Hp - d.amount);
            netRegen.Value = 0f;
            serverLastDamage = Time.time;

            bool killed = netHp.Value <= 0f;
            if (killed)
            {
                // Al caer al vacío no queda cuerpo
                netBodyHp.Value = objective || fall ? 0f : MilkTuning.I.bodyHp;
                netDead.Value = true;
            }
            if (attacker != null && attacker != this && !Allies(attacker, this))
            {
                // Daño a la carga del rival: 1 punto por cada 5 de daño; romperla vale 200
                if (objective) attacker.ServerAddScore(applied * 0.2f + (killed ? 200f : 0f));
                else if (killed)
                {
                    attacker.netKills.Value++;
                    attacker.ServerAddScore(100f);
                }
            }
            if (killed && !objective) netDeaths.Value++;
            HitRpc(d, killed);
            if (objective && MilkMatch.I != null) MilkMatch.I.ServerObjectiveDamaged(this, applied);
            if (killed && MilkMatch.I != null) MilkMatch.I.ServerOnDeath(this, d);
        }

        void ServerDamageBody(NetDamage d)
        {
            if (!HasBody) return;
            var attacker = Find(d.attacker);
            if (attacker == null || Allies(attacker, this)) return;
            netBodyHp.Value = Mathf.Max(0f, netBodyHp.Value - d.amount);
            bool broken = netBodyHp.Value <= 0f;
            BodyHitRpc(d, broken);
        }

        [Rpc(SendTo.Everyone)]
        void BodyHitRpc(NetDamage d, bool broken)
        {
            var info = new DamageInfo
            {
                amount = d.amount,
                attacker = Find(d.attacker),
                point = d.point,
                direction = d.direction,
                zone = HitZone.Body,
                kind = (DamageKind)d.kind,
                weaponIndex = d.weapon,
                longRange = d.longRange,
            };
            AnyBodyHit?.Invoke(this, info);
            if (broken) AnyBodyDestroyed?.Invoke(this);
        }

        // ------------------------------------------------------------ curar (Medic)

        /// <summary>Cura a un aliado o al caracol propio, o revive el cuerpo de un aliado. Quien cura también recupera un poco.</summary>
        public void Heal(Combatant healer)
        {
            if (!IsSpawned || (Dead && !HasBody)) return;
            ulong healerId = healer != null ? healer.NetworkObjectId : ulong.MaxValue;
            if (IsServer) ServerHeal(healerId);
            else RequestHealRpc(healerId);
        }

        [Rpc(SendTo.Server)]
        void RequestHealRpc(ulong healerId) => ServerHeal(healerId);

        void ServerHeal(ulong healerId)
        {
            if (MilkMatch.I != null && MilkMatch.I.ResultsOpen) return;
            var t = MilkTuning.I;
            var healer = Find(healerId);
            if (healer != null && !Allies(healer, this)) return;
            if (Dead)
            {
                // Según la wiki: apuntar al cuerpo de un aliado lo revive al instante con 90 de vida
                if (!HasBody || healer == null) return;
                if (MilkMatch.I != null) MilkMatch.I.ServerCancelRespawn(this);
                ApplyPendingLoadout();
                netHp.Value = Mathf.Min(MaxHp, t.healAmount);
                netRegen.Value = 0f;
                netBodyHp.Value = 0f;
                netDead.Value = false;
                if (!healer.Dead) healer.netHp.Value = Mathf.Min(healer.MaxHp, healer.Hp + t.healSelf);
                healer.ServerAddScore(80f);
                // Primero el aviso de curación (para que el revivido sepa quién fue), luego se levanta
                HealedRpc(healerId, t.healAmount);
                ReviveRpc(transform.position, transform.eulerAngles.y);
                return;
            }
            float before = Hp;
            netHp.Value = Mathf.Min(MaxHp, Hp + t.healAmount);
            if (healer != null && healer != this && !healer.Dead)
                healer.netHp.Value = Mathf.Min(healer.MaxHp, healer.Hp + t.healSelf);
            if (healer != null && healer != this) healer.ServerAddScore((netHp.Value - before) * 0.3f);
            HealedRpc(healerId, netHp.Value - before);
        }

        [Rpc(SendTo.Everyone)]
        void HealedRpc(ulong healerId, float amount)
        {
            if (Fx.I != null) Fx.I.HealBurst(Center, objective ? 1.6f : 1f);
            Sfx.Play3D(Sfx.Id.Heal, Center, 0.9f);
            AnyHealed?.Invoke(this, Find(healerId), amount);
        }

        [Rpc(SendTo.Everyone)]
        void HitRpc(NetDamage d, bool killed)
        {
            var info = new DamageInfo
            {
                amount = d.amount,
                attacker = Find(d.attacker),
                point = d.point,
                direction = d.direction,
                zone = (HitZone)d.zone,
                kind = (DamageKind)d.kind,
                weaponIndex = d.weapon,
                longRange = d.longRange,
            };
            LastDamageTime = Time.time;
            AnyDamaged?.Invoke(this, info);
            if (killed) AnyDied?.Invoke(this, info);
        }

        // ------------------------------------------------------------ reaparecer

        void ApplyPendingLoadout()
        {
            if (!hasPending) return;
            hasPending = false;
            netHero.Value = (byte)pendingHero;
            netPrimary.Value = (byte)pendingPrimary;
            netGear.Value = pendingGear;
            netBadge.Value = pendingBadge;
            netWear.Value = pendingWear;
            netStyle.Value = pendingStyle;
        }

        public void ServerRevive(Vector3 position, float yaw)
        {
            ApplyPendingLoadout();
            netBodyHp.Value = 0f;
            netHp.Value = MaxHp;
            netRegen.Value = MaxHp * MilkTuning.I.regenCapFraction;
            netDead.Value = false;
            ReviveRpc(position, yaw);
        }

        [Rpc(SendTo.Everyone)]
        void ReviveRpc(Vector3 position, float yaw)
        {
            if (rig != null) rig.SetVisible(true);
            if (IsOwner)
            {
                var player = GetComponent<PlayerController>();
                if (player != null) player.OnRevived(position, yaw);
                var bot = GetComponent<DummyBot>();
                if (bot != null) bot.PlaceAt(position, yaw);
            }
            AnyRevived?.Invoke(this);
        }

        // ------------------------------------------------------------ ayudas

        public static Combatant Find(ulong networkObjectId)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].NetworkObjectId == networkObjectId) return All[i];
            return null;
        }

        /// <summary>Daño en área con caída hacia el borde. No afecta al propio equipo.</summary>
        public static void Explode(Vector3 center, float radius, float damage, Combatant attacker, int mask)
        {
            BreakableCrate.ExplodeAt(center, radius, damage);
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var c = All[i];
                if (c.Dead && !c.HasBody) continue;
                if (attacker != null && Allies(c, attacker)) continue;
                float d = Vector3.Distance(center, c.Center);
                if (d > radius) continue;
                if (Physics.Linecast(center + Vector3.up * 0.4f, c.Center, mask, QueryTriggerInteraction.Ignore)) continue;
                c.TakeDamage(new DamageInfo
                {
                    amount = damage * Mathf.Lerp(1f, 0.3f, d / radius),
                    attacker = attacker,
                    point = c.Center,
                    direction = (c.Center - center).normalized,
                    zone = HitZone.Body,
                    kind = DamageKind.Explosion,
                });
            }
        }
    }

    public static class MilkLayers
    {
        public const int World = 0;
        public const int Character = 8;
        public const int HitboxLayer = 9;
        public const int WorldMask = 1 << World;
        public const int ShotMask = (1 << World) | (1 << HitboxLayer);
    }
}
