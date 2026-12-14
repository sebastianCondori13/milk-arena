using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Caja de La Lechería que se rompe a balazos o con explosiones y vuelve a los 25 s.
    /// La vida y si está rota las lleva el anfitrión (MilkMatch.brokenCrates); cada PC solo la muestra u oculta.
    /// </summary>
    public class BreakableCrate : MonoBehaviour
    {
        public int index;
        Renderer[] renderers;
        Collider[] colliders;
        bool shownBroken;
        float flash;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
        }

        void Update()
        {
            var match = MilkMatch.I;
            bool broken = match != null && match.CrateBroken(index);
            if (broken != shownBroken)
            {
                shownBroken = broken;
                foreach (var r in renderers) r.enabled = !broken;
                foreach (var c in colliders) c.enabled = !broken;
                if (Fx.I != null)
                {
                    Vector3 center = transform.position + Vector3.up * 0.8f;
                    if (broken)
                    {
                        Fx.I.CrateBurst(center);
                        Sfx.Play3D(Sfx.Id.CrateBreak, center, 0.9f);
                    }
                    else
                    {
                        Fx.I.JumpPuff(transform.position, Team.Milk);
                        Sfx.Play3D(Sfx.Id.BubblePop, center, 0.5f);
                    }
                }
            }
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - Time.deltaTime * 6f);
                transform.localScale = Vector3.one * (1f + flash * 0.06f);
            }
        }

        /// <summary>Al recibir un balazo: tiembla un poquito y avisa al anfitrión.</summary>
        public void Hit(float damage)
        {
            flash = 1f;
            if (MilkMatch.I != null) MilkMatch.I.DamageCrate(index, damage);
        }

        /// <summary>¿Hay alguien parado donde va a reaparecer? Entonces espera para no atraparlo.</summary>
        public bool Occupied()
        {
            var bounds = new Bounds(transform.position + Vector3.up * 1f, new Vector3(2.6f, 2.4f, 2.6f));
            foreach (var c in Combatant.All)
                if (!c.Dead && bounds.Contains(c.transform.position + Vector3.up * 0.5f)) return true;
            return false;
        }

        public static BreakableCrate Of(Collider c) => c != null ? c.GetComponentInParent<BreakableCrate>() : null;

        /// <summary>Las explosiones también rompen cajas. Lo llama quien lanzó la explosión.</summary>
        public static void ExplodeAt(Vector3 center, float radius, float damage)
        {
            var map = MapInfo.I;
            if (map == null || map.crates == null) return;
            foreach (var crate in map.crates)
            {
                if (crate == null) continue;
                float d = Vector3.Distance(center, crate.transform.position + Vector3.up * 0.8f);
                if (d > radius + 0.8f) continue;
                crate.Hit(damage * Mathf.Lerp(1f, 0.4f, d / (radius + 0.8f)));
            }
        }
    }
}
