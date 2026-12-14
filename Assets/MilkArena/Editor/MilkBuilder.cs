using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

namespace MilkArena.EditorTools
{
    /// <summary>Genera arte, prefabs y la escena de práctica. Se puede repetir sin perder nada fuera de Assets/MilkArena/Generated y la escena.</summary>
    public static class MilkBuilder
    {
        const string Root = "Assets/MilkArena";
        const string Models = Root + "/Art/Models";
        const string Icons = Root + "/Art/Icons";
        const string Hud = Root + "/Art/HUD";
        const string Mats = Root + "/Art/Materials";
        // Arte v2: texturas de los modelos de Rodin (las escribe Tools/blender/rodin_parts.py)
        const string TexV2 = Root + "/Art/Textures/v2";
        const string Gen = Root + "/Art/Generated";
        const string Prefabs = Root + "/Prefabs";
        const string Res = Root + "/Resources";
        public const string MainScenePath = Root + "/Scenes/MilkArena_Main.unity";
        public const string FarmScenePath = Root + "/Scenes/MilkArena_Granja.unity";
        public const string EscortScenePath = Root + "/Scenes/MilkArena_Escolta.unity";
        public const string PumpScenePath = Root + "/Scenes/MilkArena_Lecheria.unity";
        public const string SpaceScenePath = Root + "/Scenes/MilkArena_Luna.unity";
        const string SpaceBackdropPath = Root + "/Art/Backdrop/SpaceBackdrop.png";
        const string FarmBackdropPath = Root + "/Art/Backdrop/FarmBackdrop.png";
        const string NightBackdropPath = Root + "/Art/Backdrop/NightBackdrop.png";
        // Arte v2: La Lechería con su propio cielo (B01 más frío y limpio, mañana fresca)
        const string DairyBackdropPath = Root + "/Art/Backdrop/DairyBackdrop.png";
        const string AtlasPath = Gen + "/FxAtlas.png";
        const string ThumbFolder = Gen + "/Maps";
        static string mapMeshesPath = Gen + "/MapMeshes_Granja.asset";

        // ------------------------------------------------------------ menú

        [MenuItem("Milk Arena/Reconstruir todo", false, 0)]
        public static void BuildAll()
        {
            SetupProject();
            PaintArt();
            BuildAssets();
            BuildPrefabs();
            BuildScenes();
            BakeLighting();
        }

        /// <summary>Verdadero mientras se hornean los mapas uno tras otro.</summary>
        public static bool Baking { get; private set; }
        static readonly Queue<string> bakeQueue = new Queue<string>();

        [MenuItem("Milk Arena/Hornear luz de todos los mapas", false, 19)]
        public static void BakeLighting()
        {
            bakeQueue.Clear();
            bakeQueue.Enqueue(FarmScenePath);
            bakeQueue.Enqueue(EscortScenePath);
            bakeQueue.Enqueue(PumpScenePath);
            Baking = true;
            Debug.Log("[Milk Arena] Horneando la luz de los mapas. Tarda unos minutos.");
            BakeNext();
        }

        static void BakeNext()
        {
            if (bakeQueue.Count == 0)
            {
                RenderThumbnails();
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                Baking = false;
                Debug.Log("[Milk Arena] Luz horneada en todos los mapas. Abre MilkArena_Main y pulsa Play.");
                return;
            }
            string path = bakeQueue.Dequeue();
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            Lightmapping.bakeCompleted += OnBakeCompleted;
            if (!Lightmapping.BakeAsync())
            {
                Lightmapping.bakeCompleted -= OnBakeCompleted;
                Debug.LogError("[Milk Arena] No se pudo hornear " + path);
                EditorApplication.delayCall += BakeNext;
            }
        }

