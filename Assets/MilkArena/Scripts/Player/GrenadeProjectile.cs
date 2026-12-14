using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Granada con rebote propio y mecha. Hay cinco: normal, humo, destello, pegajosa y charco.
    /// Sin dueño es la copia que ven los demás: no hace daño, pero sí muestra el humo, el destello y el charco en cada PC.
    /// </summary>
    public class GrenadeProjectile : MonoBehaviour
    {
        Vector3 velocity;
        Combatant owner;   // quien calcula el daño (solo en la PC del que la tiró)
        Combatant source;  // quien la tiró, para saber de qué equipo es
        GrenadeKind kind;
        float fuse;
        Vector3 spinAxis;
        bool stuck;
        float armedAt;

        const int StickMask = MilkLayers.WorldMask | (1 << MilkLayers.HitboxLayer);

        public void Launch(Vector3 startVelocity, Combatant thrower) => Launch(startVelocity, thrower, thrower, GrenadeKind.Normal);

        public void Launch(Vector3 startVelocity, Combatant damageOwner, Combatant thrower, GrenadeKind grenadeKind)
        {
            velocity = startVelocity;
            owner = damageOwner;
            source = thrower;
            kind = grenadeKind;
            fuse = kind == GrenadeKind.Trap ? 25f : MilkTuning.I.grenadeFuse;
            spinAxis = Random.onUnitSphere;
            if (kind != GrenadeKind.Normal) transform.localScale *= 1.08f;
            // v3.6: cada tipo trae su propio modelo; solo la trampa (sin modelo) sigue siendo la normal pintada
            var own = transform.Find("Grenade_" + kind);
            if (own != null)
            {
                foreach (Transform c in transform) c.gameObject.SetActive(c == own);
                return;
            }
            var tint = MilkCatalog.GrenadeTint(kind);
            if (kind != GrenadeKind.Normal)
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", tint);
                    block.SetColor("_Color", tint);
                    r.SetPropertyBlock(block);
                }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            fuse -= dt;
            if (fuse <= 0f)
            {
                if (kind == GrenadeKind.Trap)
                {
                    // La trampa que nadie pisó se derrite sola
                    if (Fx.I != null) Fx.I.SmokePop(transform.position);
                    Destroy(gameObject);
                    return;
                }
                Blow();
                return;
            }
            if (stuck)
            {
                if (kind == GrenadeKind.Trap) WatchTrap();
                return;
            }

            velocity.y -= 22f * dt;
            Vector3 move = velocity * dt;
            float length = move.magnitude;
            int mask = kind == GrenadeKind.Sticky ? StickMask : MilkLayers.WorldMask;
            if (length > 0.0001f && Physics.SphereCast(transform.position, 0.1f, move / length, out RaycastHit hit, length, mask, QueryTriggerInteraction.Ignore)
                && !IsThrower(hit.collider))
            {
                transform.position += move.normalized * Mathf.Max(0f, hit.distance - 0.01f);
                float impact = velocity.magnitude;
                if (kind == GrenadeKind.Sticky)
                {
                    // Se pega a lo que toca (pared, piso o rival) y explota al segundo
                    stuck = true;
                    transform.SetParent(hit.collider.transform, true);
                    fuse = Mathf.Min(fuse, 1f);
                    Sfx.PlayOr3D("Gr_Sticky", Sfx.Id.Splat, transform.position, 0.8f);
                    return;
                }
                if (kind == GrenadeKind.Trap && hit.normal.y > 0.6f)
                {
                    // Trampa: se queda en el piso, aplastadita, y se arma en un momento
                    stuck = true;
                    armedAt = Time.time + 0.8f;
                    transform.rotation = Quaternion.identity;
                    transform.localScale = Vector3.Scale(transform.localScale, new Vector3(1.5f, 0.55f, 1.5f));
                    Sfx.Play3D(Sfx.Id.Splat, transform.position, 0.5f);
                    return;
                }
                velocity = Vector3.Reflect(velocity, hit.normal) * (kind == GrenadeKind.Puddle || kind == GrenadeKind.Trap ? 0.25f : 0.48f);
                if (impact > 1.5f) Sfx.PlayOr3D("Gr_Bounce", Sfx.Id.Tink, transform.position, Mathf.Clamp(impact / 8f, 0.35f, 0.8f));
            }
            else transform.position += move;
            transform.Rotate(spinAxis, velocity.magnitude * 90f * dt, Space.World);
        }

        /// <summary>Trampa armada: explota si un rival pasa cerca (cada PC lo ve; solo la del dueño hace daño).</summary>
        void WatchTrap()
        {
            if (Time.time < armedAt) return;
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var c = Combatant.All[i];
                if (c == null || c.Dead || c.objective || c == source) continue;
                if (source != null && Combatant.Allies(c, source)) continue;
                Vector3 d = c.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 1.6f) continue;
                d.y = 0f;
                if (d.sqrMagnitude < 1.5f * 1.5f) { Blow(); return; }
            }
        }

        bool IsThrower(Collider c)
        {
            if (source == null || c.gameObject.layer != MilkLayers.HitboxLayer) return false;
            return c.GetComponentInParent<Combatant>() == source;
        }

        void Blow()
        {
            Vector3 p = transform.position;
            var stats = MilkCatalog.GrenadeStats(kind);
            switch (kind)
            {
                case GrenadeKind.Smoke:
                    Fx.I.SmokePop(p);
                    Sfx.PlayOr3D("Gr_Smoke", Sfx.Id.Splat, p, 0.9f);
                    SmokeCloud.Spawn(p, stats.radius, stats.seconds);
                    break;
                case GrenadeKind.Flash:
                    Fx.I.FlashBang(p, stats.radius);
                    Sfx.PlayOr3D("Gr_Flash", Sfx.Id.Explosion, p, 0.8f);
                    GrenadeStatus.FlashAt(p, stats.radius, stats.seconds, source);
                    break;
                case GrenadeKind.Trap:
                    Fx.I.Explosion(p, stats.radius * 0.8f);
                    Fx.I.MilkPuddle(p, stats.radius, stats.seconds);
                    Sfx.Play3D(Sfx.Id.Explosion, p, 0.8f);
                    PuddleZone.Spawn(p, stats.radius, stats.seconds, source);
                    break;
                case GrenadeKind.Puddle:
                    Fx.I.MilkPuddle(p, stats.radius, stats.seconds);
                    Sfx.PlayOr3D("Gr_Puddle", Sfx.Id.Splat, p, 1f);
                    PuddleZone.Spawn(p, stats.radius, stats.seconds, source);
                    break;
                default:
                    Fx.I.Explosion(p, stats.radius);
                    Sfx.Play3D(Sfx.Id.Explosion, p, 0.9f);
                    break;
            }
            if (owner != null && stats.damage > 0f) Combatant.Explode(p, stats.radius, stats.damage, owner, MilkLayers.WorldMask);
            var cam = MilkCamera.Instance;
            if (cam != null && kind != GrenadeKind.Smoke)
                cam.Shake(Mathf.Lerp(kind == GrenadeKind.Puddle ? 0.15f : 0.42f, 0.05f, Vector3.Distance(cam.transform.position, p) / 30f));
            Destroy(gameObject);
        }
    }

    /// <summary>Lo que le pasa al jugador local por las granadas: ceguera del destello y lentitud del charco o del destello.</summary>
    public static class GrenadeStatus
    {
        public static float BlindUntil = -10f;
        public static float BlindLength = 1f;
        public static float SlowUntil = -10f;

        /// <summary>Qué tan ciego está ahora (1 = todo blanco).</summary>
        public static float Blind01
        {
            get
            {
                float left = BlindUntil - Time.time;
                if (left <= 0f) return 0f;
                return Mathf.Clamp01(left / Mathf.Max(0.2f, BlindLength * 0.55f));
            }
        }

        public static float SpeedMultiplier => Time.time < SlowUntil ? 0.5f : 1f;

        public static void Clear()
        {
            BlindUntil = -10f;
            SlowUntil = -10f;
        }

        /// <summary>El destello ciega a quien lo mira de frente y lo ve sin pared en medio; de espaldas, poquito.</summary>
        public static void FlashAt(Vector3 p, float radius, float seconds, Combatant thrower)
        {
            var player = MilkGame.Player;
            if (player != null)
            {
                var me = player.Combatant;
                var cam = MilkCamera.Instance;
                if (me != null && !me.Dead && (thrower == null || !Combatant.Allies(me, thrower) || me == thrower) && cam != null)
                {
                    Vector3 eye = cam.transform.position;
                    float d = Vector3.Distance(eye, p);
                    if (d < radius && !Physics.Linecast(eye, p + Vector3.up * 0.2f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore))
                    {
                        float facing = Vector3.Dot(cam.transform.forward, (p - eye).normalized);
                        float k = facing > 0.35f ? 1f : 0.35f;
                        k *= Mathf.Lerp(1f, 0.6f, d / radius);
                        if (me == thrower) k *= 0.5f;
                        float s = seconds * k;
                        if (Time.time + s > BlindUntil)
                        {
                            BlindUntil = Time.time + s;
                            BlindLength = s;
                        }
                        if (me != thrower) SlowUntil = Mathf.Max(SlowUntil, Time.time + s);
                    }
                }
            }
            // Los bots rivales también se quedan sin ver
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var c = Combatant.All[i];
                if (c == null || c.Dead || (thrower != null && Combatant.Allies(c, thrower))) continue;
                var bot = c.GetComponent<DummyBot>();
                if (bot == null || !bot.enabled) continue;
                if (Vector3.Distance(c.HeadPoint, p) > radius) continue;
                if (Physics.Linecast(c.HeadPoint, p + Vector3.up * 0.2f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                bot.Blind(seconds);
            }
        }
    }

    /// <summary>Nube de humo de cacao: tapa la vista de los bots y de las personas por unos segundos.</summary>
    public class SmokeCloud : MonoBehaviour
    {
        public static readonly List<SmokeCloud> Active = new List<SmokeCloud>();

        float radius, until, nextPuff, born;

        public static void Spawn(Vector3 p, float radius, float seconds)
        {
            var go = new GameObject("Humo de cacao");
            go.transform.position = p + Vector3.up * 0.4f;
            var s = go.AddComponent<SmokeCloud>();
            s.radius = radius;
            s.born = Time.time;
            s.until = Time.time + seconds;
        }

        /// <summary>Radio actual: crece rápido al principio y se achica al final.</summary>
        float Radius
        {
            get
            {
                float grow = Mathf.Clamp01((Time.time - born) / 0.8f);
                float fade = Mathf.Clamp01((until - Time.time) / 1.5f);
                return radius * Mathf.Min(grow, fade);
            }
        }

        void OnEnable() { Active.Add(this); }
        void OnDisable() { Active.Remove(this); }

        void Update()
        {
            if (Time.time > until)
            {
                Destroy(gameObject);
                return;
            }
            if (Time.time < nextPuff) return;
            nextPuff = Time.time + 0.12f;
            if (Fx.I != null && until - Time.time > 1.2f) Fx.I.SmokePuff(transform.position, radius);
        }

        /// <summary>¿El humo tapa la línea entre a y b?</summary>
        public static bool Blocks(Vector3 a, Vector3 b)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                var s = Active[i];
                float r = s.Radius * 0.85f;
                if (r < 0.5f) continue;
                Vector3 c = s.transform.position + Vector3.up * 0.6f;
                Vector3 ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(c - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                if ((a + ab * t - c).sqrMagnitude < r * r) return true;
            }
            return false;
        }
    }

    /// <summary>Charco de leche: los rivales que lo pisan van a la mitad de rápido.</summary>
    public class PuddleZone : MonoBehaviour
    {
        float radius, until;
        Combatant thrower;

        public static void Spawn(Vector3 p, float radius, float seconds, Combatant thrower)
        {
            Vector3 at = p;
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit g, 6f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore)) at = g.point;
            var go = new GameObject("Charco de leche");
            go.transform.position = at;
            var z = go.AddComponent<PuddleZone>();
            z.radius = radius;
            z.until = Time.time + seconds;
            z.thrower = thrower;
        }

        void Update()
        {
            if (Time.time > until)
            {
                Destroy(gameObject);
                return;
            }
            var player = MilkGame.Player;
            if (player == null) return;
            var me = player.Combatant;
            if (me == null || me.Dead || (thrower != null && Combatant.Allies(me, thrower))) return;
            Vector3 d = me.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 1.3f) return;
            d.y = 0f;
            if (d.sqrMagnitude < radius * radius) GrenadeStatus.SlowUntil = Mathf.Max(GrenadeStatus.SlowUntil, Time.time + 0.35f);
        }
    }
}
