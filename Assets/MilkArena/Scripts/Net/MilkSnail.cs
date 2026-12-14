using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Caracol del modo Escolta. Sale del lado de su equipo y avanza por su camino hasta su casa (una botella de leche).
    /// El equipo rival gana puntos dañándolo; su equipo lo defiende y el Medic lo puede curar.
    /// El host lo mueve y los demás lo ven por NetworkTransform.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public class MilkSnail : NetworkBehaviour
    {
        public static readonly List<MilkSnail> All = new List<MilkSnail>();

        [Header("Piezas (las asigna el constructor)")]
        public Transform visual;
        public Transform body;
        public Transform shell;
        public Transform cargo;
        public Renderer[] teamRenderers;

        public Combatant Combatant { get; private set; }
        public Team team => Combatant.team;
        /// <summary>Puntos que ya dio este caracol al equipo rival. Nunca pasa de los puntos por caracol.</summary>
        [System.NonSerialized] public float pointsGiven;

        Vector3[] path;
        int segment;
        float speed;
        bool arrived;
        float despawnAt = -1f;
        Team? appliedTeam;
        float wobble;

        void Awake()
        {
            Combatant = GetComponent<Combatant>();
        }

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
            wobble = Random.value * 10f;
            if (!IsServer) return;

            var map = MapInfo.I;
            Transform[] points = map != null ? map.SnailPath(team) : null;
            if (points == null || points.Length < 2)
            {
                Debug.LogWarning("[Milk Arena] El mapa no tiene camino para el caracol.");
                return;
            }
            path = new Vector3[points.Length];
            float length = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                path[i] = points[i].position;
                if (i > 0) length += Vector3.Distance(path[i - 1], path[i]);
            }
            speed = length / Mathf.Max(5f, MilkTuning.I.snailTravelSeconds);
            segment = 1;
            Vector3 dir = path[1] - path[0];
            dir.y = 0f;
            transform.SetPositionAndRotation(path[0], Quaternion.LookRotation(dir.normalized));
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
        }

        public void ServerDespawnLater(float seconds)
        {
            if (despawnAt < 0f) despawnAt = Time.time + seconds;
        }

        void Update()
        {
            if (!IsSpawned) return;
            ApplyColor();
            Animate(Time.deltaTime);
            if (!IsServer) return;

            if (despawnAt > 0f && Time.time >= despawnAt)
            {
                NetworkObject.Despawn(true);
                return;
            }
            if (Combatant.Dead || arrived || path == null) return;
            Advance(Time.deltaTime);
        }

        void Advance(float dt)
        {
            float step = speed * dt;
            Vector3 pos = transform.position;
            while (step > 0f && segment < path.Length)
            {
                Vector3 target = path[segment];
                Vector3 to = target - pos;
                float d = to.magnitude;
                if (d <= step)
                {
                    pos = target;
                    step -= d;
                    segment++;
                }
                else
                {
                    pos += to / d * step;
                    step = 0f;
                }
            }
            transform.position = pos;

            if (segment >= path.Length)
            {
                arrived = true;
                if (MilkMatch.I != null) MilkMatch.I.ServerSnailArrived(this);
                ServerDespawnLater(1.2f);
                return;
            }

            Vector3 dir = path[segment] - pos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir.normalized), 120f * dt);
        }

        /// <summary>Se estira y encoge al avanzar, y la concha se mece. Lo hace cada PC por su cuenta.</summary>
        void Animate(float dt)
        {
            bool dead = Combatant.Dead;
            if (visual != null && visual.gameObject.activeSelf == dead) visual.gameObject.SetActive(!dead);
            if (dead || body == null) return;
            wobble += dt * 3.2f;
            float s = Mathf.Sin(wobble);
            body.localScale = new Vector3(1f - s * 0.03f, 1f + s * 0.025f, 1f + s * 0.06f);
            if (shell != null) shell.localRotation = Quaternion.Euler(s * 3f, 0f, Mathf.Sin(wobble * 0.5f) * 2.5f);
            // Las tapas van pegadas a la concha
        }

        void ApplyColor()
        {
            if (appliedTeam == team) return;
            appliedTeam = team;
            var art = MilkArt.I;
            if (art == null || teamRenderers == null) return;
            Material[] source = team == Team.Milk ? art.snailMilk : art.snailChoco;
            Material[] other = team == Team.Milk ? art.snailChoco : art.snailMilk;
            if (source == null || other == null) return;
            foreach (var r in teamRenderers)
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    int slot = System.Array.IndexOf(other, mats[i]);
                    if (slot >= 0) mats[i] = source[slot];
                }
                r.sharedMaterials = mats;
            }
        }
    }
}
