using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace MilkArena.EditorTools
{
    /// <summary>
    /// v3.7: el osito nuevo de Rodin, con esqueleto y animaciones (rifle quieto, caminar, disparar, recargar,
    /// saltar, rodar, lanzar, morir, pistola quieta y caminando). Lo importa, arma su Animator y lo cuelga del prefab.
    /// </summary>
    public static class MilkBear
    {
        public const string FbxPath = "Assets/MilkArena/Art/Models/Osito/Osito.fbx";
        const string ControllerPath = "Assets/MilkArena/Art/Anim/Osito.controller";

        /// <summary>Alto del osito en el juego (hasta la punta de las orejas). El viejo medía 1.12 hasta la coronilla.</summary>
        public const float Height = 1.30f;

        // v3.7b: segundo esqueleto de Rodin con animaciones mejores. Saltar ya no es "saltar un obstáculo" (se veía raro
        // en el trampolín): es el salto en el lugar apuntando, recortado a la parte en el aire. Atrás y de lado son nuevas.
        static readonly Dictionary<string, (string name, bool loop)> Clips = new Dictionary<string, (string, bool)>
        {
            { "human_000107", ("Quieto", true) },
            { "human_000111", ("Caminar", true) },
            { "human_000099", ("PistolaQuieto", true) },
            { "human_000186", ("PistolaCaminar", true) },
            { "human_000100", ("Saltar", false) },
            { "human_000116", ("Rodar", false) },
            { "human_000115", ("Morir", false) },
            { "human_000064", ("Lanzar", false) },
            { "human_000044", ("Atras", true) },
            { "human_000077", ("Lado", true) },
        };

        /// <summary>Recortes (cuadros) de clips largos: del salto solo la parte en el aire.</summary>
        static readonly Dictionary<string, (float first, float last)> Crops = new Dictionary<string, (float, float)>
        {
            { "Saltar", (22f, 40f) },
        };

        public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) != null;

        public static void Configure()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (imp == null) return;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            var defaults = imp.defaultClipAnimations;
            var clips = new List<ModelImporterClipAnimation>();
            foreach (var c in defaults)
            {
                var key = Clips.Keys.FirstOrDefault(k => c.takeName.EndsWith(k));
                if (key == null) continue;
                c.name = Clips[key].name;
                c.loopTime = Clips[key].loop;
                c.loopPose = Clips[key].loop;
                c.lockRootPositionXZ = true;
                c.lockRootHeightY = false;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.lockRootRotation = true;
                if (Crops.TryGetValue(c.name, out var crop)) { c.firstFrame = crop.first; c.lastFrame = crop.last; }
                clips.Add(c);
            }
            imp.clipAnimations = clips.ToArray();
            imp.SaveAndReimport();
        }

        static AnimationClip Clip(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);

        /// <summary>
        /// Capa base: quieto/caminar (rifle o pistola) según Speed, en el aire, rodada y muerte.
        /// Los brazos los pone ChibiRig con IK sobre el arma, así que las animaciones de brazos solo dan el balanceo.
        /// </summary>
        static AnimatorController cached;
        public static AnimatorController Controller() => cached != null ? cached : (cached = BuildController());

        public static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("WalkRate", AnimatorControllerParameterType.Float);
            ac.AddParameter("Pistol", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Rolling", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var ps = ac.parameters;
            foreach (var p in ps) { if (p.name == "Grounded") p.defaultBool = true; if (p.name == "WalkRate") p.defaultFloat = 1f; }
            ac.parameters = ps;

            var sm = ac.layers[0].stateMachine;

            BlendTree Tree(string name, string idle, string walk)
            {
                // Speed va de -1 (retrocediendo) a 1 (avanzando o de costado); 0 quieto
                var t = new BlendTree { name = name, blendParameter = "Speed", useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(t, ac);
                t.AddChild(Clip("Atras"), -1f);
                t.AddChild(Clip(idle), 0f);
                t.AddChild(Clip(walk), 1f);
                return t;
            }

            var rifle = sm.AddState("Rifle");
            rifle.motion = Tree("Rifle", "Quieto", "Caminar");
            rifle.speedParameterActive = true;
            rifle.speedParameter = "WalkRate";
            var pistol = sm.AddState("Pistola");
            pistol.motion = Tree("Pistola", "PistolaQuieto", "PistolaCaminar");
            pistol.speedParameterActive = true;
            pistol.speedParameter = "WalkRate";
            var air = sm.AddState("Aire");
            air.motion = Clip("Saltar");
            air.speed = 0.8f;
            var roll = sm.AddState("Rodar");
            roll.motion = Clip("Rodar");
            roll.speed = 1.5f;
            var dead = sm.AddState("Muerto");
            dead.motion = Clip("Morir");
            sm.defaultState = rifle;

            AnimatorStateTransition T(AnimatorState from, AnimatorState to, float dur)
            {
                var tr = from.AddTransition(to);
                tr.hasExitTime = false;
                tr.duration = dur;
                return tr;
            }
            T(rifle, pistol, 0.15f).AddCondition(AnimatorConditionMode.If, 0, "Pistol");
            T(pistol, rifle, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0, "Pistol");
            foreach (var ground in new[] { rifle, pistol })
            {
                var up = T(ground, air, 0.08f); up.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                var r = T(ground, roll, 0.05f); r.AddCondition(AnimatorConditionMode.If, 0, "Rolling");
            }
            var land = T(air, rifle, 0.1f); land.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); land.AddCondition(AnimatorConditionMode.IfNot, 0, "Pistol");
            var landP = T(air, pistol, 0.1f); landP.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); landP.AddCondition(AnimatorConditionMode.If, 0, "Pistol");
            var rollAir = T(air, roll, 0.05f); rollAir.AddCondition(AnimatorConditionMode.If, 0, "Rolling");
            var endRoll = T(roll, rifle, 0.12f); endRoll.AddCondition(AnimatorConditionMode.IfNot, 0, "Rolling");
            var die = sm.AddAnyStateTransition(dead);
            die.hasExitTime = false; die.duration = 0.1f; die.canTransitionToSelf = false;
            die.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            var live = T(dead, rifle, 0.05f); live.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            EditorUtility.SetDirty(ac);
            return ac;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }

        /// <summary>Cuelga el osito animado del modelo y conecta sus huesos a ChibiRig. Devuelve el renderer.</summary>
        public static SkinnedMeshRenderer Attach(ChibiRig rig, Transform model, Material skin, AnimatorController controller)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            // Caja "Osito" (la mueve ChibiRig: rebote, inclinación, aplastado) y adentro el modelo con su esqueleto
            var holder = new GameObject("Osito").transform;
            holder.gameObject.layer = model.gameObject.layer;
            holder.SetParent(model, false);
            var bear = (GameObject)Object.Instantiate(fbx);
            bear.name = "Esqueleto";
            bear.transform.SetParent(holder, false);
            foreach (var t in bear.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = model.gameObject.layer;

            var smr = bear.GetComponentInChildren<SkinnedMeshRenderer>(true);
            smr.sharedMaterial = skin;
            smr.shadowCastingMode = ShadowCastingMode.On;
            smr.updateWhenOffscreen = false;

            // Medir en la pose "Quieto" de verdad (la pose guardada del FBX está corrida): alto y apoyo de los pies
            Clip("Quieto").SampleAnimation(bear, 0f);
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var toHolder = holder.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            float lo = float.MaxValue, hi = float.MinValue; Vector3 sum = Vector3.zero;
            foreach (var v in baked.vertices) { var p = toHolder.MultiplyPoint3x4(v); lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y); sum += p; }
            Vector3 center = sum / Mathf.Max(1, baked.vertexCount);
            // Piel sin orejas, para cuando lleva casco (las orejitas del casco hacen de orejas)
            {
                var pos = baked.vertices;
                float earCut = hi - (hi - lo) * 0.13f, earSide = (hi - lo) * 0.07f;
                var drop = new bool[pos.Length];
                for (int i = 0; i < pos.Length; i++)
                {
                    var p = toHolder.MultiplyPoint3x4(pos[i]);
                    drop[i] = p.y > earCut && Mathf.Abs(p.x - center.x) > earSide;
                }
                rig.bearFull = smr.sharedMesh;
                rig.bearEarless = SaveMesh(WithoutTriangles(smr.sharedMesh, drop), "Assets/MilkArena/Art/Models/Osito/Osito_sin_orejas.asset");
                rig.bearSkin = smr;
            }
            Object.DestroyImmediate(baked);
            float k = (hi - lo) > 1e-4f ? Height / (hi - lo) : 1f;
            bear.transform.localScale *= k;
            bear.transform.localPosition = new Vector3(-center.x * k, -lo * k, -center.z * k);
            Debug.Log($"Osito: alto {hi - lo:0.000} -> escala {k:0.000}, pies en {lo:0.000}");
            smr.localBounds = new Bounds(smr.localBounds.center, smr.localBounds.size * 1.6f);

            var anim = bear.GetComponent<Animator>() ?? bear.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            anim.updateMode = AnimatorUpdateMode.Normal;

            var root = bear.transform;
            rig.bear = anim;
            rig.bearRoot = holder;
            rig.boneHips = FindDeep(root, "Hips");
            rig.boneSpine = FindDeep(root, "Spine2");
            rig.boneHead = FindDeep(root, "Head");
            rig.boneArmL = FindDeep(root, "LeftArm");
            rig.boneForeL = FindDeep(root, "LeftForeArm");
            rig.boneHandL = FindDeep(root, "LeftHand");
            rig.boneArmR = FindDeep(root, "RightArm");
            rig.boneForeR = FindDeep(root, "RightForeArm");
            rig.boneHandR = FindDeep(root, "RightHand");

            // Anclas para la ropa y el casco: hijas del hueso, alineadas con el modelo en pose de descanso,
            // así lo que se armó en coordenadas del osito queda en su lugar y sigue a la cabeza y al pecho.
            rig.headAnchor = Anchor(smr, rig.boneHead, model, "Ancla cabeza");
            rig.chestAnchor = Anchor(smr, rig.boneSpine, model, "Ancla pecho");
            return smr;
        }

        /// <summary>Copia de la malla sin los triángulos que tocan algún vértice marcado (mismos vértices, huesos y UV).</summary>
        static Mesh WithoutTriangles(Mesh src, bool[] drop)
        {
            var m = Object.Instantiate(src);
            m.name = src.name + "_recortada";
            for (int sub = 0; sub < m.subMeshCount; sub++)
            {
                var tris = m.GetTriangles(sub);
                var keep = new List<int>(tris.Length);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    if (drop[tris[t]] || drop[tris[t + 1]] || drop[tris[t + 2]]) continue;
                    keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]);
                }
                m.SetTriangles(keep, sub);
            }
            return m;
        }

        /// <summary>Mallas ya guardadas en esta sesión del Editor: el jugador, los bots y el menú comparten la misma (si se
        /// borrara y rehiciera en cada prefab, los anteriores quedaban apuntando a nada).</summary>
        static readonly Dictionary<string, Mesh> saved = new Dictionary<string, Mesh>();

        static Mesh SaveMesh(Mesh m, string path)
        {
            if (saved.TryGetValue(path, out var done) && done != null) { Object.DestroyImmediate(m); return done; }
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return saved[path] = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        // ------------------------------------------------------------ cascos v3.7 (estilo banner)

        public const string HelmetDir = "Assets/MilkArena/Art/Models/Cascos";

        /// <summary>Casco nuevo de Rodin para ese héroe, colgado del ancla de la cabeza, a la medida del osito. Null si aún no hay.</summary>
        public static GameObject Helmet(string hero, Transform headAnchor)
        {
            string fbxPath = $"{HelmetDir}/{hero}.fbx";
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return null;
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
            if (imp.animationType != ModelImporterAnimationType.None || imp.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                imp.animationType = ModelImporterAnimationType.None;
                imp.importAnimation = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
                fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            }
            string matPath = $"{HelmetDir}/{hero}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("MilkArena/Toon")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{HelmetDir}/{hero}.png"));
            mat.SetFloat("_Rim", 0.18f);
            EditorUtility.SetDirty(mat);

            var holder = new GameObject("Casco " + hero);
            holder.layer = headAnchor.gameObject.layer;
            holder.transform.SetParent(headAnchor, false);
            // Casco > Ajuste (escala y lugar) > Nivel (ala derecha, un poquito hacia atrás) > modelo
            var fit = new GameObject("Ajuste").transform;
            fit.gameObject.layer = holder.layer;
            fit.SetParent(holder.transform, false);
            var level = new GameObject("Nivel").transform;
            level.gameObject.layer = holder.layer;
            level.SetParent(fit, false);
            var inst = (GameObject)Object.Instantiate(fbx);
            inst.transform.SetParent(level, false);
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = holder.layer;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            var mf = inst.GetComponentInChildren<MeshFilter>(true);
            var src = mf.sharedMesh;
            var toHolder = holder.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var v = src.vertices;
            var p = new Vector3[v.Length];
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < v.Length; i++) { p[i] = toHolder.MultiplyPoint3x4(v[i]); mid += p[i]; }
            mid /= Mathf.Max(1, v.Length);

            // El ala: la parte más ancha en cada dirección (el ala es ovalada). Se ajusta un plano a sus vértices,
            // porque el casco de Rodin puede venir inclinado (más bajo atrás).
            const int Sectors = 32;
            var sectorMax = new float[Sectors];
            int Sector(Vector3 q) => Mathf.Clamp((int)((Mathf.Atan2(q.z - mid.z, q.x - mid.x) / (2f * Mathf.PI) + 0.5f) * Sectors), 0, Sectors - 1);
            float Rad(Vector3 q) => new Vector2(q.x - mid.x, q.z - mid.z).magnitude;
            foreach (var q in p) { int k0 = Sector(q); sectorMax[k0] = Mathf.Max(sectorMax[k0], Rad(q)); }
            float maxR = sectorMax.Max();
            double sxx = 0, sxz = 0, szz = 0, sx = 0, sz = 0, n = 0, sy = 0, sxy = 0, szy = 0;
            foreach (var q in p)
            {
                if (Rad(q) < sectorMax[Sector(q)] * 0.94f) continue;
                sxx += q.x * q.x; sxz += q.x * q.z; szz += q.z * q.z; sx += q.x; sz += q.z; n++;
                sy += q.y; sxy += q.x * q.y; szy += q.z * q.y;
            }
            var M = new Matrix4x4();
            M.SetRow(0, new Vector4((float)sxx, (float)sxz, (float)sx, 0));
            M.SetRow(1, new Vector4((float)sxz, (float)szz, (float)sz, 0));
            M.SetRow(2, new Vector4((float)sx, (float)sz, (float)n, 0));
            M.SetRow(3, new Vector4(0, 0, 0, 1));
            Vector4 abc = M.inverse * new Vector4((float)sxy, (float)szy, (float)sy, 0);
            float Plane(Vector3 q) => abc.x * q.x + abc.y * q.z + abc.z;
            Vector3 brimC = new Vector3((float)(sx / n), 0f, (float)(sz / n));
            brimC.y = Plane(brimC);

            // Sin correas: fuera todo lo que cuelga por debajo del ala (quedaban en el aire o metidas en la cara)
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var q in p) { lo = Mathf.Min(lo, q.y); hi = Mathf.Max(hi, q.y); }
            float margin = (hi - lo) * 0.035f;
            var drop = new bool[p.Length];
            // Las correas cuelgan por dentro del ala; lo que está debajo del ala pero en su borde es la cúpula y se queda
            for (int i = 0; i < p.Length; i++)
                drop[i] = p[i].y < Plane(p[i]) - margin && Rad(p[i]) < sectorMax[Sector(p[i])] * 0.9f
                          || p[i].y < Plane(p[i]) - margin * 2f;
            mf.sharedMesh = SaveMesh(WithoutTriangles(src, drop), $"{HelmetDir}/{hero}_limpio.asset");

            // Ala derecha y un poquito levantada adelante, para que no tape los ojos
            Vector3 normal = new Vector3(-abc.x, 1f, -abc.y).normalized;
            Quaternion flat = Quaternion.FromToRotation(normal, Vector3.up);
            // De frente: las dos orejitas de arriba marcan la línea izquierda-derecha (los cascos que Rodin hace desde
            // texto vienen girados al azar). Se gira lo mínimo para dejar esa línea de costado.
            float yaw = 0f;
            {
                float topY = float.MinValue;
                for (int i = 0; i < p.Length; i++) if (!drop[i]) topY = Mathf.Max(topY, (flat * (p[i] - brimC)).y);
                double cxx = 0, cxz = 0, czz = 0, mx = 0, mz = 0; int cnt = 0;
                for (int i = 0; i < p.Length; i++)
                {
                    if (drop[i]) continue;
                    var q = flat * (p[i] - brimC);
                    if (q.y < topY * 0.72f) continue;
                    mx += q.x; mz += q.z; cnt++;
                }
                if (cnt > 10)
                {
                    mx /= cnt; mz /= cnt;
                    for (int i = 0; i < p.Length; i++)
                    {
                        if (drop[i]) continue;
                        var q = flat * (p[i] - brimC);
                        if (q.y < topY * 0.72f) continue;
                        double dx = q.x - mx, dz = q.z - mz;
                        cxx += dx * dx; cxz += dx * dz; czz += dz * dz;
                    }
                    // Eje principal de la nube de arriba (las dos orejas separadas)
                    float theta = 0.5f * Mathf.Atan2((float)(2 * cxz), (float)(cxx - czz)) * Mathf.Rad2Deg;
                    float spread = (float)((cxx + czz) / cnt);
                    if (spread > 1e-8f) yaw = Mathf.DeltaAngle(0f, theta);
                    if (yaw > 90f) yaw -= 180f; else if (yaw < -90f) yaw += 180f;
                    // Solo si está claramente de costado; con poco giro manda el modelo (gotas o adornos arriba engañan)
                    if (Mathf.Abs(yaw) < 45f) yaw = 0f;
                }
            }
            Quaternion tilt = Quaternion.Euler(-HelmetPitch, 0f, 0f) * Quaternion.Euler(0f, yaw + HelmetYawFix(hero), 0f) * flat;
            level.localRotation = tilt;
            inst.transform.localPosition -= brimC;

            // Medida del ala ya derecha: ancho y fondo, para calzarla justo alrededor de la cabeza del osito
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, top = float.MinValue;
            for (int i = 0; i < p.Length; i++)
            {
                if (drop[i]) continue;
                var q = tilt * (p[i] - brimC);
                top = Mathf.Max(top, q.y);
                if (q.y > (hi - lo) * 0.12f) continue;
                x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.z); z1 = Mathf.Max(z1, q.z);
            }
            float kx = HelmetWidth / Mathf.Max(1e-4f, x1 - x0), kz = HelmetDepth / Mathf.Max(1e-4f, z1 - z0);
            float k = (kx + kz) * 0.5f;
            kx = Mathf.Clamp(kx, k * 0.85f, k * 1.15f);
            kz = Mathf.Clamp(kz, k * 0.85f, k * 1.15f);
            // Alto: que tape la coronilla, pero sin pasarse (los cascos altos de Rodin quedaban como gorros enormes)
            float need = (HeadTop + 0.05f - HelmetBrimY) / Mathf.Max(1e-4f, top);
            float ky = Mathf.Max(need, Mathf.Min(k, HelmetMaxHeight / Mathf.Max(1e-4f, top)));
            fit.localScale = new Vector3(kx, ky, kz);
            fit.localPosition = new Vector3(-(x0 + x1) * 0.5f * kx, HelmetBrimY, HelmetZ - (z0 + z1) * 0.5f * kz);
            Debug.Log($"Casco {hero}: giro {yaw:0}, ala {x1 - x0:0.000} x {z1 - z0:0.000}, alto {top:0.000}, escala {kx:0.00}/{ky:0.00}/{kz:0.00}");
            return holder;
        }

        /// <summary>Medidas de la cabeza del osito (ancla de la cabeza, osito de 1.30): 0.75 de ancho, 0.62 de fondo, coronilla en 1.21.</summary>
        /// <summary>Si las orejitas no alcanzan para saber dónde está el frente (dibujo atrás), media vuelta a mano.</summary>
        static float HelmetYawFix(string hero) => 0f;

        public static float HelmetWidth = 0.86f, HelmetDepth = 0.76f, HelmetBrimY = 0.93f, HelmetZ = -0.02f, HelmetPitch = 6f, HeadTop = 1.21f, HelmetMaxHeight = 0.5f;

        /// <summary>
        /// Ancla pegada al hueso igual que la piel: se calcula con la pose de enlace del esqueleto (bindpose), así lo que
        /// cuelga de ella sigue a la cara y al pecho aunque la animación gire la cabeza. Las coordenadas del ancla son las
        /// del osito quieto (en las que se midieron ropa y casco), corridas lo que se mueve ese hueso entre enlace y quieto.
        /// </summary>
        static Transform Anchor(SkinnedMeshRenderer smr, Transform bone, Transform model, string name)
        {
            var a = new GameObject(name).transform;
            a.gameObject.layer = model.gameObject.layer;
            a.SetParent(bone, false);
            int idx = System.Array.IndexOf(smr.bones, bone);
            if (idx < 0)
            {
                a.SetPositionAndRotation(model.position, model.rotation);
                return a;
            }
            Matrix4x4 bind = smr.transform.localToWorldMatrix * smr.sharedMesh.bindposes[idx].inverse;
            Vector3 idlePos = model.InverseTransformPoint(bone.position);
            Vector3 bindPos = model.InverseTransformPoint(bind.MultiplyPoint3x4(Vector3.zero));
            Vector3 delta = bindPos - idlePos;
            Matrix4x4 want = model.localToWorldMatrix * Matrix4x4.Translate(delta);
            Matrix4x4 local = bind.inverse * want;
            a.localPosition = local.GetColumn(3);
            a.localRotation = Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
            a.localScale = new Vector3(local.GetColumn(0).magnitude, local.GetColumn(1).magnitude, local.GetColumn(2).magnitude);
            Debug.Log($"{name}: hueso entre enlace y quieto {delta}");
            return a;
        }
    }
}
