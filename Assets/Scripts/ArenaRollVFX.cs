using UnityEngine;

/// <summary>Aura cian original, ligera y reutilizada durante la habilidad de rodada.</summary>
public sealed class ArenaRollVFX : MonoBehaviour
{
    ParticleSystem aura;
    Material auraMaterial;
    Material shellMaterial;
    Texture2D particleTexture;
    Mesh shellMesh;
    GameObject shell;

    void Awake()
    {
        var go = new GameObject("Aura de rodada");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, .70f, 0f);
        go.layer = 2;
        aura = go.AddComponent<ParticleSystem>();
        aura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = aura.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.20f, .38f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, 1.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(.07f, .19f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(.24f,.80f,1f,.75f), new Color(.68f,.96f,1f,.9f));
        main.maxParticles = 80;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = aura.emission;
        emission.rateOverTime = 0f;
        var shape = aura.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .58f;
        var size = aura.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        auraMaterial = new Material(shader) { name = "AZ_roll_aura_runtime" };
        particleTexture = MakeSoftDisc();
        auraMaterial.mainTexture = particleTexture;
        renderer.sharedMaterial = auraMaterial;
        aura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        shell = new GameObject("Esfera de energia original");
        shell.transform.SetParent(transform, false);
        shell.transform.localPosition = new Vector3(0f, .84f, 0f);
        shell.transform.localScale = Vector3.one * 1.50f;
        shell.layer = 2;
        shellMesh = MakeSphere();
        shell.AddComponent<MeshFilter>().sharedMesh = shellMesh;
        var shellRenderer = shell.AddComponent<MeshRenderer>();
        Shader shellShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shellShader == null) shellShader = shader;
        shellMaterial = new Material(shellShader) { name = "AZ_roll_shell_runtime" };
        Color tint = new Color(.20f, .83f, .98f, .27f);
        shellMaterial.color = tint;
        if (shellMaterial.HasProperty("_BaseColor")) shellMaterial.SetColor("_BaseColor", tint);
        if (shellMaterial.HasProperty("_Surface")) shellMaterial.SetFloat("_Surface", 1f);
        if (shellMaterial.HasProperty("_Blend")) shellMaterial.SetFloat("_Blend", 0f);
        if (shellMaterial.HasProperty("_SrcBlend")) shellMaterial.SetFloat("_SrcBlend", 5f);
        if (shellMaterial.HasProperty("_DstBlend")) shellMaterial.SetFloat("_DstBlend", 10f);
        if (shellMaterial.HasProperty("_ZWrite")) shellMaterial.SetFloat("_ZWrite", 0f);
        shellMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        shellMaterial.renderQueue = 3000;
        shellRenderer.sharedMaterial = shellMaterial;
        shellRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shell.SetActive(false);
    }

    public void SetRolling(bool active)
    {
        if (aura == null) return;
        if (shell != null) shell.SetActive(active);
        var emission = aura.emission;
        emission.rateOverTime = active ? 58f : 0f;
        if (active)
        {
            aura.Play();
            aura.Emit(14);
        }
        else aura.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void OnDestroy()
    {
        if (auraMaterial != null) Destroy(auraMaterial);
        if (shellMaterial != null) Destroy(shellMaterial);
        if (particleTexture != null) Destroy(particleTexture);
        if (shellMesh != null) Destroy(shellMesh);
    }

    static Texture2D MakeSoftDisc()
    {
        const int size = 24;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "AZ_soft_spark_runtime";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + .5f - size * .5f) / (size * .5f);
            float dy = (y + .5f - size * .5f) / (size * .5f);
            float alpha = Mathf.Pow(Mathf.Clamp01(1f - dx * dx - dy * dy), 2f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    static Mesh MakeSphere()
    {
        const int rings = 12, segments = 24;
        var vertices = new Vector3[(rings + 1) * (segments + 1)];
        var normals = new Vector3[vertices.Length];
        var triangles = new int[rings * segments * 6];
        for (int y = 0; y <= rings; y++)
        for (int x = 0; x <= segments; x++)
        {
            float polar = Mathf.PI * y / rings;
            float azimuth = 2f * Mathf.PI * x / segments;
            Vector3 unit = new Vector3(Mathf.Sin(polar) * Mathf.Cos(azimuth),
                Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(azimuth));
            int index = y * (segments + 1) + x;
            vertices[index] = unit * .5f;
            normals[index] = unit;
        }
        int i = 0;
        for (int y = 0; y < rings; y++)
        for (int x = 0; x < segments; x++)
        {
            int a = y * (segments + 1) + x, b = a + segments + 1;
            triangles[i++] = a; triangles[i++] = a + 1; triangles[i++] = b;
            triangles[i++] = a + 1; triangles[i++] = b + 1; triangles[i++] = b;
        }
        var mesh = new Mesh { name = "AZ_energy_orb_runtime" };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        return mesh;
    }
}
