#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Reconstruye la presentación de la arena actual según el video de gameplay, sin tocar el disparo.</summary>
public static class ArenaReferencePass
{
    const string Materials = "Assets/Art/Materials/AZ_";

    [MenuItem("Arena Zero/Aplicar presentacion del gameplay de referencia")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var player = Object.FindFirstObjectByType<ArenaPlayer>();
        if (player == null) throw new System.InvalidOperationException("Abre TrainingArena antes de aplicar el pase visual.");

        var milk = Tint("milk_ground", new Color(.88f, .85f, .84f));
        var cocoa = Tint("cocoa_ground", new Color(.51f, .36f, .40f));
        var blue = Tint("reference_blue", new Color(.05f, .16f, .62f));
        var green = Tint("reference_green", new Color(.04f, .40f, .12f));
        var pale = Tint("reference_pale", new Color(.73f, .72f, .75f));
        var dark = Tint("reference_dark", new Color(.29f, .22f, .27f));
        var water = Tint("reference_horizon", new Color(.12f, .47f, .87f));
        var tree = Tint("reference_tree", new Color(.10f, .38f, .71f));
        var cloud = Tint("reference_cloud", new Color(.96f, .96f, .98f));
        var bark = Tint("reference_bark", new Color(.33f, .26f, .27f));

        Tint("floor_mint", new Color(.54f, .39f, .43f));
        Tint("platform_light", new Color(.75f, .73f, .76f));
        Tint("platform_lip", new Color(.66f, .65f, .69f));
        Tint("cover_coral", new Color(.34f, .25f, .29f));
        Tint("cover_navy", new Color(.08f, .19f, .60f));
        Tint("grid_lines", new Color(.54f, .39f, .43f));
        Tint("nimbo_body", new Color(.95f, .93f, .90f));
        Tint("nimbo_face", new Color(.98f, .96f, .94f));
        Tint("nimbo_boot", new Color(.94f, .92f, .88f));
        Tint("nimbo_trim", new Color(.07f, .65f, .68f));
        Tint("coral_body", new Color(.48f, .33f, .29f));
        Tint("coral_face", new Color(.66f, .48f, .39f));
        Tint("coral_boot", new Color(.35f, .23f, .23f));
        Tint("coral_trim", new Color(.27f, .18f, .22f));
        Tint("rifle_navy", new Color(.19f, .21f, .22f));
        Tint("rifle_gold", new Color(.07f, .08f, .09f));
        Tint("rifle_cyan", new Color(.52f, .40f, .24f));

        Transform world = Find(player.transform.root, "ESCENARIO - cajas y plataformas editables");
        foreach (Transform t in world.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("línea rejilla") || t.name.StartsWith("RUTA DE LECHE") ||
                t.name.StartsWith("BORDE CACAO") || t.name.StartsWith("Placa "))
                t.gameObject.SetActive(false);
        }
        SetMaterial(world, "PISO - plano jugable", cocoa);
        SetMaterial(world, "ZONA LECHE - suelo sur", milk);
        SetMaterial(world, "ZONA CACAO - suelo norte", cocoa);
        SetMaterial(world, "Límite sur", milk);
        SetMaterial(world, "Límite norte", blue);
        SetMaterial(world, "Límite oeste", pale);
        SetMaterial(world, "Límite este", blue);
        // Los colliders de los límites siguen protegiendo la arena; su fachada alta se sustituye por un borde bajo.
        Find(world, "Límite norte").GetComponent<MeshRenderer>().enabled = false;
        Find(world, "Límite oeste").GetComponent<MeshRenderer>().enabled = false;
        Find(world, "Límite este").GetComponent<MeshRenderer>().enabled = false;
        SetMaterial(world, "Plataforma SALTABLE BAJA (1.05 m)", pale);
        SetMaterial(world, "Plataforma SALTABLE MEDIA (1.55 m)", pale);
        SetMaterial(world, "Plataforma SALTABLE más alta (1.85 m)", pale);
        SetMaterial(world, "MURO ALTO INSALTABLE (3.7 m)", dark);
        SetMaterial(world, "MURO ALTO INSALTABLE (3.25 m)", dark);
        SetMaterial(world, "Caja cubierta 1", dark);
        SetMaterial(world, "Caja cubierta 2", pale);
        SetMaterial(world, "Caja cubierta 3", dark);

