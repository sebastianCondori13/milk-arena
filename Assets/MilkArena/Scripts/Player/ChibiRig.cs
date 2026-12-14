using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Animación del personaje hecha por código, sacada cuadro a cuadro de los videos:
    /// - Quieto: agachadito, el arma cruzada detrás de la cadera y sombra de contacto.
    /// - Corriendo: más estirado, el arma cruzada delante del pecho, sin anillo.
    /// - Recargando: el arma vertical a un costado.
    /// - Rodada: se hace bolita y gira.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public partial class ChibiRig : MonoBehaviour
    {
        public const float GunScale = 1.1f;

        [Header("Piezas (las asigna el constructor)")]
        public Transform model;
        public Transform hips;
        public Transform body;
        public Transform head;
        public Transform footL;
        public Transform footR;
        public Transform handL;
        public Transform handR;
        public Transform gunSocket;
        public Transform rifle;
        public Transform revolver;
        public Transform rifleMag;
        public Transform rifleMuzzle;
        public Transform revolverMuzzle;
        public Transform rifleEject;
        public Transform revolverEject;
        public Transform shotgun;
        [Tooltip("Armas nuevas (M4, subfusil, franco, ametralladora), en el orden de WeaponId desde M4")]
        public Transform[] extraGuns;
        public Transform[] extraMuzzles;
        public Transform[] extraEjects;
        [Tooltip("Secundarias con modelo propio: Gotero, Chispa, Mantequera (orden de WeaponId desde Gotero)")]
        public Transform[] secondaryGuns;
        public Transform[] secondaryMuzzles;
        public Transform[] secondaryEjects;
        public Transform shotgunPump;
        public Transform shotgunMuzzle;
        public Transform shotgunEject;
        public Transform mortar;
        [Tooltip("Un casco por héroe, en el orden de HeroId")]
        public GameObject[] helmets;
        /// <summary>v3.7: piel del osito con y sin orejas (sin orejas cuando lleva casco).</summary>
        public SkinnedMeshRenderer bearSkin;
        public Mesh bearFull, bearEarless;

        [Header("Osito v3.7 (esqueleto de Rodin)")]
        public Animator bear;
        public Transform bearRoot, boneHips, boneSpine, boneHead, boneArmL, boneForeL, boneHandL, boneArmR, boneForeR, boneHandR;
        /// <summary>Hijas de la cabeza y del pecho, alineadas con el modelo en pose de descanso: de ahí cuelgan casco y ropa.</summary>
        public Transform headAnchor, chestAnchor;
        public bool HasBear => bear != null;
        /// <summary>Tamaño de las armas (el osito nuevo las lleva más chicas, a su medida).</summary>
        public float gunScale = GunScale;
        /// <summary>Bracitos un poco más largos y gorditos (la manito queda del mismo tamaño) para alcanzar el arma.</summary>
        public float armScale = 1f;
        /// <summary>Giro del arma en reposo: de costado cruzada (osito viejo) o en diagonal delante de la panza.</summary>
        public Vector3 restGunEuler = new Vector3(0f, -90f, 0f);
        /// <summary>Dónde agarra la mano de adelante en el rifle (más cerca = brazos cortos).</summary>
        public float rifleFrontZ = 0.24f;

        [Header("Arte v2 (osito de Rodin)")]
        [Tooltip("Cuánto sigue la cabeza (y el casco) a la mira al subir o bajar")]
        public float headPitchFactor = 0.42f;
        [Tooltip("Altura que usa la cabeza para bajar cuando el cuerpo se aplasta")]
        public float headDropHeight = 0.70f;
        [Tooltip("Dónde va el arma quieto, corriendo, disparando y recargando (el osito v2 es más gordito: va delante del pecho)")]
        public Vector3 idleGunPos = new Vector3(0f, 0.29f, -0.3f);
        public Vector3 runGunPos = new Vector3(0f, 0.53f, 0.21f);
        public Vector3 aimGunPos = new Vector3(0.17f, 0.5f, 0.2f);
        public Vector3 reloadGunPos = new Vector3(0.33f, 0.46f, 0.05f);

        [Header("Colores de equipo")]
        public Team dropTeam = Team.Milk;

        // Lo escribe el dueño cada cuadro
        [System.NonSerialized] public Vector3 worldVelocity;
        [System.NonSerialized] public bool grounded = true;
        [System.NonSerialized] public float aimPitch;
        [System.NonSerialized] public float reload01 = -1f;
        [System.NonSerialized] public float roll01 = -1f;
        [System.NonSerialized] public bool mortarOut;
        [System.NonSerialized] public int weaponIndex;
        /// <summary>Escudo al reaparecer: el personaje parpadea en blanco para que todos lo vean.</summary>
        [System.NonSerialized] public bool shielded;
        /// <summary>Está en la zona de la botella y su equipo bombea: rebota al ritmo.</summary>
        [System.NonSerialized] public bool pumping;
        /// <summary>Lleva la leche: empuja el carrito con la mano izquierda y dispara la pistola con la derecha.</summary>
        [System.NonSerialized] public bool pushingCart;
        /// <summary>Hasta cuándo festeja (ganó la ronda): saltitos y las dos manos arriba saludando.</summary>
        [System.NonSerialized] public float celebrateUntil;
        /// <summary>Hasta cuándo está triste (perdió la ronda): cabeza gacha, más bajito y manos caídas.</summary>
        [System.NonSerialized] public float sadUntil;
        /// <summary>Camuflaje del Invisible: oculto para quien lo ve como rival, brillando para su equipo.</summary>
        [System.NonSerialized] public bool cloakHidden, cloakGlow;
        /// <summary>El dueño está mirando por la mira telescópica: su modelo no se dibuja (solo en su pantalla).</summary>
        [System.NonSerialized] public bool scopeHidden;
        bool cloakShown = true;
        float mood01, moodSign;
        float pumpPhase;

        WeaponId primaryModel = WeaponId.AT43;
        bool ShotgunOut => weaponIndex == 0 && primaryModel == WeaponId.SB18;
        Transform ExtraPart(Transform[] list) => weaponIndex == 0 && list != null && MilkCatalog.ExtraIndex(primaryModel) >= 0 && MilkCatalog.ExtraIndex(primaryModel) < list.Length ? list[MilkCatalog.ExtraIndex(primaryModel)] : null;
        public Transform Muzzle => ExtraPart(extraMuzzles) ?? SecondaryPart(secondaryMuzzles) ?? (weaponIndex == 0 ? (ShotgunOut ? shotgunMuzzle : rifleMuzzle) : revolverMuzzle);
        public Transform Eject => ExtraPart(extraEjects) ?? SecondaryPart(secondaryEjects) ?? (weaponIndex == 0 ? (ShotgunOut ? shotgunEject : rifleEject) : revolverEject);

        WeaponId secondaryModel = WeaponId.Revolver;
        int SecondaryIndex => HasModel(secondaryGuns, (int)secondaryModel - (int)WeaponId.Gotero) ? (int)secondaryModel - (int)WeaponId.Gotero : -1;
        static bool HasModel(Transform[] list, int i) => list != null && i >= 0 && i < list.Length && list[i] != null;
        Transform SecondaryPart(Transform[] list) => weaponIndex == 1 && HasModel(list, SecondaryIndex) ? list[SecondaryIndex] : null;

        /// <summary>Modelo de una secundaria (para la vitrina del menú); el revólver si no tiene propio.</summary>
        public Transform SecondaryModel(WeaponId id)
        {
            if (id == WeaponId.Cucharon) return EnsureLadle();
            int i = (int)id - (int)WeaponId.Gotero;
            return HasModel(secondaryGuns, i) ? secondaryGuns[i] : revolver;
        }

        static readonly int FlashId = Shader.PropertyToID("_Flash");

        Vector3 bodyHome, headHome, footLHome, footRHome, handLHome, handRHome, magHome, pumpHome;
        float pumpT = -1f;
        Vector3 smoothLocalVel;
        float moveBlend, phase, lastStepSign = 1f;
        float kick, kickVel, squash, squashVel, bodyKick, bodyKickVel;
        float fireBlend, lastFireTime = -10f;
        float flash, swapT = 1f, throwT = -1f, headPitch, spin;
        bool wasGrounded = true, magDropped;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        bool visible = true;
        bool lying;
        float lie01;

        bool awoke;
        Vector3 gripRWorld, gripLWorld;
        float squashXZ = 1f, squashY = 1f, bearScale = 1f, ikWeight, bearPitch, handLen = 0.08f;
        static readonly int SpeedId = Animator.StringToHash("Speed"), RateId = Animator.StringToHash("WalkRate"), PistolId = Animator.StringToHash("Pistol"),
            GroundedId = Animator.StringToHash("Grounded"), RollingId = Animator.StringToHash("Rolling"), DeadId = Animator.StringToHash("Dead");
        /// <summary>Posición de reposo del cuerpo (la ropa se cuelga desde ahí).</summary>
        public Vector3 BodyHome => awoke ? bodyHome : body.localPosition;

        /// <summary>Después de poner o sacar ropa: así el destello y el camuflaje la incluyen.</summary>
        public void RefreshRenderers() { if (model != null) renderers = model.GetComponentsInChildren<Renderer>(true); }

        void Awake()
        {
            awoke = true;
            bodyHome = body.localPosition;
            headHome = head.localPosition;
            footLHome = footL.localPosition;
            footRHome = footR.localPosition;
            handLHome = handL.localPosition;
            handRHome = handR.localPosition;
            if (rifleMag != null) magHome = rifleMag.localPosition;
            if (shotgunPump != null) pumpHome = shotgunPump.localPosition;
            renderers = model.GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
            if (mortar != null) mortar.gameObject.SetActive(false);
            if (HasBear)
            {
                bearScale = bearRoot.localScale.x;
                if (boneHandL != null && boneHandL.childCount > 0)
                {
                    // Largo de la manito: de la muñeca a los nudillos (el agarre va ahí, no en la muñeca)
                    float best = 0f;
                    foreach (Transform c in boneHandL) best = Mathf.Max(best, Vector3.Distance(c.position, boneHandL.position));
                    handLen = best;
                }
            }
            SetWeapon(0, true);
            if (useSolidBear && HasBear && bearSkin && headAnchor && chestAnchor)
            {
                AnimateGun(0f,false);
                MakeSolidBear();
            }
        }

        public void SetWeapon(int index, bool instant = false)
        {
            weaponIndex = index;
            ShowWeaponModels();
            swapT = instant ? 1f : 0f;
        }

        /// <summary>Qué arma principal lleva: el rifle AT-43 o la escopeta SB-18.</summary>
        public void SetPrimaryModel(WeaponId id)
        {
            primaryModel = MilkCatalog.ValidPrimary((int)id);
            // Sin modelo cargado para el arma nueva: se ve el AK
            if (MilkCatalog.ExtraIndex(primaryModel) >= 0 && (extraGuns == null || MilkCatalog.ExtraIndex(primaryModel) >= extraGuns.Length || extraGuns[MilkCatalog.ExtraIndex(primaryModel)] == null)) primaryModel = WeaponId.AT43;
            ShowWeaponModels();
        }

        void ShowWeaponModels()
        {
            if (rifle != null) rifle.gameObject.SetActive(weaponIndex == 0 && primaryModel == WeaponId.AT43);
            if (shotgun != null) shotgun.gameObject.SetActive(weaponIndex == 0 && primaryModel == WeaponId.SB18);
            if (extraGuns != null)
                for (int i = 0; i < extraGuns.Length; i++)
                    if (extraGuns[i] != null) extraGuns[i].gameObject.SetActive(weaponIndex == 0 && MilkCatalog.ExtraIndex(primaryModel) == i);
            int si = SecondaryIndex;
            if (revolver != null) revolver.gameObject.SetActive(weaponIndex == 1 && !secondaryMelee && si < 0);
            if (secondaryGuns != null)
                for (int i = 0; i < secondaryGuns.Length; i++)
                    if (secondaryGuns[i] != null) secondaryGuns[i].gameObject.SetActive(weaponIndex == 1 && !secondaryMelee && si == i);
            if (ladle != null) ladle.gameObject.SetActive(weaponIndex == 1 && secondaryMelee);
        }

        bool secondaryMelee;
        /// <summary>Cucharón (arma cuerpo a cuerpo), armado con formas simples la primera vez que se usa.</summary>
        public Transform ladle;

        public void SetSecondaryModel(WeaponId id)
        {
            secondaryMelee = id == WeaponId.Cucharon;
            secondaryModel = id;
            if (secondaryMelee) EnsureLadle();
            ShowWeaponModels();
        }

        public Transform EnsureLadle()
        {
            if (ladle != null) return ladle;
            Transform parent = revolver != null ? revolver.parent : gunSocket;
            ladle = new GameObject("Cucharón").transform;
            ladle.SetParent(parent, false);
            ladle.gameObject.layer = gameObject.layer;
            void Part(PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color c)
            {
                var go = GameObject.CreatePrimitive(type);
                Destroy(go.GetComponent<Collider>());
                go.layer = gameObject.layer;
                go.transform.SetParent(ladle, false);
                go.transform.localPosition = pos;
                go.transform.localScale = scale;
                go.transform.localRotation = Quaternion.Euler(euler);
                go.GetComponent<Renderer>().sharedMaterial = MilkWear.Material(c);
            }
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.16f), new Vector3(0.05f, 0.24f, 0.05f), new Vector3(90f, 0f, 0f), new Color32(0x8C, 0x5A, 0x2B, 255));
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.05f), new Vector3(0.06f, 0.04f, 0.06f), new Vector3(90f, 0f, 0f), new Color32(0x5C, 0x3A, 0x1E, 255));
            Part(PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0.46f), new Vector3(0.22f, 0.11f, 0.22f), Vector3.zero, new Color32(0xC9, 0xD1, 0xD9, 255));
            Part(PrimitiveType.Sphere, new Vector3(0f, 0.065f, 0.46f), new Vector3(0.17f, 0.05f, 0.17f), Vector3.zero, new Color32(0xF6, 0xF1, 0xE4, 255));
            ladle.gameObject.SetActive(false);
            RefreshRenderers();
            return ladle;
        }

        /// <summary>Cada héroe tiene su casco.</summary>
        /// <summary>Héroe que muestra este osito (la ropa se acomoda a él).</summary>
        public HeroId Hero { get; private set; }

        /// <summary>
        /// Lleva algo en la cabeza (gorro o peluca): reemplaza al casco del héroe, así nunca se encima con él.
        /// Todos los héroes comparten el mismo osito, así que la ropa calza igual en todos.
        /// </summary>
        public bool HeadCovered { get; private set; }

        public void SetHeadCovered(bool covered)
        {
            HeadCovered = covered;
            ApplyHero(Hero);
        }

        public void ApplyHero(HeroId hero)
        {
            Hero = hero;
            MilkWear.Refit(this);
            if (helmets == null) return;
            bool helmetOn = false;
            for (int i = 0; i < helmets.Length; i++)
            {
                if (helmets[i] == null) continue;
                bool on = i == (int)hero && !HeadCovered;
                helmets[i].SetActive(on);
                helmetOn |= on;
            }
            // Con casco las orejitas del casco son las orejas: las del osito se esconden (si no, se veían cuatro)
            if (solid) DressHead(helmetOn);
            else if (bearSkin != null && bearEarless != null) bearSkin.sharedMesh = helmetOn ? bearEarless : bearFull;
        }

        /// <summary>Corredera de la escopeta: atrás y adelante.</summary>
        public void Pump() { pumpT = 0f; }

        public void Fire(float strength)
        {
            kickVel += strength * 13f;
            lastFireTime = Time.time;
            // Todo el cuerpito se sacude un poco con cada tiro
            squashVel -= 0.12f * strength;
            bodyKickVel += strength * 2.2f;
        }

        /// <summary>
        /// Antes de leer el cañón para un disparo: pone el arma al frente en el mismo cuadro.
        /// Quieto, el arma descansa detrás de la cadera; sin esto la bala salía de la espalda.
        /// </summary>
        public void AimForShot()
        {
            lastFireTime = Time.time;
            if (fireBlend >= 1f || !visible || lying) return;
            fireBlend = 1f;
            AnimateGun(0f, roll01 >= 0f);
        }

        public void Throw() { throwT = 0f; }

        public void Flash() { flash = 1f; }
        public void Land(float speed) { squashVel -= Mathf.Clamp(speed * 0.12f, 0.2f, 1.1f); }
        public void Jump() { squashVel += 0.5f; }

        /// <summary>Viste al personaje con los colores de su equipo.</summary>
        public void ApplyTeam(Team team)
        {
            dropTeam = team;
            if (solid) SetFur(team);
            var art = MilkArt.I;
            if (art == null || art.milkSkin == null || art.chocoSkin == null) return;
            Material[] target = team == Team.Milk ? art.milkSkin : art.chocoSkin;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    int slot = System.Array.IndexOf(art.milkSkin, mats[i]);
                    if (slot < 0) slot = System.Array.IndexOf(art.chocoSkin, mats[i]);
                    if (slot < 0 || mats[i] == target[slot]) continue;
                    mats[i] = target[slot];
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        public void SetVisible(bool value)
        {
            visible = value;
            cloakShown = true;
            model.gameObject.SetActive(value);
            if (!value) StandUpNow();
        }

        /// <summary>
        /// Deja el modelo de pie al instante. Antes, al romper el cuerpo caído solo se ocultaba,
        /// el modelo se quedaba girado de espaldas y el jugador reaparecía acostado.
        /// </summary>
        void StandUpNow()
        {
            lie01 = 0f;
            downBlend = 0f;
            if (solid) solid.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            lying = false;
            model.localRotation = Quaternion.identity;
            model.localPosition = Vector3.zero;
        }

        /// <summary>Al morir el cuerpo cae de espaldas y se queda en el piso hasta que lo revivan, lo destruyan o reaparezca.</summary>
        public void SetBodyState(bool show, bool lyingDown)
        {
            if (show != visible) SetVisible(show);
            if (!lyingDown && lie01 > 0f && !show) StandUpNow();
            lying = lyingDown;
        }

        void AnimateLying(float dt)
        {
            lie01 = Mathf.MoveTowards(lie01, lying ? 1f : 0f, dt * (lying ? 3.4f : 12f));
            // Cae rápido al principio y rebota un poquito al tocar el piso
            float t = lie01;
            float fall = t < 0.8f ? 1f - (1f - t / 0.8f) * (1f - t / 0.8f) : 1f + Mathf.Sin((t - 0.8f) / 0.2f * Mathf.PI) * 0.05f;
            model.localRotation = Quaternion.Euler(-90f * fall, 0f, 0f);
            model.localPosition = new Vector3(0f, 0.34f * Mathf.Clamp01(fall), 0f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!visible) return;
            bool hide = cloakHidden || scopeHidden;
            if (cloakShown == hide)
            {
                cloakShown = !hide;
                model.gameObject.SetActive(cloakShown);
            }
            if (cloakGlow) flash = Mathf.Max(flash, 0.22f + 0.18f * Mathf.Sin(Time.time * 6f));
            if (solid)
            {
                downBlend = Mathf.MoveTowards(downBlend, lying ? 1f : 0f, dt*(lying ? 3.6f : 8f));
                if (lying)
                {
                    AnimateGun(dt, false);
                    gunSocket.gameObject.SetActive(false);
                    PoseSolid(dt, 0, false);
                    ApplyFlash(dt);
                    return;
                }
            }
            else if (HasBear)
            {
                // El osito cae con su animación de muerte. Nunca con la caída del osito viejo (giraba el modelo entero):
                // si moría con el modelo oculto (mira del francotirador, capa) reaparecía acostado y caminando así.
                if (bear.isActiveAndEnabled) bear.SetBool(DeadId, lying);
                if (lying)
                {
                    ApplyFlash(dt);
                    return;
                }
                if (lie01 > 0f || model.localRotation != Quaternion.identity) StandUpNow();
            }
            if (lying || lie01 > 0f)
            {
                AnimateLying(dt);
                if (lying)
                {
                    ApplyFlash(dt);
                    return;
                }
            }
            if (dt <= 0f)
            {
                DrawGroundMarks();
                return;
            }

            Vector3 flat = new Vector3(worldVelocity.x, 0f, worldVelocity.z);
            Vector3 localVel = transform.InverseTransformDirection(flat);
            smoothLocalVel = Vector3.Lerp(smoothLocalVel, localVel, 1f - Mathf.Exp(-dt * 14f));
            float speed01 = Mathf.Clamp01(flat.magnitude / 5.5f);
            moveBlend = Mathf.MoveTowards(moveBlend, grounded ? speed01 : 1f, dt * 7f);
            bool rolling = roll01 >= 0f;

            AnimateFeet(dt, speed01);
            AnimateBody(dt, speed01, rolling);
            AnimateGun(dt, rolling);
            if (solid) PoseSolid(dt, speed01, rolling);
            else if (HasBear) AnimateBear(dt, speed01, rolling);
            ApplyFlash(dt);
            DrawGroundMarks();
        }

        // ------------------------------------------------------------ osito con esqueleto (v3.7)

        /// <summary>
        /// El Animator ya movió piernas, cuerpo y brazos (caminar, quieto, saltar, rodar). Acá encima:
        /// el cuerpito se inclina, rebota y se aplasta como antes; la cabeza y la espalda siguen la mira;
        /// y las manos de verdad agarran el arma (IK de dos huesos hacia el agarre que calcula AnimateGun).
        /// </summary>
        void AnimateBear(float dt, float speed01, bool rolling)
        {
            if (!bear.isActiveAndEnabled) return;
            // Speed: -1 retrocediendo, 0 quieto, 1 avanzando o de costado (con la animación de caminar)
            Vector3 v = smoothLocalVel;
            bool back = v.z < -0.8f && -v.z > Mathf.Abs(v.x) * 0.7f;
            float target = grounded ? (back ? -speed01 : speed01) : 0f;
            bear.SetFloat(SpeedId, target, 0.1f, dt);
            bear.SetFloat(RateId, Mathf.Lerp(1f, back ? 1.1f : 1.9f, speed01));
            bear.SetBool(PistolId, weaponIndex == 1);
            bear.SetBool(GroundedId, grounded || rolling);
            bear.SetBool(RollingId, rolling);

            // La animación ya mueve cadera y torso; del osito viejo solo queda el aplastón al caer
            bearRoot.localPosition = Vector3.zero;
            bearRoot.localRotation = Quaternion.identity;
            bearRoot.localScale = rolling ? Vector3.one * bearScale : new Vector3(squashXZ, squashY, squashXZ) * bearScale;

            // Mira: un poco la espalda y más la cabeza
            bearPitch = Mathf.Lerp(bearPitch, Mathf.Clamp(aimPitch, -50f, 50f), 1f - Mathf.Exp(-dt * 16f));
            if (!rolling)
            {
                Vector3 right = transform.right;
                if (boneSpine != null) boneSpine.rotation = Quaternion.AngleAxis(bearPitch * 0.3f, right) * boneSpine.rotation;
                if (boneHead != null) boneHead.rotation = Quaternion.AngleAxis(bearPitch * 0.25f - bodyKick * 6f, right) * boneHead.rotation;
            }

            bool hold = !rolling && handL.gameObject.activeSelf && gunSocket.gameObject.activeSelf;
            ikWeight = Mathf.MoveTowards(ikWeight, hold ? 1f : 0f, dt * 8f);
            if (ikWeight <= 0f) return;

            // El arma va en la mano derecha de la animación (camina, salta y respira con el osito, nunca queda flotando);
            // la orientación la sigue poniendo AnimateGun (apunta adonde mira la cámara, retrocede, recarga).
            Vector3 palmR = Palm(boneHandR);
            // Lanzando granada: el arma pasa a la mano izquierda mientras la derecha lanza
            float throwA = 0f;
            if (throwT >= 0f) { throwA = throwT < 0.4f ? throwT / 0.4f : 1f - (throwT - 0.4f) / 0.6f; throwA = Mathf.Clamp01(throwA * 3f); }
            Vector3 delta = Vector3.Lerp(palmR - gripRWorld, Palm(boneHandL) - gripLWorld, throwA) * ikWeight;
            gunSocket.position += delta;
            handL.position = gripLWorld + delta;
            handR.position = gripRWorld + delta;
            Vector3 down = -transform.up, side = transform.right, backDir = -transform.forward;
            ReachArm(boneArmL, boneForeL, boneHandL, handL.position, boneArmL.position + down * 0.3f - side * 0.25f + backDir * 0.05f);

            // Granada: la manito derecha suelta el arma, va atrás por encima del hombro y lanza hacia adelante
            if (throwT >= 0f && boneArmR != null)
            {
                float a = throwT < 0.4f ? throwT / 0.4f : 1f - (throwT - 0.4f) / 0.6f;
                a = a * a * (3f - 2f * a);
                Vector3 up = model.TransformPoint(new Vector3(0.3f, 1.0f, throwT < 0.4f ? -0.2f : 0.35f));
                Vector3 goal = Vector3.Lerp(palmR, up, a);
                TwoBone(boneArmR, boneForeR, boneHandR, goal, boneArmR.position + down * 0.2f + side * 0.3f, 1f);
            }
        }

        /// <summary>Centro de la palma: entre la muñeca y la base del dedo medio.</summary>
        static Vector3 Palm(Transform hand)
        {
            foreach (Transform c in hand) if (c.name.Contains("Middle")) return Vector3.Lerp(hand.position, c.position, 0.6f);
            return hand.childCount > 0 ? Vector3.Lerp(hand.position, hand.GetChild(0).position, 0.5f) : hand.position;
        }

        void ReachArm(Transform upper, Transform lower, Transform hand, Vector3 grip, Vector3 pole)
        {
            if (upper == null || lower == null || hand == null) return;
            // La muñeca va un poco antes del agarre, hacia el hombro: así es la palma la que toca el arma
            Vector3 toGrip = grip - upper.position;
            Vector3 target = grip - toGrip.normalized * handLen * 0.55f;
            TwoBone(upper, lower, hand, target, pole, ikWeight);
            // La manito apunta hacia el arma (sus dedos se cierran sobre ella)
            Vector3 fingers = grip - hand.position;
            if (fingers.sqrMagnitude > 1e-6f && hand.childCount > 0)
            {
                Vector3 now = hand.GetChild(0).position - hand.position;
                Quaternion turn = Quaternion.FromToRotation(now, fingers);
                hand.rotation = Quaternion.Slerp(hand.rotation, turn * hand.rotation, ikWeight * 0.7f);
            }
        }

        static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole, float weight)
        {
            Vector3 aP = a.position, bP = b.position, cP = c.position;
            float la = (bP - aP).magnitude, lb = (cP - bP).magnitude;
            if (la < 1e-5f || lb < 1e-5f) return;
            Vector3 toT = target - aP;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-4f, (la + lb) * 0.999f);
            Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : (cP - aP).normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            float angA = Mathf.Acos(cosA);
            Vector3 poleDir = Vector3.ProjectOnPlane(pole - aP, dir);
            if (poleDir.sqrMagnitude < 1e-8f) poleDir = Vector3.ProjectOnPlane(bP - aP, dir);
            poleDir.Normalize();
            Vector3 elbow = aP + (dir * Mathf.Cos(angA) + poleDir * Mathf.Sin(angA)) * la;
            Quaternion ra = Quaternion.FromToRotation(bP - aP, elbow - aP);
            a.rotation = Quaternion.Slerp(a.rotation, ra * a.rotation, weight);
            bP = b.position; cP = c.position;
            Vector3 end = aP + dir * d;
            Quaternion rb = Quaternion.FromToRotation(cP - bP, end - bP);
            b.rotation = Quaternion.Slerp(b.rotation, rb * b.rotation, weight);
        }

        void AnimateFeet(float dt, float speed01)
        {
            if (grounded) phase += dt * Mathf.Lerp(0f, 17f, speed01);
            float sinL = Mathf.Sin(phase);
            float cosL = Mathf.Cos(phase);
            Vector3 dir = smoothLocalVel.sqrMagnitude > 0.05f ? smoothLocalVel.normalized : Vector3.forward;
            float stride = 0.1f * speed01;

            if (grounded)
            {
                footL.localPosition = footLHome + dir * (sinL * stride) + Vector3.up * (Mathf.Max(0f, cosL) * 0.06f * speed01);
                footR.localPosition = footRHome - dir * (sinL * stride) + Vector3.up * (Mathf.Max(0f, -cosL) * 0.06f * speed01);
                footL.localRotation = Quaternion.Euler(-sinL * 18f * speed01, 0f, 0f);
                footR.localRotation = Quaternion.Euler(sinL * 18f * speed01, 0f, 0f);

                // Cada pisada deja una gotita y suena
                float sign = solid ? -Mathf.Sign(cosL) : Mathf.Sign(sinL);
                if (sign != lastStepSign && speed01 > 0.35f && roll01 < 0f)
                {
                    lastStepSign = sign;
                    if (Fx.I != null) Fx.I.FootDrop(transform.position + (sign > 0f ? transform.right : -transform.right) * 0.12f, dropTeam);
                    Sfx.PlayStep(MilkGame.LoadedMap == 1, transform.position, 0.5f);
                }
            }
            else
            {
                float k = 1f - Mathf.Exp(-dt * 12f);
                footL.localPosition = Vector3.Lerp(footL.localPosition, footLHome + new Vector3(0f, 0.03f, -0.02f), k);
                footR.localPosition = Vector3.Lerp(footR.localPosition, footRHome + new Vector3(0f, 0.03f, 0.03f), k);
                footL.localRotation = Quaternion.Slerp(footL.localRotation, Quaternion.Euler(8f, 0f, 0f), k);
                footR.localRotation = Quaternion.Slerp(footR.localRotation, Quaternion.Euler(-6f, 0f, 0f), k);
            }
        }

        void AnimateBody(float dt, float speed01, bool rolling)
        {
            if (grounded && !wasGrounded) Land(Mathf.Abs(worldVelocity.y));
            wasGrounded = grounded;

            squashVel += (-squash * 190f - squashVel * 15f) * dt;
            squash = Mathf.Clamp(squash + squashVel * dt, -0.32f, 0.3f);

            // Quieto = agachado y ancho. Corriendo = estirado y delgado.
            float crouch = 1f - moveBlend;
            const float stretchAir = 0f;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.018f * speed01;
            float wobble = Mathf.Sin(phase) * 3f * speed01;

            float sy = 1f + squash + stretchAir - crouch * 0.08f + moveBlend * 0.02f;
            float sxz = 1f - (squash + stretchAir) * 0.55f + crouch * 0.05f - moveBlend * 0.03f;
            float breathe = Mathf.Sin(Time.time * 2.3f) * 0.012f * crouch;

            // Retroceso del cuerpo: se echa un poquito hacia atrás con cada tiro y vuelve con resorte
            bodyKickVel += (-bodyKick * 260f - bodyKickVel * 20f) * dt;
            bodyKick = Mathf.Clamp(bodyKick + bodyKickVel * dt, -0.2f, 1f);

            // Bombeando: sube y baja al ritmo, como empujando una bomba de aire
            if (pumping)
            {
                pumpPhase += dt * 9f;
                bob += Mathf.Max(0f, Mathf.Sin(pumpPhase)) * 0.05f;
                if (Mathf.Sin(pumpPhase) < 0f && Mathf.Sin(pumpPhase - dt * 9f) >= 0f) squashVel -= 0.35f;
            }

            hips.localPosition = new Vector3(0f, bob, -bodyKick * 0.035f);
            hips.localRotation = Quaternion.Euler(smoothLocalVel.z * 0.8f - bodyKick * 7f, 0f, -smoothLocalVel.x * 1.1f + wobble);

            squashXZ = sxz; squashY = sy + breathe;
            body.localScale = new Vector3(sxz, sy + breathe, sxz);
            float bodyDrop = (bodyHome.y) * (1f - sy - breathe);
            body.localPosition = bodyHome - new Vector3(0f, bodyDrop * 0.9f, 0f);

            float headDrop = headDropHeight * (1f - sy - breathe);
            head.localPosition = headHome - new Vector3(0f, headDrop, 0f);

            headPitch = Mathf.Lerp(headPitch, Mathf.Clamp(aimPitch, -45f, 45f) * headPitchFactor, 1f - Mathf.Exp(-dt * 18f));
            head.localRotation = Quaternion.Euler(headPitch, 0f, -wobble * 0.5f);

            // Rodada: se aprieta hasta quedar como una bola y da dos vueltas
            if (rolling)
            {
                spin += dt * 1180f;
                float tuck = Mathf.Clamp01(Mathf.Min(roll01, 1f - roll01) * 7f);
                Vector3 center = new Vector3(0f, 0.55f, 0f);
                hips.localPosition = center + Quaternion.Euler(spin, 0f, 0f) * (-center) * Mathf.Lerp(1f, 0.7f, tuck);
                hips.localRotation = Quaternion.Euler(spin, 0f, 0f);
                head.localPosition = Vector3.Lerp(head.localPosition, headHome + new Vector3(0f, -0.3f, 0.02f), tuck);
                body.localPosition = Vector3.Lerp(body.localPosition, bodyHome + new Vector3(0f, 0.16f, 0f), tuck);
                body.localScale = Vector3.Lerp(body.localScale, new Vector3(1.15f, 0.72f, 1.15f), tuck);
                footL.localPosition = Vector3.Lerp(footL.localPosition, footLHome + new Vector3(0.03f, 0.3f, 0f), tuck);
                footR.localPosition = Vector3.Lerp(footR.localPosition, footRHome + new Vector3(-0.03f, 0.3f, 0f), tuck);
            }
            else spin = 0f;

            // Festejo o tristeza al terminar la ronda
            bool happy = Time.time < celebrateUntil, sad = Time.time < sadUntil;
            if (happy || sad) moodSign = happy ? 1f : -1f;
            mood01 = Mathf.MoveTowards(mood01, happy || sad ? 1f : 0f, dt * 4f);
            if (mood01 > 0f && !rolling)
            {
                float m = mood01 * mood01 * (3f - 2f * mood01);
                if (moodSign > 0f)
                {
                    float t = Time.time * 7.5f;
                    float hop = Mathf.Abs(Mathf.Sin(t));
                    hips.localPosition += new Vector3(0f, hop * 0.2f * m, 0f);
                    hips.localRotation *= Quaternion.Euler(0f, Mathf.Sin(t * 0.5f) * 14f * m, 0f);
                    if (hop < 0.12f && Mathf.Sin(t - dt * 7.5f) * Mathf.Sin(t) < 0f) squashVel -= 0.45f * m;
                    head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(-14f, 0f, Mathf.Sin(t) * 8f), m);
                }
                else
                {
                    body.localScale = Vector3.Lerp(body.localScale, new Vector3(1.05f, 0.9f, 1.05f), m);
                    head.localPosition = Vector3.Lerp(head.localPosition, headHome + new Vector3(0f, -0.07f, 0.03f), m);
                    head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(26f, 0f, Mathf.Sin(Time.time * 1.3f) * 4f), m);
                    hips.localRotation *= Quaternion.Euler(6f * m, 0f, 0f);
                }
            }
        }

        void AnimateGun(float dt, bool rolling)
        {
            kickVel += (-kick * 300f - kickVel * 24f) * dt;
            kick = Mathf.Clamp(kick + kickVel * dt, -0.1f, 1.2f);
            swapT = Mathf.MoveTowards(swapT, 1f, dt * 3.6f);
            if (throwT >= 0f)
            {
                throwT += dt * 2.8f;
                if (throwT >= 1f) throwT = -1f;
            }

            // Al disparar el arma se pone al frente, apuntando adonde mira la cámara, y se queda ahí
            // un ratito después del último tiro; luego vuelve a la cadera (quieto) o al pecho (corriendo).
            bool firing = Time.time - lastFireTime < 0.45f;
            fireBlend = Mathf.MoveTowards(fireBlend, firing ? 1f : 0f, dt * (firing ? 22f : 4.5f));
            float aimBlend = fireBlend * fireBlend * (3f - 2f * fireBlend);

            float cross = moveBlend;
            bool isRifle = weaponIndex == 0;
            bool isShotgun = ShotgunOut;
            AnimatePump(dt);
            float centering = isRifle ? 0.07f : 0.0f;
            Vector3 idlePos = idleGunPos + new Vector3(centering, 0f, 0f);
            Vector3 runPos = runGunPos + new Vector3(centering, 0f, 0f);
            Vector3 restPos = Vector3.Lerp(idlePos, runPos, cross);
            // En diagonal delante del pecho: el cañón sale por delante a la izquierda y la culata por detrás a la derecha,
            // así desde la cámara se ven las dos puntas del arma mientras dispara (derecho al frente lo tapaba la cabeza).
            Vector3 aimPos = isRifle ? aimGunPos : aimGunPos + new Vector3(0.07f, 0.1f, 0.04f);
            Vector3 pos = Vector3.Lerp(restPos, aimPos, aimBlend);
            float gunPitch = Mathf.Clamp(aimPitch, -50f, 50f) * 0.85f;
            float gunYaw = isRifle ? -34f : -12f;
            Quaternion rot = Quaternion.Slerp(Quaternion.Euler(restGunEuler), Quaternion.Euler(gunPitch, gunYaw, 0f), aimBlend);

            // Sacar el arma
            float raise = 1f - swapT;
            pos += new Vector3(0f, -0.2f * raise, 0f);
            rot *= Quaternion.Euler(raise * 50f, 0f, 0f);

            // Retroceso: el arma sale hacia la culata, el cañón salta hacia arriba y se ladea un poco
            pos -= rot * Vector3.forward * (kick * 0.1f);
            pos += Vector3.up * (kick * 0.02f);
            rot *= Quaternion.Euler(-kick * 15f, 0f, kick * 4f);

            // Recarga: arma vertical al costado derecho
            float reloadBlend = 0f;
            if (reload01 >= 0f)
            {
                reloadBlend = Mathf.Clamp01(Mathf.Min(reload01 * 6f, (1f - reload01) * 6f));
                reloadBlend = reloadBlend * reloadBlend * (3f - 2f * reloadBlend);
                Vector3 side = reloadGunPos;
                Quaternion up = Quaternion.Euler(-82f, 8f, 0f);
                float shake = reload01 > 0.62f && reload01 < 0.72f ? Mathf.Sin(reload01 * 90f) * 3f : 0f;
                pos = Vector3.Lerp(pos, side, reloadBlend);
                rot = Quaternion.Slerp(rot, up * Quaternion.Euler(shake, 0f, 0f), reloadBlend);
            }
            AnimateMagazine();

            gunSocket.localPosition = pos;
            gunSocket.localRotation = rot;
            gunSocket.gameObject.SetActive(!rolling);

            // Las manitas flotan pegadas al arma, sin brazos
            bool hide = rolling;
            handL.gameObject.SetActive(!hide);
            handR.gameObject.SetActive(!hide);
            if (!hide)
            {
                // Las manitas van DEBAJO del arma (agarrándola), no con el centro en el cañón: si no, el arma las atraviesa
                Vector3 frontLocal = isShotgun ? new Vector3(0.01f, -0.075f, 0.31f + PumpOffset()) : isRifle ? new Vector3(0.01f, -0.085f, rifleFrontZ) : new Vector3(0.01f, -0.1f, 0.02f);
                if (reload01 >= 0f && reload01 > 0.18f && reload01 < 0.72f)
                    frontLocal = isRifle ? new Vector3(0f, -0.2f, 0.09f) : new Vector3(0f, -0.04f, 0.02f);
                Vector3 gripLocal = isRifle ? new Vector3(0.01f, -0.13f, -0.1f) : new Vector3(0.01f, -0.12f, -0.06f);
                PlaceHand(handL, gunSocket.localPosition + gunSocket.localRotation * (frontLocal * gunScale), handLHome);
                PlaceHand(handR, gunSocket.localPosition + gunSocket.localRotation * (gripLocal * gunScale), handRHome);
                gripRWorld = handR.position;
                gripLWorld = handL.position;

                if (pushingCart)
                {
                    // Mano izquierda en el asa del carrito, que va delante del osito
                    float push = Mathf.Sin(phase) * 0.02f;
                    handL.localPosition = new Vector3(-0.5f, 0.52f + push, 0.5f);
                    handL.localRotation = Quaternion.identity;
                }

                if (throwT >= 0f)
                {
                    float a = throwT < 0.4f ? throwT / 0.4f : 1f - (throwT - 0.4f) / 0.6f;
                    Vector3 up = new Vector3(0.52f, 1.08f, throwT < 0.4f ? -0.12f : 0.4f);
                    handR.localPosition = Vector3.Lerp(handR.localPosition, up, a);
                }
            }

            // Festejo: suelta el arma a la espalda y saluda con las dos manos; tristeza: arma y manos caídas
            if (mood01 > 0f && !hide)
            {
                float m = mood01 * mood01 * (3f - 2f * mood01);
                if (moodSign > 0f)
                {
                    float wave = Mathf.Sin(Time.time * 11f);
                    gunSocket.localPosition = Vector3.Lerp(gunSocket.localPosition, new Vector3(0.05f, 0.62f, -0.32f), m);
                    gunSocket.localRotation = Quaternion.Slerp(gunSocket.localRotation, Quaternion.Euler(0f, 90f, 60f), m);
                    handL.localPosition = Vector3.Lerp(handL.localPosition, new Vector3(-0.56f + wave * 0.05f, 1.22f, 0.12f), m);
                    handR.localPosition = Vector3.Lerp(handR.localPosition, new Vector3(0.56f - wave * 0.05f, 1.22f, 0.12f), m);
                }
                else
                {
                    gunSocket.localPosition = Vector3.Lerp(gunSocket.localPosition, new Vector3(0.3f, 0.3f, 0.1f), m);
                    gunSocket.localRotation = Quaternion.Slerp(gunSocket.localRotation, Quaternion.Euler(70f, -10f, 0f), m);
                    handL.localPosition = Vector3.Lerp(handL.localPosition, new Vector3(-0.5f, 0.42f, 0.12f), m);
                }
            }

            if (mortar != null && mortar.gameObject.activeSelf != mortarOut) mortar.gameObject.SetActive(mortarOut);
        }

        float PumpOffset()
        {
            if (pumpT < 0f) return 0f;
            return -Mathf.Sin(Mathf.Clamp01(pumpT) * Mathf.PI) * 0.09f;
        }

        void AnimatePump(float dt)
        {
            if (pumpT >= 0f)
            {
                pumpT += dt / 0.36f;
                if (pumpT >= 1f) pumpT = -1f;
            }
            if (shotgunPump != null) shotgunPump.localPosition = pumpHome + new Vector3(0f, 0f, PumpOffset());
        }

        void PlaceHand(Transform hand, Vector3 hipsLocalTarget, Vector3 home)
        {
            Vector3 toTarget = hipsLocalTarget - new Vector3(home.x, home.y, 0f);
            hand.localPosition = hipsLocalTarget - gunSocket.localRotation * Vector3.forward * 0.03f;
            if (toTarget.sqrMagnitude > 0.001f) hand.localRotation = Quaternion.LookRotation(gunSocket.localRotation * Vector3.forward, Vector3.up);
        }

        void AnimateMagazine()
        {
            if (rifleMag == null || weaponIndex != 0 || primaryModel != WeaponId.AT43)
            {
                magDropped = false;
                return;
            }

            if (reload01 < 0f)
            {
                rifleMag.localPosition = magHome;
                if (!rifleMag.gameObject.activeSelf) rifleMag.gameObject.SetActive(true);
                magDropped = false;
                return;
            }

            if (reload01 < 0.18f)
            {
                rifleMag.localPosition = magHome;
                rifleMag.gameObject.SetActive(true);
            }
            else if (reload01 < 0.58f)
            {
                if (!magDropped)
                {
                    magDropped = true;
                    if (Fx.I != null) Fx.I.DropMagazine(rifleMag.position, rifleMag.rotation, worldVelocity * 0.5f + transform.right * 0.6f);
                }
                rifleMag.gameObject.SetActive(false);
            }
            else
            {
                float k = Mathf.Clamp01(Mathf.InverseLerp(0.58f, 0.7f, reload01));
                rifleMag.gameObject.SetActive(true);
                rifleMag.localPosition = magHome + new Vector3(0f, -0.2f, 0.03f) * (1f - k);
            }
        }

        void ApplyFlash(float dt)
        {
            if (shielded) flash = Mathf.Max(flash, 0.3f + 0.25f * Mathf.Sin(Time.time * 16f));
            if (flash <= 0f) return;
            flash = Mathf.Max(0f, flash - dt * 8f);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(FlashId, flash * 0.85f);
                r.SetPropertyBlock(block);
            }
        }

        void DrawGroundMarks()
        {
            if (Fx.I == null) return;
            if (!Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 40f, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore))
                return;

            float height = hit.distance - 0.4f;
            float shadow = Mathf.Clamp01(1f - height * 0.12f);
            Fx.I.Ground(hit.point, hit.normal, 1.05f, Fx.Cell.Soft, new Color(0.14f, 0.1f, 0.1f, 0.62f * shadow));


        }
    }
}
