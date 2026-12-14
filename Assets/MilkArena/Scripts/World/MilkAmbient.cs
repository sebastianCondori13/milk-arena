using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MilkArena
{
    /// <summary>
    /// Mapa con vida (13 nov): nubes de pocos polígonos que pasan despacio por encima del mapa,
    /// vacas que respiran y miran a los lados, y árboles que se mecen con el viento.
    /// Se agrega solo a cada mapa al cargarse; no toca la luz horneada (nada de esto es estático por lotes).
    /// </summary>
    public class MilkAmbient : MonoBehaviour
    {
        struct Swayer
        {
            public Transform t;
            public Vector3 scale;
            public Quaternion rot;
            public float phase;
            public bool cow;
        }

        struct Cloud
        {
            public Transform t;
            public float angle, radius, height, speed, bob;
        }

        readonly List<Swayer> swayers = new List<Swayer>();
        readonly List<Cloud> clouds = new List<Cloud>();
        Vector3 center;
        static Mesh puffMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var map = root.GetComponentInChildren<MapInfo>();
                if (map == null || map.GetComponent<MilkAmbient>() != null) continue;
                map.gameObject.AddComponent<MilkAmbient>().Setup(map, scene.name.Contains("Escolta"));
            }
        }

        void Setup(MapInfo map, bool night)
        {
            center = map.center;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                bool cow = t.name == "Cow";
                if (!cow && t.name != "Tree") continue;
                swayers.Add(new Swayer { t = t, scale = t.localScale, rot = t.localRotation, phase = Random.Range(0f, 100f), cow = cow });
            }
            BuildClouds(night);
        }

        void BuildClouds(bool night)
        {
            if (puffMesh == null) puffMesh = BuildPuff();
            var shader = Shader.Find("MilkArena/Toon");
            if (shader == null) return;
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", night ? new Color(0.38f, 0.41f, 0.58f) : new Color(1f, 1f, 1f));
            mat.SetFloat("_Rim", night ? 0.1f : 0.2f);
            mat.SetFloat("_Wrap", 1f);
            // Aclara la parte de abajo para que se vean como nubes esponjosas y no como rocas
            mat.SetColor("_FlashColor", night ? new Color(0.55f, 0.6f, 0.8f) : new Color(1f, 1f, 1f));
            mat.SetFloat("_Flash", night ? 0.3f : 0.55f);

            int count = night ? 5 : 8;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Nube");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = puffMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                float s = Random.Range(3.2f, 5.5f);
                go.transform.localScale = new Vector3(s * Random.Range(1.3f, 1.9f), s * 0.7f, s);
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                clouds.Add(new Cloud
                {
                    t = go.transform,
                    angle = i * (360f / count) + Random.Range(-15f, 15f),
                    radius = Random.Range(62f, 100f),
                    height = Random.Range(32f, 46f),
                    speed = Random.Range(0.9f, 1.6f),
                    bob = Random.Range(0f, 10f),
                });
            }
        }

        void Update()
        {
            float time = Time.time;
            for (int i = 0; i < swayers.Count; i++)
            {
                var s = swayers[i];
                if (s.t == null) continue;
                float p = time + s.phase;
                if (s.cow)
                {
                    // Respira y de vez en cuando gira un poquito la cabeza (todo el cuerpo, es una sola pieza)
                    float breathe = 1f + Mathf.Sin(p * 2.1f) * 0.018f;
                    float look = Mathf.Sin(p * 0.23f) * Mathf.Sin(p * 0.11f) * 7f;
                    s.t.localScale = new Vector3(s.scale.x, s.scale.y * breathe, s.scale.z);
                    s.t.localRotation = s.rot * Quaternion.Euler(0f, look, 0f);
                }
                else
                {
                    // El viento mece los árboles desde la base
                    float wind = Mathf.Sin(p * 1.1f + s.t.position.x * 0.2f) * 0.9f + Mathf.Sin(p * 2.7f) * 0.25f;
                    s.t.localRotation = s.rot * Quaternion.Euler(wind, 0f, wind * 0.6f);
                }
            }

            for (int i = 0; i < clouds.Count; i++)
            {
                var c = clouds[i];
                c.angle += c.speed / c.radius * Mathf.Rad2Deg * Time.deltaTime;
                clouds[i] = c;
                float a = c.angle * Mathf.Deg2Rad;
                c.t.position = center + new Vector3(Mathf.Cos(a) * c.radius, c.height + Mathf.Sin(time * 0.3f + c.bob) * 0.6f, Mathf.Sin(a) * c.radius);
            }
        }

        /// <summary>Nube de pocos polígonos: varias bolitas de 20 caras pegadas, con caras planas.</summary>
        static Mesh BuildPuff()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var rng = new System.Random(5);
            var balls = new[]
            {
                (new Vector3(0f, 0f, 0f), 1f), (new Vector3(0.9f, -0.1f, 0.2f), 0.75f), (new Vector3(-0.9f, -0.15f, -0.1f), 0.7f),
                (new Vector3(0.3f, 0.35f, -0.3f), 0.7f), (new Vector3(-0.35f, 0.2f, 0.45f), 0.6f), (new Vector3(1.5f, -0.3f, -0.2f), 0.45f),
            };
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] ico =
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            foreach (var (offset, radius) in balls)
            {
                var spin = Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, 0f);
                for (int f = 0; f < faces.Length; f += 3)
                {
                    Vector3 a = Corner(ico[faces[f]]), b = Corner(ico[faces[f + 1]]), c = Corner(ico[faces[f + 2]]);
                    // Que cada cara mire hacia afuera (si no, el shader la descarta y la nube sale hueca)
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - offset) < 0f) (b, c) = (c, b);
                    foreach (var v in new[] { a, b, c })
                    {
                        verts.Add(v);
                        tris.Add(verts.Count - 1);
                    }
                }

                Vector3 Corner(Vector3 p)
                {
                    Vector3 v = spin * p.normalized * radius;
                    v.y *= 0.8f;
                    return offset + v;
                }
            }
            var mesh = new Mesh { name = "Nube" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
