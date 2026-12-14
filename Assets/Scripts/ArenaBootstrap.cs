using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Compatibilidad con la escena Alpha 0.2. La escena TrainingArena guarda estos objetos
/// en el Editor y no ejecuta este generador al entrar en Play.
/// </summary>
public class ArenaBootstrap : MonoBehaviour
{
    Transform world;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        // Solo pertenece a la escena Alpha original; no debe generar nada en las demás escenas.
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "ARENA_ZERO_ALPHA") return;
        // Con el dominio recargado o sin recarga no duplicamos el escenario.
        if (GameObject.Find("ARENA ZERO - RAIZ ALPHA 0.2") != null) return;
        new GameObject("ARENA ZERO - RAIZ ALPHA 0.2").AddComponent<ArenaBootstrap>();
    }

    void Awake()
    {
        Application.targetFrameRate = 120;
        QualitySettings.vSyncCount = 0;
        QualitySettings.shadowDistance = 42f;
        QualitySettings.antiAliasing = 4;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.54f,.64f,.79f);
        if (transform.childCount == 0) BuildForEditor();
    }

    // Se invoca una sola vez desde el constructor de escena del Editor.
    public void BuildForEditor()
    {
        BuildArena();
        BuildPlayer();
        BuildEnemy();
    }

    GameObject Cube(string name, Vector3 p, Vector3 scale, Material material, bool solid = true)
    {
        return ArenaVisuals.Shape(PrimitiveType.Cube, name, world, p, scale, material, solid);
    }

    void BuildArena()
    {
        var w = new GameObject("ESCENARIO - cajas y plataformas editables");
        w.transform.SetParent(transform, false);
        world = w.transform;
        var floor = ArenaVisuals.Mat("floor_mint", new Color(.65f,.82f,.76f), .43f);
        var block = ArenaVisuals.Mat("platform_light", new Color(.77f,.86f,.85f), .35f);
        var blockTop = ArenaVisuals.Mat("platform_lip", new Color(.24f,.68f,.72f), .44f);
        var cover = ArenaVisuals.Mat("cover_coral", new Color(.96f,.55f,.62f), .38f);
        var tall = ArenaVisuals.Mat("cover_navy", new Color(.22f,.39f,.52f), .37f);
        var accent = ArenaVisuals.Mat("safety_yellow", ArenaVisuals.Gold, .42f);
        var grid = ArenaVisuals.Mat("grid_lines", new Color(.42f,.64f,.66f), .2f);

        Cube("PISO - plano jugable", new Vector3(0,-.45f,0), new Vector3(38,.9f,38), floor);
        // Rejilla muy sutil que deja ver las distancias sin llenar la arena de decoración.
        for (int i = -18; i <= 18; i += 3)
        {
            Cube("línea rejilla X", new Vector3(i,.009f,0), new Vector3(.024f,.018f,36), grid, false);
            Cube("línea rejilla Z", new Vector3(0,.009f,i), new Vector3(36,.018f,.024f), grid, false);
        }
        Cube("Límite norte", new Vector3(0,1.6f,19), new Vector3(38,3.2f,.7f), tall);
        Cube("Límite sur", new Vector3(0,1.6f,-19), new Vector3(38,3.2f,.7f), tall);
        Cube("Límite oeste", new Vector3(-19,1.6f,0), new Vector3(.7f,3.2f,38), tall);
        Cube("Límite este", new Vector3(19,1.6f,0), new Vector3(.7f,3.2f,38), tall);

        // Plataformas de 1.05 y 1.55 metros: saltables con salto de 2.15 metros.
        Cube("Plataforma SALTABLE BAJA (1.05 m)", new Vector3(-4, .525f,-1.0f), new Vector3(4.6f,1.05f,4.3f), block);
        Cube("borde azul baja", new Vector3(-4,1.065f,-1f), new Vector3(4.68f,.08f,4.38f), blockTop, false);
        Cube("Plataforma SALTABLE MEDIA (1.55 m)", new Vector3(5, .775f,2), new Vector3(4.3f,1.55f,4.7f), block);
        Cube("borde azul media", new Vector3(5,1.565f,2), new Vector3(4.38f,.075f,4.78f), blockTop, false);
        Cube("Plataforma SALTABLE más alta (1.85 m)", new Vector3(-9, .925f,9), new Vector3(4,1.85f,3.1f), block);
        Cube("borde azul más alta", new Vector3(-9,1.875f,9), new Vector3(4.1f,.06f,3.2f), blockTop, false);
        // Muros altos: NO se pueden saltar desde el suelo, sí sirven de cobertura.
        Cube("MURO ALTO INSALTABLE (3.7 m)", new Vector3(10, 1.85f,-5), new Vector3(2.3f,3.7f,7.3f), tall);
        Cube("MURO ALTO INSALTABLE (3.25 m)", new Vector3(-12, 1.625f,-7), new Vector3(3.2f,3.25f,2.4f), tall);
        Cube("Barricada baja izquierda", new Vector3(-7,.55f,-6), new Vector3(2.6f,1.1f,.6f), cover);
        Cube("Barricada baja derecha", new Vector3(7,.58f,9), new Vector3(2.6f,1.16f,.65f), cover);
        Cube("Caja cubierta 1", new Vector3(-1,.55f,2), new Vector3(1.4f,1.1f,1.4f), cover);
        Cube("Caja cubierta 2", new Vector3(2,.47f,-5), new Vector3(1.15f,.94f,1.1f), cover);
        Cube("Caja cubierta 3", new Vector3(-4,.45f,10), new Vector3(1.8f,.9f,1.4f), cover);
        Cube("Rampa de salto 1", new Vector3(12,.2f,9), new Vector3(2.5f,.4f,2.5f), accent);
        Cube("Rampa de salto 2", new Vector3(-13,.2f,2), new Vector3(2.5f,.4f,2.5f), accent);

        // Los tarritos son una referencia visual de futuros modos de captura; aún NO se transportan.
        ArenaVisuals.BuildMilkJar(world, new Vector3(-14,0,-13), false);
        ArenaVisuals.BuildMilkJar(world, new Vector3(14,0,13), true);
        Cube("Placa inicio azul", new Vector3(0,.025f,-8), new Vector3(3,.05f,3), blockTop, false);
        Cube("Placa objetivo coral", new Vector3(0,.025f,9), new Vector3(3,.05f,3), cover, false);

        var skyGlow = new GameObject("Sol - luz suave");
        skyGlow.transform.SetParent(transform, false);
        skyGlow.transform.rotation = Quaternion.Euler(42f,-32f,0);
        var light = skyGlow.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f,.96f,.88f);
        light.intensity = 1.05f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = .48f;
        light.shadowBias = .06f;
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.76f,.88f,.98f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 18f;
        RenderSettings.fogEndDistance = 80f;
    }

    void BuildPlayer()
    {
        var go = new GameObject("JUGADOR - Nimbo / CharacterController");
        go.transform.SetParent(transform);
        go.transform.position = new Vector3(0,.12f,-8);
        go.layer = 2;
        var cc = go.AddComponent<CharacterController>();
        cc.height = 2.12f;
        cc.radius = .43f;
        cc.center = new Vector3(0,1.06f,0);
        cc.slopeLimit = 47f;
        cc.stepOffset = .34f;
        cc.skinWidth = .055f;
        cc.minMoveDistance = 0f;
        Transform gunPivot, muzzle;
        var visual = ArenaVisuals.BuildMascot(go.transform, false, out gunPivot, out muzzle);
        var sounds = go.AddComponent<ArenaSounds>();
        var player = go.AddComponent<ArenaPlayer>();
        player.artRoot = visual.transform;
        player.gunPivot = gunPivot;
        player.controller = cc;
        player.sounds = sounds;
        var cameraGo = new GameObject("CAMARA TERCERA PERSONA - mouse normal");
        cameraGo.transform.SetParent(transform);
        var cam = cameraGo.AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.76f,.88f,.98f);
        cam.nearClipPlane = .075f;
        cam.farClipPlane = 160f;
        cam.fieldOfView = 65f;
        cameraGo.AddComponent<AudioListener>();
        var look = cameraGo.AddComponent<ArenaLook>();
        look.target = go.transform;
        look.viewCamera = cam;
        look.yaw = 0f;
        look.pitch = 2f;
        player.look = look;
        var gun = go.AddComponent<ArenaGun>();
        gun.look = look;
        gun.player = player;
        gun.sounds = sounds;
        gun.muzzle = muzzle;
        player.gun = gun;
        var hud = cameraGo.AddComponent<ArenaHUD>();
        hud.gun = gun;
        hud.player = player;
        hud.look = look;
    }

    void BuildEnemy()
    {
        var enemy = new GameObject("OBJETIVO ROJO - CORALIN (inmóvil)");
        enemy.transform.SetParent(transform);
        enemy.transform.position = new Vector3(0,0,9);
        Transform dummyGun, muzzle;
        var visual = ArenaVisuals.BuildMascot(enemy.transform, true, out dummyGun, out muzzle);
        var component = enemy.AddComponent<ArenaDummy>();
        component.Initialize(visual.transform);

        var head = new GameObject("COLISOR_CABEZA x1.55");
        head.transform.SetParent(enemy.transform, false);
        var headCollider = head.AddComponent<SphereCollider>();
        headCollider.center = new Vector3(0,1.46f,.02f);
        headCollider.radius = .45f;
        var headBox = head.AddComponent<ArenaHitbox>();
        headBox.dummy = component;
        headBox.zone = ArenaHitZone.Head;

        var body = new GameObject("COLISOR_TORSO x1");
        body.transform.SetParent(enemy.transform, false);
        var bodyCollider = body.AddComponent<CapsuleCollider>();
        bodyCollider.center = new Vector3(0,.82f,0);
        bodyCollider.radius = .48f;
        bodyCollider.height = 1.25f;
        var bodyBox = body.AddComponent<ArenaHitbox>();
        bodyBox.dummy = component;
        bodyBox.zone = ArenaHitZone.Body;

        var legs = new GameObject("COLISOR_PIERNAS x0.8");
        legs.transform.SetParent(enemy.transform, false);
        var legsCollider = legs.AddComponent<BoxCollider>();
        legsCollider.center = new Vector3(0,.19f,.11f);
        legsCollider.size = new Vector3(.82f,.34f,.8f);
        var legsBox = legs.AddComponent<ArenaHitbox>();
        legsBox.dummy = component;
        legsBox.zone = ArenaHitZone.Legs;
    }
}
