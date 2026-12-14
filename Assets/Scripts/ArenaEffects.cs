using UnityEngine;

/// <summary>VFX de vida corta creados por Unity sin plugins ni sprites externos.</summary>
public static class ArenaEffects
{
    static Material sparkMaterial;

    public static void Tracer(Vector3 from, Vector3 to, Color tint)
    {
        GameObject go = new GameObject("Bala - estela efímera");
        var line = go.AddComponent<LineRenderer>();
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        line.material = new Material(sh);
        line.material.color = tint;
        if (line.material.HasProperty("_BaseColor")) line.material.SetColor("_BaseColor", tint);
        line.startWidth = .042f;
        line.endWidth = .007f;
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.Destroy(go, .075f);
    }

    public static void SpawnRing(Vector3 pos, Color tint, float size, float duration)
    {
        var go = ArenaVisuals.Shape(PrimitiveType.Sphere, "Partícula impacto", null, pos, Vector3.one * size, ArenaVisuals.Mat("vfx_" + tint.ToString(), tint, .55f, true));
        var fx = go.AddComponent<ArenaParticleFade>();
        fx.total = duration;
        fx.startSize = size;
        Object.Destroy(go, duration);
    }

    public static void SpawnFlash(Vector3 pos, Vector3 direction)
    {
        var root = new GameObject("Fogonazo de disparo efímero");
        root.transform.position = pos;
        root.transform.rotation = Quaternion.LookRotation(direction.sqrMagnitude > .01f ? direction : Vector3.forward);
        var bright = ArenaVisuals.Mat("muzzle_gold", new Color(1f,.82f,.4f), .2f, true);
        var core = ArenaVisuals.Shape(PrimitiveType.Sphere, "Núcleo", root.transform,
            new Vector3(0f,0f,.10f), new Vector3(.13f,.13f,.26f), bright);
        core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * .5f;
            var streak = ArenaVisuals.Shape(PrimitiveType.Sphere, "Punta de llama", root.transform,
                new Vector3(Mathf.Cos(a)*.095f, Mathf.Sin(a)*.095f, .16f),
                new Vector3(.065f,.065f,.34f), bright);
            streak.transform.localRotation = Quaternion.Euler(Mathf.Sin(a)*17f, -Mathf.Cos(a)*17f, 0f);
            streak.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Object.Destroy(root, .075f);
    }

    public static void EjectCasing(Vector3 muzzlePosition, Vector3 forward, Vector3 right)
    {
        var material = ArenaVisuals.Mat("spent_brass", new Color(.82f,.56f,.22f), .58f);
        var go = ArenaVisuals.Shape(PrimitiveType.Cylinder, "Casquillo temporal", null,
            muzzlePosition - forward * .36f + right * .14f + Vector3.up * .03f,
            new Vector3(.045f,.10f,.045f), material);
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f,360f), 90f);
        var casing = go.AddComponent<ArenaSpentCasing>();
        casing.velocity = right * Random.Range(2.3f,3.5f) - forward * .7f +
            Vector3.up * Random.Range(1.4f,2.2f);
        Object.Destroy(go, 1.8f);
    }

    public static void SpawnImpactBurst(Vector3 pos, Vector3 normal, Color tint, bool headshot = false)
    {
        var go = new GameObject("Chispas de impacto efímeras");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > .01f ? normal : Vector3.up);
        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.duration = .25f;
        main.loop = false;
        main.startLifetime = headshot ? .27f : .19f;
        main.startSpeed = headshot ? 3.6f : 2.4f;
        main.startSize = headshot ? .085f : .065f;
        main.startColor = tint;
        main.gravityModifier = .65f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 52f;
        shape.radius = .035f;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        if (sparkMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader != null) sparkMaterial = new Material(shader) { name = "AZ_ImpactSpark_Runtime" };
        }
        if (sparkMaterial != null) renderer.sharedMaterial = sparkMaterial;
        particles.Play();
        particles.Emit(headshot ? 14 : 8);
        Object.Destroy(go, .65f);
    }

    public static void PopNumber(Vector3 pos, int amount, bool head, Camera cam)
    {
        var go = new GameObject("numero impacto temporal");
        var n = go.AddComponent<ArenaFloatingNumber>();
        n.origin = pos;
        n.value = amount;
        n.headshot = head;
        n.cam = cam;
        Object.Destroy(go, 1.0f);
    }
}

public class ArenaSpentCasing : MonoBehaviour
{
    public Vector3 velocity;
    float spin = 700f;

    void Update()
    {
        velocity += Physics.gravity * Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        transform.Rotate(350f * Time.deltaTime, spin * Time.deltaTime, 0f, Space.Self);
        if (transform.position.y < .08f)
        {
            var p = transform.position;
            p.y = .08f;
            transform.position = p;
            velocity = Vector3.zero;
            enabled = false;
        }
    }
}

public class ArenaParticleFade : MonoBehaviour
{
    public float total = .15f;
    public float startSize = .2f;
    float age;
    void Update()
    {
        age += Time.deltaTime;
        transform.localScale = Vector3.one * Mathf.Lerp(startSize, startSize * 2.1f, Mathf.Clamp01(age / total));
    }
}

public class ArenaFloatingNumber : MonoBehaviour
{
    public Vector3 origin;
    public int value;
    public bool headshot;
    public Camera cam;
    float age;
    GUIStyle style;
    void OnGUI()
    {
        if (cam == null) return;
        age += Time.deltaTime;
        Vector3 screen = cam.WorldToScreenPoint(origin + Vector3.up * age * 1.4f);
        if (screen.z <= 0f) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = headshot ? 26 : 21;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = headshot ? new Color(1f,.83f,.16f) : new Color(1f,.90f,.28f);
        }
        float x = screen.x - 45f;
        float y = Screen.height - screen.y - 32f;
        GUI.Label(new Rect(x,y,90,45), value.ToString(), style);
    }
}
