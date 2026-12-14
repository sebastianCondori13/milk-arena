using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MilkArena
{
    /// <summary>
    /// Vitrina 3D del menú (U05/U06/U10): el osito de verdad (el mismo modelo del juego) o un arma, girando
    /// sobre el pedestal. Se dibuja con su propia cámara en una textura con fondo transparente que va en la UI.
    /// Lejos del mapa, por encima de la neblina baja (y = 350) y en su propia capa, así la cámara del juego no lo ve.
    /// </summary>
    public class MilkShowcase : MonoBehaviour
    {
        public const int Layer = 31;
        static readonly Vector3 Origin = new Vector3(0f, 350f, 0f);

        public static MilkShowcase I { get; private set; }

        Camera cam;
        RenderTexture rt;
        Transform pivot;
        ChibiRig rig;
        Transform gunHolder;
        GameObject gunCopy;
        float yaw = 20f, yawVel, idleSpin = 14f;
        bool showingGun;
        HeroId hero = (HeroId)255;
        Team team = Team.Milk;
        WeaponId weapon = (WeaponId)255;
        float wave;

        public Texture Texture => rt;

        /// <summary>Con la pantalla de acceso encima no se dibuja.</summary>
        public static bool Suppressed;
        internal static readonly System.Collections.Generic.HashSet<MilkShowcaseView> views = new System.Collections.Generic.HashSet<MilkShowcaseView>();

        public static MilkShowcase Ensure()
        {
            if (I != null) return I;
            var go = new GameObject("Vitrina 3D");
            DontDestroyOnLoad(go);
            I = go.AddComponent<MilkShowcase>();
            return I;
        }

        void Awake()
        {
            transform.position = Origin;
            rt = new RenderTexture(768, 768, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Vitrina" };
            rt.Create();

            var camGo = new GameObject("Cámara vitrina");
            camGo.transform.SetParent(transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << Layer;
            cam.fieldOfView = 23f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 30f;
            cam.targetTexture = rt;
            cam.allowHDR = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;

            pivot = new GameObject("Giro").transform;
            pivot.SetParent(transform, false);

            RenderPipelineManager.beginCameraRendering += BeginRender;
            RenderPipelineManager.endCameraRendering += EndRender;

            BuildRig();
            Frame(false);
            SetActive(false);
        }

        void BuildRig()
        {
            var art = MilkArt.I;
            if (art == null || art.playerPrefab == null) return;
            // Se copia el jugador dentro de un padre apagado y se le quita todo lo que no sea el dibujo
            var holder = new GameObject("Molde");
            holder.SetActive(false);
            holder.transform.SetParent(pivot, false);
            var copy = Instantiate(art.playerPrefab, holder.transform);
            copy.name = "Osito vitrina";
            foreach (var t in new[] { typeof(AbilityController), typeof(WeaponController), typeof(PlayerController), typeof(CharacterSync), typeof(Combatant) })
            {
                var c = copy.GetComponent(t);
                if (c != null) DestroyImmediate(c);
            }
            foreach (var c in copy.GetComponents<Component>())
            {
                string n = c.GetType().Name;
                if (n == "NetworkTransform") DestroyImmediate(c);
            }
            foreach (var c in copy.GetComponents<Component>())
                if (c.GetType().Name == "NetworkObject") DestroyImmediate(c);
            var cc = copy.GetComponent<CharacterController>();
            if (cc != null) DestroyImmediate(cc);
            foreach (var col in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
            foreach (Transform child in copy.transform)
                if (child.name.StartsWith("Golpe")) Destroy(child.gameObject);
            SetLayer(copy.transform, Layer);
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            holder.SetActive(true);
            rig = copy.GetComponent<ChibiRig>();

            gunHolder = new GameObject("Arma").transform;
            gunHolder.SetParent(pivot, false);
            gunHolder.localPosition = new Vector3(0f, 0.75f, 0f);
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        /// <summary>Enciende o apaga la cámara (solo dibuja mientras el menú la muestra).</summary>
        public void SetActive(bool value)
        {
            if (cam != null) cam.enabled = value;
        }

        /// <summary>Hacia dónde mira el osito (180 = de espaldas, para ver la mochila o la capa).</summary>
        public float FacingOffset;
        uint wear;
        bool wearApplied;

        public void SetWear(uint w)
        {
            if (rig == null || (wearApplied && w == wear)) return;
            wear = w;
            wearApplied = true;
            MilkWear.Apply(rig, w);
        }

        public void ShowHero(HeroId h, Team t, WeaponId primary)
        {
            showingGun = false;
            if (rig == null) return;
            rig.gameObject.SetActive(true);
            if (gunCopy != null) gunCopy.SetActive(false);
            if (h != hero) { rig.ApplyHero(h); hero = h; wave = 1.2f; }
            if (t != team) { rig.ApplyTeam(t); team = t; }
            rig.SetPrimaryModel(primary);
            rig.SetWeapon(0, true);
            Frame(false);
        }

        public void ShowWeapon(WeaponId w)
        {
            showingGun = true;
            if (rig == null) return;
            rig.gameObject.SetActive(false);
            if (w != weapon || gunCopy == null)
            {
                weapon = w;
                if (gunCopy != null) Destroy(gunCopy);
                Transform source = GunModel(w);
                if (source != null)
                {
                    gunCopy = Instantiate(source.gameObject, gunHolder);
                    gunCopy.SetActive(true);
                    gunCopy.transform.localPosition = Vector3.zero;
                    // El revólver viene modelado en otro eje: se acuesta de costado con el cañón a la izquierda
                    gunCopy.transform.localRotation = source == rig.revolver
                        ? Quaternion.AngleAxis(180f, Vector3.right) * Quaternion.AngleAxis(90f, Vector3.forward) * Quaternion.Euler(-90f, 90f, 0f)
                        : Quaternion.Euler(0f, 90f, 0f);
                    // Centrar y agrandar según su tamaño
                    var b = Bounds(gunCopy);
                    float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    float s = size > 0.001f ? 1.15f / size : 1f;
                    gunCopy.transform.localScale *= s;
                    b = Bounds(gunCopy);
                    gunCopy.transform.position += gunHolder.position - b.center;
                    SetLayer(gunCopy.transform, Layer);
                }
            }
            if (gunCopy != null) gunCopy.SetActive(true);
            Frame(true);
        }

        Transform GunModel(WeaponId w)
        {
            if (rig == null) return null;
            switch (w)
            {
                case WeaponId.AT43: return rig.rifle;
                case WeaponId.SB18: return rig.shotgun;
                case WeaponId.Revolver: return rig.revolver;
            }
            if (MilkCatalog.IsSecondary(w)) return rig.SecondaryModel(w);
            int i = MilkCatalog.ExtraIndex(w);
            return rig.extraGuns != null && i >= 0 && i < rig.extraGuns.Length ? rig.extraGuns[i] : rig.rifle;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.5f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        void Frame(bool gun)
        {
            if (cam == null) return;
            // El osito mide ~1.5 m con el casco; el arma se ve más de cerca
            cam.fieldOfView = gun ? 26f : 23f;
            cam.transform.localPosition = gun ? new Vector3(0f, 0.95f, 3.4f) : new Vector3(0f, 1.05f, 6.2f);
            cam.transform.LookAt(transform.position + (gun ? new Vector3(0f, 0.75f, 0f) : new Vector3(0f, 0.78f, 0f)));
        }

        /// <summary>Arrastre del ratón sobre la imagen: gira el modelo.</summary>
        public void Drag(float dx)
        {
            yawVel = -dx * 0.45f;
            yaw += yawVel;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            // Solo dibuja mientras alguna imagen de vitrina está a la vista
            views.RemoveWhere(v => v == null || !v.isActiveAndEnabled);
            cam.enabled = views.Count > 0 && !Suppressed;
            if (pivot.gameObject.activeSelf != cam.enabled) pivot.gameObject.SetActive(cam.enabled);
            // La cámara del juego nunca dibuja la capa de la vitrina
            var main = Camera.main;
            if (main != null && main != cam) main.cullingMask &= ~(1 << Layer);
            if (!cam.enabled) return;
            float dt = Time.unscaledDeltaTime;
            // Gira solo despacito; después de arrastrar sigue un poco por inercia
            yawVel = Mathf.Lerp(yawVel, 0f, dt * 4f);
            yaw += (showingGun ? idleSpin * 2f : idleSpin * Mathf.Sin(Time.unscaledTime * 0.35f) * 0.9f) * dt + yawVel * dt * 10f;
            if (!showingGun && Mathf.Abs(yawVel) < 0.01f)
            {
                // El osito vuelve a mirar a la cámara poco a poco
                yaw = Mathf.LerpAngle(yaw, 22f * Mathf.Sin(Time.unscaledTime * 0.4f) + FacingOffset, dt * (FacingOffset != 0f ? 2.5f : 0.8f));
            }
            pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (gunHolder != null && showingGun) gunHolder.localPosition = new Vector3(0f, 0.75f + Mathf.Sin(Time.unscaledTime * 1.6f) * 0.04f, 0f);

            if (rig != null && !showingGun)
            {
                // Al cambiar de héroe saluda (el mismo festejo del final de ronda, corto)
                if (wave > 0f)
                {
                    wave -= dt;
                    rig.celebrateUntil = Time.time + 0.2f;
                }
                rig.grounded = true;
                rig.worldVelocity = Vector3.zero;
            }
        }

        // Luz propia de la vitrina: cálida como la Granja, sin importar el mapa de fondo.
        // Se cambian las variables globales del sombreado solo mientras dibuja esta cámara.
        static readonly string[] VecNames = { "_MilkAmbientTop", "_MilkAmbientBottom", "_MilkSunColor", "_MilkSunDir" };
        static readonly string[] FloatNames = { "_MilkFogDensity", "_MilkHazeTop", "_MilkHazeBottom" };
        static readonly Vector4[] VecShow =
        {
            new Vector4(1.0f, 0.95f, 0.88f, 1f), new Vector4(0.74f, 0.64f, 0.58f, 1f), new Vector4(0.24f, 0.21f, 0.16f, 1f), new Vector4(-0.42f, 0.68f, 0.6f, 0f),
        };
        static readonly float[] FloatShow = { 0f, -10000f, -10001f };
        readonly Vector4[] vecSaved = new Vector4[4];
        readonly float[] floatSaved = new float[3];

        void BeginRender(ScriptableRenderContext ctx, Camera c)
        {
            if (c != cam) return;
            for (int i = 0; i < VecNames.Length; i++) { vecSaved[i] = Shader.GetGlobalVector(VecNames[i]); Shader.SetGlobalVector(VecNames[i], VecShow[i]); }
            for (int i = 0; i < FloatNames.Length; i++) { floatSaved[i] = Shader.GetGlobalFloat(FloatNames[i]); Shader.SetGlobalFloat(FloatNames[i], FloatShow[i]); }
        }

        void EndRender(ScriptableRenderContext ctx, Camera c)
        {
            if (c != cam) return;
            for (int i = 0; i < VecNames.Length; i++) Shader.SetGlobalVector(VecNames[i], vecSaved[i]);
            for (int i = 0; i < FloatNames.Length; i++) Shader.SetGlobalFloat(FloatNames[i], floatSaved[i]);
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BeginRender;
            RenderPipelineManager.endCameraRendering -= EndRender;
            if (rt != null) rt.Release();
            if (I == this) I = null;
        }
    }

    /// <summary>Imagen de la vitrina en la UI: al arrastrarla gira el modelo.</summary>
    public class MilkShowcaseView : RawImage, IDragHandler
    {
        /// <summary>
        /// Solo se agarra el clic en el centro (donde está el osito): el cuadro de la vitrina es más grande
        /// que el modelo y antes tapaba botones como VOLVER o las filas de la ropa.
        /// </summary>
        public override bool Raycast(Vector2 sp, Camera eventCamera)
        {
            if (!base.Raycast(sp, eventCamera)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, sp, eventCamera, out var local)) return false;
            var r = rectTransform.rect;
            float nx = (local.x - r.center.x) / (r.width * 0.26f);
            float ny = (local.y - r.center.y) / (r.height * 0.36f);
            return nx * nx + ny * ny <= 1f;
        }

        public void OnDrag(PointerEventData e)
        {
            if (MilkShowcase.I != null) MilkShowcase.I.Drag(e.delta.x);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (!Application.isPlaying) return;
            var s = MilkShowcase.Ensure();
            texture = s.Texture;
            MilkShowcase.views.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (!Application.isPlaying) return;
            MilkShowcase.views.Remove(this);
        }
    }
}
