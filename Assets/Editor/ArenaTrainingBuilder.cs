#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Crea la primera escena persistente sin tocar la escena Alpha original.</summary>
public static class ArenaTrainingBuilder
{
    public const string ScenePath = "Assets/Scenes/TrainingArena.unity";

    [MenuItem("Arena Zero/Crear TrainingArena persistente")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[ARENA ZERO] Sal de Play Mode antes de crear TrainingArena.");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            Debug.Log("[ARENA ZERO] TrainingArena ya existe; se conservan los cambios hechos a mano.");
            EditorSceneManager.OpenScene(ScenePath);
            return;
        }
        if (SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogError("[ARENA ZERO] Guarda la escena activa antes de crear TrainingArena.");
            return;
        }

        Folder("Assets", "Art");
        Folder("Assets/Art", "Meshes");
        Folder("Assets/Art", "Animations");
        Folder("Assets/Art", "Materials");
        Folder("Assets", "Prefabs");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("ARENA ZERO - RAIZ ALPHA 0.2");
        var builder = root.AddComponent<ArenaBootstrap>();
        builder.BuildForEditor();
        Object.DestroyImmediate(builder);
        var player = root.GetComponentInChildren<ArenaPlayer>();
        var dummy = root.GetComponentInChildren<ArenaDummy>();
        if (player == null || dummy == null) throw new System.InvalidOperationException("Faltó jugador o rival al construir la escena.");
        var gun = player.GetComponent<ArenaGun>();
        var hud = root.GetComponentInChildren<ArenaHUD>();
        AnimatorController controller = ArenaAvatarFactory.CreateController();

        Object.DestroyImmediate(player.artRoot.gameObject);
        var playerVisual = ArenaAvatarFactory.Create(player.transform, false, controller,
            out Transform gunPivot, out Transform muzzle, out ArenaAvatarMotion motion);
        player.artRoot = playerVisual.transform;
        player.gunPivot = gunPivot;
        player.avatarMotion = motion;
        motion.player = player;
        motion.look = player.look;
        var rollFx = player.gameObject.AddComponent<ArenaRollVFX>();
        player.rollVfx = rollFx;
        gun.muzzle = muzzle;