        static void OnBakeCompleted()
        {
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Milk Arena] Mapa horneado: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " (" + LightmapSettings.lightmaps.Length + " lightmaps)");
            EditorApplication.delayCall += BakeNext;
        }

        [MenuItem("Milk Arena/Vincular a Unity Cloud (para jugar con código)", false, 40)]
        public static void OpenCloudLink() => SettingsService.OpenProjectSettings("Project/Services");

        [MenuItem("Milk Arena/Solo escenas", false, 20)]
        public static void BuildSceneOnly() => BuildScenes();

        [MenuItem("Milk Arena/Solo prefabs y escenas", false, 21)]
        public static void BuildPrefabsAndScene()
        {
            BuildPrefabs();
            BuildScenes();
        }

        /// <summary>Ropa v2: mallas de Wear.fbx (Tools/blender/wear_parts.py) con su textura, para MilkWear y el cielo lunar.</summary>
        [MenuItem("Milk Arena/Solo ropa", false, 21)]
        public static void BuildWearOnly()
        {
            var art = AssetDatabase.LoadAssetAtPath<MilkArt>($"{Res}/MilkArt.asset");
            BuildWear(art);
            AssetDatabase.SaveAssets();
        }

        static void BuildWear(MilkArt art)
        {
            string path = $"{Models}/Wear.fbx";
            if (AssetImporter.GetAtPath(path) == null) return;
            ConfigureModel(path);
            var wear = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var names = new List<string>();
            var meshes = new List<Mesh>();
            var mats = new List<Material>();
            foreach (Transform t in wear.transform)
            {
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null) continue;
                var mat = MapMaterials(t.GetComponent<MeshRenderer>(), null)[0];
                if (t.name == "Planeta")
                {
                    art.planetMesh = mf.sharedMesh;
                    art.planetMaterial = mat;
                    continue;
                }
                names.Add(t.name);
                meshes.Add(mf.sharedMesh);
                mats.Add(mat);
            }
            art.wearNames = names.ToArray();
            art.wearMeshes = meshes.ToArray();
            art.wearMaterials = mats.ToArray();
            art.wearIcons = names.Select(n => AssetDatabase.LoadAssetAtPath<Sprite>($"{Icons}/wear/{n}.png")).ToArray();
            EditorUtility.SetDirty(art);
        }

        /// <summary>Solo el personaje y las armas: no toca las escenas, así no se pierde la luz horneada.</summary>
        [MenuItem("Milk Arena/Solo prefabs (sin escenas)", false, 21)]
        public static void BuildPrefabsOnly() => BuildPrefabs();

        [MenuItem("Milk Arena/Solo arte 2D", false, 22)]
        public static void BuildArtOnly()
        {
            PaintArt();
            BuildAssets();
        }

        // ------------------------------------------------------------ proyecto

        public static void SetupProject()
        {
            foreach (var d in new[] { Mats, Gen, Prefabs, Res, Root + "/Scenes", Hud })
                Directory.CreateDirectory(d);
            AssetDatabase.Refresh();

            SetLayer(MilkLayers.Character, "Character");
            SetLayer(MilkLayers.HitboxLayer, "Hitbox");
            Physics.IgnoreLayerCollision(MilkLayers.HitboxLayer, MilkLayers.Character);
            Physics.IgnoreLayerCollision(MilkLayers.HitboxLayer, MilkLayers.World);

            if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
            {
                AssetDatabase.ImportPackage("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage", false);
                AssetDatabase.Refresh();
            }

            ConfigureUrp();
            EnsureAxis("Submit", "return");
            EnsureAxis("Cancel", "escape");
            EnsureAlwaysIncluded("UI/Default");

            PlayerSettings.productName = "Milk Arena";
            PlayerSettings.companyName = "Proyecto entre amigos";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
        }

        static void SetLayer(int index, string name)
        {
            var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = manager.FindProperty("layers");
            var layer = layers.GetArrayElementAtIndex(index);
            if (layer.stringValue == name) return;
            layer.stringValue = name;
            manager.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Sin esto el HUD sale magenta en el .exe, aunque en el Editor se vea bien.</summary>
        static void EnsureAlwaysIncluded(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception("No se encontró el shader " + shaderName);
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var list = settings.FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Los botones del menú de pausa necesitan estos ejes y el proyecto no los traía.</summary>
        static void EnsureAxis(string name, string positive)
        {
            var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset")[0]);
            var axes = manager.FindProperty("m_Axes");
            for (int i = 0; i < axes.arraySize; i++)
                if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == name) return;
            axes.arraySize++;
            var a = axes.GetArrayElementAtIndex(axes.arraySize - 1);
            a.FindPropertyRelative("m_Name").stringValue = name;
            a.FindPropertyRelative("descriptiveName").stringValue = "";
            a.FindPropertyRelative("descriptiveNegativeName").stringValue = "";
            a.FindPropertyRelative("negativeButton").stringValue = "";
            a.FindPropertyRelative("positiveButton").stringValue = positive;
            a.FindPropertyRelative("altNegativeButton").stringValue = "";
            a.FindPropertyRelative("altPositiveButton").stringValue = "";
            a.FindPropertyRelative("gravity").floatValue = 1000f;
            a.FindPropertyRelative("dead").floatValue = 0.001f;
            a.FindPropertyRelative("sensitivity").floatValue = 1000f;
            a.FindPropertyRelative("snap").boolValue = false;
            a.FindPropertyRelative("invert").boolValue = false;
            a.FindPropertyRelative("type").intValue = 0;
            a.FindPropertyRelative("axis").intValue = 0;
            a.FindPropertyRelative("joyNum").intValue = 0;
            manager.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureUrp()
        {
            var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return;
            var so = new SerializedObject(asset);
            void SetInt(string p, int v) { var q = so.FindProperty(p); if (q != null) q.intValue = v; }
            void SetBool(string p, bool v) { var q = so.FindProperty(p); if (q != null) q.boolValue = v; }
            void SetFloat(string p, float v) { var q = so.FindProperty(p); if (q != null) q.floatValue = v; }
            SetInt("m_MSAA", 4);
            SetBool("m_SupportsHDR", false);
            SetBool("m_MainLightShadowsSupported", false);
            SetBool("m_AdditionalLightShadowsSupported", false);
            SetFloat("m_RenderScale", 1f);
            SetBool("m_UseSRPBatcher", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        // ------------------------------------------------------------ arte 2D

        public static void PaintArt()
        {
            Directory.CreateDirectory(Gen);
            Directory.CreateDirectory(Hud);
            MilkPainter.PaintFxAtlas(AtlasPath);
            MilkPainter.PaintHud(Hud);
            Color iconEdge = new Color32(0x2A, 0x1C, 0x1A, 255);
            foreach (var n in new[] { "icon_rifle", "icon_revolver", "icon_bullet", "icon_shotgun", "icon_m4", "icon_smg", "icon_sniper", "icon_mg", "icon_licuadora", "icon_trabuco", "icon_galletera", "icon_catalejo", "icon_gotero", "icon_chispa", "icon_mantequera", "icon_cucharon" })
                if (File.Exists($"{Icons}/{n}.png"))
                MilkPainter.OutlineIcon($"{Icons}/{n}.png", $"{Hud}/{n}_o.png", n == "icon_bullet" ? 4 : 5, iconEdge);
            AssetDatabase.Refresh();

            var ti = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.mipMapBias = -0.3f;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;
            ti.SaveAndReimport();

            foreach (string file in Directory.GetFiles(Hud, "*.png").Concat(Directory.GetFiles(Icons, "*.png")))
            {
                string path = file.Replace('\\', '/');
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                // Con mipmaps los íconos se encogen sin bordes dentados
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.maxTextureSize = 2048;
                if (path.EndsWith("panel.png"))
                {
                    var settings = new TextureImporterSettings();
                    imp.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    imp.SetTextureSettings(settings);
                    imp.spriteBorder = new Vector4(24f, 24f, 24f, 24f);
                }
                imp.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------ materiales y fuentes

        static Material Toon(string hex, bool world = false)
        {
            string path = $"{Mats}/{(world ? "w" : "t")}_{hex}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("MilkArena/Toon"));
                AssetDatabase.CreateAsset(m, path);
            }
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            m.SetColor("_BaseColor", c);
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Arte v2: material Toon con la textura de un modelo de Rodin (armas, vaca, caja, muro...).</summary>
        static Material TexturedToon(string name)
        {
            string path = $"{Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("MilkArena/Toon"));
                AssetDatabase.CreateAsset(m, path);
            }
            // El revólver de acero inoxidable se veía casi blanco con la luz del juego
            m.SetColor("_BaseColor", name == "tex_revolver" ? new Color(0.62f, 0.64f, 0.68f) : Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexV2}/{name}.png"));
            m.SetFloat("_Rim", 0.18f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Material de mapa con manchas suaves hechas en el shader (hojas, tierra, nieve).</summary>
        static Material ToonPattern(string hex, float pattern, float scale)
        {
            string path = $"{Mats}/w_{hex}_p{Mathf.RoundToInt(pattern * 100)}_{Mathf.RoundToInt(scale * 100)}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("MilkArena/Toon"));
                AssetDatabase.CreateAsset(m, path);
            }
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Pattern", pattern);
            m.SetFloat("_PatternScale", scale);
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Cada color de piso o seto con su textura; lo demás, liso.</summary>
        static Material WorldMaterial(string hex)
        {
            switch (hex)
            {
                case Hedge:
                case HedgeDark: return ToonPattern(hex, 0.16f, 1.5f);
                case Snow: return ToonPattern(hex, 0.035f, 0.3f);
                case Dirt: return ToonPattern(hex, 0.09f, 0.55f);
                case Meadow: return ToonPattern(hex, 0.08f, 0.14f);
                case FloorCream: return ToonPattern(hex, 0.04f, 0.35f);
                case FloorChoco: return ToonPattern(hex, 0.07f, 0.45f);
                case FloorLow: return ToonPattern(hex, 0.06f, 0.4f);
                case RoofTop: return ToonPattern(hex, 0.05f, 0.4f);
                case MoonDust: return ToonPattern(hex, 0.09f, 0.22f);
                case MoonFloor: return ToonPattern(hex, 0.05f, 0.35f);
                default: return Toon(hex);
            }
        }

        static Material ShaderMat(string name, string shader)
        {
            string path = $"{Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        static TMP_FontAsset BuildFontAsset()
        {
            string fontPath = Root + "/Art/Fonts/LilitaOne-Regular.ttf";
            string assetPath = Gen + "/LilitaOne SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(fontPath);
            importer.includeFontData = true;
            importer.fontTextureCase = FontTextureCase.Dynamic;
            importer.SaveAndReimport();

            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            var asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = "LilitaOne SDF";
            AssetDatabase.CreateAsset(asset, assetPath);
            asset.atlasTextures[0].name = "LilitaOne Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = "LilitaOne Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.TryAddCharacters("0123456789/:!?+-−mMILKCHOWNabcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZáéíóúñÑ. ");
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static Material OutlineMaterial(TMP_FontAsset font, string name, Color color, float width, float dilate)
        {
            string path = $"{Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(font.material);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = font.material.shader;
            m.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            m.SetFloat(ShaderUtilities.ID_GradientScale, font.atlasPadding + 1);
            m.SetFloat(ShaderUtilities.ID_TextureWidth, font.atlasWidth);
            m.SetFloat(ShaderUtilities.ID_TextureHeight, font.atlasHeight);
            m.EnableKeyword("OUTLINE_ON");
            m.SetColor(ShaderUtilities.ID_OutlineColor, color);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------ modelos

        static void ConfigureModel(string path, bool lightmapUv = false)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.animationType = ModelImporterAnimationType.None;
            imp.importAnimation = false;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importVisibility = false;
            imp.generateSecondaryUV = lightmapUv;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            // Legible: la malla de navegación de los bots se arma en el juego con estos colliders
            imp.isReadable = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.SaveAndReimport();
        }

        static string MaterialHex(string name)
        {
            string n = name.Split(' ')[0];
            return n.StartsWith("c_") ? n.Substring(2) : null;
        }

        // Las ranuras nuevas van al final: los índices viejos no cambian
        static readonly string[] SkinSlots = { "m_skin", "m_foot", "m_helmet", "m_helmet_dark", "m_trim", "m_lens",
            "v2_body", "v2_hero_assault", "v2_hero_medic", "v2_hero_launcher", "v2_hero_shadow", "v2_hero_shield", "v2_hero_bomber", "v2_hero_recon", "v2_hero_air", "v2_hero_invisible", "v2_hero_armor", "v2_hero_volt", "v2_hero_trap",
            "v2_helmet_assault", "v2_helmet_medic", "v2_helmet_launcher", "v2_helmet_shadow", "v2_helmet_shield", "v2_helmet_bomber", "v2_helmet_recon", "v2_helmet_air", "v2_helmet_invisible", "v2_helmet_armor", "v2_helmet_volt", "v2_helmet_trap", "v3_bear" };
        static readonly string[] MilkColors = { "F2EEE0", "F2EEE0", "7DBAB3", "14A09C", "2B2622", "6FD8F5", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF" , "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF" };
        static readonly string[] ChocoColors = { "6F4A30", "553525", "8A5A38", "3E2418", "1F1512", "FFC94A", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF" , "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF", "FFFFFF" , "FFFFFF" };

        static Material TeamMaterial(string team, string slot, string hex)
        {
            string path = $"{Mats}/{team}_{slot}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("MilkArena/Toon"));
                AssetDatabase.CreateAsset(m, path);
            }
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            m.SetColor("_BaseColor", c);
            // Arte v2: las ranuras v2_* llevan la textura de Rodin (la del Choco, recoloreada a cacao y coral)
            if (slot.StartsWith("v2_") || slot.StartsWith("v3_"))
            {
                string tex = $"{TexV2}/{slot}{(team == "choco" ? "_choco" : "")}.png";
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex) ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexV2}/{slot}.png"));
                m.SetFloat("_Rim", 0.22f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material[] MapMaterials(Renderer src, Dictionary<string, Material> slots)
        {
            return src.sharedMaterials.Select(m =>
            {
                string name = m.name.Split(' ')[0];
                if (slots != null && slots.TryGetValue(name, out Material slot)) return slot;
                if (name == "m_can") return Toon("F2EEDC");
                if (name == "m_glass") return ShaderMat("Glass", "MilkArena/Glass");
                if (name.StartsWith("tex_")) return TexturedToon(name);
                string hex = MaterialHex(name);
                return Toon(hex ?? "FF00FF");
            }).ToArray();
        }

        static GameObject Part(GameObject fbx, string name, Transform parent, Dictionary<string, Material> slots = null)
        {
            Transform src = fbx.transform.Find(name);
            if (src == null) throw new System.Exception("Falta la pieza " + name + " en " + fbx.name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = src.localPosition;
            go.transform.localRotation = src.localRotation;
            go.transform.localScale = src.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = MapMaterials(src.GetComponent<MeshRenderer>(), slots);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------ assets

        public static void BuildAssets()
        {
            ConfigureModel($"{Models}/Character.fbx");
            if (MilkBear.Available) MilkBear.Configure();
            ConfigureModel($"{Models}/Weapons.fbx");
            ConfigureModel($"{Models}/Props.fbx", true);

            var weapons = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Weapons.fbx");

            var art = AssetDatabase.LoadAssetAtPath<MilkArt>($"{Res}/MilkArt.asset");
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<MilkArt>();
                AssetDatabase.CreateAsset(art, $"{Res}/MilkArt.asset");
            }
            if (AssetDatabase.LoadAssetAtPath<MilkTuning>($"{Res}/MilkTuning.asset") == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MilkTuning>(), $"{Res}/MilkTuning.asset");

            var fx = ShaderMat("Fx", "MilkArena/Fx");
            fx.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath));
            fx.renderQueue = 3100;
            EditorUtility.SetDirty(fx);
            art.fxMaterial = fx;

            Mesh M(string n) => weapons.transform.Find(n).GetComponent<MeshFilter>().sharedMesh;
            Material[] Ms(string n) => MapMaterials(weapons.transform.Find(n).GetComponent<MeshRenderer>(), null);
            art.casingMesh = M("Casing");
            art.casingMaterials = Ms("Casing");
            art.bulletMesh = M("Bullet");
            art.bulletMaterials = Ms("Bullet");
            art.rifleMagMesh = M("Rifle_Mag");
            art.rifleMagMaterials = Ms("Rifle_Mag");
            art.shellMesh = M("Shell");
            art.shellMaterials = Ms("Shell");

            art.fontBold = BuildFontAsset();
            art.fontPlain = TMP_Settings.defaultFontAsset;
            if (art.fontPlain != null && !art.fontBold.fallbackFontAssetTable.Contains(art.fontPlain))
                art.fontBold.fallbackFontAssetTable.Add(art.fontPlain);
            EditorUtility.SetDirty(art.fontBold);
            art.fontBoldOutline = OutlineMaterial(art.fontBold, "Font Bold Outline", new Color32(0x2A, 0x1C, 0x1A, 255), 0.26f, 0.14f);
            art.fontPlainOutline = OutlineMaterial(art.fontPlain, "Font Plain Outline", new Color32(0x2A, 0x1C, 0x1A, 255), 0.2f, 0.2f);

            Sprite S(string folder, string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/{n}.png");
            art.panel = S(Hud, "panel");
            art.circle = S(Hud, "circle");
            art.ring = S(Hud, "ring");
            art.pinLight = S(Hud, "pin_light");
            art.pinDark = S(Hud, "pin_dark");
            art.canWhite = S(Hud, "can_white");
            art.canBrown = S(Hud, "can_brown");
            art.cartMilk = S(Hud, "cart_milk");
            art.cartChoco = S(Hud, "cart_choco");
            art.messageBar = S(Hud, "message_bar");
            art.line = S(Hud, "line");
            art.jarGlass = S(Hud, "jar_glass");
            art.jarFill = S(Hud, "jar_fill");
            art.faceNormal = S(Hud, "face_normal");
            art.faceHurt = S(Hud, "face_hurt");
            art.faceDead = S(Hud, "face_dead");
            art.door = S(Hud, "door");
            art.skull = S(Hud, "skull");
            art.splatCream = S(Hud, "splat_cream");
            art.splatDark = S(Hud, "splat_dark");
            art.hitX = S(Hud, "hit_x");
            art.classDiamond = S(Hud, "class_diamond");
            art.tagIcon = S(Hud, "tag");
            art.rollIcon = S(Hud, "roll");
            art.iconRifle = S(Hud, "icon_rifle_o");
            art.iconRevolver = S(Hud, "icon_revolver_o");
            art.iconShotgun = S(Hud, "icon_shotgun_o");
            art.iconExtraGuns = new[] { S(Hud, "icon_m4_o"), S(Hud, "icon_smg_o"), S(Hud, "icon_sniper_o"), S(Hud, "icon_mg_o"), S(Hud, "icon_licuadora_o"), S(Hud, "icon_trabuco_o"), S(Hud, "icon_galletera_o"), S(Hud, "icon_catalejo_o") };
            art.iconHeal = S(Hud, "heal");
            art.iconBodyAlly = S(Hud, "body_ally");
            art.iconBodyEnemy = S(Hud, "body_enemy");
            art.iconSnail = S(Icons, "icon_snail");
            art.heroIcons = new[] { S(Icons, "hero_assault"), S(Icons, "hero_medic"), S(Icons, "hero_launcher"), S(Icons, "hero_shadow"), S(Icons, "hero_shield"), S(Icons, "hero_bomber"), S(Icons, "hero_recon"), S(Icons, "hero_air"), S(Icons, "hero_invisible"), S(Icons, "hero_armor"), S(Icons, "hero_volt"), S(Icons, "hero_trap") };
            art.mapThumbs = MilkCatalog.Maps.Select((m, i) => AssetDatabase.LoadAssetAtPath<Sprite>($"{ThumbFolder}/map_{i}.png")).ToArray();
            art.iconGrenade = S(Icons, "icon_grenade");
            art.iconGrenades = new[] { S(Icons, "icon_grenade"), S(Icons, "icon_grenade_smoke"), S(Icons, "icon_grenade_flash"), S(Icons, "icon_grenade_sticky"), S(Icons, "icon_grenade_puddle"), null };
            art.iconSecondaries = new[] { S(Hud, "icon_gotero_o"), S(Hud, "icon_chispa_o"), S(Hud, "icon_mantequera_o"), S(Hud, "icon_cucharon_o") };
            art.iconMortar = S(Icons, "icon_mortar");
            art.iconBullet = S(Hud, "icon_bullet_o");
            art.iconJump = S(Icons, "icon_jump");

            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------ prefabs

        public static void BuildPrefabs()
        {
            var art = AssetDatabase.LoadAssetAtPath<MilkArt>($"{Res}/MilkArt.asset");
            var weapons = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Weapons.fbx");
            var props = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Props.fbx");

            art.milkSkin = SkinSlots.Select((s, i) => TeamMaterial("milk", s, MilkColors[i])).ToArray();
            art.chocoSkin = SkinSlots.Select((s, i) => TeamMaterial("choco", s, ChocoColors[i])).ToArray();
            art.canMilkMaterial = TeamMaterial("milk", "can", "F4F0DF");
            art.canChocoMaterial = TeamMaterial("choco", "can", "5A3226");
            // Arte v2: lechera de Rodin con su textura (la del Choco recoloreada)
            var canTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexV2}/tex_can.png");
            if (canTex != null)
            {
                art.canMilkMaterial.SetColor("_BaseColor", Color.white);
                art.canMilkMaterial.SetTexture("_BaseMap", canTex);
                art.canChocoMaterial.SetColor("_BaseColor", Color.white);
                art.canChocoMaterial.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexV2}/tex_can_choco.png") ?? canTex);
            }
            art.snailMilk = SnailSlots.Select((s, i) => TeamMaterial("milk", s.Substring(2), SnailMilkColors[i])).ToArray();
            art.snailChoco = SnailSlots.Select((s, i) => TeamMaterial("choco", s.Substring(2), SnailChocoColors[i])).ToArray();

            BuildWear(art);

            var grenade = new GameObject("Granada");
            var gp = Part(weapons, "Grenade", grenade.transform);
            gp.transform.localPosition = Vector3.zero;
            // v3.6: cada tipo con su modelo (en el orden de GrenadeKind); GrenadeProjectile muestra el que toca
            foreach (string kind in new[] { "Smoke", "Flash", "Sticky", "Puddle" })
            {
                if (weapons.transform.Find("Grenade_" + kind) == null) continue;
                var k = Part(weapons, "Grenade_" + kind, grenade.transform);
                k.transform.localPosition = Vector3.zero;
                k.SetActive(false);
            }
            art.grenadePrefab = PrefabUtility.SaveAsPrefabAsset(grenade, $"{Prefabs}/Granada.prefab");
            Object.DestroyImmediate(grenade);

            art.playerPrefab = BuildCharacterPrefab("Jugador", art, false);
            art.botPrefab = BuildCharacterPrefab("Muñeco", art, true);

            var can = new GameObject("Lechera");
            can.AddComponent<NetworkObject>();
            var canScript = can.AddComponent<MilkCan>();
            var canMesh = Part(props, "Can", can.transform);
            canMesh.transform.localPosition = Vector3.zero;
            canScript.visual = canMesh.GetComponent<MeshRenderer>();
            if (props.transform.Find("MilkCart") != null)
            {
                // Arte v2: carrito lechero que se ve al llevar la leche
                var cart = Part(props, "MilkCart", can.transform);
                cart.transform.localPosition = Vector3.zero;
                cart.SetActive(false);
                canScript.cartVisual = cart;
            }
            art.canPrefab = PrefabUtility.SaveAsPrefabAsset(can, $"{Prefabs}/Lechera.prefab");
            Object.DestroyImmediate(can);

            art.snailPrefab = BuildSnailPrefab(art, props);

            var match = new GameObject("Partida");
            match.AddComponent<NetworkObject>();
            match.AddComponent<MilkMatch>();
            art.matchPrefab = PrefabUtility.SaveAsPrefabAsset(match, $"{Prefabs}/Partida.prefab");
            Object.DestroyImmediate(match);

            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
        }

        // Milk: cuerpo blanco y concha gris oscura. Choco: cuerpo café oscuro y concha gris clara (fotos del original).
        static readonly string[] SnailSlots = { "m_shell", "m_shell_dark", "m_cargo", "m_snail_body", "m_snail_body_dark" };
        static readonly string[] SnailMilkColors = { "4C5056", "8C9298", "6A6F75", "F6F3EC", "D9D3C7" };
        static readonly string[] SnailChocoColors = { "C9CBCC", "E7E8E9", "A7AAAD", "4A2C24", "3A221B" };

        /// <summary>Caracol de la escolta: cuerpo, concha que se mece y caja de leche encima. Lo mueve el host.</summary>
        static GameObject BuildSnailPrefab(MilkArt art, GameObject props)
        {
            var slots = new Dictionary<string, Material>();
            for (int i = 0; i < SnailSlots.Length; i++) slots[SnailSlots[i]] = art.snailMilk[i];

            var root = new GameObject("Caracol") { layer = MilkLayers.Character };
            root.AddComponent<NetworkObject>().AutoObjectParentSync = false;
            var sync = root.AddComponent<NetworkTransform>();
            sync.SyncRotAngleX = false;
            sync.SyncRotAngleZ = false;
            sync.SyncScaleX = false;
            sync.SyncScaleY = false;
            sync.SyncScaleZ = false;
            sync.Interpolate = true;
            sync.InLocalSpace = false;
            sync.PositionInterpolationType = NetworkTransform.InterpolationTypes.Lerp;
            sync.RotationInterpolationType = NetworkTransform.InterpolationTypes.Lerp;
            sync.PositionMaxInterpolationTime = 0.08f;

            var visual = new GameObject("Modelo").transform;
            visual.SetParent(root.transform, false);
            var body = Part(props, "Snail_Body", visual, slots);
            var shell = Part(props, "Snail_Shell", visual, slots);
            var cargo = Part(props, "Snail_Cargo", shell.transform, slots);
            cargo.transform.localPosition = props.transform.Find("Snail_Cargo").localPosition - props.transform.Find("Snail_Shell").localPosition;

            var combatant = root.AddComponent<Combatant>();
            combatant.objective = true;
            var snail = root.AddComponent<MilkSnail>();
            snail.visual = visual;
            snail.body = body.transform;
            snail.shell = shell.transform;
            snail.cargo = cargo.transform;
            snail.teamRenderers = new Renderer[] { body.GetComponent<MeshRenderer>(), shell.GetComponent<MeshRenderer>(), cargo.GetComponent<MeshRenderer>() };

            // Mide como un metro, como en el original
            AddBoxHitbox(root.transform, combatant, HitZone.Body, new Vector3(0f, 0.17f, 0.02f), new Vector3(0.7f, 0.34f, 1.5f));
            AddHitbox(root.transform, combatant, HitZone.Body, new Vector3(0f, 0.56f, -0.14f), 0.44f, 0f);
            AddHitbox(root.transform, combatant, HitZone.Head, new Vector3(0f, 0.45f, 0.52f), 0.26f, 0f);

            var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/Caracol.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        static void AddBoxHitbox(Transform parent, Combatant owner, HitZone zone, Vector3 center, Vector3 size)
        {
            var go = new GameObject("Golpe caja") { layer = MilkLayers.HitboxLayer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var b = go.AddComponent<BoxCollider>();
            b.size = size;
            b.isTrigger = true;
            var hb = go.AddComponent<Hitbox>();
            hb.owner = owner;
            hb.zone = zone;
        }

        static GameObject BuildCharacterPrefab(string name, MilkArt art, bool bot)
        {
            var character = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Character.fbx");
            var weapons = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Weapons.fbx");
            var slots = new Dictionary<string, Material>();
            for (int i = 0; i < SkinSlots.Length; i++) slots[SkinSlots[i]] = art.milkSkin[i];

            var root = new GameObject(name) { layer = MilkLayers.Character };
            var netObject = root.AddComponent<NetworkObject>();
            netObject.AutoObjectParentSync = false;

            var transformSync = root.AddComponent<NetworkTransform>();
            transformSync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            transformSync.SyncRotAngleX = false;
            transformSync.SyncRotAngleZ = false;
            transformSync.SyncScaleX = false;
            transformSync.SyncScaleY = false;
            transformSync.SyncScaleZ = false;
            transformSync.Interpolate = true;
            transformSync.InLocalSpace = false;
            transformSync.PositionInterpolationType = NetworkTransform.InterpolationTypes.Lerp;
            transformSync.RotationInterpolationType = NetworkTransform.InterpolationTypes.Lerp;
            transformSync.PositionMaxInterpolationTime = 0.08f;
            transformSync.PositionThreshold = 0.002f;
            transformSync.RotAngleThreshold = 0.1f;

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.4f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.72f, 0f);
            cc.stepOffset = 0.36f;
            cc.slopeLimit = 52f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;

            var model = new GameObject("Modelo").transform;
            model.SetParent(root.transform, false);
            var hips = new GameObject("Cadera").transform;
            hips.SetParent(model, false);

            var body = Part(character, "Body", hips, slots);
            var head = Part(character, "Head", hips, slots);
            var helmets = new List<GameObject>();
            // v3.6: un solo osito (leche o chocolate) y un casco por héroe, colgado del cuerpo para que se estire y
            // se aplaste con él. Antes cada héroe era un osito completo de Rodin (brazos de más, la ropa no calzaba).
            string[] heroNames = { "Assault", "Medic", "Launcher", "Shadow", "Shield", "Bomber", "Recon", "Air", "Invisible", "Armor", "Volt", "Trap" };
            bool bear = character.transform.Find("Helmet_Assault") != null;
            bool v2 = bear || character.transform.Find("Hero_Assault") != null;
            if (bear)
            {
                foreach (string hero in heroNames)
                {
                    var src = character.transform.Find("Helmet_" + hero);
                    if (src == null) { helmets.Add(null); continue; }
                    var h = Part(character, "Helmet_" + hero, body.transform, slots);
                    h.transform.localPosition = src.localPosition - character.transform.Find("Body").localPosition;
                    h.SetActive(helmets.Count == 0);
                    helmets.Add(h);
                }
            }
            else if (v2)
            {
                foreach (string hero in heroNames)
                {
                    string piece = "Hero_" + hero;
                    if (character.transform.Find(piece) == null) { helmets.Add(null); continue; }
                    var h = Part(character, piece, body.transform, slots);
                    h.transform.localPosition = character.transform.Find(piece).localPosition - character.transform.Find("Body").localPosition;
                    h.SetActive(helmets.Count == 0);
                    helmets.Add(h);
                }
            }
            else
            {
                // Un casco por héroe; solo se muestra el del héroe elegido
                foreach (string piece in new[] { "Helmet", "Helmet_Medic", "Helmet_Launcher" })
                {
                    var h = Part(character, piece, head.transform, slots);
                    h.transform.localPosition = character.transform.Find(piece).localPosition - character.transform.Find("Head").localPosition;
                    h.SetActive(helmets.Count == 0);
                    helmets.Add(h);
                }
            }
            var footL = Part(character, "Foot_L", model, slots);
            var footR = Part(character, "Foot_R", model, slots);
            var handL = Part(character, "Hand_L", hips, slots);
            var handR = Part(character, "Hand_R", hips, slots);

            var socket = new GameObject("Soporte del arma").transform;
            socket.SetParent(hips, false);

            var rifle = new GameObject("AK").transform;
            rifle.SetParent(socket, false);
            rifle.localScale = Vector3.one * ChibiRig.GunScale;
            Part(weapons, "Rifle_Body", rifle);
            var mag = Part(weapons, "Rifle_Mag", rifle);
            var rifleMuzzle = Marker("Boca", rifle, new Vector3(0f, 0.005f, 0.6f), Quaternion.identity);
            var rifleEject = Marker("Expulsión", rifle, new Vector3(-0.035f, 0.035f, 0.05f), Quaternion.Euler(0f, 180f, 0f));

            var revolver = new GameObject("Revólver").transform;
            revolver.SetParent(socket, false);
            revolver.localScale = Vector3.one * ChibiRig.GunScale;
            Part(weapons, "Revolver_Body", revolver);
            var revMuzzle = Marker("Boca", revolver, new Vector3(0f, 0.052f, 0.33f), Quaternion.identity);
            var revEject = Marker("Expulsión", revolver, new Vector3(-0.03f, 0.05f, 0.02f), Quaternion.Euler(0f, 180f, 0f));

            var shotgun = new GameObject("SB-18").transform;
            shotgun.SetParent(socket, false);
            shotgun.localScale = Vector3.one * ChibiRig.GunScale;
            Part(weapons, "Shotgun_Body", shotgun);
            var pump = Part(weapons, "Shotgun_Pump", shotgun);
            var shotMuzzle = Marker("Boca", shotgun, new Vector3(0f, 0.022f, 0.71f), Quaternion.identity);
            var shotEject = Marker("Expulsión", shotgun, new Vector3(-0.035f, 0.02f, 0.0f), Quaternion.Euler(0f, 180f, 0f));
            shotgun.gameObject.SetActive(false);

            // Armas nuevas de Rodin: cada una con su boca (punta del cañón) y su expulsión
            var extraNames = new[] { ("M4", "M4_Body", 0.60f), ("Batidora", "SMG_Body", 0.47f), ("Largavista", "Sniper_Body", 0.82f), ("Ordeñadora", "MG_Body", 0.74f), ("Licuadora", "Licuadora_Body", 0.50f), ("Trabuco", "Trabuco_Body", 0.66f), ("Galletera", "Galletera_Body", 0.45f), ("Catalejo", "Catalejo_Body", 0.80f) };
            var extraGuns = new Transform[extraNames.Length];
            var extraMuzzles = new Transform[extraNames.Length];
            var extraEjects = new Transform[extraNames.Length];
            for (int i = 0; i < extraNames.Length; i++)
            {
                if (weapons.transform.Find(extraNames[i].Item2) == null) continue;
                var g = new GameObject(extraNames[i].Item1).transform;
                g.SetParent(socket, false);
                g.localScale = Vector3.one * ChibiRig.GunScale;
                Part(weapons, extraNames[i].Item2, g);
                extraMuzzles[i] = Marker("Boca", g, new Vector3(0f, 0.01f, extraNames[i].Item3), Quaternion.identity);
                extraEjects[i] = Marker("Expulsión", g, new Vector3(-0.035f, 0.035f, 0.05f), Quaternion.Euler(0f, 180f, 0f));
                g.gameObject.SetActive(false);
                extraGuns[i] = g;
            }

            // Secundarias con modelo propio (Gotero, Chispa, Mantequera), en el orden de WeaponId desde Gotero
            var secNames = new[] { ("Gotero", "Gotero_Body", 0.34f), ("Chispa", "Chispa_Body", 0.33f), ("Mantequera", "Mantequera_Body", 0.33f) };
            var secGuns = new Transform[secNames.Length];
            var secMuzzles = new Transform[secNames.Length];
            var secEjects = new Transform[secNames.Length];
            for (int i = 0; i < secNames.Length; i++)
            {
                if (weapons.transform.Find(secNames[i].Item2) == null) continue;
                var g = new GameObject(secNames[i].Item1).transform;
                g.SetParent(socket, false);
                g.localScale = Vector3.one * ChibiRig.GunScale;
                Part(weapons, secNames[i].Item2, g);
                secMuzzles[i] = Marker("Boca", g, new Vector3(0f, 0.05f, secNames[i].Item3), Quaternion.identity);
                secEjects[i] = Marker("Expulsión", g, new Vector3(-0.03f, 0.05f, 0.02f), Quaternion.Euler(0f, 180f, 0f));
                g.gameObject.SetActive(false);
                secGuns[i] = g;
            }
            Transform ladle = null;
            if (weapons.transform.Find("Cucharon_Body") != null)
            {
                ladle = new GameObject("Cucharón").transform;
                ladle.SetParent(socket, false);
                Part(weapons, "Cucharon_Body", ladle);
                ladle.gameObject.SetActive(false);
            }

            var mortar = Part(weapons, "Mortar", model);
            mortar.transform.localPosition = new Vector3(-0.7f, 0f, 0.12f);

            var rig = root.AddComponent<ChibiRig>();
            rig.model = model;
            rig.hips = hips;
            rig.body = body.transform;
            rig.head = head.transform;
            rig.footL = footL.transform;
            rig.footR = footR.transform;
            rig.handL = handL.transform;
            rig.handR = handR.transform;
            rig.gunSocket = socket;
            rig.rifle = rifle;
            rig.revolver = revolver;
            rig.rifleMag = mag.transform;
            rig.rifleMuzzle = rifleMuzzle;
            rig.revolverMuzzle = revMuzzle;
            rig.rifleEject = rifleEject;
            rig.revolverEject = revEject;
            rig.mortar = mortar.transform;
            rig.shotgun = shotgun;
            rig.shotgunPump = pump.transform;
            rig.shotgunMuzzle = shotMuzzle;
            rig.shotgunEject = shotEject;
            rig.extraGuns = extraGuns;
            rig.extraMuzzles = extraMuzzles;
            rig.extraEjects = extraEjects;
            rig.secondaryGuns = secGuns;
            rig.secondaryMuzzles = secMuzzles;
            rig.secondaryEjects = secEjects;
            rig.ladle = ladle;
            rig.helmets = helmets.ToArray();
            if (v2)
            {
                // La cara va en el cuerpo: la "cabeza" casi no se inclina y sigue la altura del osito al aplastarse
                rig.headPitchFactor = 0.08f;
                rig.headDropHeight = 1.2f;
                // Osito de 0.84 x 0.79: el arma va delante del pecho en todas las poses (si no, queda dentro del cuerpo)
                rig.idleGunPos = new Vector3(0.1f, 0.44f, 0.58f);
                rig.runGunPos = new Vector3(0.08f, 0.52f, 0.6f);
                rig.aimGunPos = new Vector3(0.2f, 0.58f, 0.58f);
                rig.reloadGunPos = new Vector3(0.52f, 0.5f, 0.28f);
            }

            if (MilkBear.Available)
            {
                // v3.7: osito con esqueleto. Las piezas viejas quedan invisibles (ChibiRig sigue usándolas
                // para calcular el arma y dónde van las manos) y el casco pasa a la cabeza animada.
                foreach (var t in new[] { body.transform, head.transform, footL.transform, footR.transform, handL.transform, handR.transform })
                    t.GetComponent<Renderer>().enabled = false;
                MilkBear.Attach(rig, model, art.milkSkin[System.Array.IndexOf(SkinSlots, "v3_bear")], MilkBear.Controller());
                // Los cascos viejos eran del osito anterior y le tapaban la cara: el osito nuevo va sin casco
                // hasta tener los cascos nuevos a su medida
                for (int i = 0; i < helmets.Count; i++)
                {
                    if (helmets[i] != null) { Object.DestroyImmediate(helmets[i]); helmets[i] = null; }
                    // v3.7: casco nuevo estilo banner, si ya está modelado
                    if (i < heroNames.Length) helmets[i] = MilkBear.Helmet(heroNames[i], rig.headAnchor);
                    if (helmets[i] != null) helmets[i].SetActive(i == 0);
                }
                rig.helmets = helmets.ToArray();
                rig.headPitchFactor = 0f;
                // Armas a la medida del osito (antes eran más largas que él) y bracitos que alcanzan
                const float bearGun = 0.82f;
                foreach (Transform g in socket) g.localScale *= bearGun / ChibiRig.GunScale;
                rig.gunScale = bearGun;
                rig.armScale = 1f;
                rig.rifleFrontZ = 0.12f;
                rig.restGunEuler = new Vector3(18f, -48f, 0f);
                rig.idleGunPos = new Vector3(0.05f, 0.48f, 0.3f);
                rig.runGunPos = new Vector3(0.04f, 0.52f, 0.31f);
                rig.aimGunPos = new Vector3(0.1f, 0.56f, 0.32f);
                rig.reloadGunPos = new Vector3(0.2f, 0.5f, 0.28f);
            }

            var combatant = root.AddComponent<Combatant>();
            combatant.rig = rig;
            root.AddComponent<CharacterSync>();

            if (v2)
            {
                // Osito v2: más redondo (0.84 de ancho, 1.3 de alto con casco). Cabeza = parte de arriba con el casco
                AddHitbox(root.transform, combatant, HitZone.Head, new Vector3(0f, 1.0f, 0f), 0.38f, 0f);
                AddHitbox(root.transform, combatant, HitZone.Body, new Vector3(0f, 0.42f, 0f), 0.4f, 0.84f);
            }
            else
            {
                // Del tamaño del casco: antes sobresalía y daban balazos "en el aire"
                AddHitbox(root.transform, combatant, HitZone.Head, new Vector3(0f, 1.0f, 0f), 0.37f, 0f);
                AddHitbox(root.transform, combatant, HitZone.Body, new Vector3(0f, 0.42f, 0f), 0.31f, 0.9f);
            }

            if (bot)
            {
                root.AddComponent<DummyBot>();
            }
            else
            {
                root.AddComponent<PlayerController>();
                root.AddComponent<WeaponController>();
                root.AddComponent<AbilityController>();
            }

            var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{name}.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        static Transform Marker(string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot;
            return t;
        }

        static void AddHitbox(Transform parent, Combatant owner, HitZone zone, Vector3 center, float radius, float height)
        {
            var go = new GameObject(zone == HitZone.Head ? "Golpe cabeza" : "Golpe cuerpo") { layer = MilkLayers.HitboxLayer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            if (height > 0f)
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = radius;
                c.height = height;
                c.isTrigger = true;
            }
            else
            {
                var s = go.AddComponent<SphereCollider>();
                s.radius = radius;
                s.isTrigger = true;
            }
            var hb = go.AddComponent<Hitbox>();
            hb.owner = owner;
            hb.zone = zone;
        }

        // ------------------------------------------------------------ escena

        const string FloorCream = "F0E0C2";
        const string FloorChoco = "7B4F37";
        const string RoofTop = "F3E6CE";
        const string GlassFrame = "3A2A2A";

        const float RoofY = 8f;
        const float SlabThickness = 1.6f;

        static Transform worldRoot;
        static GameObject propsFbx;
        static readonly List<Mesh> pendingMeshes = new List<Mesh>();

        /// <summary>Una escena para el juego (cámara, red, HUD, menú) y una por mapa, cada una con su luz horneada y su fondo.</summary>
        public static void BuildScenes()
        {
            AssetDatabase.DeleteAsset(Root + "/Scenes/MilkArena_Practica.unity");
            AssetDatabase.DeleteAsset(Root + "/Scenes/MilkArena_Practica");
            AssetDatabase.DeleteAsset(Gen + "/MapMeshes.asset");
            AssetDatabase.DeleteAsset(Gen + "/MilkLighting.lighting");

            BuildFarmScene();
            BuildEscortScene();
            BuildPumpScene();
            BuildSpaceScene();
            BuildMainScene();

            var list = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MainScenePath, true),
                new EditorBuildSettingsScene(FarmScenePath, true),
                new EditorBuildSettingsScene(EscortScenePath, true),
                new EditorBuildSettingsScene(PumpScenePath, true),
                new EditorBuildSettingsScene(SpaceScenePath, true),
            };
            foreach (var s in EditorBuildSettings.scenes)
                if (list.All(x => x.path != s.path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) != null)
                    list.Add(new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
        }

        static void BuildMainScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;
            var lighting = LightingAsset("Main");
            lighting.bakedGI = false;
            lighting.realtimeGI = false;
            Lightmapping.lightingSettings = lighting;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 900f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.45f, 0.62f, 0.78f);
            cam.allowMSAA = true;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<MilkCamera>();
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 21f, -48f), Quaternion.Euler(14f, 0f, 0f));

            var fxGo = new GameObject("Efectos");
            fxGo.AddComponent<Fx>();

            var netGo = new GameObject("Red");
            var manager = netGo.AddComponent<NetworkManager>();
            var transport = netGo.AddComponent<UnityTransport>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                TickRate = 60,
            };
            netGo.AddComponent<MilkNetwork>();

            var game = new GameObject("Juego");
            var hud = game.AddComponent<MilkHud>();
            var menu = game.AddComponent<MilkMenu>();
            var mg = game.AddComponent<MilkGame>();
            mg.hud = hud;
            mg.menu = menu;
            game.AddComponent<MilkAutoTest>();

            EditorSceneManager.SaveScene(scene, MainScenePath);
        }

        [MenuItem("Milk Arena/Solo Bosque nocturno", false, 23)]
        public static void BuildEscortSceneOnly() => BuildEscortScene();

        static void BuildFarmScene()
        {
            var scene = BeginMapScene("Granja");
            BuildEnvironment("Granja", FarmBackdropPath, 0f, Quaternion.Euler(44f, -38f, 0f), new Color(1f, 0.97f, 0.9f), 0.72f,
                new Color(0.72f, 0.8f, 0.86f), new Color(0.68f, 0.72f, 0.68f), new Color(0.45f, 0.52f, 0.46f), null);
            var map = BuildMap();
            map.practiceBot = Empty("Muñeco de práctica", new Vector3(6f, 0.06f, -34f), 180f);
            EndMapScene(scene, FarmScenePath);
        }

        static void BuildEscortScene()
        {
            var scene = BeginMapScene("Escolta");
            // Luz de luna desde la misma dirección que la luna pintada en el fondo.
            // Unity pone el centro de la panorámica de Blender al revés, por eso el cielo gira 180 grados.
            Vector3 toMoon = new Vector3(-0.5f, 0.62f, 0.6f).normalized;
            BuildEnvironment("Escolta", NightBackdropPath, 180f, Quaternion.LookRotation(-toMoon), new Color(0.86f, 0.89f, 1f), 0.95f,
                new Color(0.44f, 0.48f, 0.78f), new Color(0.38f, 0.4f, 0.6f), new Color(0.28f, 0.28f, 0.38f), env =>
                {
                    env.zenith = new Color32(0x1A, 0x1D, 0x5E, 255);
                    env.horizon = new Color32(0x55, 0x59, 0xBE, 255);
                    env.below = new Color32(0x4F, 0x6A, 0x35, 255);
                    env.ambientTop = new Color(0.78f, 0.8f, 0.96f);
                    env.ambientBottom = new Color(0.5f, 0.5f, 0.66f);
                    env.sun = new Color(0.12f, 0.12f, 0.16f);
                    env.fogStart = 70f;
                    env.fogDensity = 0.004f;
                });
            BuildEscortMap();
            EndMapScene(scene, EscortScenePath);
        }

        static UnityEngine.SceneManagement.Scene BeginMapScene(string name)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            pendingMeshes.Clear();
            mapMeshesPath = $"{Gen}/MapMeshes_{name}.asset";
            AssetDatabase.DeleteAsset(mapMeshesPath);
            propsFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Props.fbx");
            return scene;
        }

        static void EndMapScene(UnityEngine.SceneManagement.Scene scene, string path)
        {
            SaveMapMeshes();
            EditorSceneManager.SaveScene(scene, path);
        }

        static void ImportBackdrop(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) throw new System.Exception("Falta el fondo " + path + ": ejecuta los scripts de Tools/blender");
            imp.textureType = TextureImporterType.Default;
            imp.textureShape = TextureImporterShape.TextureCube;
            imp.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        static void BuildEnvironment(string name, string backdrop, float skyRotation, Quaternion sunRotation, Color sunColor, float sunIntensity,
            Color ambientSky, Color ambientEquator, Color ambientGround, System.Action<MilkEnvironment> setup)
        {
            ImportBackdrop(backdrop);
            var sky = ShaderMat("Sky_" + name, "Skybox/Cubemap");
            sky.shader = Shader.Find("Skybox/Cubemap");
            sky.SetTexture("_Tex", AssetDatabase.LoadAssetAtPath<Cubemap>(backdrop));
            sky.SetFloat("_Exposure", 1f);
            sky.SetFloat("_Rotation", skyRotation);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;

            var sun = new GameObject(name == "Escolta" ? "Luna" : "Sol");
            sun.transform.rotation = sunRotation;
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = sunColor;
            light.intensity = sunIntensity;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
            light.shadowAngle = 7f;
            RenderSettings.sun = light;

            Lightmapping.lightingSettings = LightingAsset(name);

            var env = new GameObject("Ambiente").AddComponent<MilkEnvironment>();
            env.sunTransform = sun.transform;
            setup?.Invoke(env);
            env.Apply();
        }

        /// <summary>Más resolución y más muestras que antes, con limpieza de ruido: sombras nítidas y pisos sin manchas.</summary>
        static LightingSettings LightingAsset(string name)
        {
            string path = $"{Gen}/MilkLighting_{name}.lighting";
            var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (s == null)
            {
                s = new LightingSettings { name = "MilkLighting_" + name };
                AssetDatabase.CreateAsset(s, path);
            }
            s.bakedGI = true;
            s.realtimeGI = false;
            s.autoGenerate = false;
            s.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
            s.prioritizeView = false;
            s.directSampleCount = 32;
            s.indirectSampleCount = 128;
            s.environmentSampleCount = 128;
            s.maxBounces = 2;
            s.lightmapResolution = 9f;
            s.lightmapMaxSize = 2048;
            s.lightmapPadding = 4;
            s.lightmapCompression = LightmapCompression.None;
            s.directionalityMode = LightmapsMode.NonDirectional;
            s.filteringMode = LightingSettings.FilterMode.Advanced;
            s.denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage;
            s.denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage;
            s.denoiserTypeAO = LightingSettings.DenoiserType.OpenImage;
            s.ao = true;
            s.aoMaxDistance = 1.8f;
            s.aoExponentDirect = 0.3f;
            s.aoExponentIndirect = 1f;
            s.albedoBoost = 1f;
            s.indirectScale = 1f;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            return s;
        }

        // ------------------------------------------------------------ fotos de los mapas para el menú

        /// <summary>Saca una foto de cada mapa ya horneado para las tarjetas del menú.</summary>
        public static void RenderThumbnails()
        {
            Directory.CreateDirectory(ThumbFolder);
            var poses = new[]
            {
                (FarmScenePath, new Vector3(-48f, 30f, -86f), new Vector3(0f, 0f, -12f)),
                (EscortScenePath, new Vector3(-30f, 32f, -66f), new Vector3(2f, 0f, 2f)),
                (PumpScenePath, new Vector3(-46f, 34f, -58f), new Vector3(0f, 0f, 0f)),
                (SpaceScenePath, new Vector3(-34f, 26f, -52f), new Vector3(0f, 1f, -2f)),
            };
            var art = AssetDatabase.LoadAssetAtPath<MilkArt>($"{Res}/MilkArt.asset");
            var thumbs = new Sprite[poses.Length];
            for (int i = 0; i < poses.Length; i++)
            {
                EditorSceneManager.OpenScene(poses[i].Item1, OpenSceneMode.Single);
                foreach (var env in Object.FindObjectsByType<MilkEnvironment>(FindObjectsSortMode.None)) env.Apply();
                var go = new GameObject("Foto");
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 48f;
                cam.farClipPlane = 900f;
                cam.clearFlags = CameraClearFlags.Skybox;
                go.transform.position = poses[i].Item2;
                go.transform.rotation = Quaternion.LookRotation(poses[i].Item3 - poses[i].Item2);
                var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                cam.targetTexture = null;
                string file = $"{ThumbFolder}/map_{i}.png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
                AssetDatabase.ImportAsset(file);
                var imp = (TextureImporter)AssetImporter.GetAtPath(file);
                imp.textureType = TextureImporterType.Sprite;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
                thumbs[i] = AssetDatabase.LoadAssetAtPath<Sprite>(file);
            }
            if (art != null)
            {
                art.mapThumbs = thumbs;
                EditorUtility.SetDirty(art);
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>Marca un objeto para recibir luz horneada: sombras difuminadas y rebote de color.</summary>
        static void MarkBaked(GameObject go, float lightmapScale = 1f)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI);
            var r = go.GetComponent<MeshRenderer>();
            r.receiveGI = ReceiveGI.Lightmaps;
            r.shadowCastingMode = ShadowCastingMode.On;
            var so = new SerializedObject(r);
            var scale = so.FindProperty("m_ScaleInLightmap");
            if (scale != null)
            {
                scale.floatValue = lightmapScale;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// Bloque con un bisel suave en las aristas: atrapa la luz y deja ver la forma (fase 1c).
        /// bevel &lt; 0 usa el bisel automático según el tamaño; 0 lo deja recto.
        /// </summary>
        static GameObject Block(string name, Vector3 baseCenter, Vector3 size, string hex, Vector3 euler = default, bool fades = false, float lightmapScale = 1f, float bevel = -1f, Material material = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            go.transform.SetPositionAndRotation(baseCenter + Vector3.up * size.y * 0.5f, Quaternion.Euler(euler));
            float minSide = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            if (bevel < 0f) bevel = Mathf.Min(0.09f, minSide * 0.2f);
            if (bevel < 0.01f) bevel = 0f;
            var mesh = MilkMeshKit.RoundedBox(name, size, bevel, bevel > 0f ? 2 : 1);
            UnwrapParam.SetDefaults(out UnwrapParam unwrap);
            Unwrapping.GenerateSecondaryUVSet(mesh, unwrap);
            pendingMeshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material != null ? material : WorldMaterial(hex);
            go.AddComponent<BoxCollider>().size = size;
            MarkBaked(go, lightmapScale);
            if (fades) go.AddComponent<FadeBlock>();
            return go;
        }

        static GameObject Prop(string piece, Vector3 pos, float yaw, Transform parent = null, float scale = 1f)
        {
            var go = Part(propsFbx, piece, parent != null ? parent : worldRoot);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        /// <summary>Vaca de bloques. Choca con su forma exacta: antes las cajas de choque sobresalían y tapaban disparos.</summary>
        static void Cow(Vector3 pos, float yaw)
        {
            var go = Prop("Cow", pos, yaw);
            MarkBaked(go);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<FadeBlock>();
        }

        /// <summary>Arte v2: pieza de cobertura de Rodin (muro en L, seto, caja) con choque de su forma exacta.</summary>
        static void Cover(string piece, Vector3 pos, float yaw, float scale)
        {
            if (propsFbx == null || propsFbx.transform.Find(piece) == null) return;
            var go = Prop(piece, pos, yaw, null, scale);
            MarkBaked(go);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<FadeBlock>();
        }

        static void Tree(Vector3 pos, float yaw = 0f)
        {
            var go = Prop("Tree", pos, yaw);
            MarkBaked(go);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<FadeBlock>();
        }

        static Transform Empty(string name, Vector3 pos, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(worldRoot, false);
            t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return t;
        }

        static void SaveMapMeshes()
        {
            if (pendingMeshes.Count == 0) return;
            AssetDatabase.CreateAsset(pendingMeshes[0], mapMeshesPath);
            for (int i = 1; i < pendingMeshes.Count; i++)
                AssetDatabase.AddObjectToAsset(pendingMeshes[i], mapMeshesPath);
            AssetDatabase.ImportAsset(mapMeshesPath);
        }

        static void Pad(Vector3 pos, float yaw, Vector3 target)
        {
            var go = Prop("JumpPad", pos + Vector3.up * 0.015f, yaw);
            var pad = go.AddComponent<JumpPad>();
            pad.target = Empty("Destino de placa", target);
        }

        static Transform Jar(Vector3 pos)
        {
            var root = new GameObject("Frasco").transform;
            root.SetParent(worldRoot, false);
            root.position = pos;
            var liquid = Prop("Jar_Liquid", pos + Vector3.up * 0.05f, 0f, root);
            liquid.transform.localScale = new Vector3(1f, 0.34f, 1f);
            var glass = Prop("Jar_Glass", pos, 0f, root);
            // Antes tenía un cilindro invisible de 6 m que tapaba los disparos por encima
            glass.AddComponent<MeshCollider>().sharedMesh = glass.GetComponent<MeshFilter>().sharedMesh;
            return root;
        }

        // ------------------------------------------------------------ La Lechería (bombear leche)

        const string DairyFloor = "F3E6CE";
        const string DairyLine = "4A9A9D";
        const string CatwalkDeck = "A76B3F";
        const string CatwalkRail = "B87333";
        const string PillarGrey = "4A9A9D";
        const string SpawnWallMilk = "EDE7D8";
        const string SpawnWallChoco = "6A4332";
        const string LowWall = "E9D9BD";
        const string CrateWood = "C99A62";
        const string CrateBand = "9C7340";
        const string CartBlue = "4A9A9D";
        const string CartWhite = "F4F2EA";
        const string RailGrey = "6E6A64";
        const string BeltDark = "3E4A4C";
        const string BeltStripe = "D7DCE0";
        const string FenceWhite = "F4F1EA";
        const float PumpHalfX = 54f, PumpHalfZ = 28f, CatwalkY = 4.2f;

        // ------------------------------------------------------------ Base Lunar (batalla, mapa del espacio)

        const string MoonDust = "B4ACC6";
        const string MoonFloor = "D2CCDF";
        const string MoonMetal = "DCE2EA";
        const string MoonMetalDark = "7D86A0";
        const string MoonTeal = "39B8B4";
        const string MoonGlow = "9FE6F0";
        const float SpaceHalfX = 31f, SpaceHalfZ = 40f, TowerH = 3f;

        [MenuItem("Milk Arena/Solo Base Lunar", false, 25)]
        public static void BuildSpaceSceneOnly() => BuildSpaceScene();

        static void BuildSpaceScene()
        {
            var scene = BeginMapScene("Luna");
            BuildEnvironment("Luna", SpaceBackdropPath, 0f, Quaternion.Euler(40f, -32f, 0f), new Color(0.93f, 0.94f, 1f), 0.85f,
                new Color(0.62f, 0.58f, 0.82f), new Color(0.55f, 0.52f, 0.7f), new Color(0.34f, 0.31f, 0.44f), env =>
                {
                    env.zenith = new Color32(0x14, 0x18, 0x40, 255);
                    env.horizon = new Color32(0x5A, 0x48, 0x90, 255);
                    env.below = new Color32(0x6E, 0x66, 0x86, 255);
                    env.ambientTop = new Color(0.82f, 0.8f, 0.96f);
                    env.ambientBottom = new Color(0.56f, 0.52f, 0.66f);
                    env.sun = new Color(0.14f, 0.13f, 0.2f);
                    env.fogStart = 140f;
                    env.fogDensity = 0.0012f;
                });
            var map = BuildSpaceMap();
            map.practiceBot = Empty("Muñeco de práctica", new Vector3(6f, 0.06f, -40f), 180f);
            EndMapScene(scene, SpaceScenePath);
        }

        /// <summary>
        /// Base Lunar v2 (9 dic): mucho más amplia y abierta, como el mapa del espacio del original pero mejor.
        /// Base Leche en -Z y Choco en +Z, en espejo. Placas de salto por todos lados: de cada base a dos islas
        /// flotantes, de las islas a la torre del centro, a las torres laterales y a los nidos de francotirador
        /// de cada base (7 m, con baranda). Al fondo del cielo, un planeta rojo. Gravedad baja.
        /// </summary>
        static MapInfo BuildSpaceMap()
        {
            const float HX = 54f, HZ = 68f, Nest = 7f, SideTower = 5.5f, IslandTop = 4.6f;
            worldRoot = new GameObject("Mapa").transform;
            var map = worldRoot.gameObject.AddComponent<MapInfo>();
            map.center = new Vector3(0f, 3f, 0f);
            map.orbitRadius = 96f;
            map.orbitHeight = 42f;
            map.gravityScale = 0.7f;
            map.crates = new BreakableCrate[0];

            // ---- Suelo lunar, piso de la base y placas de cada equipo
            Block("Regolito", new Vector3(0f, -0.06f, 0f), new Vector3(600f, 0.02f, 600f), MoonDust, lightmapScale: 0.005f);
            Block("Piso lunar", new Vector3(0f, -0.6f, 0f), new Vector3(HX * 2f, 0.6f, HZ * 2f), MoonFloor, lightmapScale: 0.35f);
            Block("Base Leche", new Vector3(0f, 0f, -61f), new Vector3(HX * 2f, 0.03f, 14f), FloorCream, lightmapScale: 0.35f);
            Block("Base Choco", new Vector3(0f, 0f, 61f), new Vector3(HX * 2f, 0.03f, 14f), FloorChoco, lightmapScale: 0.35f);
            foreach (float x in new[] { -30f, -10f, 10f, 30f })
                Block("Franja", new Vector3(x, 0f, 0f), new Vector3(0.5f, 0.035f, 100f), MoonTeal, lightmapScale: 0.2f);
            Block("Círculo central", new Vector3(0f, 0f, 0f), new Vector3(22f, 0.03f, 22f), MoonMetal, lightmapScale: 0.3f, bevel: 0f);

            // ---- Borde bajo de metal y paredes invisibles
            foreach (float z in new[] { -HZ, HZ })
                Block("Borde", new Vector3(0f, 0f, z), new Vector3(HX * 2f, 0.7f, 0.8f), MoonMetalDark, lightmapScale: 0.3f);
            foreach (float x in new[] { -HX, HX })
                Block("Borde", new Vector3(x, 0f, 0f), new Vector3(0.8f, 0.7f, HZ * 2f), MoonMetalDark, lightmapScale: 0.3f);
            InvisibleWall(new Vector3(0f, 0f, -HZ - 0.5f), new Vector3(HX * 2f + 2f, 30f, 1f));
            InvisibleWall(new Vector3(0f, 0f, HZ + 0.5f), new Vector3(HX * 2f + 2f, 30f, 1f));
            InvisibleWall(new Vector3(-HX - 0.5f, 0f, 0f), new Vector3(1f, 30f, HZ * 2f + 2f));
            InvisibleWall(new Vector3(HX + 0.5f, 0f, 0f), new Vector3(1f, 30f, HZ * 2f + 2f));

            for (int side = -1; side <= 1; side += 2)
            {
                float s = side;
                bool milk = side < 0;
                float face = milk ? 0f : 180f;

                // ---- Muro que tapa la aparición, con salidas a los lados
                Block("Muro de la aparición", new Vector3(0f, 0f, 54f * s), new Vector3(22f, 3.6f, 1.2f), milk ? SpawnWallMilk : SpawnWallChoco);
                Block("Franja del muro", new Vector3(0f, 3.6f, 54f * s), new Vector3(22.2f, 0.25f, 1.3f), MoonTeal, lightmapScale: 0.3f);

                // ---- Nidos de francotirador en las esquinas de cada base: torre de 7 m con baranda
                foreach (float nx in new[] { -42f, 42f })
                {
                    Vector3 nest = new Vector3(nx, 0f, 50f * s);
                    Block("Nido de francotirador", nest, new Vector3(6f, Nest, 6f), MoonMetal, lightmapScale: 0.4f);
                    Block("Borde del nido", nest + Vector3.up * Nest, new Vector3(6.3f, 0.16f, 6.3f), MoonTeal, lightmapScale: 0.3f);
                    // Baranda baja: cubre agachado hacia el campo, abierta hacia atrás para aterrizar
                    Block("Baranda", nest + new Vector3(0f, Nest, -2.85f * s), new Vector3(6f, 0.95f, 0.3f), MoonMetalDark, lightmapScale: 0.3f);
                    Block("Baranda", nest + new Vector3(2.85f * Mathf.Sign(-nx), Nest, -1.2f * s), new Vector3(0.3f, 0.95f, 3.4f), MoonMetalDark, lightmapScale: 0.3f);
                    var lampNest = Block("Luz del nido", nest + new Vector3(2.6f * Mathf.Sign(nx), Nest, 2.6f * s), new Vector3(0.5f, 0.5f, 0.5f), MoonGlow, bevel: 0.2f);
                    Object.DestroyImmediate(lampNest.GetComponent<BoxCollider>());
                    Pad(new Vector3(nx * 0.8f, 0.03f, 56f * s), face + (nx < 0 ? -60f : 60f), nest + new Vector3(0f, Nest + 0.05f, 1.2f * s));
                }

                // ---- Placas de la base a dos islas flotantes
                foreach (float ix in new[] { -18f, 18f })
                {
                    Pad(new Vector3(ix, 0.03f, 44f * s), face, new Vector3(ix, IslandTop + 0.05f, 28f * s));
                    Island(new Vector3(ix, IslandTop, 27f * s), new Vector3(10f, 0.9f, 9f));
                    // De la isla a la torre del centro, y de la isla a la torre lateral
                    Pad(new Vector3(ix * 0.82f, IslandTop + 0.03f, 23.6f * s), face, new Vector3(ix * 0.12f, TowerH + 1.05f, 2.2f * s));
                    Pad(new Vector3(ix * 1.2f, IslandTop + 0.03f, 27f * s), ix < 0 ? 270f : 90f, new Vector3(Mathf.Sign(ix) * 44f, SideTower + 0.05f, 2.6f * s));
                }

                // ---- Islas altas de cada lado del centro (para saltar entre ellas)
                Island(new Vector3(-24f * s, 7.2f, 12f * s), new Vector3(6f, 0.8f, 6f));
                Pad(new Vector3(-24f * s, 0.03f, 20f * s), face, new Vector3(-24f * s, 7.25f, 12f * s));
                Pad(new Vector3(-24f * s, 7.23f, 9.8f * s), face, new Vector3(0f, TowerH + 1.05f, -1.6f * s));

                // ---- Plataformas de los carriles (1.5 m) con escalones
                float px = 33f * s;
                Block("Plataforma", new Vector3(px, 0f, -22f * s), new Vector3(8f, 1.5f, 10f), MoonMetal, lightmapScale: 0.4f);
                Block("Franja de la plataforma", new Vector3(px, 1.5f, -22f * s), new Vector3(8.1f, 0.12f, 10.1f), MoonTeal, lightmapScale: 0.3f);
                for (int step = 0; step < 2; step++)
                    Block("Escalón", new Vector3(px, 0f, (-22f + 5.5f + step * 1f) * s), new Vector3(4f, 1.0f - step * 0.5f, 1f), MoonMetal, lightmapScale: 0.3f);

                // ---- Cobertura en espejo por todo el campo: muros en L, cajas, rocas y paredes bajas
                Cover("WallL", new Vector3(-10f, 0f, 38f * s), face, 1.2f);
                Cover("WallL", new Vector3(10f, 0f, 38f * s), milk ? 90f : 270f, 1.2f);
                Cover("WallL", new Vector3(-26f, 0f, 32f * s), milk ? 90f : 270f, 1.1f);
                Cover("WallL", new Vector3(26f, 0f, 32f * s), face, 1.1f);
                Cover("Crate", new Vector3(-4f, 0f, 44f * s), 12f, 0.55f);
                Cover("Crate", new Vector3(5f, 0f, 43f * s), -8f, 0.55f);
                Cover("Crate", new Vector3(0f, 0f, 16f * s), 0f, 0.55f);
                Cover("Crate", new Vector3(-14f, 0f, 14f * s), 30f, 0.5f);
                Cover("Crate", new Vector3(16f, 0f, 18f * s), -20f, 0.5f);
                Cover("Rock", new Vector3(-40f, 0f, 30f * s), 30f, 1.4f);
                Cover("Rock", new Vector3(40f, 0f, 22f * s), 140f, 1.2f);
                Cover("Rock", new Vector3(-22f, 0f, 6f * s), 210f, 1f);
                Cover("Rock", new Vector3(24f, 0f, 8f * s), 80f, 0.9f);
                Cover("Rock", new Vector3(-46f, 0f, 8f * s), 300f, 1.3f);
                Block("Pared baja", new Vector3(-8f, 0f, 26f * s), new Vector3(7f, 1.1f, 0.8f), MoonMetalDark, lightmapScale: 0.3f);
                Block("Pared baja", new Vector3(9f, 0f, 24f * s), new Vector3(6f, 1.1f, 0.8f), MoonMetalDark, lightmapScale: 0.3f);
                Block("Pared baja", new Vector3(36f * s, 0f, 40f * s), new Vector3(0.8f, 1.1f, 8f), MoonMetalDark, lightmapScale: 0.3f);
            }

            // ---- Torre de control: 4 m, escaleras a los dos lados (pasos de 0.5 m), tanques de leche arriba
            float th = TowerH + 1f;
            Block("Torre de control", Vector3.zero, new Vector3(9f, th, 9f), MoonMetal, lightmapScale: 0.5f);
            Block("Borde de la torre", new Vector3(0f, th, 0f), new Vector3(9.2f, 0.18f, 9.2f), MoonTeal, lightmapScale: 0.3f);
            foreach (float sx in new[] { -1f, 1f })
                for (int step = 0; step < 7; step++)
                {
                    float top = th - 0.5f * (step + 1);
                    if (top <= 0.05f) break;
                    Block("Escalón de la torre", new Vector3(sx * (5.1f + step * 1.1f), 0f, 0f), new Vector3(1.2f, top, 3.4f), MoonMetalDark, lightmapScale: 0.3f);
                }
            foreach (var p in new[] { new Vector3(-3f, th, -3f), new Vector3(3f, th, 3f) })
            {
                var tank = Prop("Can", p, 20f, null, 1.5f);
                MarkBaked(tank);
                tank.AddComponent<MeshCollider>().sharedMesh = tank.GetComponent<MeshFilter>().sharedMesh;
            }
            Block("Antena", new Vector3(0f, th, 0f), new Vector3(0.25f, 3.6f, 0.25f), MoonMetalDark, lightmapScale: 0.2f);
            var lamp = Block("Luz de la antena", new Vector3(0f, th + 3.6f, 0f), new Vector3(0.6f, 0.6f, 0.6f), MoonGlow, bevel: 0.28f);
            Object.DestroyImmediate(lamp.GetComponent<BoxCollider>());

            // ---- Torres laterales neutrales (5.5 m): se llega con placas desde los dos lados
            foreach (float sx in new[] { -44f, 44f })
            {
                Block("Torre lateral", new Vector3(sx, 0f, 0f), new Vector3(7f, SideTower, 7f), MoonMetal, lightmapScale: 0.4f);
                Block("Borde de la torre lateral", new Vector3(sx, SideTower, 0f), new Vector3(7.2f, 0.16f, 7.2f), MoonTeal, lightmapScale: 0.3f);
                Block("Baranda", new Vector3(sx - Mathf.Sign(sx) * 3.35f, SideTower, 0f), new Vector3(0.3f, 0.95f, 7f), MoonMetalDark, lightmapScale: 0.3f);
                foreach (float sz in new[] { -1f, 1f })
                    Pad(new Vector3(sx * 0.82f, 0.03f, 13f * sz), sz < 0 ? 0f : 180f, new Vector3(sx, SideTower + 0.05f, 1.6f * sz));
            }

            // ---- Afuera: tanques, antenas y rocas para que el horizonte no se vea vacío
            foreach (var (p, sc) in new[] { (new Vector2(-70f, -30f), 2.6f), (new Vector2(72f, 26f), 3f), (new Vector2(-74f, 40f), 2.4f), (new Vector2(68f, -44f), 2.8f) })
            {
                var tank = Prop("Can", new Vector3(p.x, -0.05f, p.y), p.x * 3f, null, sc);
                MarkBaked(tank);
            }
            foreach (var p in new[] { new Vector2(-60f, -80f), new Vector2(60f, 82f), new Vector2(-82f, 4f), new Vector2(82f, -6f) })
            {
                Block("Antena", new Vector3(p.x, 0f, p.y), new Vector3(0.4f, 11f, 0.4f), MoonMetalDark, lightmapScale: 0.2f);
                var l = Block("Luz", new Vector3(p.x, 11f, p.y), new Vector3(0.9f, 0.9f, 0.9f), MoonGlow, bevel: 0.4f);
                Object.DestroyImmediate(l.GetComponent<BoxCollider>());
            }
            if (propsFbx != null && propsFbx.transform.Find("Rock") != null)
                foreach (var (p, yaw, sc) in new[] { (new Vector2(-76f, -58f), 20f, 2.8f), (new Vector2(78f, 60f), 200f, 3.2f), (new Vector2(-48f, 86f), 90f, 2.4f), (new Vector2(48f, -86f), 300f, 2.6f), (new Vector2(90f, 40f), 45f, 3.4f), (new Vector2(-90f, -16f), 120f, 3f) })
                    MarkBaked(Prop("Rock", new Vector3(p.x, -0.1f, p.y), yaw, null, sc));

            // ---- Planeta rojo y su luna en el cielo (sin choque ni luz horneada)
            // Ropa v2 trae el planeta con anillos de Rodin; si no está, el de esferas de antes
            if (!RingedPlanet(worldRoot))
            {
                Planet("Planeta rojo", new Vector3(-170f, 120f, 300f), 70f, "D8584A");
                Planet("Anillo del planeta", new Vector3(-170f, 120f, 300f), 0f, "F2B39A", ring: true);
            }
            Planet("Luna chica", new Vector3(210f, 80f, -240f), 22f, "E9E4F4");

            // ---- Apariciones detrás del muro de cada base
            var spawns = new[] { new Vector2(-8f, -62f), new Vector2(-4f, -62f), new Vector2(0f, -62f), new Vector2(4f, -62f), new Vector2(8f, -62f) };
            map.milkSpawns = spawns.Select(v => Empty("Aparición Milk", new Vector3(v.x, 0.06f, v.y), 0f)).ToArray();
            map.chocoSpawns = spawns.Select(v => Empty("Aparición Choco", new Vector3(-v.x, 0.06f, -v.y), 180f)).ToArray();
            return map;
        }

        /// <summary>Isla flotante de metal con franja turquesa y una roca colgando abajo.</summary>
        static void Island(Vector3 top, Vector3 size)
        {
            Block("Isla flotante", top - Vector3.up * size.y, size, MoonMetal, lightmapScale: 0.4f);
            Block("Franja de la isla", top - Vector3.up * 0.06f, new Vector3(size.x + 0.15f, 0.14f, size.z + 0.15f), MoonTeal, lightmapScale: 0.3f);
            var under = Block("Base de la isla", top - Vector3.up * (size.y + 1.6f), new Vector3(size.x * 0.6f, 1.6f, size.z * 0.6f), MoonMetalDark, lightmapScale: 0.3f, bevel: 0.3f);
            Object.DestroyImmediate(under.GetComponent<BoxCollider>());
            var glow = Block("Propulsor", top - Vector3.up * (size.y + 1.9f), new Vector3(1.2f, 0.3f, 1.2f), MoonGlow, bevel: 0.12f);
            Object.DestroyImmediate(glow.GetComponent<BoxCollider>());
        }

        /// <summary>Planeta de Rodin con sus anillos (Wear.fbx → MilkArt.planetMesh), sin choque ni luz horneada.</summary>
        static bool RingedPlanet(Transform parent)
        {
            var art = AssetDatabase.LoadAssetAtPath<MilkArt>($"{Res}/MilkArt.asset");
            if (art == null || art.planetMesh == null) return false;
            var go = new GameObject("Planeta con anillos");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-170f, 120f, 300f);
            go.transform.rotation = Quaternion.Euler(16f, 35f, -20f);
            go.transform.localScale = Vector3.one * 118f;   // el modelo mide 2 m de ancho con los anillos
            go.AddComponent<MeshFilter>().sharedMesh = art.planetMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = art.planetMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return true;
        }

        /// <summary>Cambia el planeta de la Base Lunar sin reconstruir la escena (así no se pierde la luz horneada).</summary>
        [MenuItem("Milk Arena/Arreglar planeta lunar", false, 26)]
        public static void FixMoonPlanet()
        {
            var scene = EditorSceneManager.OpenScene(SpaceScenePath, OpenSceneMode.Single);
            Transform parent = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Planeta rojo" || t.name == "Anillo del planeta" || t.name == "Planeta con anillos")
                    {
                        parent = t.parent;
                        Object.DestroyImmediate(t.gameObject);
                    }
            if (parent != null && RingedPlanet(parent))
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[MilkBuilder] Planeta lunar cambiado");
            }
        }

        /// <summary>Esfera (o anillo aplanado) del cielo: no choca ni se hornea.</summary>
        static void Planet(string name, Vector3 pos, float radius, string hex, bool ring = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(worldRoot, false);
            go.transform.position = pos;
            go.transform.localScale = ring ? new Vector3(230f, 3f, 230f) : Vector3.one * radius * 2f;
            if (ring) go.transform.rotation = Quaternion.Euler(18f, 0f, -24f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = WorldMaterial(hex);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }


        [MenuItem("Milk Arena/Solo La Lechería", false, 24)]
        public static void BuildPumpSceneOnly() => BuildPumpScene();

        static void BuildPumpScene()
        {
            var scene = BeginMapScene("Lecheria");
            BuildEnvironment("Lecheria", DairyBackdropPath, 0f, Quaternion.Euler(50f, -50f, 0f), new Color(0.94f, 0.98f, 1f), 0.8f,
                new Color(0.72f, 0.8f, 0.86f), new Color(0.68f, 0.72f, 0.68f), new Color(0.45f, 0.52f, 0.46f), null);
            var map = BuildPumpMap();
            map.practiceBot = Empty("Muñeco de práctica", new Vector3(14f, 0.06f, -4f), -90f);
            EndMapScene(scene, PumpScenePath);
        }

        /// <summary>
        /// La Lechería (diseño propio, aprobado el 13 nov). Bases a los lados (Leche en -X, Choco en +X), cada una con
        /// un muro que tapa la aparición. Arriba y abajo, pasarelas altas con barandas, escaleras y placas de salto.
        /// Al centro, la botella gigante con su zona de bombeo y cuatro muritos. En medio: cajas que se rompen,
        /// dos cintas que empujan y dos carritos que van y vienen por su riel.
        /// </summary>
        static MapInfo BuildPumpMap()
        {
            worldRoot = new GameObject("Mapa").transform;
            var map = worldRoot.gameObject.AddComponent<MapInfo>();
            map.center = new Vector3(0f, 2f, 0f);
            map.orbitRadius = 72f;
            map.orbitHeight = 30f;
            worldRoot.gameObject.AddComponent<PumpBottleView>();

            // ---- Piso, bases y pradera de afuera
            var meadow = Block("Pradera", new Vector3(0f, -0.06f, 0f), new Vector3(420f, 0.02f, 420f), Meadow, lightmapScale: 0.01f);
            Block("Piso", new Vector3(0f, -0.6f, 0f), new Vector3(PumpHalfX * 2f, 0.6f, PumpHalfZ * 2f), DairyFloor, lightmapScale: 0.6f);
            Block("Base Leche", new Vector3(-43.5f, 0f, 0f), new Vector3(21f, 0.03f, PumpHalfZ * 2f), FloorCream, lightmapScale: 0.6f);
            Block("Base Choco", new Vector3(43.5f, 0f, 0f), new Vector3(21f, 0.03f, PumpHalfZ * 2f), FloorChoco, lightmapScale: 0.6f);

            // ---- Cerca blanca y paredes invisibles
            PumpFence();
            InvisibleWall(new Vector3(0f, 0f, -PumpHalfZ - 0.5f), new Vector3(PumpHalfX * 2f + 2f, 12f, 1f));
            InvisibleWall(new Vector3(0f, 0f, PumpHalfZ + 0.5f), new Vector3(PumpHalfX * 2f + 2f, 12f, 1f));
            InvisibleWall(new Vector3(-PumpHalfX - 0.5f, 0f, 0f), new Vector3(1f, 12f, PumpHalfZ * 2f + 2f));
            InvisibleWall(new Vector3(PumpHalfX + 0.5f, 0f, 0f), new Vector3(1f, 12f, PumpHalfZ * 2f + 2f));

            // ---- Muros que tapan la aparición (contra los que campean)
            Block("Muro de la aparición Leche", new Vector3(-33.5f, 0f, 0f), new Vector3(1.2f, 3.4f, 22f), SpawnWallMilk);
            Block("Muro de la aparición Choco", new Vector3(33.5f, 0f, 0f), new Vector3(1.2f, 3.4f, 22f), SpawnWallChoco);

            // ---- Pasarelas altas: piso, pilares, barandas (con huecos para bajar y disparar) y escaleras en las puntas
            foreach (float side in new[] { -1f, 1f })
            {
                float zc = side * 23.3f;
                Block("Pasarela", new Vector3(0f, CatwalkY - 0.5f, zc), new Vector3(62f, 0.5f, 5.8f), CatwalkDeck, lightmapScale: 0.6f);
                for (float x = -28f; x <= 28.1f; x += 8f)
                    Block("Pilar", new Vector3(x, 0f, zc), new Vector3(0.8f, CatwalkY - 0.5f, 0.8f), PillarGrey);
                Block("Baranda", new Vector3(0f, CatwalkY, side * 26.05f), new Vector3(62f, 1f, 0.3f), CatwalkRail, lightmapScale: 0.5f);
                foreach (var (x0, x1) in new[] { (-26f, -17f), (-13f, -4f), (4f, 13f), (17f, 26f) })
                    Block("Baranda", new Vector3((x0 + x1) * 0.5f, CatwalkY, side * 20.55f), new Vector3(x1 - x0, 1f, 0.3f), CatwalkRail, lightmapScale: 0.5f);
                foreach (float xs in new[] { -28.5f, 28.5f })
                    for (int step = 0; step < 3; step++)
                    {
                        float top = CatwalkY - 1.05f * (step + 1);
                        Block("Escalón", new Vector3(xs, 0f, side * (19.8f - step * 1.2f)), new Vector3(4f, top, 1.2f), CatwalkDeck, lightmapScale: 0.5f);
                    }
                // Placas en cada base que lanzan a la punta de su pasarela
                Pad(new Vector3(-40.5f, 0.03f, side * 22f), 90f, new Vector3(-25f, CatwalkY + 0.05f, zc));
                Pad(new Vector3(40.5f, 0.03f, side * 22f), -90f, new Vector3(25f, CatwalkY + 0.05f, zc));
            }

            // ---- Centro: plataforma, botella gigante, zona de bombeo y cuatro muritos
            Block("Plataforma de la botella", Vector3.zero, new Vector3(17f, 0.3f, 17f), DairyLine, lightmapScale: 0.6f);
            Block("Plataforma de la botella", Vector3.zero, new Vector3(17f, 0.3f, 17f), DairyLine, new Vector3(0f, 45f, 0f), lightmapScale: 0.6f);
            PumpBottle(new Vector3(0f, 0.3f, 0f), map);
            map.pumpCenter = Empty("Zona de bombeo", new Vector3(0f, 0.3f, 0f));
            foreach (var (pos, yaw) in new[] { (new Vector3(0f, 0f, -9.8f), 0f), (new Vector3(0f, 0f, 9.8f), 0f), (new Vector3(-9.8f, 0f, 0f), 90f), (new Vector3(9.8f, 0f, 0f), 90f) })
                Block("Murito", pos, new Vector3(4.2f, 1.6f, 1.2f), LowWall, new Vector3(0f, yaw, 0f));
            // Arte v2: cobertura nueva en espejo. Muros en L frente a las apariciones, cajas-escalón para subir
            // a los muritos (1.6 m no se alcanza de un salto) y cajas bajas en los flancos
            for (int side = -1; side <= 1; side += 2)
            {
                float s = side;
                Cover("WallL", new Vector3(-29.5f * s, 0f, -12f * s), side < 0 ? 0f : 180f, 1.2f);
                Cover("WallL", new Vector3(-29.5f * s, 0f, 12f * s), side < 0 ? 90f : 270f, 1.2f);
                Cover("Crate", new Vector3(2.9f * s, 0f, -10.6f * s), 10f, 0.5f);
                Cover("Crate", new Vector3(-10.6f * s, 0f, -2.9f * s), -10f, 0.5f);
                Cover("Crate", new Vector3(-20.5f * s, 0f, 4f * s), 25f, 0.5f);
                Cover("Crate", new Vector3(-3f * s, 0f, -19f * s), 0f, 0.5f);
            }

            // ---- Cintas transportadoras (cada una empuja hacia una base)
            Belt(new Vector3(-16.3f, 0f, -10.9f), -90f, 16.3f);
            Belt(new Vector3(16.3f, 0f, 10.9f), 90f, 16.3f);

            // ---- Carritos de leche que van y vienen por su riel
            Cart(new Vector3(-17.7f, 0f, 0f), 0f);
            Cart(new Vector3(17.7f, 0f, 0f), 0.5f);

            // ---- Cajas que se rompen (el orden es el índice compartido por la red)
            var crateSpots = new[]
            {
                new Vector3(-26.2f, 0f, -4f), new Vector3(-26.2f, 0f, -1.2f), new Vector3(-6.8f, 0f, -15f), new Vector3(-10.2f, 0f, 15f),
                new Vector3(-7.4f, 0f, 15f), new Vector3(-24f, 0f, 14f), new Vector3(26.2f, 0f, 4f), new Vector3(26.2f, 0f, 1.2f),
                new Vector3(6.8f, 0f, 15f), new Vector3(10.2f, 0f, -15f), new Vector3(7.4f, 0f, -15f), new Vector3(24f, 0f, -14f),
            };
            var crates = new List<BreakableCrate>();
            for (int i = 0; i < crateSpots.Length; i++) crates.Add(Crate(crateSpots[i], i));
            map.crates = crates.ToArray();

            // ---- Lecheras gigantes de adorno que sirven de cobertura fija
            foreach (var p in new[] { new Vector3(-23.8f, 0f, 8f), new Vector3(23.8f, 0f, -8f), new Vector3(-12f, 0f, 4.5f), new Vector3(12f, 0f, -4.5f) })
            {
                var can = Prop("Can", p, 0f, null, 2.6f);
                MarkBaked(can);
                can.AddComponent<MeshCollider>().sharedMesh = can.GetComponent<MeshFilter>().sharedMesh;
            }

            // ---- Afuera de la cerca: vacas y árboles para que no se vea vacío
            foreach (var (p, yaw) in new[] { (new Vector2(-30f, -40f), 30f), (new Vector2(22f, -42f), 200f), (new Vector2(-10f, 42f), 120f), (new Vector2(34f, 40f), 300f), (new Vector2(-66f, 10f), 80f), (new Vector2(66f, -12f), 260f) })
                Cow(new Vector3(p.x, -0.05f, p.y), yaw);
            foreach (var p in new[] { new Vector2(-50f, -38f), new Vector2(-6f, -44f), new Vector2(44f, -36f), new Vector2(-40f, 40f), new Vector2(12f, 44f), new Vector2(56f, 38f), new Vector2(-68f, -20f), new Vector2(68f, 22f) })
                Tree(new Vector3(p.x, -0.05f, p.y));

            // ---- Apariciones detrás del muro de cada base
            var spawns = new[] { new Vector2(-44f, -6f), new Vector2(-44f, 0f), new Vector2(-44f, 6f), new Vector2(-40f, -3f), new Vector2(-40f, 3f) };
            map.milkSpawns = spawns.Select(v => Empty("Aparición Milk", new Vector3(v.x, 0.06f, v.y), 90f)).ToArray();
            map.chocoSpawns = spawns.Select(v => Empty("Aparición Choco", new Vector3(-v.x, 0.06f, -v.y), -90f)).ToArray();
            return map;
        }

        /// <summary>Quita lo de "horneado" a algo que se mueve o desaparece: si no, su sombra quedaría pegada en el piso.</summary>
        static void Unbake(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            var r = go.GetComponent<MeshRenderer>();
            if (r == null) return;
            r.receiveGI = ReceiveGI.LightProbes;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void PumpBottle(Vector3 pos, MapInfo map)
        {
            const float size = 2.8f;
            var root = new GameObject("Botella gigante").transform;
            root.SetParent(worldRoot, false);
            root.position = pos;
            // El nivel de la leche se escala en Y desde la base (lo mueve PumpBottleView)
            var level = new GameObject("Nivel de leche").transform;
            level.SetParent(root, false);
            level.position = pos + Vector3.up * 0.1f;
            var liquid = Prop("Jar_Liquid", pos + Vector3.up * 0.1f, 0f, level, size * 0.97f);
            map.pumpLiquid = level;
            map.pumpLiquidRenderer = liquid.GetComponent<Renderer>();
            var glass = Prop("Jar_Glass", pos, 0f, root, size);
            glass.AddComponent<MeshCollider>().sharedMesh = glass.GetComponent<MeshFilter>().sharedMesh;
        }

        static void PumpFence()
        {
            float hx = PumpHalfX - 0.3f, hz = PumpHalfZ - 0.3f;
            foreach (float z in new[] { -hz, hz })
            {
                for (float x = -hx; x <= hx + 0.01f; x += 4f) Post(new Vector3(x, 0f, z));
                Rail(new Vector3(0f, 0.45f, z), new Vector3(hx * 2f, 0.14f, 0.12f));
                Rail(new Vector3(0f, 0.85f, z), new Vector3(hx * 2f, 0.14f, 0.12f));
            }
            foreach (float x in new[] { -hx, hx })
            {
                for (float z = -hz; z <= hz + 0.01f; z += 4f) Post(new Vector3(x, 0f, z));
                Rail(new Vector3(x, 0.45f, 0f), new Vector3(0.12f, 0.14f, hz * 2f));
                Rail(new Vector3(x, 0.85f, 0f), new Vector3(0.12f, 0.14f, hz * 2f));
            }

            void Post(Vector3 p)
            {
                var go = Block("Poste", p, new Vector3(0.22f, 1.1f, 0.22f), FenceWhite, lightmapScale: 0.3f);
                Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            }

            void Rail(Vector3 baseCenter, Vector3 size)
            {
                var go = Block("Travesaño", baseCenter, size, FenceWhite, lightmapScale: 0.3f);
                Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            }
        }

        /// <summary>Cinta que empuja hacia "yaw". Las rayas de arriba se mueven (ConveyorBelt).</summary>
        static void Belt(Vector3 pos, float yaw, float length)
        {
            var root = new GameObject("Cinta").transform;
            root.SetParent(worldRoot, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var size = new Vector3(2.7f, 0.25f, length);
            var bed = Block("Cinta", pos, size, BeltDark, new Vector3(0f, yaw, 0f), lightmapScale: 0.5f, bevel: 0.05f);
            bed.transform.SetParent(root, true);
            foreach (float sx in new[] { -1f, 1f })
            {
                var frame = Block("Borde de la cinta", pos + root.right * sx * (size.x * 0.5f + 0.15f), new Vector3(0.3f, 0.45f, length + 0.4f), PillarGrey, new Vector3(0f, yaw, 0f), lightmapScale: 0.4f);
                frame.transform.SetParent(root, true);
            }
            var belt = root.gameObject.AddComponent<ConveyorBelt>();
            belt.size = size;
            belt.speed = 4.5f;
            var stripes = new List<Transform>();
            int n = Mathf.Max(4, Mathf.RoundToInt(length / 1.4f));
            var mat = Toon(BeltStripe);
            for (int i = 0; i < n; i++)
            {
                var stripe = new GameObject("Raya");
                stripe.transform.SetParent(root, false);
                stripe.transform.localPosition = new Vector3(0f, size.y + 0.012f, -length * 0.5f + (i + 0.5f) * length / n);
                var mesh = MilkMeshKit.RoundedBox("Raya", new Vector3(size.x * 0.82f, 0.02f, 0.35f), 0f, 1);
                pendingMeshes.Add(mesh);
                stripe.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = stripe.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                stripes.Add(stripe.transform);
            }
            belt.stripes = stripes.ToArray();
        }

        /// <summary>Riel fijo y un carrito azul que va y viene por él (MovingCart). El carrito no se hornea.</summary>
        static void Cart(Vector3 railCenter, float phase)
        {
            const float half = 15f;
            foreach (float sx in new[] { -0.9f, 0.9f })
            {
                var rail = Block("Riel", railCenter + new Vector3(sx, 0f, 0f), new Vector3(0.22f, 0.1f, half * 2f + 4f), RailGrey, lightmapScale: 0.3f);
                Object.DestroyImmediate(rail.GetComponent<BoxCollider>());
            }
            var root = new GameObject("Carrito").transform;
            root.SetParent(worldRoot, false);
            root.position = railCenter + new Vector3(0f, 0f, -half);
            var body = Block("Carrito", root.position + Vector3.up * 0.35f, new Vector3(2.6f, 1.7f, 3.2f), CartBlue, bevel: 0.18f);
            body.transform.SetParent(root, true);
            Unbake(body);
            var band = Block("Franja", root.position + Vector3.up * 1.0f, new Vector3(2.66f, 0.35f, 3.26f), CartWhite, bevel: 0.05f);
            band.transform.SetParent(root, true);
            Object.DestroyImmediate(band.GetComponent<BoxCollider>());
            Unbake(band);
            foreach (var w in new[] { new Vector3(-1.1f, 0f, -1.1f), new Vector3(1.1f, 0f, -1.1f), new Vector3(-1.1f, 0f, 1.1f), new Vector3(1.1f, 0f, 1.1f) })
            {
                var wheel = Block("Rueda", root.position + w, new Vector3(0.35f, 0.5f, 0.5f), RailGrey, bevel: 0.15f);
                wheel.transform.SetParent(root, true);
                Object.DestroyImmediate(wheel.GetComponent<BoxCollider>());
                Unbake(wheel);
            }
            var can = Prop("Can", root.position + Vector3.up * 2.05f, 30f, root, 1.3f);
            Unbake(can);
            var rb = root.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var cart = root.gameObject.AddComponent<MovingCart>();
            cart.from = railCenter + new Vector3(0f, 0f, -half);
            cart.to = railCenter + new Vector3(0f, 0f, half);
            cart.speed = 2.6f;
            cart.phase = phase;
            cart.pause = 1.2f;
        }

        /// <summary>Caja de madera con dos franjas oscuras. Se rompe (BreakableCrate) y por eso no se hornea.</summary>
        static BreakableCrate Crate(Vector3 pos, int index)
        {
            var root = new GameObject("Caja " + index).transform;
            root.SetParent(worldRoot, false);
            root.position = pos;
            var box = Block("Caja", pos, new Vector3(2.6f, 2.4f, 2.6f), CrateWood, bevel: 0.14f);
            box.transform.SetParent(root, true);
            Unbake(box);
            box.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            if (propsFbx != null && propsFbx.transform.Find("Crate") != null)
            {
                // Arte v2: la caja de Rodin a la vista; el bloque queda solo como choque (mismo tamaño que antes)
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                var look = Prop("Crate", pos, 0f, root);
                Unbake(look);
                look.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                var crateV2 = root.gameObject.AddComponent<BreakableCrate>();
                crateV2.index = index;
                return crateV2;
            }
            foreach (float y in new[] { 0.55f, 1.65f })
            {
                var band = Block("Tabla", pos + Vector3.up * y, new Vector3(2.66f, 0.22f, 2.66f), CrateBand, bevel: 0.04f);
                band.transform.SetParent(root, true);
                Object.DestroyImmediate(band.GetComponent<BoxCollider>());
                Unbake(band);
            }
            var crate = root.gameObject.AddComponent<BreakableCrate>();
            crate.index = index;
            return crate;
        }

        // ------------------------------------------------------------ Bosque nocturno (escolta)

        const string Snow = "F1ECE4";
        const string SnowPath = "F6E2A2";
        const string SnowPathEdge = "D8BF78";
        const string Dirt = "73492F";
        const string DirtPath = "4D3029";
        const string DirtPathEdge = "5C3A30";
        const string Hedge = "1E8C32";
        const string HedgeDark = "187A2B";
        const string SnowBox = "F3E6CE";
        const string ChocoBox = "4B2E27";
        const string Meadow = "86A85A";

        // Medidas del original, en metros de este juego (1 m del original = 1.5 m aquí; el personaje mide 1.4).
        const float EscortHalfX = 46f;
        const float EscortHalfZ = 32f;

        /// <summary>
        /// Mapa de escolta como el del juego (sacado de las fotos y de la wiki): de noche, nieve del lado Milk y tierra del lado
        /// Choco, separados por setos en fila con huecos chicos, uno grande al centro y dos grandes en las orillas alrededor de un
        /// árbol más grande. No tiene paredes en el borde: protección invisible contra caídas y, afuera, pradera con pinos y piedras.
        /// Cada caracol sale de la orilla de su equipo, junto a sus apariciones, y camina en zigzag hasta su casa en la orilla contraria.
        /// </summary>
        static void BuildEscortMap()
        {
            worldRoot = new GameObject("Mapa").transform;
            var map = worldRoot.gameObject.AddComponent<MapInfo>();
            map.center = new Vector3(0f, 2f, -4f);
            map.orbitRadius = 62f;
            map.orbitHeight = 30f;
            var rnd = new System.Random(42);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // ---- Piso: nieve (Milk) y tierra (Choco); pradera alrededor
            Block("Nieve", new Vector3(0f, -0.6f, -EscortHalfZ * 0.5f), new Vector3(EscortHalfX * 2f, 0.6f, EscortHalfZ), Snow, lightmapScale: 0.8f);
            Block("Tierra", new Vector3(0f, -0.6f, EscortHalfZ * 0.5f), new Vector3(EscortHalfX * 2f, 0.6f, EscortHalfZ), Dirt, lightmapScale: 0.8f);
            var meadow = Block("Pradera", new Vector3(0f, -0.04f, 0f), new Vector3(420f, 0.02f, 420f), Meadow, lightmapScale: 0.01f);
            Object.DestroyImmediate(meadow.GetComponent<BoxCollider>());

            // ---- Protección contra caídas: paredes invisibles en el borde
            InvisibleWall(new Vector3(0f, 0f, -EscortHalfZ - 0.5f), new Vector3(EscortHalfX * 2f + 2f, 12f, 1f));
            InvisibleWall(new Vector3(0f, 0f, EscortHalfZ + 0.5f), new Vector3(EscortHalfX * 2f + 2f, 12f, 1f));
            InvisibleWall(new Vector3(-EscortHalfX - 0.5f, 0f, 0f), new Vector3(1f, 12f, EscortHalfZ * 2f + 2f));
            InvisibleWall(new Vector3(EscortHalfX + 0.5f, 0f, 0f), new Vector3(1f, 12f, EscortHalfZ * 2f + 2f));

            // ---- Caminos de los caracoles en zigzag (el de Choco es el de Milk girado media vuelta)
            var milkPath = new[]
            {
                new Vector2(-42f, -12f), new Vector2(-28f, -12f), new Vector2(-28f, -24f), new Vector2(-10f, -24f), new Vector2(-10f, -10f),
                new Vector2(10f, -10f), new Vector2(10f, -24f), new Vector2(28f, -24f), new Vector2(28f, -12f), new Vector2(42f, -12f),
            };
            var chocoPath = milkPath.Select(v => -v).ToArray();
            PathStrip("Camino Milk", milkPath, SnowPath, SnowPathEdge);
            PathStrip("Camino Choco", chocoPath, DirtPath, DirtPathEdge);
            map.milkSnailPath = milkPath.Select((v, i) => Empty("Paso Milk " + i, new Vector3(v.x, 0.02f, v.y))).ToArray();
            map.chocoSnailPath = chocoPath.Select((v, i) => Empty("Paso Choco " + i, new Vector3(v.x, 0.02f, v.y))).ToArray();

            // ---- Casas: botellas de leche al final de cada camino
            House(new Vector3(44.3f, 0f, -12f), -90f, Team.Milk);
            House(new Vector3(-44.3f, 0f, 12f), 90f, Team.Choco);

            // ---- Setos del medio: columnas altas en fila, con huecos chicos, uno grande al centro
            // y uno grande en cada orilla alrededor de un árbol más grande
            var gaps = new[]
            {
                (-43f, -33f), (-28f, -26.4f), (-19f, -17.4f), (-10.8f, -9.2f), (-3.5f, 3.5f),
                (9.2f, 10.8f), (17.4f, 19f), (26.4f, 28f), (33f, 43f),
            };
            float x = -EscortHalfX;
            foreach (var gap in gaps.Concat(new[] { (EscortHalfX, EscortHalfX) }))
            {
                while (x < gap.Item1 - 0.05f)
                {
                    float w = Mathf.Min(R(1.2f, 1.6f), gap.Item1 - x);
                    float h = R(3.4f, 5f);
                    Vector3 c = new Vector3(x + w * 0.5f, 0f, R(-0.1f, 0.1f));
                    HedgeColumn(c, new Vector3(w + 0.02f, h, R(1.6f, 1.9f)), rnd.NextDouble() < 0.5);
                    // Algunas columnas con un piso más, como las torres de las fotos
                    if (rnd.NextDouble() < 0.18) HedgeColumn(c + Vector3.up * h, new Vector3(w * 0.7f, R(0.9f, 1.4f), 1.2f), rnd.NextDouble() < 0.5);
                    x += w;
                }
                x = gap.Item2;
            }
            BigHedgeTree(new Vector3(-38f, 0f, 0f));
            BigHedgeTree(new Vector3(38f, 0f, 0f));

            // ---- Coberturas del lado Milk; el lado Choco es el mismo girado media vuelta.
            // Cajas largas de 2.2 a 2.6 m (más altas que el personaje) y setos de 1.2 a 1.6 m (se suben de un salto).
            var cover = new (Vector2 pos, Vector3 size, bool hedge, float y)[]
            {
                // Cajas largas
                (new Vector2(-34f, -18f), new Vector3(7f, 2.4f, 2.4f), false, 0f),
                (new Vector2(-20f, -17f), new Vector3(2.4f, 2.4f, 6f), false, 0f),
                (new Vector2(-2f, -17f), new Vector3(8f, 2.2f, 2.6f), false, 0f),
                (new Vector2(16f, -17f), new Vector3(2.6f, 2.4f, 7f), false, 0f),
                (new Vector2(34f, -28f), new Vector3(7f, 2.3f, 2.4f), false, 0f),
                (new Vector2(-20f, -29f), new Vector3(8f, 2.2f, 2.4f), false, 0f),
                (new Vector2(0f, -29f), new Vector3(6f, 2.2f, 2.4f), false, 0f),
                // Setos
                (new Vector2(-33f, -6.5f), new Vector3(3.5f, 1.5f, 2.2f), true, 0f),
                (new Vector2(-22f, -5f), new Vector3(4f, 1.4f, 2.4f), true, 0f),
                (new Vector2(-4f, -4.5f), new Vector3(3f, 1.5f, 3f), true, 0f),
                (new Vector2(16f, -5f), new Vector3(4.5f, 1.5f, 2.2f), true, 0f),
                (new Vector2(30f, -5f), new Vector3(3f, 1.4f, 3f), true, 0f),
                (new Vector2(-32f, -28f), new Vector3(3f, 1.5f, 2.5f), true, 0f),
                (new Vector2(22f, -30f), new Vector3(3.5f, 1.4f, 2.4f), true, 0f),
                (new Vector2(40f, -27f), new Vector3(3f, 1.5f, 3f), true, 0f),
                // Setos de dos pisos
                (new Vector2(-15f, -17f), new Vector3(3.5f, 1.5f, 3f), true, 0f),
                (new Vector2(-15f, -17f), new Vector3(2.2f, 1.2f, 2f), true, 1.5f),
                (new Vector2(24f, -18f), new Vector3(3.5f, 1.5f, 3.5f), true, 0f),
                (new Vector2(24f, -18f), new Vector3(2.2f, 1.2f, 2.2f), true, 1.5f),
                (new Vector2(40f, -5f), new Vector3(3.5f, 1.5f, 3f), true, 0f),
                (new Vector2(40f, -5f), new Vector3(2f, 1.1f, 2f), true, 1.5f),
                // Torre de la esquina
                (new Vector2(-40f, -28f), new Vector3(4f, 2.8f, 4f), true, 0f),
                (new Vector2(-40f, -28f), new Vector3(3f, 1.4f, 3f), true, 2.8f),
                // Setos bajitos
                (new Vector2(-14f, -2.8f), new Vector3(2f, 1.2f, 2f), true, 0f),
                (new Vector2(8f, -3f), new Vector3(2.2f, 1.2f, 2f), true, 0f),
                (new Vector2(-26f, -2.8f), new Vector3(2f, 1.2f, 1.8f), true, 0f),
                (new Vector2(36f, -18f), new Vector3(2f, 1.2f, 2f), true, 0f),
            };
            foreach (var c in cover)
            {
                foreach (int side in new[] { 1, -1 })
                {
                    Vector3 basePos = new Vector3(c.pos.x * side, c.y, c.pos.y * side);
                    string color = c.hedge ? (rnd.NextDouble() < 0.5 ? Hedge : HedgeDark) : side > 0 ? SnowBox : ChocoBox;
                    var go = Block(c.hedge ? "Seto" : "Caja", basePos, c.size, color);
                    go.AddComponent<FadeBlock>();
                }
            }

            // ---- Afuera: pinos y piedras sobre la pradera, como en las fotos
            var outside = new GameObject("Bosque de afuera").transform;
            outside.SetParent(worldRoot, false);
            for (int i = 0; i < 170; i++)
            {
                Vector3 p = new Vector3(R(-95f, 95f), 0f, R(-80f, 80f));
                if (Mathf.Abs(p.x) < EscortHalfX + 4f && Mathf.Abs(p.z) < EscortHalfZ + 4f) continue;
                var pine = Prop("Pine", p, R(0f, 360f), outside, R(0.85f, 1.3f));
                MarkBaked(pine, 0.12f);
            }
            for (int i = 0; i < 70; i++)
            {
                Vector3 p = new Vector3(R(-70f, 70f), -0.03f, R(-60f, 60f));
                if (Mathf.Abs(p.x) < EscortHalfX + 1.5f && Mathf.Abs(p.z) < EscortHalfZ + 1.5f) continue;
                var rock = Prop("Rock", p, R(0f, 360f), outside, R(0.6f, 1.5f));
                MarkBaked(rock, 0.2f);
            }

            // ---- Apariciones junto a la salida del caracol propio (en el original el caracol sale al lado)
            // Arte v2: cobertura agrupada (plano E01), fuera de la vía del caracol (z de -8 a -26 del lado Leche)
            for (int side = -1; side <= 1; side += 2)
            {
                float s = -side;
                Cover("WallL", new Vector3(-34f * s, 0f, -29f * s), side < 0 ? 0f : 180f, 1.2f);
                Cover("Hedge", new Vector3(-18f * s, 0f, -29.5f * s), 0f, 1.6f);
                Cover("WallL", new Vector3(0f, 0f, -29f * s), side < 0 ? 0f : 180f, 1.2f);
                Cover("Crate", new Vector3(3f * s, 0f, -29.5f * s), 0f, 0.5f);
                Cover("Hedge", new Vector3(18f * s, 0f, -29.5f * s), 0f, 1.6f);
                Cover("Crate", new Vector3(34f * s, 0f, -28.5f * s), 20f, 0.5f);
                Cover("Crate", new Vector3(-20f * s, 0f, -5f * s), -15f, 0.5f);
                Cover("Hedge", new Vector3(20f * s, 0f, -5f * s), 0f, 1.0f);
            }

            var milkSpawns = new[] { new Vector2(-40f, -17f), new Vector2(-37.5f, -19.5f), new Vector2(-40f, -21.5f), new Vector2(-37.5f, -7f), new Vector2(-40f, -4.5f) };
            map.milkSpawns = milkSpawns.Select(v => Empty("Aparición Milk", new Vector3(v.x, 0.06f, v.y), 90f)).ToArray();
            map.chocoSpawns = milkSpawns.Select(v => Empty("Aparición Choco", new Vector3(-v.x, 0.06f, -v.y), -90f)).ToArray();
            map.practiceBot = Empty("Muñeco de práctica", new Vector3(-22f, 0.06f, -9f), -90f);
            map.milkCanHomes = new Transform[0];
            map.chocoCanHomes = new Transform[0];
        }

        /// <summary>Pared sin dibujo: solo choca. Es la protección contra caídas del original.</summary>
        static void InvisibleWall(Vector3 baseCenter, Vector3 size)
        {
            var go = new GameObject("Borde invisible");
            go.transform.SetParent(worldRoot, false);
            go.transform.position = baseCenter + Vector3.up * size.y * 0.5f;
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>El árbol grande de cada orilla del seto: bloques apilados.</summary>
        static void BigHedgeTree(Vector3 pos)
        {
            HedgeColumn(pos, new Vector3(4f, 5f, 4f), false);
            HedgeColumn(pos + Vector3.up * 5f, new Vector3(3.2f, 1.6f, 3.2f), true);
            HedgeColumn(pos + Vector3.up * 6.6f, new Vector3(2.2f, 1.2f, 2.2f), false);
        }

        /// <summary>Franja del camino con un borde un poco más oscuro, sin colisión.</summary>
        static void PathStrip(string name, Vector2[] points, string inner, string edge)
        {
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                Vector2 mid = (a + b) * 0.5f;
                bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.y - a.y);
                float length = (b - a).magnitude;
                foreach (var (width, height, color) in new[] { (3.4f, 0.012f, edge), (2.7f, 0.022f, inner) })
                {
                    Vector3 size = alongX ? new Vector3(length + width, height, width) : new Vector3(width, height, length + width);
                    var go = Block(name, new Vector3(mid.x, 0f, mid.y), size, color, lightmapScale: 0.6f);
                    Object.DestroyImmediate(go.GetComponent<BoxCollider>());
                }
            }
        }

        static void HedgeColumn(Vector3 baseCenter, Vector3 size, bool dark)
        {
            // Seto con las esquinas bien redondeadas, como un arbusto podado.
            var go = Block("Seto", baseCenter, size, dark ? HedgeDark : Hedge, lightmapScale: 0.8f, bevel: Mathf.Min(0.24f, Mathf.Min(size.x, size.z) * 0.18f));
            go.AddComponent<FadeBlock>();
            if (propsFbx != null && propsFbx.transform.Find("Hedge") != null)
            {
                // Arte v2: el seto de Rodin estirado al tamaño del bloque; el bloque queda solo como choque
                Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
                bool alongZ = size.z > size.x;
                var look = Prop("Hedge", baseCenter, alongZ ? 90f : 0f, go.transform.parent);
                look.transform.localScale = alongZ
                    ? new Vector3(size.z / 2.4f, size.y / 1.1f, size.x / 1.0f)
                    : new Vector3(size.x / 2.4f, size.y / 1.1f, size.z / 1.0f);
                MarkBaked(look);
            }
        }

        /// <summary>Casa del caracol: botella cuadrada con un arco de puerta hacia su camino.</summary>
        static void House(Vector3 pos, float yaw, Team team)
        {
            var root = new GameObject("Casa " + team).transform;
            root.SetParent(worldRoot, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(2.3f, 3.8f, 2.3f);
            collider.center = new Vector3(0f, 1.9f, 0f);
            var slots = new Dictionary<string, Material>
            {
                { "m_house_milk", Toon(team == Team.Milk ? "F4F0E2" : "6A3A2A") },
            };
            var liquid = Part(propsFbx, "House_Liquid", root, slots);
            liquid.transform.localPosition = Vector3.up * 0.05f;
            liquid.transform.localScale = new Vector3(1f, 1.35f, 1f);
            var glass = Part(propsFbx, "House_Glass", root, slots);
            glass.transform.localPosition = Vector3.zero;
            var door = Part(propsFbx, "House_Door", root, slots);
            door.transform.localPosition = Vector3.zero;
            MarkBaked(door);
        }

        // ------------------------------------------------------------ Granja (captura la leche)

        // Alturas: plataformas de equipo a 0, la de abajo 4.5 m más baja y la de arriba (techo) a 8 m
        const float FarmLowY = -4.5f;
        const string FloorLow = "86C35C";
        const string CakeSponge = "6B4430";

        /// <summary>
        /// La granja flotante del original, con sus 4 plataformas (según la wiki y las fotos):
        /// - Milk (crema) y Choco (chocolate), cada una con 3 vacas, 4 árboles, su botella al fondo al centro
        ///   y una placa de salto en la orilla que da al centro, que lanza a la plataforma de arriba.
        /// - Arriba (techo): 3 vacas y 2 árboles. De su parte de abajo cuelga una pared de botellas de vidrio
        ///   que no deja pelear directo de una base a la otra.
        /// - Abajo (más baja, entre las dos bases): 2 vacas, 4 árboles y 4 placas en las esquinas que suben a las bases.
        /// Cada equipo tiene 4 lecheras en fila al fondo de la base rival.
        /// </summary>
        static MapInfo BuildMap()
        {
            worldRoot = new GameObject("Mapa").transform;
            var map = worldRoot.gameObject.AddComponent<MapInfo>();
            map.center = new Vector3(0f, 2f, 0f);
            map.orbitRadius = 74f;
            map.orbitHeight = 26f;

            // ---- Plataformas
            const float teamSlab = 6f;
            // Arte v2: islas como pastel (biblia de arte): capa de arriba del color del piso y bizcocho de chocolate debajo
            const float topLayer = 0.9f;
            Block("Base Milk", new Vector3(0f, -topLayer, -42f), new Vector3(50f, topLayer, 40f), FloorCream, lightmapScale: 0.8f);
            Block("Base Choco", new Vector3(0f, -topLayer, 42f), new Vector3(50f, topLayer, 40f), FloorChoco, lightmapScale: 0.8f);
            foreach (float z in new[] { -42f, 42f })
                Block("Bizcocho", new Vector3(0f, -teamSlab, z), new Vector3(49.4f, teamSlab - topLayer, 39.4f), CakeSponge, lightmapScale: 0.3f);
            Block("Plataforma de abajo", new Vector3(0f, FarmLowY - SlabThickness, 0f), new Vector3(46f, SlabThickness, 44f), FloorLow, lightmapScale: 0.8f);
            Block("Bizcocho", new Vector3(0f, FarmLowY - SlabThickness - 3.5f, 0f), new Vector3(45.4f, 3.5f, 43.4f), CakeSponge, lightmapScale: 0.3f);
            // La de arriba llega justo hasta la orilla de cada base (antes quedaba un hueco de 6 m entre las dos)
            Block("Plataforma de arriba", new Vector3(0f, RoofY - 1.2f, 0f), new Vector3(44f, 1.2f, 44f), RoofTop, lightmapScale: 0.8f);

            // ---- Pared de botellas vacías colgando de la plataforma de arriba (con sus tapas grises)
            var glassMat = ShaderMat("Glass", "MilkArena/Glass");
            const float glassBottom = 0.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 15.2f;
                for (int i = 0; i < 7; i++)
                {
                    float bx = -18.6f + i * 6.2f;
                    var crown = Prop("Crown", new Vector3(bx, RoofY - 1.2f, z), side < 0 ? 0f : 180f);
                    MarkBaked(crown, 0.5f);
                    var frame = Block("Marco", new Vector3(bx - 3.1f, glassBottom, z), new Vector3(0.05f, RoofY - 1.2f - glassBottom, 0.05f), GlassFrame);
                    Object.DestroyImmediate(frame.GetComponent<BoxCollider>());
                }
                var lastFrame = Block("Marco", new Vector3(21.7f, glassBottom, z), new Vector3(0.05f, RoofY - 1.2f - glassBottom, 0.05f), GlassFrame);
                Object.DestroyImmediate(lastFrame.GetComponent<BoxCollider>());
                var pane = new GameObject("Pared de botellas");
                pane.transform.SetParent(worldRoot, false);
                float h = RoofY - 1.2f - glassBottom;
                pane.transform.position = new Vector3(0f, glassBottom + h * 0.5f, z);
                var mesh = MilkMeshKit.RoundedBox("Vidrio", new Vector3(43.4f, h, 0.08f), 0f, 1);
                pendingMeshes.Add(mesh);
                pane.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = pane.AddComponent<MeshRenderer>();
                r.sharedMaterial = glassMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                pane.AddComponent<BoxCollider>().size = new Vector3(43.4f, h, 0.4f);
            }

            // ---- Placas de salto: una por base hacia arriba, y cuatro en las esquinas de abajo hacia las bases
            // Las de las bases van 8 m antes de la orilla para que el salto pase por encima de la plataforma de arriba
            Pad(new Vector3(0f, 0f, -30f), 0f, new Vector3(0f, RoofY + 0.05f, -10f));
            Pad(new Vector3(0f, 0f, 30f), 180f, new Vector3(0f, RoofY + 0.05f, 10f));
            foreach (float px in new[] { -19f, 19f })
            {
                Pad(new Vector3(px, FarmLowY, -18.5f), 180f, new Vector3(px, 0.05f, -29f));
                Pad(new Vector3(px, FarmLowY, 18.5f), 0f, new Vector3(px, 0.05f, 29f));
            }

            // ---- Base Milk: 3 vacas y 4 árboles. La de Choco es la misma girada media vuelta.
            var teamCows = new[] { (new Vector2(-14f, -36f), 20f), (new Vector2(13f, -42f), 200f), (new Vector2(-8f, -29f), 90f) };
            var teamTrees = new[] { new Vector2(7f, -31f), new Vector2(-19f, -46f), new Vector2(19f, -51f), new Vector2(-9f, -40f) };
            foreach (int side in new[] { 1, -1 })
            {
                foreach (var (p, yaw) in teamCows) Cow(new Vector3(p.x * side, 0f, p.y * side), side > 0 ? yaw : yaw + 180f);
                foreach (var p in teamTrees) Tree(new Vector3(p.x * side, 0f, p.y * side));
            }

            // ---- Arriba: 3 vacas y 2 árboles
            Cow(new Vector3(-12f, RoofY, -4f), 35f);
            Cow(new Vector3(12f, RoofY, 4f), 215f);
            Cow(new Vector3(1f, RoofY, 0f), 90f);
            Tree(new Vector3(-16f, RoofY, 8f));
            Tree(new Vector3(16f, RoofY, -8f));

            // ---- Abajo: 2 vacas y 4 árboles
            Cow(new Vector3(-9f, FarmLowY, 6f), 20f);
            Cow(new Vector3(9f, FarmLowY, -6f), 200f);
            Tree(new Vector3(-14f, FarmLowY, -9f));
            Tree(new Vector3(14f, FarmLowY, 9f));
            Tree(new Vector3(4f, FarmLowY, 13f));
            Tree(new Vector3(-4f, FarmLowY, -13f));

            // ---- Arte v2: grupos de cobertura (plano G01 de la biblia): pieza alta + pieza saltable y salidas a los lados.
            // En espejo (rotación de 180°) para que los dos equipos tengan lo mismo.
            for (int side = -1; side <= 1; side += 2)
            {
                float s = side;
                Cover("WallL", new Vector3(-15f * s, 0f, -40f * s), side < 0 ? 0f : 180f, 1.4f);
                Cover("Hedge", new Vector3(-10.5f * s, 0f, -37f * s), side < 0 ? 0f : 180f, 1.0f);
                // Cajas-escalón junto a los muros: se puede subir encima y disparar desde arriba
                Cover("Crate", new Vector3(-18.6f * s, 0f, -42.5f * s), 0f, 0.5f);
                Cover("Crate", new Vector3(18.6f * s, 0f, -42.5f * s), 0f, 0.5f);
                Cover("WallL", new Vector3(15f * s, 0f, -40f * s), side < 0 ? 90f : 270f, 1.4f);
                Cover("Hedge", new Vector3(10.5f * s, 0f, -37f * s), side < 0 ? 0f : 180f, 1.0f);
                Cover("Crate", new Vector3(-6f * s, 0f, -27f * s), 15f, 0.5f);
                Cover("Crate", new Vector3(6f * s, 0f, -27f * s), -10f, 0.5f);
                Cover("Hedge", new Vector3(-21f * s, 0f, -50f * s), 90f, 1.6f);
                Cover("Hedge", new Vector3(21f * s, 0f, -50f * s), 90f, 1.6f);
                // Abajo: muro a cada lado y setos al centro para cruzar cubierto
                Cover("WallL", new Vector3(-18f * s, FarmLowY, 2f * s), side < 0 ? 90f : 270f, 1.4f);
                Cover("Hedge", new Vector3(0f, FarmLowY, 7f * s), 0f, 1.6f);
                Cover("Crate", new Vector3(-6f * s, FarmLowY, -1f * s), 30f, 0.5f);
                // Arriba: setos cortos que obligan a moverse para cambiar de ángulo
                Cover("Hedge", new Vector3(-6f * s, RoofY, -11f * s), 0f, 1.0f);
            }

            // ---- Botellas de cada equipo, al fondo al centro de su base
            map.milkJar = Jar(new Vector3(0f, 0f, -50f));
            map.chocoJar = Jar(new Vector3(0f, 0f, 50f));
            map.milkJarLiquid = map.milkJar.Find("Jar_Liquid");
            map.chocoJarLiquid = map.chocoJar.Find("Jar_Liquid");

            // ---- 4 lecheras de cada equipo, en fila al fondo de la base rival
            float[] row = { -13f, -8.5f, 8.5f, 13f };
            map.milkCanHomes = row.Select((cx, i) => Empty("Lechera Milk " + (i + 1), new Vector3(-cx, 0.02f, 55f))).ToArray();
            map.chocoCanHomes = row.Select((cx, i) => Empty("Lechera Choco " + (i + 1), new Vector3(cx, 0.02f, -55f))).ToArray();

            // ---- Apariciones detrás de la botella propia
            var spawns = new[] { new Vector2(-4f, -57f), new Vector2(4f, -57f), new Vector2(-2f, -59f), new Vector2(2f, -59f), new Vector2(0f, -56f) };
            map.milkSpawns = spawns.Select(v => Empty("Aparición Milk", new Vector3(v.x, 0.06f, v.y), 0f)).ToArray();
            map.chocoSpawns = spawns.Select(v => Empty("Aparición Choco", new Vector3(-v.x, 0.06f, -v.y), 180f)).ToArray();

            return map;
        }
    }
}
