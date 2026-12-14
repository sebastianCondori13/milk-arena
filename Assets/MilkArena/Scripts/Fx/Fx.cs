using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Todos los efectos del juego en un solo draw call: fogonazos, trazadoras, casquillos, tinta,
    /// explosiones, calcomanías y flechas de daño. Una malla dinámica y un atlas evitan la carga
    /// de cientos de objetos, algo importante para que el multijugador vaya fluido en una laptop.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class Fx : MonoBehaviour
    {
        public static Fx I { get; private set; }

        public enum Cell
        {
            Star8, Star4, Soft, Puff, InkA, InkB, SplatA, SplatB,
            Drop, Hole, Chalk, Ring, Tail, Spark, Arrow, Target,
            Ghost, Fire, Smoke, CyanBall, Crescent, CyanBurst, OrangeRing, Scorch,
        }

        const int Grid = 8;
        const int MaxSprites = 1400;
        const int MaxDecals = 360;
        const int MaxQuads = MaxSprites + MaxDecals + 16;
        const int MaxDebris = 90;
        const int MaxTracers = 48;

        enum Mode : byte { Billboard, Stretch, Surface }

        struct Sprite
        {
            public Vector3 pos, vel, normal, forward;
            public float size0, size1, length, rot, rotVel, age, life, gravity, drag, fadeStart;
            public Color color;
            public Cell cell;
            public Mode mode;
            public bool additive, oneFrame;
        }

        struct Debris
        {
            public Mesh mesh;
            public Material[] mats;
            public Vector3 pos, vel, axis;
            public Quaternion rot;
            public float spin, age, life, scale, restitution;
            public int bounces;
            public bool resting, tink;
        }

        struct TracerShot
        {
            public Vector3 pos, end, dir;
            public float left;
        }

        struct Arrow
        {
            public Vector3 from;
            public float age;
        }

        readonly Sprite[] sprites = new Sprite[MaxSprites];
        readonly Sprite[] decals = new Sprite[MaxDecals];
        readonly Debris[] debris = new Debris[MaxDebris];
        readonly TracerShot[] tracers = new TracerShot[MaxTracers];
        readonly List<Arrow> arrows = new List<Arrow>();
        int spriteCount, decalHead, decalCount, debrisHead, debrisCount, tracerCount;

        Mesh mesh;
        Vector3[] verts;
        Vector2[] uvs;
        Color32[] colors;
        int[] tris;
        Camera cam;
        bool linear;
        Transform arrowTarget;

        static readonly Color CreamInk = new Color(0.98f, 0.95f, 0.86f);
        static readonly Color DarkInk = new Color(0.13f, 0.07f, 0.06f);

        void Awake()
        {
            I = this;
            mesh = new Mesh { name = "FxMesh" };
            mesh.MarkDynamic();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            r.sharedMaterial = MilkArt.I.fxMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = 20;

            verts = new Vector3[MaxQuads * 4];
            uvs = new Vector2[MaxQuads * 4];
            colors = new Color32[MaxQuads * 4];
            tris = new int[MaxQuads * 6];
            for (int i = 0; i < MaxQuads; i++)
            {
                int v = i * 4, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (I == this) I = null;
        }

        // ------------------------------------------------------------ API de bajo nivel

        void Add(Cell cell, Vector3 pos, Vector3 vel, float s0, float s1, float life, Color color,
            float gravity = 0f, float drag = 0f, float rot = 0f, float rotVel = 0f, float delay = 0f,
            float fadeStart = 0.35f, bool additive = false, Mode mode = Mode.Billboard, float length = 0f, bool oneFrame = false)
        {
            if (spriteCount >= MaxSprites) return;
            ref Sprite s = ref sprites[spriteCount++];
            s = new Sprite
            {
                cell = cell, pos = pos, vel = vel, size0 = s0, size1 = s1, life = life, color = color,
                gravity = gravity, drag = drag, rot = rot, rotVel = rotVel, age = -delay, fadeStart = fadeStart,
                additive = additive, mode = mode, length = length, oneFrame = oneFrame,
            };
        }

        /// <summary>Sprite plano sobre una superficie, dibujado solo este cuadro (anillo, sombra, diana).</summary>
        public void Ground(Vector3 pos, Vector3 normal, float size, Cell cell, Color color, float rot = 0f)
        {
            if (spriteCount >= MaxSprites) return;
            ref Sprite s = ref sprites[spriteCount++];
            s = new Sprite
            {
                cell = cell, pos = pos, normal = normal, size0 = size, size1 = size, life = 1f, color = color,
                rot = rot, mode = Mode.Surface, oneFrame = true, fadeStart = 1f,
            };
        }

        void Decal(Cell cell, Vector3 pos, Vector3 normal, float size, float life, Color color, float rot = -1000f)
        {
            ref Sprite s = ref decals[decalHead];
            s = new Sprite
            {
                cell = cell, pos = pos, normal = normal, size0 = size, size1 = size, life = life, color = color,
                rot = rot < -999f ? Random.Range(0f, 360f) : rot, mode = Mode.Surface, fadeStart = 0.85f,
            };
            decalHead = (decalHead + 1) % MaxDecals;
            decalCount = Mathf.Min(decalCount + 1, MaxDecals);
        }

        bool GroundBelow(Vector3 p, out RaycastHit hit, float reach = 12f)
        {
            return Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out hit, reach, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------ disparo

        public void MuzzleFlash(Vector3 pos, Vector3 dir, float scale)
        {
            Vector3 p = pos + dir * 0.08f;
            Add(Cell.Star8, p, Vector3.zero, 0.34f * scale, Random.Range(0.5f, 0.68f) * scale, 0.07f, Color.white, rot: Random.Range(0f, 360f), fadeStart: 0.55f);
            Add(Cell.Star4, p, Vector3.zero, 0.5f * scale, 0.8f * scale, 0.05f, new Color(1f, 0.95f, 0.65f), rot: Random.Range(0f, 360f), fadeStart: 0.6f);
            Add(Cell.Soft, p, Vector3.zero, 0.8f * scale, 1.15f * scale, 0.07f, new Color(1f, 0.7f, 0.2f, 0.5f), additive: true);
        }

        public void Tracer(Vector3 from, Vector3 to)
        {
            if (tracerCount >= MaxTracers) return;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.5f) return;
            tracers[tracerCount++] = new TracerShot { pos = from, end = to, dir = d / len, left = len };
        }

        public static bool NoCasings = true;

        public void Casing(Vector3 pos, Vector3 vel)
        {
            // v3.7: sin casquillos (se amontonaban en el piso y molestaban)
            if (NoCasings) return;
            AddDebris(MilkArt.I.casingMesh, MilkArt.I.casingMaterials, pos, Random.rotation, vel, 5f, 0.46f, 0.82f, true);
        }

        /// <summary>Cartucho rojo de la escopeta.</summary>
        public void Shell(Vector3 pos, Vector3 vel)
        {
            if (NoCasings) return;
            AddDebris(MilkArt.I.shellMesh, MilkArt.I.shellMaterials, pos, Random.rotation, vel, 5f, 0.38f, 1f, true);
        }

        /// <summary>Destello verde y cruces que suben al curar.</summary>
        public void HealBurst(Vector3 center, float scale)
        {
            Add(Cell.Soft, center, Vector3.zero, 1f * scale, 2.6f * scale, 0.45f, new Color(0.35f, 1f, 0.55f, 0.65f), additive: true);
            Add(Cell.Ring, center, Vector3.zero, 0.4f * scale, 2.4f * scale, 0.4f, new Color(0.55f, 1f, 0.65f, 0.9f), fadeStart: 0.3f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 o = Random.insideUnitSphere * 0.5f * scale;
                Add(Cell.Star4, center + o, Vector3.up * Random.Range(1.2f, 2.4f), 0.22f * scale, 0.08f, Random.Range(0.5f, 0.9f), new Color(0.7f, 1f, 0.75f), drag: 1.5f, fadeStart: 0.4f, delay: i * 0.03f);
            }
        }

        /// <summary>El caracol revienta: mucha leche o chocolate y una mancha grande en el piso.</summary>
        public void SnailPop(Vector3 center, Team team)
        {
            Death(center, team);
            Death(center + Vector3.up * 0.6f, team);
            Death(center + Vector3.up * 0.3f + Random.insideUnitSphere * 0.5f, team);
        }

        public void DropMagazine(Vector3 pos, Quaternion rot, Vector3 vel)
        {
            AddDebris(MilkArt.I.rifleMagMesh, MilkArt.I.rifleMagMaterials, pos, rot, vel + Vector3.down * 0.5f, 6f, 0.26f, 1f, true);
        }

        void AddDebris(Mesh m, Material[] mats, Vector3 pos, Quaternion rot, Vector3 vel, float life, float restitution, float scale, bool tink)
        {
            if (m == null) return;
            debris[debrisHead] = new Debris
            {
                mesh = m, mats = mats, pos = pos, rot = rot, vel = vel, life = life, restitution = restitution, scale = scale,
                axis = Random.onUnitSphere, spin = Random.Range(320f, 900f), tink = tink,
            };
            debrisHead = (debrisHead + 1) % MaxDebris;
            debrisCount = Mathf.Min(debrisCount + 1, MaxDebris);
        }

        public void ImpactWorld(Vector3 point, Vector3 normal)
        {
            Add(Cell.Star8, point + normal * 0.05f, Vector3.zero, 0.3f, 0.62f, 0.09f, new Color(1f, 0.96f, 0.72f), rot: Random.Range(0f, 360f), fadeStart: 0.5f);
            Add(Cell.Soft, point + normal * 0.06f, Vector3.zero, 0.2f, 0.9f, 0.12f, new Color(1f, 0.9f, 0.55f, 0.55f), additive: true);
            // Salpicadura: gotitas que saltan y caen
            for (int i = 0; i < 5; i++)
            {
                Vector3 v = (normal * 1.2f + Random.insideUnitSphere).normalized * Random.Range(2.2f, 4.2f);
                Add(i % 2 == 0 ? Cell.InkA : Cell.InkB, point + normal * 0.06f, v, Random.Range(0.08f, 0.14f), Random.Range(0.12f, 0.2f), Random.Range(0.32f, 0.5f), CreamInk,
                    gravity: 9f, drag: 1.5f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-300f, 300f), fadeStart: 0.6f);
            }
            if (normal.y > 0.6f)
                Add(Cell.Ring, point + normal * 0.03f, Vector3.zero, 0.15f, 0.85f, 0.28f, new Color(1f, 0.97f, 0.88f, 0.75f), mode: Mode.Surface, fadeStart: 0.2f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 v = (normal + Random.insideUnitSphere * 0.75f).normalized * Random.Range(1f, 2.4f);
                Add(Cell.Puff, point + normal * 0.08f, v, 0.14f, Random.Range(0.32f, 0.52f), Random.Range(0.28f, 0.45f), new Color(0.84f, 0.8f, 0.76f, 0.85f), gravity: -0.4f, drag: 4f, rot: Random.Range(0f, 360f), rotVel: 90f);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 v = (normal + Random.insideUnitSphere * 0.9f).normalized * Random.Range(5f, 10f);
                Add(Cell.Spark, point, v, 0.035f, 0.02f, Random.Range(0.08f, 0.16f), new Color(1f, 0.9f, 0.5f), gravity: 9f, mode: Mode.Stretch, length: 0.34f);
            }

            if (Mathf.Abs(normal.y) < 0.6f) Decal(Cell.Hole, point, normal, 0.46f, 14f, new Color(0.62f, 0.6f, 0.58f, 0.95f));
            else
            {
                Decal(Cell.Hole, point, normal, 0.36f, 9f, new Color(0.3f, 0.26f, 0.25f, 0.7f));
                Decal(Cell.Drop, point + Random.insideUnitSphere * 0.25f, normal, Random.Range(0.11f, 0.2f), 7f, CreamInk);
            }
        }

        // ------------------------------------------------------------ personajes

        public void HitCharacter(Vector3 point, Vector3 dir, Team team)
        {
            Color ink = team == Team.Milk ? CreamInk : DarkInk;
            Add(Cell.Star8, point - dir * 0.1f, Vector3.zero, 0.22f, 0.5f, 0.07f, new Color(1f, 0.9f, 0.45f), rot: Random.Range(0f, 360f), fadeStart: 0.5f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 v = (-dir * 0.5f + Random.insideUnitSphere + Vector3.up * 0.4f).normalized * Random.Range(1.2f, 3.2f);
                Cell c = i % 2 == 0 ? Cell.InkA : Cell.InkB;
                Add(c, point, v, Random.Range(0.18f, 0.34f), Random.Range(0.28f, 0.5f), Random.Range(0.3f, 0.5f), ink, gravity: 6f, drag: 2f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-200f, 200f), fadeStart: 0.6f);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = point + new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f));
                if (GroundBelow(p, out RaycastHit g)) Decal(Cell.Drop, g.point, g.normal, Random.Range(0.1f, 0.22f), 9f, ink);
            }
        }

        /// <summary>Nubecita que queda en el piso al despegar, como en el video.</summary>
        public void JumpPuff(Vector3 pos, Team team)
        {
            Color c = team == Team.Milk ? new Color(1f, 0.98f, 0.9f, 0.95f) : new Color(0.4f, 0.3f, 0.26f, 0.9f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 o = new Vector3(Random.Range(-0.2f, 0.2f), 0.12f, Random.Range(-0.2f, 0.2f));
                Add(Cell.Puff, pos + o, o * 0.7f, Random.Range(0.3f, 0.42f), Random.Range(0.5f, 0.72f), Random.Range(0.34f, 0.5f), c, drag: 2f, rot: Random.Range(0f, 360f), fadeStart: 0.45f);
            }
        }

        /// <summary>Destello de la placa amarilla al lanzar a alguien.</summary>
        public void PadBurst(Vector3 pos)
        {
            Vector3 c = pos + Vector3.up * 0.2f;
            Add(Cell.Soft, c, Vector3.zero, 1.2f, 3f, 0.24f, new Color(1f, 0.9f, 0.3f, 0.7f), additive: true);
            for (int i = 0; i < 8; i++)
            {
                Vector3 v = (Random.insideUnitSphere * 0.6f + Vector3.up).normalized * Random.Range(6f, 11f);
                Add(Cell.Spark, c, v, 0.1f, 0.02f, Random.Range(0.16f, 0.3f), new Color(1f, 0.95f, 0.5f), mode: Mode.Stretch, length: 0.8f);
            }
        }

        /// <summary>Mochila cohete: llamita y humo que salen hacia abajo por detrás de la espalda (se llama cada cuadro).</summary>
        public void RocketTrail(Vector3 nozzle, Vector3 velocity)
        {
            Vector3 down = -velocity * 0.15f + Vector3.down * 2.5f;
            Add(Cell.Fire, nozzle, down + Random.insideUnitSphere * 0.4f, Random.Range(0.22f, 0.32f), 0.05f, Random.Range(0.12f, 0.2f), Color.white, rot: Random.Range(0f, 360f), fadeStart: 0.5f);
            Add(Cell.Soft, nozzle, Vector3.zero, 0.35f, 0.1f, 0.08f, new Color(1f, 0.7f, 0.25f, 0.8f), additive: true);
            if (Random.value < 0.6f)
                Add(Cell.Smoke, nozzle + Random.insideUnitSphere * 0.08f, down * 0.25f + Random.insideUnitSphere * 0.3f, 0.2f, Random.Range(0.6f, 0.9f), Random.Range(0.6f, 0.9f), new Color(1f, 1f, 1f, 0.7f),
                    drag: 1.5f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-60f, 60f), fadeStart: 0.3f);
        }

        /// <summary>Radar del Explorador: un anillo turquesa que se abre por el piso y chispas que suben.</summary>
        public void RadarPulse(Vector3 pos)
        {
            for (int i = 0; i < 3; i++)
            {
                Add(Cell.Ring, pos + Vector3.up * 0.06f, Vector3.zero, 0.6f, 26f, 0.9f, new Color(0.45f, 1f, 0.9f, 0.85f), delay: i * 0.18f, mode: Mode.Surface, fadeStart: 0.2f, additive: true);
                sprites[spriteCount - 1].normal = Vector3.up;
            }
            Add(Cell.Soft, pos + Vector3.up * 0.8f, Vector3.zero, 0.8f, 3.2f, 0.35f, new Color(0.4f, 1f, 0.9f, 0.6f), additive: true);
            for (int i = 0; i < 14; i++)
            {
                Vector3 v = (Random.onUnitSphere * 0.5f + Vector3.up).normalized * Random.Range(3f, 6f);
                Add(Cell.Spark, pos + Vector3.up * 0.6f, v, 0.08f, 0.02f, Random.Range(0.3f, 0.5f), new Color(0.6f, 1f, 0.95f), drag: 2f, mode: Mode.Stretch, length: 0.5f);
            }
        }

        /// <summary>Ráfaga de granadas del Bombardero: destello naranja y humo en la mano al lanzar.</summary>
        public void VolleyFlash(Vector3 hand)
        {
            Add(Cell.Star8, hand, Vector3.zero, 0.3f, 1.1f, 0.12f, new Color(1f, 0.8f, 0.4f), rot: Random.Range(0f, 360f), fadeStart: 0.3f, additive: true);
            for (int i = 0; i < 4; i++)
                Add(Cell.Smoke, hand + Random.insideUnitSphere * 0.15f, Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f, 0.2f, 0.7f, 0.6f, new Color(1f, 1f, 1f, 0.6f), drag: 1.5f, rot: Random.Range(0f, 360f), fadeStart: 0.3f);
        }

        /// <summary>Nubecita lila al camuflarse o al perder el camuflaje.</summary>
        public void CloakPuff(Vector3 pos)
        {
            Vector3 c = pos + Vector3.up * 0.7f;
            Add(Cell.Soft, c, Vector3.zero, 0.8f, 2.4f, 0.25f, new Color(0.75f, 0.6f, 1f, 0.6f), additive: true);
            for (int i = 0; i < 8; i++)
            {
                Vector3 o = Random.insideUnitSphere * 0.4f;
                Add(Cell.Puff, c + o, o * 2f + Vector3.up * 0.4f, 0.3f, 0.8f, Random.Range(0.4f, 0.6f), new Color(0.85f, 0.8f, 1f, 0.75f), drag: 2.5f, rot: Random.Range(0f, 360f), fadeStart: 0.35f);
            }
        }

        /// <summary>Brillito casi invisible que deja el camuflado al moverse: el rival atento lo puede ver.</summary>
        public void CloakShimmer(Vector3 pos)
        {
            Add(Cell.Star4, pos + Random.insideUnitSphere * 0.2f, Vector3.up * 0.3f, 0.12f, 0.02f, 0.35f, new Color(0.9f, 0.9f, 1f, 0.55f), rot: Random.Range(0f, 360f), fadeStart: 0.3f, additive: true);
        }

        int footSteps;

        /// <summary>
        /// Huella de cada pisada: un piecito redondo (como los de los personajes) que se borra solo a los 5 s.
        /// Cada tantos pasos cae además una gotita del color del equipo.
        /// </summary>
        /// <summary>Caja que se rompe: astillas que saltan, polvo y un destello.</summary>
        public void CrateBurst(Vector3 center)
        {
            Color wood = new Color(0.79f, 0.6f, 0.38f);
            Add(Cell.Star8, center, Vector3.zero, 0.6f, 1.6f, 0.12f, new Color(1f, 0.95f, 0.75f), rot: Random.Range(0f, 360f), fadeStart: 0.4f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 v = (Random.insideUnitSphere + Vector3.up * 0.8f).normalized * Random.Range(3f, 7f);
                Add(i % 2 == 0 ? Cell.InkA : Cell.InkB, center + Random.insideUnitSphere * 0.4f, v, Random.Range(0.18f, 0.3f), Random.Range(0.2f, 0.32f), Random.Range(0.5f, 0.8f), wood,
                    gravity: 12f, drag: 0.8f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-500f, 500f), fadeStart: 0.7f);
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 o = Random.insideUnitSphere * 0.6f;
                Add(Cell.Puff, center + o, o * 1.5f + Vector3.up * 0.6f, Random.Range(0.5f, 0.8f), Random.Range(1.1f, 1.6f), Random.Range(0.45f, 0.7f), new Color(0.9f, 0.85f, 0.78f, 0.85f),
                    drag: 2.5f, rot: Random.Range(0f, 360f), rotVel: 60f, fadeStart: 0.4f);
            }
        }

        public void FootDrop(Vector3 pos, Team team)
        {
            if (!GroundBelow(pos, out RaycastHit g, 2f)) return;
            footSteps++;
            Decal(Cell.Soft, g.point, g.normal, 0.3f, 5f, new Color(0.18f, 0.12f, 0.1f, 0.32f));
            Decal(Cell.Soft, g.point, g.normal, 0.17f, 5f, new Color(0.12f, 0.08f, 0.07f, 0.28f));
            if (footSteps % 3 == 0)
            {
                Vector3 jitter = new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f));
                Decal(Cell.Drop, g.point + jitter, g.normal, Random.Range(0.1f, 0.16f), 6f, team == Team.Milk ? CreamInk : DarkInk);
            }
        }

        /// <summary>Estallido de tinta enorme, mancha en el piso y el fantasma que sube.</summary>
        public void Death(Vector3 center, Team team)
        {
            Color ink = team == Team.Milk ? CreamInk : DarkInk;
            Add(Cell.InkA, center, Vector3.zero, 0.8f, 3.3f, 0.34f, ink, rot: Random.Range(0f, 360f), fadeStart: 0.72f);
            Add(Cell.InkB, center, Vector3.zero, 0.5f, 3.6f, 0.42f, ink, rot: Random.Range(0f, 360f), fadeStart: 0.62f);
            for (int i = 0; i < 16; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(3.5f, 8f);
                v.y = Mathf.Abs(v.y);
                Add(Cell.Drop, center, v, Random.Range(0.11f, 0.26f), 0.08f, Random.Range(0.4f, 0.8f), ink, gravity: 13f, rot: Random.Range(0f, 360f), fadeStart: 0.7f);
            }
            if (GroundBelow(center, out RaycastHit g))
            {
                Decal(team == Team.Milk ? Cell.SplatB : Cell.SplatA, g.point, g.normal, 3.2f, 24f, team == Team.Milk ? CreamInk : new Color(0.3f, 0.08f, 0.08f, 0.9f));
                Decal(Cell.Chalk, g.point, g.normal, 2f, 24f, Color.white);
            }
            Add(Cell.Ghost, center + Vector3.up * 0.4f, Vector3.up * 1.15f, 1.15f, 1.3f, 2.8f, Color.white, delay: 0.16f, fadeStart: 0.72f);
        }

        // ------------------------------------------------------------ explosiones

        // ------------------------------------------------------------ granadas especiales

        /// <summary>Al reventar la granada de humo.</summary>
        public void SmokePop(Vector3 pos)
        {
            Add(Cell.Soft, pos + Vector3.up * 0.3f, Vector3.zero, 0.6f, 3f, 0.25f, new Color(0.9f, 0.8f, 0.7f, 0.6f));
            for (int i = 0; i < 10; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(2f, 5f);
                v.y = Mathf.Abs(v.y) + 1f;
                Add(Cell.Smoke, pos, v, 0.6f, Random.Range(2.4f, 3.4f), Random.Range(1f, 1.6f), new Color(0.55f, 0.42f, 0.36f, 0.95f), drag: 2f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-40f, 40f), fadeStart: 0.5f);
            }
        }

        /// <summary>Bocanadas que mantienen viva la nube de humo.</summary>
        public void SmokePuff(Vector3 center, float radius)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 o = Random.insideUnitSphere * radius * 0.7f;
                o.y = Mathf.Abs(o.y) * 0.55f;
                Add(Cell.Smoke, center + o, Random.insideUnitSphere * 0.3f + Vector3.up * 0.15f, radius * 0.55f, radius * 0.85f, Random.Range(1.6f, 2.3f),
                    new Color(Random.Range(0.5f, 0.6f), 0.43f, 0.37f, 0.97f), drag: 0.5f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-15f, 15f), fadeStart: 0.25f);
            }
        }

        /// <summary>Destello: bola blanca muy brillante y chispas.</summary>
        public void FlashBang(Vector3 pos, float radius)
        {
            Vector3 c = pos + Vector3.up * 0.3f;
            Add(Cell.Soft, c, Vector3.zero, 2f, radius * 1.6f, 0.35f, new Color(1f, 1f, 0.92f, 1f), additive: true, fadeStart: 0.2f);
            Add(Cell.Star8, c, Vector3.zero, 1.5f, radius * 0.9f, 0.22f, new Color(1f, 0.97f, 0.7f, 1f), additive: true, rot: Random.Range(0f, 360f));
            for (int i = 0; i < 16; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(8f, 16f);
                Add(Cell.Spark, c, v, 0.1f, 0.03f, Random.Range(0.12f, 0.24f), Color.white, drag: 3f, mode: Mode.Stretch, length: 1.2f);
            }
            for (int i = 0; i < 4; i++)
                Add(Cell.Smoke, c + Random.insideUnitSphere * 0.5f, Vector3.up * 0.6f, 0.5f, 1.6f, 1f, new Color(1f, 1f, 1f, 0.6f), rot: Random.Range(0f, 360f), delay: 0.1f);
        }

        /// <summary>Charco de leche resbaloso que dura unos segundos.</summary>
        public void MilkPuddle(Vector3 pos, float radius, float seconds)
        {
            Color milk = new Color(0.97f, 0.96f, 0.9f, 1f);
            Add(Cell.Soft, pos + Vector3.up * 0.4f, Vector3.zero, 0.8f, 3f, 0.25f, new Color(1f, 1f, 1f, 0.7f));
            for (int i = 0; i < 18; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(3f, 8f);
                v.y = Mathf.Abs(v.y) + 2f;
                Add(Cell.Drop, pos + Vector3.up * 0.2f, v, Random.Range(0.15f, 0.32f), 0.1f, Random.Range(0.5f, 0.8f), milk, gravity: 16f, mode: Mode.Stretch, length: 0.5f);
            }
            if (GroundBelow(pos + Vector3.up, out RaycastHit g, 8f))
            {
                Decal(Cell.SplatA, g.point, g.normal, radius * 2.1f, seconds, milk);
                Decal(Cell.SplatB, g.point + Random.insideUnitSphere * 0.4f, g.normal, radius * 1.5f, seconds, milk);
            }
        }

        public void Explosion(Vector3 pos, float radius)
        {
            float k = radius / 5f;
            Vector3 c = pos + Vector3.up * 0.6f * k;
            Add(Cell.Soft, c, Vector3.zero, 3f * k, 13f * k, 0.3f, new Color(1f, 0.74f, 0.25f, 0.75f), additive: true);
            for (int i = 0; i < 11; i++)
            {
                Vector3 o = Random.insideUnitSphere * radius * 0.45f;
                o.y = Mathf.Abs(o.y) * 0.8f;
                Add(Cell.Fire, c + o, o * 0.9f, Random.Range(0.8f, 1.4f) * k, Random.Range(2.3f, 3.6f) * k, Random.Range(0.26f, 0.44f), Color.white, rot: Random.Range(0f, 360f), rotVel: Random.Range(-90f, 90f), delay: Random.Range(0f, 0.08f), fadeStart: 0.7f);
            }
            for (int i = 0; i < 13; i++)
            {
                Vector3 o = Random.insideUnitSphere * radius * 0.55f;
                o.y = Mathf.Abs(o.y);
                Add(Cell.Smoke, c + o, o * 0.32f + Vector3.up * Random.Range(0.5f, 1.3f), 1f * k, Random.Range(2.6f, 4f) * k, Random.Range(1.1f, 2f), new Color(1f, 1f, 1f, 0.95f), drag: 1.2f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-30f, 30f), delay: Random.Range(0.1f, 0.26f), fadeStart: 0.45f);
            }
            for (int i = 0; i < 12; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(10f, 20f) * k;
                v.y = Mathf.Abs(v.y) * 0.8f;
                Add(Cell.Spark, c, v, 0.12f * k, 0.03f, Random.Range(0.14f, 0.26f), Color.white, drag: 3f, mode: Mode.Stretch, length: 1.5f * k);
            }
            for (int i = 0; i < 12; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(4f, 10f) * k;
                v.y = Mathf.Abs(v.y) + 2f;
                Add(Cell.InkA, c, v, Random.Range(0.12f, 0.3f), 0.1f, Random.Range(0.5f, 0.9f), new Color(0.1f, 0.07f, 0.06f), gravity: 16f, rot: Random.Range(0f, 360f), rotVel: 300f);
            }
            // v3.7: más detalle. Destello blanco del núcleo, luz que ilumina alrededor, tierra que salta,
            // polvo que corre por el piso y una columna de humo que se queda un rato
            Add(Cell.Soft, c, Vector3.zero, 1.5f * k, 7f * k, 0.13f, new Color(1f, 0.97f, 0.85f, 1f), additive: true);
            FlashLight(c, new Color(1f, 0.72f, 0.38f), 9f * k, radius * 3.2f, 0.32f);
            for (int i = 0; i < 14; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(5f, 11f) * k;
                v.y = Mathf.Abs(v.y) * 1.3f + 3f;
                Add(Cell.InkA, c, v, Random.Range(0.1f, 0.26f) * k, 0.08f, Random.Range(0.8f, 1.3f), new Color(0.33f, 0.25f, 0.18f), gravity: 18f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-400f, 400f));
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 o = Random.insideUnitSphere * radius * 0.25f;
                o.y = Mathf.Abs(o.y) * 0.5f;
                Add(Cell.Smoke, c + o, Vector3.up * Random.Range(0.9f, 1.6f), 1.6f * k, Random.Range(3.5f, 5f) * k, Random.Range(2.6f, 3.6f), new Color(0.55f, 0.52f, 0.5f, 0.75f), drag: 0.6f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-15f, 15f), delay: Random.Range(0.25f, 0.6f), fadeStart: 0.35f);
            }
            if (GroundBelow(pos + Vector3.up, out RaycastHit g, 8f))
            {
                for (int i = 0; i < 16; i++)
                {
                    float ang = i / 16f * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Add(Cell.Smoke, g.point + dir * radius * 0.25f + Vector3.up * 0.25f, dir * Random.Range(6f, 9f) * k + Vector3.up * 0.4f, 0.8f * k, Random.Range(2f, 2.8f) * k, Random.Range(0.9f, 1.4f), new Color(0.78f, 0.7f, 0.58f, 0.8f), drag: 3.2f, rot: Random.Range(0f, 360f), rotVel: Random.Range(-40f, 40f), delay: Random.Range(0.02f, 0.1f), fadeStart: 0.3f);
                }
                Add(Cell.Ring, g.point + g.normal * 0.06f, Vector3.zero, 1f * k, radius * 2.6f, 0.3f, new Color(1f, 1f, 1f, 0.9f), mode: Mode.Surface, fadeStart: 0.3f);
                sprites[spriteCount - 1].normal = g.normal;
                Decal(Cell.Scorch, g.point, g.normal, radius * 1.9f, 22f, new Color(0.1f, 0.08f, 0.08f, 0.85f));
            }
        }

        // ------------------------------------------------------------ luz de destello

        readonly Light[] flashLights = new Light[4];
        readonly float[] flashStart = new float[4], flashLife = new float[4], flashPeak = new float[4];
        int flashNext;

        /// <summary>Una luz puntual que ilumina el entorno un instante (explosiones). Cuatro reutilizables.</summary>
        public void FlashLight(Vector3 pos, Color color, float intensity, float range, float life)
        {
            int i = flashNext; flashNext = (flashNext + 1) % flashLights.Length;
            if (flashLights[i] == null)
            {
                var go = new GameObject("Destello");
                go.transform.SetParent(transform, false);
                flashLights[i] = go.AddComponent<Light>();
                flashLights[i].type = LightType.Point;
                flashLights[i].shadows = LightShadows.None;
            }
            var l = flashLights[i];
            l.transform.position = pos;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.enabled = true;
            flashStart[i] = Time.time; flashLife[i] = life; flashPeak[i] = intensity;
        }

        void UpdateFlashLights()
        {
            for (int i = 0; i < flashLights.Length; i++)
            {
                var l = flashLights[i];
                if (l == null || !l.enabled) continue;
                float t = (Time.time - flashStart[i]) / flashLife[i];
                if (t >= 1f) { l.enabled = false; continue; }
                l.intensity = flashPeak[i] * (1f - t) * (1f - t);
            }
        }

        // ------------------------------------------------------------ rodada cian

        // Acentos de menos de medio segundo, usando el atlas ya cargado.
        public void CastAccent(HeroId hero,Vector3 pos, Vector3 f,Vector3 r)
        {
            var up=Vector3.up;
            var hand=pos+up*.7f+f*.32f-r*.31f;
            var ice=new Color(.46f,.91f,1f,.84f);
            var warm=new Color(1f,.70f,.19f,.88f);
            if(hero==HeroId.Medic) { HealBurst(hand,.58f); return; }
            if(hero==HeroId.Shield || hero==HeroId.Armor)
            {
                for(int i=0;i<7;i++)
                {
                    float u=i/3f-1;
                    var p=pos+r*(u*.53f)+up*.25f+f*(.58f-.21f*u*u);
                    Add(Cell.Spark,p,up*2.9f,.058f,.015f,.31f,ice,delay:.05f*Mathf.Abs(u),mode:Mode.Stretch,length:.28f);
                }
            }
            if(hero==HeroId.Recon || hero==HeroId.Launcher)
                Add(Cell.Star4,hand+up*.23f,Vector3.zero,.31f,.025f,.28f,ice,delay:.09f,rotVel:120f);
            if(hero==HeroId.Ghost || hero==HeroId.Trap || hero==HeroId.Volt)
            {
                for(int i=0;i<9;i++)
                {
                    var n=Quaternion.Euler(0,40*i,0)*f;
                    bool jump=hero==HeroId.Ghost;
                    bool low=hero==HeroId.Trap;
                    var a=pos+up*(low?.16f:.62f)+n*(jump?.94f:.21f);
                    var vel=n*(jump?-2.6f:1.95f)+up*(low?.5f:1.45f);
                    var tint=jump ? new Color(.81f,.59f,1,.8f): low ? new Color(1,.47f,.61f,.8f) : warm;
                    Add(Cell.Star4,a,vel,.137f,.024f,.32f,tint,delay:.011f*i,rotVel:170f,additive:true);
                }
            }
        }

        public void RollBurst(Vector3 pos)
        {
            Vector3 c = pos + Vector3.up * 0.5f;
            Add(Cell.CyanBurst, c, Vector3.zero, 0.8f, 2f, 0.2f, Color.white, rot: Random.Range(-14f, 14f), fadeStart: 0.45f);
            Add(Cell.Soft, c, Vector3.zero, 1.2f, 2.6f, 0.22f, new Color(0.3f, 0.95f, 1f, 0.6f), additive: true);
            for (int i = 0; i < 10; i++)
            {
                Vector3 v = (Random.onUnitSphere + Vector3.up * 0.6f).normalized * Random.Range(4f, 9f);
                Add(Cell.Spark, c, v, 0.07f, 0.02f, Random.Range(0.12f, 0.26f), new Color(0.65f, 1f, 1f), drag: 2f, mode: Mode.Stretch, length: 0.6f);
            }
        }

        /// <summary>Arco breve y estela: se mantiene visible la silueta del osito.</summary>
        public void RollBall(Vector3 center, float progress)
        {
            float k = Mathf.Sin(Mathf.PI * Mathf.Clamp01(progress));
            if (k < .01f) return;
            Add(Cell.Soft,center,Vector3.zero,1.7f,1.7f,1f,new Color(.3f,.86f,1,.095f*k),
                additive:true,fadeStart:1f,oneFrame:true);
            Add(Cell.Crescent,center-Vector3.up*.105f,Vector3.zero,1.48f,1.48f,1f,
                new Color(.74f,1f,1f,.53f*k),rot:progress*360f,fadeStart:1f,oneFrame:true);
            if (Time.deltaTime>0f && Random.value<Time.deltaTime*26f)
                Add(Cell.Spark,center-Vector3.up*.4f,Vector3.up*.58f,.075f,.01f,.155f,
                    new Color(.64f,.95f,1f,.8f),mode:Mode.Stretch,length:.22f);
        }

        public void RollHit(Vector3 center)
        {
            Add(Cell.OrangeRing, center, Vector3.zero, 0.6f, 3.4f, 0.36f, Color.white, rot: Random.Range(0f, 360f), fadeStart: 0.45f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(3f, 7f);
                Add(i % 2 == 0 ? Cell.Puff : Cell.InkA, center, v, 0.2f, 0.4f, Random.Range(0.25f, 0.45f), i % 2 == 0 ? Color.white : new Color(0.95f, 0.3f, 0.12f), gravity: 8f, drag: 2f, rot: Random.Range(0f, 360f));
            }
        }

        // ------------------------------------------------------------ flecha de daño

        /// <summary>Flecha dorada en el piso, del lado de quien te dispara y apuntando hacia ti.</summary>
        public void ShowDamageArrow(Transform player, Vector3 attackerPos)
        {
            arrowTarget = player;
            for (int i = 0; i < arrows.Count; i++)
            {
                if (Vector3.SqrMagnitude(arrows[i].from - attackerPos) < 9f)
                {
                    arrows[i] = new Arrow { from = attackerPos, age = 0f };
                    return;
                }
            }
            if (arrows.Count >= 3) arrows.RemoveAt(0);
            arrows.Add(new Arrow { from = attackerPos });
        }

        // ------------------------------------------------------------ actualización y malla

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            UpdateFlashLights();
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            UpdateDebris(dt);
            UpdateTracers(dt);
            UpdateArrows(dt);

            Vector3 camRight = cam.transform.right;
            Vector3 camUp = cam.transform.up;
            Vector3 camPos = cam.transform.position;
            int quads = 0;

            int start = (decalHead - decalCount + MaxDecals) % MaxDecals;
            for (int n = 0; n < decalCount; n++)
            {
                int i = (start + n) % MaxDecals;
                ref Sprite d = ref decals[i];
                if (d.life <= 0f) continue;
                d.age += dt;
                if (d.age >= d.life)
                {
                    d.life = 0f;
                    continue;
                }
                AppendSurface(ref quads, ref d, d.pos + d.normal * 0.018f);
            }

            for (int i = spriteCount - 1; i >= 0; i--)
            {
                ref Sprite s = ref sprites[i];
                s.age += s.oneFrame ? 0f : dt;
                if (s.age >= s.life)
                {
                    sprites[i] = sprites[--spriteCount];
                    continue;
                }
                if (s.age < 0f) continue;

                if (s.gravity != 0f) s.vel.y -= s.gravity * dt;
                if (s.drag > 0f) s.vel *= Mathf.Exp(-s.drag * dt);
                s.pos += s.vel * dt;
                s.rot += s.rotVel * dt;

                switch (s.mode)
                {
                    case Mode.Billboard: AppendBillboard(ref quads, ref s, camRight, camUp); break;
                    case Mode.Stretch: AppendStretch(ref quads, ref s, camPos); break;
                    default: AppendSurface(ref quads, ref s, s.pos + s.normal * 0.03f); break;
                }

                if (s.oneFrame)
                {
                    sprites[i] = sprites[--spriteCount];
                }
            }

            AppendArrows(ref quads);

            mesh.Clear(true);
            if (quads == 0) return;
            mesh.SetVertices(verts, 0, quads * 4);
            mesh.SetUVs(0, uvs, 0, quads * 4);
            mesh.SetColors(colors, 0, quads * 4);
            mesh.SetTriangles(tris, 0, quads * 6, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);
        }

        void UpdateDebris(float dt)
        {
            for (int n = 0; n < debrisCount; n++)
            {
                ref Debris d = ref debris[n];
                if (d.mesh == null) continue;
                d.age += dt;
                if (d.age >= d.life)
                {
                    d.mesh = null;
                    continue;
                }

                if (!d.resting)
                {
                    d.vel.y -= 16f * dt;
                    Vector3 move = d.vel * dt;
                    float len = move.magnitude;
                    if (len > 0.0001f && Physics.Raycast(d.pos, move / len, out RaycastHit hit, len + 0.03f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore))
                    {
                        d.pos = hit.point + hit.normal * 0.03f;
                        float impact = d.vel.magnitude;
                        d.vel = Vector3.Reflect(d.vel, hit.normal) * d.restitution;
                        d.spin *= 0.6f;
                        d.bounces++;
                        // v3.7: los casquillos suenan solo al primer golpe y bajito (antes molestaban)
                        // (sin sonido: molestaba)
                        if (d.vel.magnitude < 0.8f && hit.normal.y > 0.6f)
                        {
                            d.resting = true;
                            d.rot = Quaternion.AngleAxis(Random.Range(0f, 360f), hit.normal) * Quaternion.FromToRotation(Vector3.up, Vector3.ProjectOnPlane(Random.onUnitSphere, hit.normal).normalized);
                        }
                    }
                    else
                    {
                        d.pos += move;
                        if (d.pos.y < -8f) d.mesh = null;
                    }
                    d.rot = Quaternion.AngleAxis(d.spin * dt, d.axis) * d.rot;
                }

                if (d.mesh == null) continue;
                Matrix4x4 m = Matrix4x4.TRS(d.pos, d.rot, Vector3.one * d.scale);
                for (int s = 0; s < d.mats.Length; s++)
                    Graphics.DrawMesh(d.mesh, m, d.mats[s], 0, null, s, null, false, false);
            }
        }

        void UpdateTracers(float dt)
        {
            const float Speed = 95f;
            for (int i = tracerCount - 1; i >= 0; i--)
            {
                ref TracerShot t = ref tracers[i];
                float step = Speed * dt;
                t.left -= step;
                if (t.left <= 0f)
                {
                    tracers[i] = tracers[--tracerCount];
                    continue;
                }
                t.pos += t.dir * step;

                var art = MilkArt.I;
                Matrix4x4 m = Matrix4x4.TRS(t.pos, Quaternion.LookRotation(t.dir), Vector3.one * 1.05f);
                if (art.bulletMesh != null)
                    for (int s = 0; s < art.bulletMaterials.Length; s++)
                        Graphics.DrawMesh(art.bulletMesh, m, art.bulletMaterials[s], 0, null, s, null, false, false);

                float tail = Mathf.Min(1.5f, 0.3f + (t.left + step) * 0.05f);
                Add(Cell.Tail, t.pos - t.dir * tail * 0.5f, t.dir * 0.001f, 0.34f, 0.34f, 1f, Color.white, mode: Mode.Stretch, length: tail, fadeStart: 1f, oneFrame: true);
            }
        }

        void UpdateArrows(float dt)
        {
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                Arrow a = arrows[i];
                a.age += dt;
                if (a.age > 2.1f) arrows.RemoveAt(i);
                else arrows[i] = a;
            }
        }

        void AppendArrows(ref int quads)
        {
            if (arrowTarget == null) return;
            foreach (var a in arrows)
            {
                Vector3 to = a.from - arrowTarget.position;
                to.y = 0f;
                if (to.sqrMagnitude < 0.01f) continue;
                to.Normalize();
                float alpha = Mathf.Clamp01((2.1f - a.age) / 0.6f);
                float grow = Mathf.Clamp01(a.age / 0.09f);
                Vector3 c = arrowTarget.position + to * 2.05f + Vector3.up * 0.07f;
                float size = 1.65f * Mathf.Lerp(1.5f, 1f, grow);
                Vector3 forward = -to * size * 0.5f;
                Vector3 right = Vector3.Cross(Vector3.up, -to) * size * 0.5f;
                AppendQuad(ref quads, c - right - forward, c - right + forward, c + right + forward, c + right - forward, Cell.Arrow, new Color(1f, 1f, 1f, alpha), false);
            }
        }

        void AppendBillboard(ref int quads, ref Sprite s, Vector3 right, Vector3 up)
        {
            float t = Mathf.Clamp01(s.age / s.life);
            float size = Mathf.Lerp(s.size0, s.size1, 1f - (1f - t) * (1f - t)) * 0.5f;
            float rad = s.rot * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            Vector3 x = (right * cos + up * sin) * size;
            Vector3 y = (-right * sin + up * cos) * size;
            AppendQuad(ref quads, s.pos - x - y, s.pos - x + y, s.pos + x + y, s.pos + x - y, s.cell, FadeColor(ref s, t), s.additive);
        }

        void AppendStretch(ref int quads, ref Sprite s, Vector3 camPos)
        {
            if (s.vel.sqrMagnitude < 1e-10f) return;
            float t = Mathf.Clamp01(s.age / s.life);
            Vector3 dir = s.vel.normalized;
            Vector3 side = Vector3.Cross(dir, camPos - s.pos).normalized;
            float width = Mathf.Lerp(s.size0, s.size1, t) * 0.5f;
            Vector3 x = side * width;
            Vector3 y = dir * (s.length * 0.5f);
            AppendQuad(ref quads, s.pos - x - y, s.pos - x + y, s.pos + x + y, s.pos + x - y, s.cell, FadeColor(ref s, t), s.additive);
        }

        void AppendSurface(ref int quads, ref Sprite s, Vector3 center)
        {
            float t = Mathf.Clamp01(s.age / s.life);
            float size = Mathf.Lerp(s.size0, s.size1, 1f - (1f - t) * (1f - t)) * 0.5f;
            Vector3 n = s.normal.sqrMagnitude > 0.01f ? s.normal : Vector3.up;
            Vector3 tangent = Mathf.Abs(n.y) > 0.95f ? Vector3.forward : Vector3.up;
            Vector3 f = Vector3.ProjectOnPlane(tangent, n).normalized;
            if (s.rot != 0f) f = Quaternion.AngleAxis(s.rot, n) * f;
            Vector3 r = Vector3.Cross(n, f);
            Vector3 x = r * size;
            Vector3 y = f * size;
            AppendQuad(ref quads, center - x - y, center - x + y, center + x + y, center + x - y, s.cell, FadeColor(ref s, t), s.additive);
        }

        Color FadeColor(ref Sprite s, float t)
        {
            Color c = s.color;
            if (t > s.fadeStart)
            {
                float k = 1f - (t - s.fadeStart) / Mathf.Max(0.001f, 1f - s.fadeStart);
                c.a *= k;
            }
            return c;
        }

        void AppendQuad(ref int quads, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Cell cell, Color color, bool additive)
        {
            if (quads >= MaxQuads) return;
            int i = quads * 4;
            verts[i] = a;
            verts[i + 1] = b;
            verts[i + 2] = c;
            verts[i + 3] = d;

            int id = (int)cell;
            const float Cell01 = 1f / Grid;
            const float Inset = 1.5f / 2048f;
            float u0 = (id % Grid) * Cell01 + Inset;
            float u1 = (id % Grid + 1) * Cell01 - Inset;
            float v1 = 1f - (id / Grid) * Cell01 - Inset;
            float v0 = 1f - (id / Grid + 1) * Cell01 + Inset;
            uvs[i] = new Vector2(u0, v0);
            uvs[i + 1] = new Vector2(u0, v1);
            uvs[i + 2] = new Vector2(u1, v1);
            uvs[i + 3] = new Vector2(u1, v0);

            Color rgb = linear ? color.linear : color;
            Color32 v = new Color32(
                (byte)(Mathf.Clamp01(rgb.r * color.a) * 255f),
                (byte)(Mathf.Clamp01(rgb.g * color.a) * 255f),
                (byte)(Mathf.Clamp01(rgb.b * color.a) * 255f),
                additive ? (byte)0 : (byte)(Mathf.Clamp01(color.a) * 255f));
            colors[i] = v;
            colors[i + 1] = v;
            colors[i + 2] = v;
            colors[i + 3] = v;
            quads++;
        }
    }
}