        Object.DestroyImmediate(dummy.model.gameObject);
        var enemyVisual = ArenaAvatarFactory.Create(dummy.transform, true, controller,
            out _, out _, out _);
        dummy.Initialize(enemyVisual.transform);
        dummy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        // Render Settings quedan serializados en la escena. No se crean cámaras adicionales.
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.56f, .66f, .78f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.76f, .88f, .98f);
        RenderSettings.fogStartDistance = 18f;
        RenderSettings.fogEndDistance = 80f;

        SaveMaterials(root);
        SavePrefab(gunPivot.gameObject, "Rifle");
        SavePrefab(player.gameObject, "PlayerAvatar");
        SavePrefab(dummy.gameObject, "TrainingDummy");
        if (hud != null) SavePrefab(hud.gameObject, "TrainingHUDCamera");
        SaveNamed(root.transform, "Plataforma SALTABLE BAJA (1.05 m)", "CoverLow");
        SaveNamed(root.transform, "Plataforma SALTABLE MEDIA (1.55 m)", "CoverMid");
        SaveNamed(root.transform, "MURO ALTO INSALTABLE (3.7 m)", "WallHigh");

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Unity no pudo guardar " + ScenePath);
        EditorBuildSettings.scenes = new[] {
            new EditorBuildSettingsScene(ScenePath, true),
            new EditorBuildSettingsScene("Assets/Scenes/ARENA_ZERO_ALPHA.unity", false)
        };
        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA ZERO] TrainingArena persistente guardada: jugador, dummy, rifle, coberturas y HUD. Una sola cámara.");
    }

    static void Folder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
    }

    static void SaveMaterials(GameObject root)
    {
        var seen = new HashSet<Material>();
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        foreach (var material in renderer.sharedMaterials)
        {
            if (material == null || !seen.Add(material) || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material))) continue;
            string safe = material.name.Replace("/", "_").Replace("\\", "_").Replace(":", "_");
            string path = "Assets/Art/Materials/" + safe + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
                AssetDatabase.CreateAsset(material, path);
        }
    }

    static void SaveNamed(Transform root, string objectName, string prefabName)
    {
        foreach (var candidate in root.GetComponentsInChildren<Transform>())
        {
            if (candidate.name != objectName) continue;
            SavePrefab(candidate.gameObject, prefabName);
            return;
        }
        Debug.LogWarning("[ARENA ZERO] No se encontró " + objectName);
    }

    static void SavePrefab(GameObject instance, string name)
    {
        string path = "Assets/Prefabs/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            PrefabUtility.SaveAsPrefabAssetAndConnect(instance, path, InteractionMode.AutomatedAction);
    }

    [MenuItem("Arena Zero/Actualizar rifle manos y rodada")]
    public static void TuneRifleAndHands()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        ArenaAvatarFactory.CreateController();
        string playerPath = "Assets/Prefabs/PlayerAvatar.prefab";
        string riflePath = "Assets/Prefabs/Rifle.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(playerPath) == null) return;
        var rifle = PrefabUtility.LoadPrefabContents(riflePath);
        try
        {
            var rightGrip = Find(rifle.transform, "RightHandGrip");
            var leftGrip = Find(rifle.transform, "LeftHandSupport");
            rightGrip.localPosition = new Vector3(-.20f, -.08f, -.02f);
            leftGrip.localPosition = new Vector3(-.76f, -.08f, .12f);
            PrefabUtility.SaveAsPrefabAsset(rifle, riflePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(rifle); }
        var player = PrefabUtility.LoadPrefabContents(playerPath);
        try
        {
            Find(player.transform, "HandL").localPosition = new Vector3(.31f, .02f, .60f);
            Find(player.transform, "HandR").localPosition = new Vector3(-.06f, .02f, .50f);
            Find(player.transform, "Rifle - pivot").localPosition = new Vector3(.64f, -.02f, .60f);
            var playerComponent = player.GetComponent<ArenaPlayer>();
            var avatarMotion = player.GetComponent<ArenaAvatarMotion>();
            avatarMotion.hips = Find(player.transform, "Hips");
            var rollFx = player.GetComponent<ArenaRollVFX>();
            if (rollFx == null) rollFx = player.AddComponent<ArenaRollVFX>();
            playerComponent.rollVfx = rollFx;
            var look = playerComponent.look;
            if (look != null)
            {
                look.distance = 4.35f;
                look.shoulder = .45f;
                look.cameraRise = .77f;
            }
            PrefabUtility.SaveAsPrefabAsset(player, playerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(player); }
        var scenePlayer = Object.FindFirstObjectByType<ArenaPlayer>();
        if (scenePlayer != null)
        {
            scenePlayer.look.distance = 4.35f;
            scenePlayer.look.shoulder = .45f;
            scenePlayer.look.cameraRise = .77f;
            scenePlayer.rollVfx = scenePlayer.GetComponent<ArenaRollVFX>();
            scenePlayer.avatarMotion.hips = Find(scenePlayer.transform, "Hips");
            var sceneRiflePivot = Find(scenePlayer.transform, "Rifle - pivot");
            sceneRiflePivot.localPosition = new Vector3(.64f, -.02f, .60f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sceneRiflePivot);
            PrefabUtility.RecordPrefabInstancePropertyModifications(scenePlayer.look);
            PrefabUtility.RecordPrefabInstancePropertyModifications(scenePlayer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(scenePlayer.avatarMotion);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA ZERO] Rifle, manos y rodada actualizados en los prefabs.");
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        throw new System.InvalidOperationException("No se encontró " + name + " en " + root.name);
    }

    [MenuItem("Arena Zero/Aplicar paleta leche y cacao")]
    public static void ApplyTrainingPalette()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Tint("floor_mint", new Color(.38f,.68f,.62f));
        Tint("platform_light", new Color(.65f,.77f,.72f));
        Tint("platform_lip", new Color(.15f,.63f,.66f));
        Tint("cover_coral", new Color(.94f,.50f,.58f));
        Tint("cover_navy", new Color(.20f,.33f,.43f));
        Tint("safety_yellow", new Color(.99f,.73f,.34f));
        Tint("grid_lines", new Color(.25f,.47f,.47f));
        Tint("nimbo_body", new Color(.89f,.86f,.79f));
        Tint("nimbo_face", new Color(.97f,.94f,.85f));
        Tint("nimbo_boot", new Color(.75f,.73f,.65f));
        Tint("nimbo_trim", new Color(.12f,.48f,.72f));
        Tint("coral_body", new Color(.43f,.25f,.20f));
        Tint("coral_face", new Color(.72f,.48f,.34f));
        Tint("coral_boot", new Color(.25f,.13f,.16f));
        Tint("coral_trim", new Color(.84f,.40f,.45f));
        Tint("cheek", new Color(.88f,.36f,.42f));
        Tint("jar_blue", new Color(.17f,.58f,.57f));
        Tint("jar_red", new Color(.63f,.34f,.27f));
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.35f,.38f,.43f);
        RenderSettings.reflectionIntensity = .35f;
        RenderSettings.fog = false;
        var light = Find(Object.FindFirstObjectByType<ArenaPlayer>().transform.root, "Sol - luz suave").GetComponent<Light>();
        if (light != null)
        {
            light.intensity = .90f;
            light.color = new Color(1f,.95f,.84f);
            light.shadowStrength = .68f;
            EditorUtility.SetDirty(light);
        }
        var camera = Object.FindFirstObjectByType<ArenaLook>().viewCamera;
        camera.backgroundColor = new Color(.56f,.49f,.66f);
        EditorUtility.SetDirty(camera);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA ZERO] Contraste, luz y paleta leche/cacao guardados en TrainingArena.");
    }

    [MenuItem("Arena Zero/Añadir ruta de leche y cacao")]
    public static void AddMilkCocoaRoute()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var player = Object.FindFirstObjectByType<ArenaPlayer>();
        if (player == null) return;
        var world = Find(player.transform.root, "ESCENARIO - cajas y plataformas editables");
        var milk = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/AZ_nimbo_face.mat");
        var cocoa = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/AZ_coral_body.mat");
        AddFloorRibbon(world, "RUTA DE LECHE - superficie decorativa", new Vector3(0f,.025f,0f),
            new Vector3(3.1f,.025f,14f), milk);
        AddFloorRibbon(world, "BORDE CACAO IZQUIERDO", new Vector3(-1.63f,.026f,0f),
            new Vector3(.13f,.028f,14f), cocoa);
        AddFloorRibbon(world, "BORDE CACAO DERECHO", new Vector3(1.63f,.026f,0f),
            new Vector3(.13f,.028f,14f), cocoa);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[ARENA ZERO] Ruta de leche y bordes de cacao guardados en la misma arena.");
    }

    [MenuItem("Arena Zero/Marcar zonas de leche y cacao")]
    public static void MarkTeamZones()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var player = Object.FindFirstObjectByType<ArenaPlayer>();
        if (player == null) return;
        var world = Find(player.transform.root, "ESCENARIO - cajas y plataformas editables");
        var milk = GroundMaterial("milk_ground", new Color(.70f,.68f,.63f));
        var cocoa = GroundMaterial("cocoa_ground", new Color(.51f,.36f,.39f));
        AddFloorRibbon(world, "ZONA LECHE - suelo sur", new Vector3(0f,.016f,-10.25f),
            new Vector3(37.2f,.018f,16.5f), milk);
        AddFloorRibbon(world, "ZONA CACAO - suelo norte", new Vector3(0f,.016f,10.25f),
            new Vector3(37.2f,.018f,16.5f), cocoa);
        Find(world, "Límite sur").GetComponent<MeshRenderer>().sharedMaterial = milk;
        Find(world, "Límite norte").GetComponent<MeshRenderer>().sharedMaterial = cocoa;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA ZERO] Dos zonas cromáticas de equipo guardadas sin cambiar el mapa.");
    }

    static Material GroundMaterial(string key, Color color)
    {
        string path = "Assets/Art/Materials/AZ_" + key + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = "AZ_" + key };
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .22f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void AddFloorRibbon(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        if (parent.Find(name) != null) return;
        var ribbon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ribbon.name = name;
        ribbon.transform.SetParent(parent, false);
        ribbon.transform.localPosition = position;
        ribbon.transform.localScale = scale;
        ribbon.layer = 2;
        Object.DestroyImmediate(ribbon.GetComponent<Collider>());
        ribbon.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    [MenuItem("Arena Zero/Actualizar personajes y rodada corta")]
    public static void RefreshCharactersAndRoll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        ArenaAvatarFactory.RefreshCharacterMeshes();
        const string playerPath = "Assets/Prefabs/PlayerAvatar.prefab";
        var prefab = PrefabUtility.LoadPrefabContents(playerPath);
        try
        {
            var player = prefab.GetComponent<ArenaPlayer>();
            player.rollDuration = 1.35f;
            player.rollSpeed = 6.5f;
            PrefabUtility.SaveAsPrefabAsset(prefab, playerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
        var scenePlayer = Object.FindFirstObjectByType<ArenaPlayer>();
        if (scenePlayer != null)
        {
            scenePlayer.rollDuration = 1.35f;
            scenePlayer.rollSpeed = 6.5f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(scenePlayer);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
        var sceneDummy = Object.FindFirstObjectByType<ArenaDummy>();
        if (sceneDummy != null)
        {
            sceneDummy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sceneDummy.transform);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA ZERO] Mallas originales de leche/cacao y rodada corta guardadas.");
    }

    static void Tint(string key, Color color)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/AZ_" + key + ".mat");
        if (material == null) return;
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
    }

    [MenuItem("Arena Zero/Reparar hitboxes del dummy")]
    public static void RepairDummyHitboxes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        const string path = "Assets/Prefabs/TrainingDummy.prefab";
        var prefab = PrefabUtility.LoadPrefabContents(path);
        try
        {
            WireHitboxes(prefab);
            PrefabUtility.SaveAsPrefabAsset(prefab, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
        var sceneDummy = Object.FindFirstObjectByType<ArenaDummy>();
        if (sceneDummy != null)
        {
            WireHitboxes(sceneDummy.gameObject);
            foreach (var hitbox in sceneDummy.GetComponentsInChildren<ArenaHitbox>())
                PrefabUtility.RecordPrefabInstancePropertyModifications(hitbox);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ARENA ZERO] Hitboxes reparadas: cabeza, torso y piernas vinculadas al dummy.");
    }

    static void WireHitboxes(GameObject root)
    {
        var dummy = root.GetComponent<ArenaDummy>();
        string[] names = { "COLISOR_CABEZA x1.55", "COLISOR_TORSO x1", "COLISOR_PIERNAS x0.8" };
        ArenaHitZone[] zones = { ArenaHitZone.Head, ArenaHitZone.Body, ArenaHitZone.Legs };
        for (int i = 0; i < names.Length; i++)
        {
            var target = Find(root.transform, names[i]).gameObject;
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(target);
            var hitbox = target.GetComponent<ArenaHitbox>();
            if (hitbox == null) hitbox = target.AddComponent<ArenaHitbox>();
            hitbox.dummy = dummy;
            hitbox.zone = zones[i];
            EditorUtility.SetDirty(hitbox);
        }
    }

}
#endif
