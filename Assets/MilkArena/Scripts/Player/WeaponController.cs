using System;
using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Arma principal (AT-43 o escopeta SB-18) y revólver: cadencia, dispersión, recarga, cambio de arma y disparo por rayo.
    /// Tiene disparo manual y automático: con el automático dispara solo mientras la mira esté sobre un rival.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        public const int WeaponCount = 2;

        public int Current { get; private set; }
        public bool Reloading { get; private set; }
        /// <summary>v3.7: después de disparar el Franco la mira se quita hasta que monta la siguiente bala.</summary>
        public float ScopeLockUntil { get; private set; }
        public float Reload01 { get; private set; } = -1f;
        public float SpreadDegrees { get; private set; }
        public float AimDistance { get; private set; }
        public bool AimOnEnemy { get; private set; }
        public WeaponId Primary { get; private set; } = WeaponId.AT43;
        public int Ammo(int index) => ammo[index];
        public WeaponId Secondary { get; private set; } = WeaponId.Revolver;
        public WeaponId IdOf(int slot) => slot == 0 ? Primary : Secondary;
        public WeaponDef Def(int slot) => MilkTuning.I.Weapon(IdOf(slot));
        public WeaponDef CurrentDef => Def(Current);

        public event Action Fired;

        readonly int[] ammo = new int[WeaponCount];
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Dictionary<Combatant, PelletHits> pelletHits = new Dictionary<Combatant, PelletHits>();
        PlayerController player;
        Combatant self;
        ChibiRig rig;
        CharacterSync sync;
        bool sustained;
        float nextShot, reloadTimer, bloom, reloadSoundStep, swapLock, autoDelay, pumpAt = -1f;
        int weaponBeforeCarry = -1;
        int shellsToLoad;

        struct PelletHits
        {
            public float amount;
            public bool head;
            public bool longRange;
            public Vector3 point;
        }

        void Awake()
        {
            player = GetComponent<PlayerController>();
            self = GetComponent<Combatant>();
            rig = GetComponent<ChibiRig>();
            sync = GetComponent<CharacterSync>();
            RefillAll();
        }

        public void SetPrimary(WeaponId id)
        {
            id = MilkCatalog.ValidPrimary((int)id);
            Primary = id;
            rig.SetPrimaryModel(id);
            RefillAll();
        }

        public void SetSecondary(WeaponId id)
        {
            Secondary = MilkCatalog.ValidSecondary((int)id);
            rig.SetSecondaryModel(Secondary);
            RefillAll();
        }

        public void RefillAll()
        {
            sustained = false;
            nextShot = 0f;
            for (int i = 0; i < WeaponCount; i++) ammo[i] = Def(i).magazine;
            CancelReload();
        }

        void CancelReload()
        {
            Reloading = false;
            Reload01 = -1f;
            if (rig != null) rig.reload01 = -1f;
        }

        public void Tick(InputFrame input, float dt)
        {
            HandleCarry();
            HandleSwap(input);
            HandleReload(input, dt);
            UpdateSpread(input, dt);
            UpdateAim();
            UpdatePump();

            swapLock -= dt;
            if (player.Abilities.BlocksShooting)
            {
                sustained = false;
                return;
            }

            // Disparo automático: un instante después de que la mira toca a un rival
            autoDelay = MilkInput.AutoFire && AimOnEnemy ? autoDelay + dt : 0f;
            bool wantsFire = input.fire || autoDelay > MilkTuning.I.autoFireDelay;

            // La escopeta puede interrumpir su recarga para disparar si ya tiene cartuchos
            if (wantsFire && Reloading && CurrentDef.shellReload && ammo[Current] > 0) CancelReload();

            bool continuous = wantsFire && !Reloading && swapLock <= 0f && !player.Rolling;
            bool compensate = continuous && sustained;
            sustained = continuous;
            if (continuous && Time.time >= nextShot)
            {
                if (ammo[Current] > 0) Shoot(compensate);
                else
                {
                    Sfx.Play2D(Sfx.Id.Empty, 0.7f);
                    nextShot = Time.time + 0.25f;
                    StartReload();
                }
            }
        }

        /// <summary>Con la lechera solo se puede usar el revólver, como en el video.</summary>
        void HandleCarry()
        {
            bool carrying = MilkCan.IsCarrying(self);
            if (carrying && weaponBeforeCarry < 0)
            {
                weaponBeforeCarry = Current;
                SwitchTo(1);
            }
            else if (!carrying && weaponBeforeCarry >= 0)
            {
                SwitchTo(weaponBeforeCarry);
                weaponBeforeCarry = -1;
            }
        }

        void HandleSwap(InputFrame input)
        {
            if (weaponBeforeCarry >= 0) return;
            int target = Current;
            if (input.weapon1Down) target = 0;
            if (input.weapon2Down) target = 1;
            if (input.swapDown) target = 1 - Current;
            if (target != Current) SwitchTo(target);
        }

        void SwitchTo(int target)
        {
            if (target == Current) return;
            Current = target;
            CancelReload();
            pumpAt = -1f;
            rig.SetWeapon(Current);
            swapLock = 0.28f;
            Sfx.Play2D(Sfx.Id.Swap, 0.7f);
        }

        void HandleReload(InputFrame input, float dt)
        {
            if (input.reloadDown) StartReload();
            if (!Reloading) return;
            var def = CurrentDef;

            if (def.shellReload)
            {
                // Un cartucho a la vez, con su clic
                reloadTimer += dt;
                Reload01 = Mathf.Clamp01((ammo[Current] - (def.magazine - shellsToLoad) + reloadTimer / def.shellTime) / Mathf.Max(1, shellsToLoad));
                rig.reload01 = Mathf.Lerp(0.2f, 0.8f, Reload01);
                if (reloadTimer >= def.shellTime)
                {
                    reloadTimer -= def.shellTime;
                    ammo[Current]++;
                    Sfx.Play2D(Sfx.Id.ShellIn, 0.85f);
                    if (ammo[Current] >= def.magazine)
                    {
                        Sfx.Play2D(Sfx.Id.Pump, 0.8f);
                        rig.Pump();
                        CancelReload();
                    }
                }
                return;
            }

            float time = def.reloadTime;
            reloadTimer += dt;
            Reload01 = Mathf.Clamp01(reloadTimer / time);
            rig.reload01 = Reload01;

            // v3.6: cada arma con su propia recarga grabada, estirada o apurada para que termine con la barra
            if (reloadSoundStep < 1f)
            {
                string clip = "Reload_" + IdOf(Current);
                float len = Sfx.Length(clip);
                if (len > time * 0.55f)
                {
                    // grabación larga: cubre toda la recarga
                    reloadSoundStep = 9f;
                    Sfx.PlayNamed(clip, null, 0.85f, Mathf.Clamp(len / (time * 0.95f), 0.8f, 1.3f));
                }
                else if (len > 0f)
                {
                    // grabación corta: es el "sacar cargador" propio del arma; luego meter y montar
                    reloadSoundStep = 1f;
                    Sfx.PlayNamed(clip, null, 0.85f);
                }
            }
            if (reloadSoundStep < 1f && Reload01 > 0.18f) { reloadSoundStep = 1f; Sfx.Play2D(Sfx.Id.MagOut, 0.85f); }
            if (reloadSoundStep < 2f && Reload01 > 0.66f) { reloadSoundStep = 2f; Sfx.Play2D(Sfx.Id.MagIn, 0.9f); }
            if (reloadSoundStep < 3f && Reload01 > 0.86f) { reloadSoundStep = 3f; Sfx.Play2D(Sfx.Id.Bolt, 0.9f); }

            if (reloadTimer >= time)
            {
                ammo[Current] = def.magazine;
                CancelReload();
            }
        }

        void StartReload()
        {
            if (Reloading || ammo[Current] >= CurrentDef.magazine || player.Rolling) return;
            Reloading = true;
            reloadTimer = 0f;
            reloadSoundStep = 0f;
            Reload01 = 0f;
            rig.reload01 = 0f;
            shellsToLoad = CurrentDef.magazine - ammo[Current];
            pumpAt = -1f;
        }

        /// <summary>Después de cada disparo de escopeta: corredera atrás y adelante, y sale el cartucho rojo.</summary>
        void UpdatePump()
        {
            if (pumpAt < 0f || Time.time < pumpAt) return;
            pumpAt = -1f;
            rig.Pump();
            Sfx.Play2D(Sfx.Id.Pump, 0.85f);
            Transform eject = rig.Eject;
            Fx.I.Shell(eject.position, eject.up * UnityEngine.Random.Range(1.4f, 2.4f) + eject.right * UnityEngine.Random.Range(1.2f, 2.4f) + player.Velocity * 0.6f);
        }

        void UpdateSpread(InputFrame input, float dt)
        {
            var def = CurrentDef;
            float speed = new Vector3(player.Velocity.x, 0f, player.Velocity.z).magnitude;
            float baseSpread = player.Grounded
                ? Mathf.Lerp(def.spreadStill, def.spreadMoving, Mathf.Clamp01(speed / MilkTuning.I.moveSpeed))
                : def.spreadAir;
            if (input.aim) baseSpread *= 0.55f;
            else baseSpread += MilkTuning.HipSpread(IdOf(Current));
            bloom = Mathf.Max(0f, bloom - def.spreadRecovery * dt);
            SpreadDegrees = Mathf.Min(baseSpread + bloom, def.spreadMax) + def.pelletSpread * 0.5f;
        }

        void UpdateAim()
        {
            Ray ray = player.cam.AimRay;
            AimOnEnemy = false;
            AimDistance = CurrentDef.range;
            if (!TraceShot(ray, CurrentDef.range, out RaycastHit hit, out Hitbox box)) return;
            AimDistance = Vector3.Distance(transform.position + Vector3.up * player.cam.Height, hit.point);
            AimOnEnemy = box != null && box.owner != null && !box.owner.Dead && !Combatant.Allies(box.owner, self) && !SmokeCloud.Blocks(ray.origin, hit.point);
        }

        /// <summary>El primer impacto delante del jugador, ignorando lo que queda entre la cámara y él.</summary>
        bool TraceShot(Ray ray, float range, out RaycastHit best, out Hitbox bestBox)
        {
            best = default;
            bestBox = null;
            float skip = Vector3.Dot(transform.position + Vector3.up * player.cam.Height - ray.origin, ray.direction);
            skip = Mathf.Max(0f, skip - 0.2f);
            Vector3 origin = ray.origin + ray.direction * skip;
            int count = Physics.RaycastNonAlloc(origin, ray.direction, hits, range, MilkLayers.ShotMask, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hits[i];
                if (h.distance <= 0f || h.distance >= closest) continue;
                Hitbox box = null;
                if (h.collider.gameObject.layer == MilkLayers.HitboxLayer)
                {
                    box = h.collider.GetComponent<Hitbox>();
                    if (box == null || box.owner == self || box.owner == null) continue;
                    // De los caídos solo cuenta el cuerpo de un rival (para romperlo); los aliados no tapan las balas
                    if (box.owner.Dead && !(box.owner.HasBody && !Combatant.Allies(box.owner, self))) continue;
                }
                else if (h.collider.isTrigger) continue;
                closest = h.distance;
                best = h;
                bestBox = box;
                found = true;
            }
            return found;
        }

        void Shoot(bool compensate)
        {
            var def = CurrentDef;
            WeaponId id = IdOf(Current);
            // El redondeo al fotograma penalizaba al equipo con menos FPS.
            // Compensar sólo el desfase de un cuadro continuo. No acumular pausas.
            float interval = def.fireInterval * (player.Abilities != null && player.Abilities.Overcharged ? .72f : 1f);
            float late = Time.time-nextShot;
            float credit = compensate && late <= Mathf.Min(Time.deltaTime+.001f,.05f) ? Mathf.Min(late,interval*.65f) : 0f;
            nextShot = Time.time + interval - credit;
            if (id == WeaponId.Sniper) ScopeLockUntil = nextShot - 0.15f;
            bool melee = def.category == WeaponCategory.Melee;
            if (!melee) ammo[Current]--;
            if (GetComponent<Combatant>().Cloaked) sync.Uncloak();

            Ray aim = player.cam.AimRay;
            rig.AimForShot();
            Transform muzzle = rig.Muzzle;
            int pellets = Mathf.Max(1, def.pellets);
            float spread = SpreadDegrees - def.pelletSpread * 0.5f;
            Vector3 firstEnd = aim.origin + aim.direction * def.range;
            pelletHits.Clear();
            BreakableCrate hitCrate = null;
            float crateDamage = 0f;

            for (int p = 0; p < pellets; p++)
            {
                float cone = spread + (pellets > 1 ? def.pelletSpread : 0f);
                Vector2 offset = UnityEngine.Random.insideUnitCircle * Mathf.Tan(cone * Mathf.Deg2Rad);
                if (pellets > 1 && p == 0) offset *= 0.25f;
                Vector3 dir = (aim.direction + player.cam.transform.right * offset.x + player.cam.transform.up * offset.y).normalized;
                // El cucharón golpea desde el pecho del oso (la cámara está unos metros atrás)
                Ray ray = new Ray(melee ? transform.position + Vector3.up * 0.9f : aim.origin, dir);
                Vector3 end = ray.origin + dir * def.range;

                if (TraceShot(ray, def.range, out RaycastHit hit, out Hitbox box))
                {
                    end = hit.point;
                    if (box != null)
                    {
                        if (!Combatant.Allies(box.owner, self))
                        {
                            bool head = box.zone == HitZone.Head;
                            float distance = Vector3.Distance(transform.position, hit.point);
                            float amount = UnityEngine.Random.Range(def.damageMin, def.damageMax) * def.RangeFactor(distance);
                            if (head) amount *= def.headMultiplier;
                            pelletHits.TryGetValue(box.owner, out PelletHits sum);
                            sum.amount += amount;
                            sum.head |= head;
                            sum.longRange |= MilkTuning.ToShopMeters(distance) > def.effectiveRange;
                            sum.point = hit.point;
                            pelletHits[box.owner] = sum;
                        }
                    }
                    else
                    {
                        var crate = BreakableCrate.Of(hit.collider);
                        if (crate != null)
                        {
                            hitCrate = crate;
                            crateDamage += UnityEngine.Random.Range(def.damageMin, def.damageMax) * def.RangeFactor(Vector3.Distance(transform.position, hit.point));
                        }
                        if (p < 2)
                        {
                            Fx.I.ImpactWorld(hit.point, hit.normal);
                            sync.ImpactFxRpc(hit.point, hit.normal);
                        }
                    }
                }
                if (p == 0) firstEnd = end;
                if (!melee) Fx.I.Tracer(muzzle.position, end);
            }

            if (hitCrate != null) hitCrate.Hit(crateDamage);

            // Los perdigones que dan al mismo rival se suman en un solo golpe y un solo número
            foreach (var pair in pelletHits)
            {
                pair.Key.TakeDamage(new DamageInfo
                {
                    amount = Mathf.Round(pair.Value.amount),
                    attacker = self,
                    point = pair.Value.point,
                    direction = aim.direction,
                    zone = pair.Value.head ? HitZone.Head : HitZone.Body,
                    kind = DamageKind.Bullet,
                    weaponIndex = (int)id,
                    longRange = pair.Value.longRange,
                });
            }

            if (melee)
            {
                // Golpe: el brazo se mueve como al lanzar y suena un chapoteo
                rig.Throw();
                sync.ShotFxRpc(firstEnd, (byte)Current, (byte)id);
                player.cam.Kick(def.recoilPitch, UnityEngine.Random.Range(-def.recoilYaw, def.recoilYaw));
                Sfx.PlayGun(id, null, 0.8f);
                if (pelletHits.Count > 0 && !Sfx.PlayNamed("Melee_Hit", null, 0.9f)) Sfx.Play2D(Sfx.Id.HitBody, 0.8f);
                Fired?.Invoke();
                return;
            }

            bool shotgun = id == WeaponId.SB18;
            Fx.I.MuzzleFlash(muzzle.position, muzzle.forward, shotgun ? 1.35f : Current == 0 ? 1f : 0.85f);
            if (!shotgun)
            {
                Transform eject = rig.Eject;
                Fx.I.Casing(eject.position, eject.up * UnityEngine.Random.Range(1.6f, 3.2f) + eject.right * UnityEngine.Random.Range(0.8f, 2.6f) + eject.forward * UnityEngine.Random.Range(-1.4f, 1.4f) + player.Velocity * 0.6f);
            }
            else pumpAt = Time.time + 0.28f;
            sync.ShotFxRpc(firstEnd, (byte)Current, (byte)id);

            bloom += def.spreadPerShot;
            player.cam.Kick(def.recoilPitch, UnityEngine.Random.Range(-def.recoilYaw, def.recoilYaw));
            rig.Fire(shotgun ? 2.2f : Current == 0 ? 1f : 1.6f);
            // La escopeta suena más fuerte, luego el revólver y el rifle (que dispara en ráfaga)
            bool sniper = Current == 0 && id == WeaponId.Sniper;
            Sfx.PlayGun(id, null, shotgun ? 0.75f : sniper ? 0.9f : Current == 0 ? 0.8f : 0.75f);
            Fired?.Invoke();

            if (ammo[Current] <= 0) StartReload();
        }
    }
}
