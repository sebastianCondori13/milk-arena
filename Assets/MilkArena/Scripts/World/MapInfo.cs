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

        /// <summary>Todos contra todos: el punto de aparición (de cualquier base) más lejos de los demás vivos.</summary>
        public void PickSpawnAny(Combatant who, out Vector3 position, out float yaw)
        {
            Transform best = milkSpawns[0];
            float bestRoom = -1f;
            foreach (var list in new[] { milkSpawns, chocoSpawns })
                foreach (Transform point in list)
                {
                    float room = float.MaxValue;
                    foreach (Combatant c in Combatant.All)
                        if (c != who && !c.Dead && !c.objective) room = Mathf.Min(room, (c.transform.position - point.position).sqrMagnitude);
                    room += Random.Range(0f, 40f);
                    if (room > bestRoom) { bestRoom = room; best = point; }
                }
            position = best.position;
            yaw = best.eulerAngles.y;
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
