using System.Collections.Generic;
using Unity.Netcode.Components;
using UnityEngine;

namespace MilkArena
{
    /// <summary>Jugador local: mira, movimiento, salto, placas de salto y rodada de Assault. En las demás PC este script está apagado.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        const float FallDeathHeight = -26f;

        public MilkCamera cam;

        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public Vector3 Velocity => velocity;
        public bool Grounded { get; private set; } = true;
        public bool Rolling => rollLeft > 0f;
        /// <summary>Recién conectado: espera a que cargue el mapa de la partida antes de aparecer.</summary>
        public bool WaitingForMap => pendingSpawn;
        public HeroDef Hero => MilkTuning.I.Hero(Abilities != null ? Abilities.HeroId : HeroId.Assault);

        public Combatant Combatant { get; private set; }
        public WeaponController Weapons { get; private set; }
        public AbilityController Abilities { get; private set; }
        public ChibiRig Rig { get; private set; }
        public CharacterSync Sync { get; private set; }

        CharacterController controller;
        NetworkTransform netTransform;
        Vector3 velocity, rollDir;
        float coyote, buffer, rollLeft, boostUntil;
        bool padFlight, pendingSpawn, wasCarrying;
        float glideUntil;
        float shieldUntil = -1f;

        public bool StealBoost => Time.time < boostUntil;
        readonly HashSet<Combatant> rollHits = new HashSet<Combatant>();

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            netTransform = GetComponent<NetworkTransform>();
            Combatant = GetComponent<Combatant>();
            Weapons = GetComponent<WeaponController>();
            Abilities = GetComponent<AbilityController>();
            Rig = GetComponent<ChibiRig>();
            Sync = GetComponent<CharacterSync>();
            Yaw = transform.eulerAngles.y;
            Weapons.Fired += EndShield;
        }

        /// <summary>Escudo al reaparecer, para salir de la base aunque alguien campee desde arriba.</summary>
        void StartSpawnShield()
        {
            shieldUntil = Time.time + MilkTuning.I.spawnShieldSeconds;
            Combatant.Shielded = true;
        }

        void EndShield()
        {
            if (shieldUntil < 0f) return;
            shieldUntil = -1f;
            Combatant.Shielded = false;
        }

        /// <summary>El jugador local acaba de entrar a la partida.</summary>
        public void OnLocalSpawn()
        {
            ApplyLoadout();
            Combatant.RequestLoadout(MilkLoadout.Hero, MilkLoadout.Primary);
            pendingSpawn = true;
            controller.enabled = false;
            TrySpawn();
        }

        void TrySpawn()
        {
            var match = MilkMatch.I;
            if (match == null || !MilkGame.MapReady(match.mapIndex.Value)) return;
            pendingSpawn = false;
            controller.enabled = true;
            Vector3 position;
            float yaw;
            if (MilkMatch.FreeForAll) MapInfo.I.PickSpawnAny(Combatant, out position, out yaw);
            else MapInfo.I.PickSpawn(Combatant.team, out position, out yaw);
            TeleportTo(position, yaw);
            StartSpawnShield();
        }

        public void OnRevived(Vector3 position, float yaw)
        {
            GrenadeStatus.Clear();
            ApplyLoadout();
            TeleportTo(position, yaw);
            StartSpawnShield();
            Weapons.RefillAll();
            Abilities.ResetCooldowns();
        }

        /// <summary>Héroe y arma elegidos en el menú o en la barra al morir.</summary>
        void ApplyLoadout()
        {
            Abilities.SetHero(MilkLoadout.Hero);
            Weapons.SetPrimary(MilkLoadout.Primary);
            Weapons.SetSecondary(MilkLoadout.Secondary);
            Rig.ApplyHero(MilkLoadout.Hero);
        }

        /// <summary>Saltarín: impulso de la mochila; conserva el empuje en el aire y luego planea.</summary>
        public void RocketLaunch(Vector3 launch, float glideSeconds)
        {
            velocity = launch;
            padFlight = true;
            Grounded = false;
            glideUntil = Time.time + glideSeconds;
            Rig.Jump();
        }

        public void TeleportTo(Vector3 position, float yaw)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            if (netTransform != null && netTransform.IsSpawned)
                netTransform.Teleport(position, transform.rotation, transform.localScale);
            Yaw = yaw;
            Pitch = 4f;
            velocity = Vector3.zero;
            rollLeft = 0f;
            boostUntil = 0f;
            padFlight = false;
            glideUntil = 0f;
            Combatant.Invulnerable = false;
        }

        void Update()
        {
            if (!Combatant.IsSpawned) return;
            if (pendingSpawn)
            {
                TrySpawn();
                if (pendingSpawn) return;
            }
            float dt = Time.deltaTime;
            InputFrame input = MilkInput.Read();
            var t = MilkTuning.I;

            // Con zoom el mouse gira más despacio, para poder apuntar fino con la mira
            float zs = cam != null ? cam.ZoomSensitivity : 1f;
            Yaw += input.look.x * zs;
            Pitch = Mathf.Clamp(Pitch - input.look.y * zs, -t.pitchUp, t.pitchDown);
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);

            if (Combatant.Dead)
            {
                EndShield();
                // El cuerpo se queda donde cayó, pero no flota
                velocity.x = velocity.z = 0f;
                velocity.y = Grounded ? -2f : velocity.y - MapInfo.Gravity * Time.deltaTime;
                if (controller.enabled)
                    Grounded = (controller.Move(Vector3.up * velocity.y * Time.deltaTime) & CollisionFlags.Below) != 0;
                Rig.worldVelocity = Vector3.zero;
                Rig.reload01 = -1f;
                Rig.roll01 = -1f;
                return;
            }

            if (shieldUntil > 0f && (Time.time >= shieldUntil || MilkCan.IsCarrying(Combatant))) EndShield();
            Move(input, dt);
            Weapons.Tick(input, dt);
            Abilities.Tick(input, dt);

            Rig.worldVelocity = velocity;
            Rig.grounded = Grounded;
            Rig.aimPitch = Pitch;
            Rig.roll01 = Rolling ? 1f - rollLeft / t.rollDuration : -1f;

            // Caerse de la isla es morir
            if (transform.position.y < FallDeathHeight)
            {
                Combatant.TakeDamage(new DamageInfo
                {
                    amount = 99999f,
                    attacker = Combatant,
                    point = transform.position,
                    direction = Vector3.up,
                    zone = HitZone.Body,
                    kind = DamageKind.Fall,
                });
            }
        }

        void Move(InputFrame input, float dt)
        {
            var t = MilkTuning.I;
            var hero = Hero;

            Vector3 wish = transform.TransformDirection(new Vector3(input.move.x, 0f, input.move.y));
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            if (!Rolling && Abilities.ConsumeRoll(input)) StartRoll(wish);

            // Al agarrar una lechera: unos segundos de carrera para escapar de la base rival
            bool carrying = MilkCan.IsCarrying(Combatant);
            if (carrying && !wasCarrying) boostUntil = Time.time + t.stealBoostSeconds;
            if (!carrying) boostUntil = 0f;
            wasCarrying = carrying;

            float speed = t.moveSpeed * hero.speedMultiplier * (input.aim ? t.aimSpeedMultiplier : 1f);
            if (Weapons != null && Weapons.CurrentDef != null) speed *= Mathf.Clamp(Weapons.CurrentDef.moveMultiplier, 0.6f, 1.2f);
            speed *= GrenadeStatus.SpeedMultiplier;
            if (cam != null && cam.Scope01 > 0.5f) speed *= 0.5f;   // con mira telescópica se camina despacio
            if (Abilities != null) speed *= Abilities.SpeedBuff;
            if (carrying) speed *= t.carrySpeedMultiplier * (StealBoost ? t.stealBoostMultiplier : 1f);
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);

            if (Rolling) horizontal = TickRoll(dt, wish);
            else if (padFlight)
            {
                // En el arco de la placa se conserva el impulso; el control solo corrige un poco
                float limit = Mathf.Max(horizontal.magnitude, speed);
                horizontal = Vector3.ClampMagnitude(horizontal + wish * (t.airAcceleration * 0.5f * dt), limit);
            }
            else horizontal = Vector3.MoveTowards(horizontal, wish * speed, (Grounded ? t.groundAcceleration : t.airAcceleration) * dt);

            coyote = Grounded ? t.coyoteTime : coyote - dt;
            buffer = input.jumpDown ? t.jumpBuffer : buffer - dt;
            if (buffer > 0f && coyote > 0f && !Rolling)
            {
                velocity.y = t.jumpSpeed * hero.jumpMultiplier;
                buffer = 0f;
                coyote = 0f;
                Rig.Jump();
                Fx.I.JumpPuff(transform.position, Combatant.team);
                Sync.JumpFxRpc(false);
                Sfx.Play2D(Sfx.Id.Jump, 0.5f);
            }

            // Saltarín: al bajar de la mochila cohete planea despacio
            bool gliding = Time.time < glideUntil && velocity.y < 0f && !Grounded;
            velocity.y -= MapInfo.Gravity * (gliding ? 0.3f : 1f) * dt;
            if (gliding && velocity.y < -3.5f) velocity.y = -3.5f;
            if (Grounded && velocity.y < 0f) velocity.y = -3f;

            // Placas de salto
            if (Grounded && !padFlight && !Rolling)
            {
                var pad = JumpPad.Under(transform.position);
                if (pad != null)
                {
                    Vector3 launch = pad.LaunchVelocity(transform.position, MapInfo.Gravity);
                    velocity.y = launch.y;
                    horizontal = new Vector3(launch.x, 0f, launch.z);
                    padFlight = true;
                    Grounded = false;
                    Fx.I.PadBurst(transform.position);
                    Sync.JumpFxRpc(true);
                    Sfx.Play2D(Sfx.Id.Pad, 0.9f);
                }
            }

            float fallSpeed = velocity.y;
            // La cinta transportadora empuja lo que está parado encima
            Vector3 belt = Grounded ? ConveyorBelt.PushAt(transform.position) : Vector3.zero;
            CollisionFlags flags = controller.Move(new Vector3(horizontal.x + belt.x, velocity.y, horizontal.z + belt.z) * dt);
            // Si un carrito se le metió encima, lo saca hacia afuera
            if (MovingCart.All.Count > 0)
            {
                Vector3 push = MovingCart.Depenetrate(controller);
                if (push.sqrMagnitude > 0f) controller.Move(push);
            }
            bool nowGrounded = (flags & CollisionFlags.Below) != 0;
            if (nowGrounded && !Grounded && fallSpeed < -4f) Sfx.Play2D(Sfx.Id.Land, 0.6f);
            Grounded = nowGrounded;
            if (Grounded) padFlight = false;
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
            if ((flags & CollisionFlags.Sides) != 0 && padFlight) horizontal *= 0.6f;

            velocity.x = horizontal.x;
            velocity.z = horizontal.z;
        }

        void StartRoll(Vector3 wish)
        {
            var t = MilkTuning.I;
            rollDir = wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward;
            rollLeft = t.rollDuration;
            rollHits.Clear();
            Combatant.Invulnerable = true;
            Fx.I.RollBurst(transform.position);
            Sync.RollFxRpc();
            Sfx.Play2D(Sfx.Id.Roll, 0.85f);
        }

        /// <summary>
        /// Rodada: la bola va rápido casi todo el tiempo y frena al final. Se dirige con WASD,
        /// pero gira despacio (rollTurnRate), así que hay que apuntarla bien. Atropellar a un rival le hace 60.
        /// </summary>
        Vector3 TickRoll(float dt, Vector3 wish)
        {
            var t = MilkTuning.I;
            rollLeft -= dt;
            float progress = 1f - Mathf.Clamp01(rollLeft / t.rollDuration);
            if (wish.sqrMagnitude > 0.01f)
                rollDir = Vector3.RotateTowards(rollDir, wish.normalized, t.rollTurnRate * Mathf.Deg2Rad * dt, 0f);
            Fx.I.RollBall(transform.position + Vector3.up * 0.72f, progress);

            for (int i = Combatant.All.Count - 1; i >= 0; i--)
            {
                var other = Combatant.All[i];
                if (other == Combatant || other.Dead || Combatant.Allies(other, Combatant) || rollHits.Contains(other)) continue;
                if (Vector3.Distance(other.Center, transform.position + Vector3.up * 0.6f) > t.rollHitRadius) continue;
                rollHits.Add(other);
                Fx.I.RollHit(other.Center);
                Sync.RollHitFxRpc(other.Center);
                other.TakeDamage(new DamageInfo
                {
                    amount = t.rollDamage,
                    attacker = Combatant,
                    point = other.Center,
                    direction = rollDir,
                    zone = HitZone.Body,
                    kind = DamageKind.Roll,
                });
            }

            if (rollLeft <= 0f)
            {
                rollLeft = 0f;
                Combatant.Invulnerable = false;
                Fx.I.RollBurst(transform.position);
                Sync.RollFxRpc();
            }
            float slow = Mathf.InverseLerp(0.72f, 1f, progress);
            return rollDir * Mathf.Lerp(t.rollSpeed, t.moveSpeed, slow * slow);
        }
    }
}
