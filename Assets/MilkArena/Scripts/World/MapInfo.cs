using UnityEngine;

namespace MilkArena
{
    /// <summary>Lugares importantes del mapa: apariciones, lecheras y frascos de entrega.</summary>
    public class MapInfo : MonoBehaviour
    {
        public static MapInfo I { get; private set; }

        public Transform[] milkSpawns;
        public Transform[] chocoSpawns;
        public Transform[] milkCanHomes;
        public Transform[] chocoCanHomes;
        public Transform milkJar;
        public Transform chocoJar;
        public Transform milkJarLiquid;
        public Transform chocoJarLiquid;
        [Header("Escolta")]
        public Transform[] milkSnailPath;
        public Transform[] chocoSnailPath;
        [Header("Bombear leche")]
        public Transform pumpCenter;
        public Transform pumpLiquid;
        public Renderer pumpLiquidRenderer;
        [Tooltip("Cajas que se rompen a balazos, en el mismo orden en todas las PC")]
        public BreakableCrate[] crates;
        [Header("Menú y práctica")]
        public Transform practiceBot;
        public Vector3 center = new Vector3(0f, 6f, 0f);
        public float orbitRadius = 48f;
        public float orbitHeight = 15f;
        [Tooltip("Gravedad del mapa (1 = normal). En la Base Lunar se salta más alto y se cae más despacio")]
        public float gravityScale = 1f;

        /// <summary>Gravedad del mapa cargado.</summary>
        public static float Gravity => MilkTuning.I.gravity * (I != null ? I.gravityScale : 1f);

        public Transform[] SnailPath(Team team) => team == Team.Milk ? milkSnailPath : chocoSnailPath;

        void Awake()
        {
            I = this;
        }

        /// <summary>El punto con más espacio libre. Cada PC elige por su cuenta, y así nadie aparece encima de otro.</summary>
        public void PickSpawn(Team team, out Vector3 position, out float yaw)
        {
            Transform[] list = team == Team.Milk ? milkSpawns : chocoSpawns;
            Transform best = list[0];
            float bestRoom = -1f;
            foreach (Transform point in list)
            {
                float room = float.MaxValue;
                foreach (Combatant c in Combatant.All)
                    if (!c.Dead) room = Mathf.Min(room, (c.transform.position - point.position).sqrMagnitude);
                if (room > bestRoom)
                {
                    bestRoom = room;
                    best = point;
                }
            }
            position = best.position;
            yaw = best.eulerAngles.y;
        }

        /// <summary>
        /// Todos contra todos: un lugar al azar de todo el mapa, lejos de los demás vivos.
        /// Los lugares salen de la malla de navegación (solo piso al que se llega caminando desde una base).
        /// </summary>
        public void PickSpawnAny(Combatant who, out Vector3 position, out float yaw)
        {
            var points = FreeSpawns();
            const float WantRoom = 14f * 14f;
            int start = Random.Range(0, points.Count);
            int bestIndex = 0;
            float bestRoom = -1f;
            for (int k = 0; k < points.Count; k++)
            {
                int i = (start + k) % points.Count;
                float room = RoomAt(points[i], who);
                // El primero (desde un índice al azar) que tenga espacio: así cada vez sale un lugar distinto
                if (room >= WantRoom) { bestIndex = i; bestRoom = room; break; }
                if (room > bestRoom) { bestRoom = room; bestIndex = i; }
            }
            position = points[bestIndex];
            Vector3 look = center - position;
            look.y = 0f;
            yaw = look.sqrMagnitude > 0.01f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : 0f;
        }

        static float RoomAt(Vector3 point, Combatant who)
        {
            float room = float.MaxValue;
            foreach (Combatant c in Combatant.All)
                if (c != null && c != who && !c.Dead && !c.objective) room = Mathf.Min(room, (c.transform.position - point).sqrMagnitude);
            return room;
        }

        System.Collections.Generic.List<Vector3> freeSpawns;

        System.Collections.Generic.List<Vector3> FreeSpawns()
        {
            if (freeSpawns != null) return freeSpawns;
            freeSpawns = new System.Collections.Generic.List<Vector3>();
            foreach (var list in new[] { milkSpawns, chocoSpawns })
                if (list != null) foreach (var t in list) if (t != null) freeSpawns.Add(t.position);
            try
            {
                MilkNav.Ensure();
                var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
                if (tri.indices == null || tri.indices.Length < 3 || milkSpawns == null || milkSpawns.Length == 0) return freeSpawns;
                // Piso al que se llega caminando desde alguna de las dos bases (hay mapas partidos al medio por saltos)
                var homes = new System.Collections.Generic.List<Vector3>();
                foreach (var list in new[] { milkSpawns, chocoSpawns })
                    if (list != null && list.Length > 0 && list[0] != null &&
                        UnityEngine.AI.NavMesh.SamplePosition(list[0].position, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) homes.Add(hit.position);
                var path = new UnityEngine.AI.NavMeshPath();
                var rng = new System.Random(name.GetHashCode());
                int triangles = tri.indices.Length / 3, tries = Mathf.Min(900, triangles * 2);
                const float MinGap = 7f;
                for (int n = 0; n < tries && freeSpawns.Count < 64; n++)
                {
                    int t = rng.Next(triangles) * 3;
                    Vector3 a = tri.vertices[tri.indices[t]], b = tri.vertices[tri.indices[t + 1]], c = tri.vertices[tri.indices[t + 2]];
                    if (Vector3.Cross(b - a, c - a).magnitude * 0.5f < 1.5f) continue; // triángulos chicos: bordes y rincones
                    float u = (float)rng.NextDouble(), v = (float)rng.NextDouble();
                    if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                    Vector3 p = a + (b - a) * u + (c - a) * v + Vector3.up * 0.08f;
                    bool near = false;
                    foreach (var q in freeSpawns) if ((q - p).sqrMagnitude < MinGap * MinGap) { near = true; break; }
                    if (near) continue;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.55f, p + Vector3.up * 1.25f, 0.4f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                    bool reach = false;
                    foreach (var h in homes)
                        if (UnityEngine.AI.NavMesh.CalculatePath(h, p, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete) { reach = true; break; }
                    if (!reach) continue;
                    freeSpawns.Add(p);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Milk Arena] Apariciones al azar: " + e.Message); }
            Debug.Log("[Milk Arena] Todos contra todos: " + freeSpawns.Count + " lugares de aparición en " + name);
            return freeSpawns;
        }

        public bool JarOf(Team team, out Vector3 position)
        {
            Transform t = team == Team.Milk ? milkJar : chocoJar;
            position = t != null ? t.position : Vector3.zero;
            return t != null;
        }

        /// <summary>La leche sube dentro del frasco con cada entrega.</summary>
        public void UpdateJarLevels(int milk, int choco, float dt)
        {
            Level(milkJarLiquid, milk, dt);
            Level(chocoJarLiquid, choco, dt);
        }

        static void Level(Transform liquid, int score, float dt)
        {
            if (liquid == null) return;
            float wanted = Mathf.Lerp(0.34f, 2.15f, Mathf.Clamp01(score / (float)MilkMatch.CaptureWinScore));
            Vector3 s = liquid.localScale;
            s.y = Mathf.MoveTowards(s.y, wanted, dt * 0.8f);
            liquid.localScale = s;
        }
    }
}