        var scenery = world.Find("AZ - decorado gameplay");
        if (scenery == null)
        {
            scenery = new GameObject("AZ - decorado gameplay").transform;
            scenery.SetParent(world, false);
            Block(scenery, "Terreno azul exterior", new Vector3(0, -.67f, 0),
                new Vector3(92f, .18f, 92f), water, false);
            // Fachadas de bloques y pilares visibles en la referencia. Conservan el recorrido central.
            Block(scenery, "Bloque azul oeste", new Vector3(-15.7f, 2.2f, 7.5f),
                new Vector3(2.4f, 4.4f, 4.2f), blue, true);
            Block(scenery, "Bloque azul noreste", new Vector3(15.4f, 2.5f, 12f),
                new Vector3(2.5f, 5f, 4.3f), blue, true);
            Block(scenery, "Cubo cacao central", new Vector3(4.0f, 1.15f, 10.5f),
                new Vector3(2.7f, 2.3f, 2.9f), dark, true);
            Block(scenery, "Cubo crema oeste", new Vector3(-10.5f, 1.0f, -11.0f),
                new Vector3(2.6f, 2f, 3f), pale, true);
            GreenPillar(scenery, new Vector3(-14f, 0f, 3.5f), green, bark);
            GreenPillar(scenery, new Vector3(12.8f, 0f, 6.5f), green, bark);
            GreenPillar(scenery, new Vector3(-6.8f, 0f, 15f), green, bark);
            GreenPillar(scenery, new Vector3(14f, 0f, -12f), green, bark);
            for (int i = 0; i < 15; i++)
            {
                float angle = i * Mathf.PI * 2f / 15f;
                var pos = new Vector3(Mathf.Cos(angle) * 27f, 0f, Mathf.Sin(angle) * 27f);
                SoftTree(scenery, pos, tree, bark);
            }
            for (int i = 0; i < 6; i++)
            {
                float x = -24f + i * 10f;
                var c = ArenaVisuals.Shape(PrimitiveType.Sphere, "Nube clara", scenery,
                    new Vector3(x, 13f + i % 2 * 2f, 35f), new Vector3(5f, .55f, 1.7f), cloud);
                c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        if (scenery.Find("Borde azul norte") == null)
        {
            Block(scenery, "Borde azul norte", new Vector3(0f,.12f,18.7f),
                new Vector3(38f,.36f,.48f), blue, false);
            Block(scenery, "Borde azul oeste", new Vector3(-18.7f,.12f,0f),
                new Vector3(.48f,.36f,38f), blue, false);
            Block(scenery, "Borde azul este", new Vector3(18.7f,.12f,0f),
                new Vector3(.48f,.36f,38f), blue, false);
            for (int i = 0; i < 8; i++)
            {
                float x = -25f + i * 7f;
                ArenaVisuals.Shape(PrimitiveType.Sphere, "Colina azul distante", scenery,
                    new Vector3(x,-.30f,24f + i%3*4f), new Vector3(5f,1.3f,3.6f), water);
            }
        }
        foreach (Transform t in scenery.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != "Nube clara") continue;
            t.localScale = new Vector3(2.7f,1.15f,1.6f);
            if (t.Find("Copo izquierdo") != null) continue;
            ArenaVisuals.Shape(PrimitiveType.Sphere, "Copo izquierdo", t,
                new Vector3(-.52f,-.08f,0f), new Vector3(.68f,.72f,.82f), cloud);
            ArenaVisuals.Shape(PrimitiveType.Sphere, "Copo derecho", t,
                new Vector3(.52f,-.07f,0f), new Vector3(.68f,.68f,.82f), cloud);
        }

        // Tres rivales locales comparten el mismo rig y reglas de daño; se mueven y responden al jugador.
        const string botPrefabPath = "Assets/Prefabs/TrainingDummy.prefab";
        var botPrefab = PrefabUtility.LoadPrefabContents(botPrefabPath);
        try
        {
            if (botPrefab.GetComponent<ArenaSounds>() == null) botPrefab.AddComponent<ArenaSounds>();
            if (botPrefab.GetComponent<ArenaBotAI>() == null) botPrefab.AddComponent<ArenaBotAI>();
            PrefabUtility.SaveAsPrefabAsset(botPrefab, botPrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(botPrefab); }
        ArenaDummy center = null;
        foreach (var candidate in Object.FindObjectsByType<ArenaDummy>(FindObjectsSortMode.None))
            if (candidate.name.Contains("inmóvil") || candidate.name == "BOT CACAO CENTRAL")
            { center = candidate; break; }
        if (center == null) throw new System.InvalidOperationException("Falta el rival central.");
        center.name = "BOT CACAO CENTRAL";
        if (center.GetComponent<ArenaSounds>() == null) center.gameObject.AddComponent<ArenaSounds>();
        if (center.GetComponent<ArenaBotAI>() == null) center.gameObject.AddComponent<ArenaBotAI>();
        AddBot(center.transform.parent, "BOT CACAO OESTE", new Vector3(-7f,0f,12f), botPrefabPath);
        AddBot(center.transform.parent, "BOT CACAO ESTE", new Vector3(6f,0f,12f), botPrefabPath);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.62f, .62f, .66f);
        RenderSettings.reflectionIntensity = .48f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.73f, .83f, .96f);
        RenderSettings.fogStartDistance = 30f;
        RenderSettings.fogEndDistance = 72f;
        RenderSettings.skybox = null;
        var camera = Object.FindFirstObjectByType<ArenaLook>().viewCamera;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.72f, .83f, .96f);
        EditorUtility.SetDirty(camera);
        var light = Find(player.transform.root, "Sol - luz suave").GetComponent<Light>();
        light.intensity = 1.18f;
        light.color = new Color(1f, .95f, .91f);
        light.shadowStrength = .55f;
        EditorUtility.SetDirty(light);

        ArenaAvatarFactory.RefreshCharacterMeshes();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA ZERO] Presentación del gameplay de referencia guardada en TrainingArena.");
    }

    static Material Tint(string key, Color color)
    {
        string path = Materials + key + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader) { name = "AZ_" + key };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .30f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        throw new System.InvalidOperationException("Falta objeto " + name);
    }

    static void SetMaterial(Transform root, string name, Material material)
    {
        var renderer = Find(root, name).GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
    }

    static void Block(Transform parent, string name, Vector3 pos, Vector3 size,
        Material material, bool collision)
    {
        ArenaVisuals.Shape(PrimitiveType.Cube, name, parent, pos, size, material, collision);
    }

    static void GreenPillar(Transform parent, Vector3 pos, Material crown, Material bark)
    {
        var group = new GameObject("Pilar verde - cobertura").transform;
        group.SetParent(parent, false);
        group.localPosition = pos;
        Block(group, "Tronco", new Vector3(0f, .42f, 0f), new Vector3(.35f, .84f, .35f), bark, true);
        Block(group, "Copa rectangular", new Vector3(0f, 2.18f, 0f), new Vector3(.95f, 3.38f, .93f), crown, true);
    }

    static void SoftTree(Transform parent, Vector3 pos, Material crown, Material bark)
    {
        var group = new GameObject("Arbol azul del horizonte").transform;
        group.SetParent(parent, false);
        group.localPosition = pos;
        float height = 1.2f + (Mathf.Abs(pos.x) % 3f) * .25f;
        ArenaVisuals.Shape(PrimitiveType.Cylinder, "Tallo", group, new Vector3(0f, height * .5f, 0f),
            new Vector3(.18f, height * .5f, .18f), bark);
        ArenaVisuals.Shape(PrimitiveType.Sphere, "Copa", group, new Vector3(0f, height + .25f, 0f),
            new Vector3(1.1f, .82f, 1.0f), crown);
    }

    static void AddBot(Transform parent, string name, Vector3 position, string prefabPath)
    {
        if (parent.Find(name) != null) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var clone = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
        clone.name = name;
        clone.transform.SetParent(parent, false);
        clone.transform.position = position;
        clone.transform.rotation = Quaternion.Euler(0f,180f,0f);
    }
}
#endif
