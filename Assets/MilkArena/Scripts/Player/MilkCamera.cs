using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Cámara como la del juego móvil: siempre detrás, sin chocar con las paredes.
    /// Solo se vuelve translúcido lo que queda entre la cámara y el personaje; las paredes de enfrente siguen sólidas.
    /// </summary>
    [DefaultExecutionOrder(500)]
    [RequireComponent(typeof(Camera))]
    public class MilkCamera : MonoBehaviour
    {
        public static MilkCamera Instance { get; private set; }

        public PlayerController target;

        public float Height => MilkTuning.I.cameraHeight;
        public Ray AimRay => new Ray(transform.position, transform.forward);
        public Camera Cam { get; private set; }

        readonly RaycastHit[] hits = new RaycastHit[24];
        float kickPitch, kickPitchVel, kickYaw, kickYawVel, shake;

        /// <summary>0 = cámara normal, 1 = mirando por la mira telescópica (primera persona, círculo negro en el HUD).</summary>
        public float Scope01 { get; private set; }
        float scopedTime, swayPitch, swayYaw;
        /// <summary>Cuánto baja la sensibilidad del mouse con el zoom (1 = sin zoom).</summary>
        public float ZoomSensitivity => Cam != null ? Mathf.Clamp(Cam.fieldOfView / MilkTuning.I.fieldOfView, 0.2f, 1f) : 1f;
        bool scopedBefore;

        void Awake()
        {
            Instance = this;
            Cam = GetComponent<Camera>();
        }

        public void Kick(float pitch, float yaw)
        {
            kickPitchVel += pitch * 26f;
            kickYawVel += yaw * 26f;
        }

        public void Shake(float amount) { shake = Mathf.Max(shake, amount); }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            var t = MilkTuning.I;
            if (target == null)
            {
                OrbitForMenu();
                return;
            }

            kickPitchVel += (-kickPitch * 110f - kickPitchVel * 17f) * dt;
            kickPitch += kickPitchVel * dt;
            kickYawVel += (-kickYaw * 110f - kickYawVel * 17f) * dt;
            kickYaw += kickYawVel * dt;
            shake = Mathf.MoveTowards(shake, 0f, dt * 0.9f);

            float pitch = target.Pitch - kickPitch + swayPitch;
            float yaw = target.Yaw + kickYaw + swayYaw;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);

            // En el video el personaje nunca se mueve en pantalla al saltar: la cámara va pegada a él.
            Vector3 feet = target.transform.position;
            Vector3 pivot = feet + Vector3.up * t.cameraHeight;

            // Mirando hacia arriba la cámara baja y se acerca en vez de meterse bajo el piso
            float distance = t.cameraDistance;
            float minY = feet.y + 0.28f;
            Vector3 back = rot * Vector3.back;
            if (back.y < -0.001f) distance = Mathf.Min(distance, (pivot.y - minY) / -back.y);
            distance = AvoidWalls(pivot, back, distance);
            // Con mira telescópica la cámara entra a la cabeza del osito
            Vector3 pos = pivot + back * (distance * (1f - Scope01));

            if (shake > 0f)
            {
                float s = shake * shake * 0.9f;
                pos += new Vector3(Mathf.PerlinNoise(Time.time * 31f, 0.1f) - 0.5f, Mathf.PerlinNoise(0.7f, Time.time * 31f) - 0.5f, 0f) * s;
            }

            transform.SetPositionAndRotation(pos, rot);

            bool aiming = MilkInput.Read().aim && !target.Combatant.Dead && !target.Rolling;
            WeaponId held = target.Weapons != null ? target.Weapons.IdOf(target.Weapons.Current) : WeaponId.AT43;
            bool scope = aiming && MilkTuning.HasScope(held) && !(target.Weapons != null && (target.Weapons.Reloading || Time.time < target.Weapons.ScopeLockUntil));
            // Respiración: la mira se mueve un poco y más mientras más rato llevas apuntando (no se puede acampar perfecto)
            scopedTime = scope ? scopedTime + dt : 0f;
            float sway = MilkTuning.ScopeSway(held) * Scope01 * (1f + Mathf.Clamp01((scopedTime - 2.5f) / 3f) * 1.6f);
            swayPitch = (Mathf.PerlinNoise(Time.time * 0.55f, 3.1f) - 0.5f) * 2f * sway;
            swayYaw = (Mathf.PerlinNoise(7.3f, Time.time * 0.45f) - 0.5f) * 2f * sway;
            float zoom = MilkTuning.ScopeFov(held);
            // Sin apuntar: normal. Franco recargando: zoom suave. Si no, el zoom propio del arma
            float wantFov = !aiming ? t.fieldOfView : MilkTuning.HasScope(held) && !scope ? t.aimFieldOfView : zoom > 0f ? zoom : t.aimFieldOfView;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, wantFov, 1f - Mathf.Exp(-dt * 16f));
            Scope01 = Mathf.MoveTowards(Scope01, scope ? 1f : 0f, dt * 7f);
            if (scope && !scopedBefore && !Sfx.PlayNamed("Scope_In", null, 0.6f)) Sfx.Play2D(Sfx.Id.Bolt, 0.35f);
            scopedBefore = scope;
            // El propio osito se esconde mientras mira por la mira (si no, taparía la pantalla)
            if (target.Rig != null) target.Rig.scopeHidden = Scope01 > 0.6f;

            FadeOccluders(pos, pivot, distance);
        }

        /// <summary>
        /// Las paredes que no se aclaran (bordes del mapa, vidrio) acercan la cámara en vez de taparla.
        /// Lo que sí se aclara (setos bajos, cajas, vacas, árboles) se vuelve translúcido como siempre.
        /// </summary>
        float AvoidWalls(Vector3 pivot, Vector3 back, float distance)
        {
            int count = Physics.SphereCastNonAlloc(pivot, 0.22f, back, hits, distance, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore);
            float limit = distance;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || h.normal.y > 0.7f) continue;
                if (h.collider.GetComponentInParent<FadeBlock>() != null) continue;
                limit = Mathf.Min(limit, Mathf.Max(0.6f, h.distance - 0.05f));
            }
            return limit;
        }

        void OrbitForMenu()
        {
            float a = Time.time * 0.05f;
            var map = MapInfo.I;
            Vector3 center = map != null ? map.center : Vector3.zero;
            float radius = map != null ? map.orbitRadius : 48f;
            float height = map != null ? map.orbitHeight : 15f;
            Vector3 pos = center + new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius);
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(center - pos));
            Cam.fieldOfView = MilkTuning.I.fieldOfView;
        }

        void FadeOccluders(Vector3 pos, Vector3 pivot, float distance)
        {
            var t = MilkTuning.I;

            // Lo que hay entre la cámara y el personaje
            Vector3 toPivot = pivot - pos;
            float len = toPivot.magnitude;
            if (len > 0.01f)
            {
                int count = Physics.SphereCastNonAlloc(pos, 0.25f, toPivot / len, hits, len, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore);
                Mark(count, t.fadedAlphaBlocking);
            }

            FadeBlock.TickAll(Time.deltaTime);
        }

        void Mark(int count, float alpha)
        {
            for (int i = 0; i < count; i++)
            {
                var block = hits[i].collider.GetComponentInParent<FadeBlock>();
                if (block != null) block.Request(alpha);
            }
        }
    }
}
