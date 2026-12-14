using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// La única habilidad del héroe (Q) y la granada (G), que es un arma más.
    /// - Assault, Rodar: se pide aquí y la hace PlayerController.
    /// - Medic, Curar: la mira se pone azul; el primer aliado que toque recibe 90 de vida, a cualquier distancia.
    /// - Launcher, Mortero: mantener Q muestra la diana en el piso y al soltar cae el disparo.
    /// </summary>
    public class AbilityController : MonoBehaviour
    {
        public HeroId HeroId { get; private set; }
        public HeroDef Hero => MilkTuning.I.Hero(HeroId);
        public float SkillSeconds => abilityLeft;
        public float ThrowSeconds => grenadeLeft;
        public float Cooldown01 => Mathf.Clamp01(abilityLeft / Mathf.Max(0.01f, Hero.abilityCooldown));
        public float GrenadeCooldown01 => Mathf.Clamp01(grenadeLeft / MilkTuning.I.grenadeCooldown);
        public bool Targeting { get; private set; }
        public bool HealArmed { get; private set; }
        /// <summary>La habilidad está en uso: el botón se pinta de azul.</summary>
        public bool Active => Targeting || HealArmed || ShieldUp || BuffOn;
        /// <summary>Coraza (Acero) o Sobrecarga (Voltio) encendida.</summary>
        public bool BuffOn => buffUntil > Time.time;
        public bool Overcharged => BuffOn && Hero.ability == AbilityKind.Overcharge;
        public float SpeedBuff => !BuffOn ? 1f : Hero.ability == AbilityKind.Overcharge ? 1.3f : Hero.ability == AbilityKind.Armor ? 0.85f : 1f;
        float buffUntil;
        GameObject buffVisual;
        public bool BlocksShooting => Targeting || ShieldUp;
        public bool ShieldUp => shieldUntil > Time.time;
        float shieldUntil, teleportAt = -1f;
        Vector3 teleportTo;
        GameObject shieldVisual;

        readonly RaycastHit[] hits = new RaycastHit[32];
        PlayerController player;
        Combatant self;
        ChibiRig rig;
        CharacterSync sync;
        float grenadeLeft, abilityLeft, healUntil;
        Vector3 marker, pendingStrike;
        Vector3 markerNormal = Vector3.up;
        bool markerValid;
        float strikeIn = -1f;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            self = GetComponent<Combatant>();
            rig = GetComponent<ChibiRig>();
            sync = GetComponent<CharacterSync>();
        }

        public void SetHero(HeroId hero)
        {
            HeroId = hero;
            ResetCooldowns();
        }

        public void ResetCooldowns()
        {
            grenadeLeft = 0f;
            abilityLeft = 0f;
            Targeting = false;
            HealArmed = false;
            strikeIn = -1f;
            shieldUntil = 0f;
            // Cambiar de clase antes de terminar Escudo no vuelve a ejecutar
            // HandleShield. Restablecer el estado compartido junto con el local.
            if (self != null && self.IsSpawned && self.IsOwner)
            {
                if (self.netFrontShield.Value) self.netFrontShield.Value = false;
                if (self.netBuff.Value != 0) self.netBuff.Value = 0;
                if (self.Cloaked && sync != null) sync.Uncloak();
            }
            buffUntil = 0f;
            teleportAt = -1f;
            if (rig != null) rig.mortarOut = false;
        }

        /// <summary>Assault: si se pidió rodar y está lista, descuenta la espera y avisa que ruede.</summary>
        public bool ConsumeRoll(InputFrame input)
        {
            if (Hero.ability != AbilityKind.Roll || !input.abilityDown || abilityLeft > 0f) return false;
            abilityLeft = Hero.abilityCooldown;
            return true;
        }

        public void Tick(InputFrame input, float dt)
        {
            grenadeLeft = Mathf.Max(0f, grenadeLeft - dt);
            abilityLeft = Mathf.Max(0f, abilityLeft - dt);

            if (input.grenadeDown && grenadeLeft <= 0f && !player.Rolling) ThrowGrenade();
            switch (Hero.ability)
            {
                case AbilityKind.Mortar: HandleMortar(input); break;
                case AbilityKind.Heal: HandleHeal(input); break;
                case AbilityKind.Teleport: HandleTeleport(input); break;
                case AbilityKind.FrontShield: HandleShield(input); break;
                case AbilityKind.GrenadeVolley: HandleVolley(input); break;
                case AbilityKind.Radar: HandleRadar(input); break;
                case AbilityKind.RocketJump: HandleRocket(input); break;
                case AbilityKind.Cloak: HandleCloak(input); break;
                case AbilityKind.Armor:
                case AbilityKind.Overcharge: HandleBuff(input); break;
                case AbilityKind.Trap: HandleTrap(input); break;
            }
            byte buff = !BuffOn ? (byte)0 : Hero.ability == AbilityKind.Armor ? (byte)1 : (byte)2;
            if (self.IsSpawned && self.IsOwner && self.netBuff.Value != buff) self.netBuff.Value = buff;

            if (strikeIn >= 0f)
            {
                strikeIn -= dt;
                Fx.I.Ground(pendingStrike, Vector3.up, MilkTuning.I.mortarRadius * 2f, Fx.Cell.Target, new Color(1f, 1f, 1f, 0.8f));
                if (strikeIn < 0f) Strike();
            }
        }

        void ThrowGrenade()
        {
            grenadeLeft = MilkTuning.I.grenadeCooldown;
            rig.Throw();
            Sfx.Play2D(Sfx.Id.Throw, 0.8f);
            LaunchGrenade(0f, self.Grenade);
        }

        void LaunchGrenade(float yaw, GrenadeKind kind = GrenadeKind.Normal, float power = 1f)
        {
            var t = MilkTuning.I;
            Vector3 start = transform.position + Vector3.up * 1.15f + transform.right * 0.25f + transform.forward * 0.3f;
            Vector3 dir = (Quaternion.AngleAxis(yaw, Vector3.up) * player.cam.transform.forward + Vector3.up * 0.26f).normalized;
            Vector3 velocity = dir * t.grenadeThrowSpeed * Hero.grenadeMultiplier * power + player.Velocity * 0.5f;
            var go = Instantiate(MilkArt.I.grenadePrefab, start, Random.rotation);
            go.AddComponent<GrenadeProjectile>().Launch(velocity, self, self, kind);
            sync.GrenadeFxRpc(start, velocity, (byte)kind);
        }

        // ------------------------------------------------------------ Bombardero: racimo de tres granadas
        void HandleVolley(InputFrame input)
        {
            if (!input.abilityDown || abilityLeft > 0f || player.Rolling) return;
            abilityLeft = Hero.abilityCooldown;
            rig.Throw();
            Sfx.Play2D(Sfx.Id.Throw, 1f);
            Fx.I.VolleyFlash(transform.position + Vector3.up * 1.1f + transform.right * 0.3f);
            LaunchGrenade(-14f);
            LaunchGrenade(0f);
            LaunchGrenade(14f);
        }

        // ------------------------------------------------------------ Explorador: radar
        /// <summary>Hasta cuándo el HUD muestra a los rivales a través de las paredes.</summary>
        public static float RadarUntil;

        void HandleRadar(InputFrame input)
        {
            if (!input.abilityDown || abilityLeft > 0f) return;
            abilityLeft = Hero.abilityCooldown + 6f;
            RadarUntil = Time.time + 6f;
            sync.RadarPulse();
            Sfx.PlayOr("Ab_Radar", Sfx.Id.Swap, 0.9f);
        }

        // ------------------------------------------------------------ Saltarín: mochila cohete
        void HandleRocket(InputFrame input)
        {
            if (!input.abilityDown || abilityLeft > 0f || player.Rolling) return;
            abilityLeft = Hero.abilityCooldown;
            Vector3 fwd = player.cam.transform.forward;
            fwd.y = 0f;
            player.RocketLaunch(fwd.normalized * 7.5f + Vector3.up * 14f, 2.6f);
            sync.StartRocket(1.1f);
            Fx.I.PadBurst(transform.position);
            sync.JumpFxRpc(true);
            Sfx.PlayOr("Ab_Rocket", Sfx.Id.Pad, 1f);
        }

        // ------------------------------------------------------------ Acero (Coraza) y Voltio (Sobrecarga): 5 s de refuerzo
        void HandleBuff(InputFrame input)
        {
            if (!input.abilityDown || abilityLeft > 0f || BuffOn) return;
            buffUntil = Time.time + 5f;
            abilityLeft = Hero.abilityCooldown + 5f;
            if (Hero.ability == AbilityKind.Armor) Sfx.PlayOr("Ab_Armor", Sfx.Id.Tink, 1f); else Sfx.PlayOr("Ab_Overcharge", Sfx.Id.Pickup, 1f);
        }

        // ------------------------------------------------------------ Trampa: trampa de helado en el piso
        void HandleTrap(InputFrame input)
        {
            if (!input.abilityDown || abilityLeft > 0f || player.Rolling) return;
            abilityLeft = Hero.abilityCooldown;
            rig.Throw();
            Sfx.PlayOr("Gr_Sticky", Sfx.Id.Throw, .65f);
            LaunchGrenade(0f, GrenadeKind.Trap, 0.55f);
        }

        // ------------------------------------------------------------ Invisible: camuflaje
        void HandleCloak(InputFrame input)
        {
            if (!input.abilityDown || abilityLeft > 0f) return;
            abilityLeft = Hero.abilityCooldown + 5f;
            sync.Cloak(5f);
            Sfx.PlayOr("Ab_Cloak", Sfx.Id.Swap, 0.9f);
        }

        // ------------------------------------------------------------ Medic

        // ------------------------------------------------------------ Sombra: salto sombra
        void HandleTeleport(InputFrame input)
        {
            if (teleportAt > 0f)
            {
                // Tiembla un instante y aparece en el punto
                rig.Flash();
                if (Time.time >= teleportAt)
                {
                    teleportAt = -1f;
                    var cc = GetComponent<CharacterController>();
                    Fx.I.Ground(transform.position + Vector3.up * 0.05f, Vector3.up, 2.2f, Fx.Cell.Target, new Color(0.4f, 0.3f, 0.6f, 0.8f));
                    if (cc != null) cc.enabled = false;
                    transform.position = teleportTo;
                    if (cc != null) cc.enabled = true;
                    Fx.I.Ground(teleportTo + Vector3.up * 0.05f, Vector3.up, 2.2f, Fx.Cell.Target, new Color(0.4f, 0.3f, 0.6f, 0.8f));
                    Sfx.PlayOr("Ab_Teleport", Sfx.Id.Pad, 0.9f);
                }
                return;
            }
            if (!input.abilityDown || abilityLeft > 0f) return;
            Ray ray = player.cam.AimRay;
            float skip = Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up * player.cam.Height - ray.origin, ray.direction) - 0.2f);
            ray.origin += ray.direction * skip;
            if (!Physics.Raycast(ray, out RaycastHit hit, 24f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.7f)
            {
                // Pared o cielo: no hay dónde caer (como en la ficha: se pierde solo el intento, no la espera)
                Sfx.Play2D(Sfx.Id.Empty, 0.8f);
                return;
            }
            abilityLeft = Hero.abilityCooldown;
            teleportTo = hit.point + Vector3.up * 0.08f;
            teleportAt = Time.time + 0.35f;
            Sfx.Play2D(Sfx.Id.Swap, 0.8f);
        }

        // ------------------------------------------------------------ Escudo: escudo frontal
        void HandleShield(InputFrame input)
        {
            if (input.abilityDown && abilityLeft <= 0f && !ShieldUp)
            {
                shieldUntil = Time.time + 4f;
                abilityLeft = Hero.abilityCooldown + 4f;
                Sfx.PlayOr("Ab_Shield", Sfx.Id.Pickup, 0.9f);
            }
            bool up = ShieldUp;
            if (self.netFrontShield.Value != up && self.IsSpawned && self.IsOwner) self.netFrontShield.Value = up;
        }

        void LateUpdate()
        {
            // El escudo se ve en todos los clientes (lo dice la red)
            bool show = self != null && self.IsSpawned && self.netFrontShield.Value && !self.Dead;
            if (show && shieldVisual == null)
            {
                shieldVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(shieldVisual.GetComponent<Collider>());
                shieldVisual.transform.SetParent(transform, false);
                shieldVisual.transform.localPosition = new Vector3(0f, 0.7f, 0.75f);
                shieldVisual.transform.localScale = new Vector3(1.5f, 1.5f, 0.35f);
                var mat = new Material(Shader.Find("Sprites/Default"));
                mat.color = new Color(0.55f, 0.95f, 1f, 0.35f);
                shieldVisual.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            if (shieldVisual != null && shieldVisual.activeSelf != show) shieldVisual.SetActive(show);
            if (show) shieldVisual.transform.localScale = new Vector3(1.5f, 1.5f, 0.35f) * (1f + Mathf.Sin(Time.time * 12f) * 0.02f);

            // Coraza (gris dorado) y Sobrecarga (amarillo que titila): una burbuja que ven todos
            byte buff = self != null && self.IsSpawned && !self.Dead ? self.netBuff.Value : (byte)0;
            if (buff != 0 && buffVisual == null)
            {
                buffVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(buffVisual.GetComponent<Collider>());
                buffVisual.transform.SetParent(transform, false);
                buffVisual.transform.localPosition = new Vector3(0f, 0.68f, 0f);
                buffVisual.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            }
            if (buffVisual != null)
            {
                bool on = buff != 0 && !(self != null && self.Cloaked);
                if (buffVisual.activeSelf != on) buffVisual.SetActive(on);
                if (on)
                {
                    var r = buffVisual.GetComponent<MeshRenderer>();
                    float flick = buff == 2 ? 0.16f + Mathf.PerlinNoise(Time.time * 14f, 0f) * 0.22f : 0.24f;
                    r.sharedMaterial.color = buff == 1 ? new Color(0.95f, 0.82f, 0.45f, flick) : new Color(1f, 0.95f, 0.3f, flick);
                    buffVisual.transform.localScale = Vector3.one * 1.7f * (1f + Mathf.Sin(Time.time * (buff == 2 ? 20f : 6f)) * 0.025f);
                }
            }
        }

        void HandleHeal(InputFrame input)
        {
            var t = MilkTuning.I;
            if (input.abilityDown)
            {
                if (HealArmed)
                {
                    HealArmed = false;
                    return;
                }
                if (abilityLeft > 0f) return;
                HealArmed = true;
                healUntil = Time.time + t.healArmSeconds;
                Sfx.PlayOr("BubblePop",Sfx.Id.Swap,.48f);
            }
            if (!HealArmed) return;
            if (Time.time > healUntil)
            {
                HealArmed = false;
                return;
            }

            Combatant ally = AllyUnderCrosshair();
            if (ally == null) return;
            ally.Heal(self);
            HealArmed = false;
            abilityLeft = Hero.abilityCooldown;
        }

        /// <summary>El primer aliado bajo la mira (vivo, o su cuerpo para revivirlo), a cualquier distancia, si no hay pared en medio.</summary>
        Combatant AllyUnderCrosshair()
        {
            Ray ray = player.cam.AimRay;
            float skip = Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up * player.cam.Height - ray.origin, ray.direction) - 0.2f);
            Vector3 origin = ray.origin + ray.direction * skip;
            int count = Physics.RaycastNonAlloc(origin, ray.direction, hits, 400f, MilkLayers.ShotMask, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            Combatant best = null;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.distance >= closest) continue;
                if (h.collider.gameObject.layer == MilkLayers.HitboxLayer)
                {
                    var box = h.collider.GetComponent<Hitbox>();
                    if (box == null || box.owner == null || box.owner == self) continue;
                    if (box.owner.Dead && !box.owner.HasBody) continue;
                    closest = h.distance;
                    best = box.owner != self && Combatant.Allies(box.owner, self) ? box.owner : null;
                }
                else if (!h.collider.isTrigger)
                {
                    closest = h.distance;
                    best = null;
                }
            }
            return best;
        }

        // ------------------------------------------------------------ Launcher

        void HandleMortar(InputFrame input)
        {
            var t = MilkTuning.I;
            bool ready = abilityLeft <= 0f && strikeIn < 0f && !player.Rolling;

            if (input.abilityHeld && ready)
            {
                Targeting = true;
                rig.mortarOut = true;
                UpdateMarker();
                if (markerValid)
                    Fx.I.Ground(marker, markerNormal, t.mortarRadius * 2f, Fx.Cell.Target, new Color(1f, 1f, 1f, 0.72f));
                return;
            }

            if (!Targeting) return;
            Targeting = false;
            if (markerValid)
            {
                pendingStrike = marker;
                strikeIn = t.mortarDelay;
                abilityLeft = Hero.abilityCooldown;
                Fx.I.MuzzleFlash(rig.mortar.position + Vector3.up * 1.05f, Vector3.up, 1.1f);
                Sfx.Play2D(Sfx.Id.MortarFire, 1f);
                sync.MortarFxRpc(marker, t.mortarDelay);
                Invoke(nameof(HideMortar), 0.6f);
            }
            else rig.mortarOut = false;
        }

        void HideMortar() { rig.mortarOut = false; }

        /// <summary>
        /// La diana del mortero va solo en el piso, justo donde apuntas. Si apuntas a una pared, cae en el piso
        /// delante de ella. Antes se buscaba el piso desde 30 m de altura: caía encima de setos, paredes o la
        /// plataforma de arriba, y con los bordes redondeados la diana se dibujaba inclinada sobre la pared.
        /// </summary>
        void UpdateMarker()
        {
            var t = MilkTuning.I;
            Ray ray = player.cam.AimRay;
            // Lo que queda entre la cámara y el personaje no cuenta
            float skip = Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up * player.cam.Height - ray.origin, ray.direction) - 0.2f);
            ray.origin += ray.direction * skip;

            Vector3 aim;
            if (Physics.Raycast(ray, out RaycastHit hit, 200f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                aim = hit.point;
                // Pared o costado: retrocede un poco por el rayo para caer en el piso de enfrente
                if (hit.normal.y < 0.7f) aim -= ray.direction * 0.9f;
            }
            else aim = ray.origin + ray.direction * t.mortarRange;

            Vector3 toTarget = aim - transform.position;
            float height = toTarget.y;
            toTarget.y = 0f;
            if (toTarget.magnitude > t.mortarRange) toTarget = toTarget.normalized * t.mortarRange;

            // Busca el piso justo debajo del punto apuntado, sin subirse a lo que haya encima
            Vector3 from = transform.position + toTarget + Vector3.up * (Mathf.Max(height, -20f) + 1.2f);
            markerValid = Physics.Raycast(from, Vector3.down, out RaycastHit ground, 40f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore)
                && ground.normal.y > 0.85f;
            if (!markerValid) return;
            marker = ground.point;
            // Siempre plana sobre el piso
            markerNormal = Vector3.up;
        }

        void Strike()
        {
            var t = MilkTuning.I;
            Fx.I.Explosion(pendingStrike, t.mortarRadius);
            Sfx.Play3D(Sfx.Id.Explosion, pendingStrike, 1f);
            Combatant.Explode(pendingStrike, t.mortarRadius, t.mortarDamage, self, MilkLayers.WorldMask);
            player.cam.Shake(Mathf.Lerp(0.5f, 0.12f, Vector3.Distance(transform.position, pendingStrike) / 30f));
        }
    }
}
