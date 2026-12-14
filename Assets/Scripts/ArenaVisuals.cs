using System.Collections.Generic;
using UnityEngine;

/// <summary>Construcción de modelos originales usando primitivas de Unity, sin assets de MilkChoco.</summary>
public static class ArenaVisuals
{
    public static readonly Color Cyan = new Color(.25f, .75f, .79f);
    public static readonly Color Red = new Color(.96f, .43f, .55f);
    public static readonly Color Cream = new Color(.97f, .94f, .83f);
    public static readonly Color Navy = new Color(.13f, .22f, .30f);
    public static readonly Color Purple = new Color(.57f, .42f, .85f);
    public static readonly Color Gold = new Color(1f, .76f, .36f);
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    public static Material Mat(string key, Color color, float smooth = .35f, bool emission = false)
    {
        if (cache.TryGetValue(key, out var m)) return m;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Diffuse");
        m = new Material(shader) { name = "AZ_" + key, color = color };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.08f);
        if (emission)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * 1.2f);
        }
        cache[key] = m;
        return m;
    }

    public static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        if (!collider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Object.Destroy(c);
                else Object.DestroyImmediate(c);
            }
            go.layer = 2; // Ignore Raycast
        }
        else go.layer = 0;
        return go;
    }

    public static GameObject BuildMascot(Transform parent, bool enemy, out Transform gunPivot, out Transform muzzle)
    {
        var root = new GameObject(enemy ? "Coralín - objetivo quieto" : "Nimbo - personaje de prueba");
        root.transform.SetParent(parent, false);
        root.layer = 2;
        var baseTint = Mat(enemy ? "coral_body" : "sky_body", enemy ? new Color(1f,.59f,.53f) : new Color(.62f,.88f,1f), .52f);
        var headTint = Mat(enemy ? "coral_head" : "sky_head", enemy ? new Color(1f,.76f,.68f) : Cream, .52f);
        var accent = Mat(enemy ? "coral_accent" : "sky_accent", enemy ? new Color(.79f,.20f,.32f) : new Color(.14f,.49f,.80f));
        var eye = Mat("ink", Navy, .6f);
        var white = Mat("white_eyes", Color.white, .4f);
        var blush = Mat("blush", new Color(1f, .48f, .56f), .4f);
        var shoe = Mat(enemy ? "coral_shoes" : "sky_shoes", enemy ? new Color(.42f,.16f,.30f) : new Color(.15f,.29f,.50f));

        Shape(PrimitiveType.Sphere, "cuerpo suave", root.transform, new Vector3(0,.88f,0), new Vector3(.98f,1.03f,.85f), baseTint);
        Shape(PrimitiveType.Sphere, "cabeza redonda", root.transform, new Vector3(0,1.44f,.02f), new Vector3(.91f,.83f,.88f), headTint);
        Shape(PrimitiveType.Sphere, "mejilla izquierda", root.transform, new Vector3(-.36f,1.35f,.41f), new Vector3(.16f,.08f,.035f), blush);
        Shape(PrimitiveType.Sphere, "mejilla derecha", root.transform, new Vector3(.36f,1.35f,.41f), new Vector3(.16f,.08f,.035f), blush);
        Shape(PrimitiveType.Sphere, "ojo izquierdo", root.transform, new Vector3(-.19f,1.51f,.442f), new Vector3(.13f,.18f,.08f), eye);
        Shape(PrimitiveType.Sphere, "ojo derecho", root.transform, new Vector3(.19f,1.51f,.442f), new Vector3(.13f,.18f,.08f), eye);
        Shape(PrimitiveType.Sphere, "brillo ojo izquierdo", root.transform, new Vector3(-.22f,1.57f,.497f), new Vector3(.036f,.05f,.02f), white);
        Shape(PrimitiveType.Sphere, "brillo ojo derecho", root.transform, new Vector3(.16f,1.57f,.497f), new Vector3(.036f,.05f,.02f), white);
        Shape(PrimitiveType.Sphere, "sonrisa", root.transform, new Vector3(0,1.33f,.461f), new Vector3(.16f,.045f,.035f), eye);
        Shape(PrimitiveType.Sphere, "bota izquierda", root.transform, new Vector3(-.28f,.17f,.11f), new Vector3(.36f,.34f,.51f), shoe);
        Shape(PrimitiveType.Sphere, "bota derecha", root.transform, new Vector3(.28f,.17f,.11f), new Vector3(.36f,.34f,.51f), shoe);
        Shape(PrimitiveType.Sphere, "brazo izquierdo", root.transform, new Vector3(-.52f,.88f,.13f), new Vector3(.34f,.56f,.32f), baseTint);
        Shape(PrimitiveType.Sphere, "brazo derecho", root.transform, new Vector3(.52f,.88f,.13f), new Vector3(.34f,.56f,.32f), baseTint);
        Shape(PrimitiveType.Cylinder, "corona decorativa", root.transform, new Vector3(0,1.89f,0), new Vector3(.28f,.08f,.28f), accent);
        Shape(PrimitiveType.Sphere, "pompón", root.transform, new Vector3(0,2.04f,0), new Vector3(.18f,.18f,.18f), accent);

        var gunBase = new GameObject("arma - pivot de animación");
        gunBase.transform.SetParent(root.transform, false);
        gunBase.transform.localPosition = new Vector3(.30f,.97f,.48f);
        gunBase.layer = 2;
        gunPivot = gunBase.transform;
        Material bodyGun = Mat("toy_gun_body", new Color(.18f,.27f,.40f), .58f);
        Material bits = Mat("toy_gun_bright", Gold, .55f);
        Shape(PrimitiveType.Cube, "carcasa rifle", gunBase.transform, new Vector3(0,0,.20f), new Vector3(.27f,.26f,.68f), bodyGun);
        Shape(PrimitiveType.Cylinder, "cañón redondeado", gunBase.transform, new Vector3(0,.015f,.67f), new Vector3(.087f,.21f,.087f), bodyGun).transform.localRotation = Quaternion.Euler(90,0,0);
        Shape(PrimitiveType.Cube, "visor", gunBase.transform, new Vector3(0,.18f,.15f), new Vector3(.19f,.12f,.22f), bits);
        Shape(PrimitiveType.Cube, "cargador", gunBase.transform, new Vector3(0,-.23f,.1f), new Vector3(.17f,.35f,.18f), bodyGun);
        var tip = new GameObject("BOCA_ARMA");
        tip.transform.SetParent(gunBase.transform, false);
        tip.transform.localPosition = new Vector3(0,.015f,.9f);
        tip.layer = 2;
        muzzle = tip.transform;
        return root;
    }

    public static GameObject BuildMilkJar(Transform parent, Vector3 pos, bool red)
    {
        var root = new GameObject(red ? "tarrito objetivo coral - decorativo" : "tarrito objetivo azul - decorativo");
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        Material tint = Mat(red ? "jar_red" : "jar_blue", red ? Red : Cyan, .55f);
        Shape(PrimitiveType.Cylinder, "tarro", root.transform, new Vector3(0,.55f,0), new Vector3(.52f,.54f,.52f), tint);
        Shape(PrimitiveType.Cylinder, "tapa", root.transform, new Vector3(0,1.11f,0), new Vector3(.60f,.1f,.60f), Mat("jar_cap", Cream));
        Shape(PrimitiveType.Sphere, "gotita", root.transform, new Vector3(0,1.36f,0), new Vector3(.27f,.39f,.27f), Mat("milk_drop", Cream, .65f));
        return root;
    }
}
