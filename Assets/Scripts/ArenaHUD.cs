using UnityEngine;

public class ArenaHUD : MonoBehaviour
{
    public ArenaPlayer player;
    public ArenaGun gun;
    public ArenaLook look;
    GUIStyle txt, heading, small, big, crosshair, center, abilityLabel;
    bool help;
    float smoothFps;
    Texture2D milkSplashLeft;
    Texture2D milkSplashRight;
    Texture2D abilityDisc;

    void Awake()
    {
        MakeMilkSplashes(out milkSplashLeft, out milkSplashRight);
        abilityDisc = MakeAbilityDisc();
    }

    void OnDestroy()
    {
        if (milkSplashLeft != null) Destroy(milkSplashLeft);
        if (milkSplashRight != null) Destroy(milkSplashRight);
        if (abilityDisc != null) Destroy(abilityDisc);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) help = !help;
        smoothFps = Mathf.Lerp(smoothFps, 1f / Mathf.Max(.001f,Time.unscaledDeltaTime), Time.unscaledDeltaTime * 3f);
    }

    void SetupStyles()
    {
        if (txt != null) return;
        txt = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle=FontStyle.Bold, normal={textColor=Color.white} };
        heading = new GUIStyle(txt) { fontSize = 21 };
        small = new GUIStyle(txt) { fontSize = 14, fontStyle=FontStyle.Normal, normal={textColor=new Color(.94f,.95f,.98f)} };
        big = new GUIStyle(txt) { fontSize = 27, alignment=TextAnchor.MiddleRight };
        center = new GUIStyle(txt) { fontSize = 17, alignment=TextAnchor.MiddleCenter };
        crosshair = new GUIStyle(txt) { fontSize=20, alignment=TextAnchor.MiddleCenter };
        abilityLabel = new GUIStyle(heading) { alignment = TextAnchor.MiddleCenter };
    }

    static void Panel(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnGUI()
    {
        if (player == null || look == null || gun == null) return;
        SetupStyles();
        float w = Screen.width;
        float h = Screen.height;
        float scale = Mathf.Clamp(Mathf.Min(w / 1600f, h / 900f), .65f, 1.25f);
        var oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale,scale,1f));
        float sw = w / scale;
        float sh = h / scale;
        float cx = sw / 2f;
        float cy = sh / 2f;
        // Distribución compacta del video: equipos a la izquierda, vida arriba y armas a la derecha.
        Panel(new Rect(19, 19, 103, 48), new Color(.15f,.12f,.19f,.76f));
        Panel(new Rect(125, 19, 103, 48), new Color(.15f,.12f,.19f,.76f));
        GUI.Label(new Rect(27,20,94,21), "LECHE", small);
        GUI.Label(new Rect(133,20,94,21), "CACAO", small);
        GUI.Label(new Rect(27,41,94,22), ArenaDummy.TotalEliminations + " / 10", txt);
        GUI.Label(new Rect(133,41,94,22), "0 / 10", txt);
        Panel(new Rect(cx-229,16,458,57), new Color(.15f,.12f,.19f,.70f));
        Panel(new Rect(cx-216,22,44,44), new Color(.96f,.91f,.84f,1f));
        Panel(new Rect(cx-218,20,48,16), new Color(.07f,.65f,.68f,1f));
        GUI.Label(new Rect(cx-163,19,197,22), "NIMBO  •  LECHE", small);
        Panel(new Rect(cx-164,44,361,16), new Color(.22f,.19f,.25f,.95f));
        Panel(new Rect(cx-164,44,361 * Mathf.Clamp01(player.health/100f),16),
            player.health > 30 ? new Color(.20f,.80f,.92f) : new Color(.98f,.31f,.35f));
        GUI.Label(new Rect(cx+112,19,85,24), player.health + " HP", small);

        Panel(new Rect(sw-305,18,135,59), new Color(.28f,.25f,.32f,.76f));
        Panel(new Rect(sw-166,18,145,59), new Color(.18f,.15f,.20f,.79f));
        GUI.Label(new Rect(sw-295,21,110,21), "R  RECARGA", small);
        GUI.Label(new Rect(sw-155,21,125,22), "2  RIFLE", txt);
        GUI.Label(new Rect(sw-155,45,123,24), gun.reloading ? "RECARGANDO" : gun.rounds + " / " + gun.reserve, small);
        if (gun.reloading)
            Panel(new Rect(sw-163,72,142 * gun.ReloadProgress,3), new Color(.29f,.90f,.80f,1f));

        ArenaDummy dummy = FindFirstObjectByType<ArenaDummy>();
        if (dummy != null)
        {
            Panel(new Rect(sw-234,98,213,32), new Color(.18f,.15f,.20f,.51f));
            GUI.Label(new Rect(sw-225,101,205,25), dummy.alive ?
                "CORALÍN  " + dummy.health + "/" + dummy.maxHealth : "CORALÍN  REAPARECE", small);
        }

        if (abilityDisc != null)
        {
            Color previous = GUI.color;
            GUI.color = player.IsRolling ? new Color(.26f,.87f,.92f) :
                player.RollReadyIn <= 0f ? new Color(.17f,.94f,.53f) : new Color(.58f,.61f,.63f);
            GUI.DrawTexture(new Rect(sw - 174, sh - 133, 85, 85), abilityDisc);
            GUI.color = previous;
            GUI.Label(new Rect(sw - 174, sh - 129, 85, 75),
                player.RollReadyIn <= 0f ? "Q" : player.RollReadyIn.ToString("0"), abilityLabel);
            GUI.Label(new Rect(sw - 174, sh - 47, 100, 22), "RODAR", small);
        }
        Panel(new Rect(sw-79, sh-112, 58, 58), new Color(.96f,.96f,.98f,.38f));
        GUI.Label(new Rect(sw-79,sh-103,58,42), "R", abilityLabel);
        Panel(new Rect(20, sh-122, 184, 103), new Color(.15f,.12f,.19f,.38f));
        GUI.Label(new Rect(34,sh-113,158,29), "WASD  MOVER", txt);
        GUI.Label(new Rect(34,sh-82,158,25), "F1  AYUDA", small);
        GUI.Label(new Rect(34, sh-53, 135, 23), Mathf.RoundToInt(smoothFps) + " FPS", small);

        if (help)
        {
            Panel(new Rect(22,91, 430,199), new Color(.15f,.12f,.19f,.85f));
            GUI.Label(new Rect(41,101,390,30), "PRUEBA DE MOVIMIENTO Y TIRO", txt);
            GUI.Label(new Rect(41,135,394,158),
                "WASD  mover relativo a cámara    •    Mouse  apuntar\n" +
                "ESPACIO  saltar     •     SHIFT  correr\n" +
                "CLIC IZQ  disparar     •     CLIC DER  acercar mira\n" +
                "R  recargar     •     Q  rodar\n" +
                "T  disparo al alinear    •    V  invertir Y\n" +
                "H  probar daño     •     P  reiniciar rival\n" +
                "F1  ayuda     •    ESC  liberar mouse", small);
        }

        // Retícula fija: apuntado al centro de la cámara, NO a una coordenada de pantalla arbitraria.
        Color aimColor = gun.CrosshairEnemy ? new Color(1f,.28f,.30f) : new Color(.32f,.96f,.34f);
        float spread = (gun.reloading ? 7 : Input.GetMouseButton(1) ? 5 : 9) + gun.VisualSpread;
        Panel(new Rect(cx-1,cy-spread-10,2,7), aimColor);
        Panel(new Rect(cx-1,cy+spread+3,2,7), aimColor);
        Panel(new Rect(cx-spread-10,cy-1,7,2), aimColor);
        Panel(new Rect(cx+spread+3,cy-1,7,2), aimColor);
        Panel(new Rect(cx-1,cy-1,2,2), aimColor);
        if (Time.time <= gun.EventUntil)
            GUI.Label(new Rect(cx-230,78,460,31), gun.EventText, center);
        if (!look.locked)
        {
            Panel(new Rect(cx-270,cy-83,540,165), new Color(.15f,.12f,.19f,.94f));
            GUI.Label(new Rect(cx-250,cy-58,500,100), "MOUSE LIBRE\nHaz clic en el juego para volver a apuntar", center);
        }
        float damage = player.DamagePulse;
        if (damage > 0f && milkSplashLeft != null)
        {
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, damage * .82f);
            GUI.DrawTexture(new Rect(0f, sh - 230f, 380f, 230f), milkSplashLeft);
            GUI.DrawTexture(new Rect(sw - 380f, sh - 230f, 380f, 230f), milkSplashRight);
            GUI.color = previous;
        }
        GUI.matrix = oldMatrix;
    }

    static void MakeMilkSplashes(out Texture2D left, out Texture2D right)
    {
        const int width = 256, height = 156;
        var pixels = new Color[width * height];
        var mirrored = new Color[pixels.Length];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = x / (float)(width - 1);
            float v = y / (float)(height - 1);
            float edge = .18f + .035f * Mathf.Sin(u * 18f) + .025f * Mathf.Sin(u * 39f);
            float alpha = Mathf.Clamp01((edge - v) * 22f) * Mathf.Clamp01((1.08f - u) * 6f);
            alpha = Mathf.Max(alpha, Drop(u, v, .11f, .54f, .105f, .34f));
            alpha = Mathf.Max(alpha, Drop(u, v, .32f, .40f, .085f, .26f));
            alpha = Mathf.Max(alpha, Drop(u, v, .53f, .62f, .065f, .105f));
            alpha = Mathf.Max(alpha, Drop(u, v, .70f, .33f, .10f, .13f));
            alpha = Mathf.Max(alpha, Drop(u, v, .85f, .45f, .035f, .045f));
            Color color = new Color(.99f, .96f, .84f, alpha);
            pixels[y * width + x] = color;
            mirrored[y * width + (width - 1 - x)] = color;
        }
        left = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "AZ_milk_hit_left" };
        right = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "AZ_milk_hit_right" };
        left.SetPixels(pixels); left.Apply();
        right.SetPixels(mirrored); right.Apply();
    }

    static float Drop(float u, float v, float x, float y, float rx, float ry)
    {
        float a = (u - x) / rx;
        float b = (v - y) / ry;
        return Mathf.Clamp01((1f - a * a - b * b) * 8f);
    }

    static Texture2D MakeAbilityDisc()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "AZ_roll_ability_disc" };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + .5f - size * .5f) / (size * .5f);
            float v = (y + .5f - size * .5f) / (size * .5f);
            float radius = Mathf.Sqrt(u * u + v * v);
            float fill = radius < .77f ? .70f : radius < .94f ? 1f : 0f;
            pixels[y * size + x] = new Color(1f, 1f, 1f, fill);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }
}
