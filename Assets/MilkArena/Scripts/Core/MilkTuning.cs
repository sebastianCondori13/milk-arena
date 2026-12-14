using UnityEngine;

namespace MilkArena
{
    [System.Serializable]
    public class WeaponDef
    {
        public string displayName = "AT-43";
        public WeaponId id = WeaponId.AT43;
        public WeaponCategory category = WeaponCategory.HeavyAuto;
        [Tooltip("Daño de cada bala o de cada perdigón")]
        public float damageMin = 50f;
        public float damageMax = 52f;
        public float headMultiplier = 1.5f;
        [Tooltip("Perdigones por disparo: 1 en rifles y pistolas, 4 en la escopeta")]
        public int pellets = 1;
        [Tooltip("Abertura extra de los perdigones, en grados")]
        public float pelletSpread = 0f;

        [Header("Alcance, en metros del juego original (los de la barra de la tienda)")]
        [Tooltip("Número de la izquierda de la barra: más cerca que esto el daño baja un poco")]
        public float effectiveMin = 0f;
        [Tooltip("Inicio de la parte amarilla: hasta aquí el daño es completo. Más lejos los metros de la mira se ponen rojos")]
        public float effectiveRange = 10f;
        [Tooltip("Fin de la parte amarilla: aquí el daño ya llegó a su mínimo")]
        public float maxRange = 14f;
        [Tooltip("Número de la derecha de la barra")]
        public float shopMaxRange = 40f;
        public float longRangeMultiplier = 0.75f;
        [Tooltip("Hasta dónde llega la bala, en metros de este juego")]
        public float range = 140f;

        [Header("Cadencia y recarga")]
        [Tooltip("Segundos entre disparos")] public float fireInterval = 0.125f;
        public int magazine = 30;
        public float reloadTime = 2f;
        [Tooltip("Recarga cartucho por cartucho (escopeta)")]
        public bool shellReload;
        public float shellTime = 0.45f;
        [Tooltip("Tiempo de la corredera después de cada disparo (escopeta)")]
        public float pumpTime;

        [Header("Dispersión (grados)")]
        public float spreadStill = 0.2f;
        public float spreadMoving = 0.85f;
        public float spreadAir = 1.6f;
        public float spreadPerShot = 0.3f;
        public float spreadMax = 3.2f;
        public float spreadRecovery = 7f;
        [Header("Retroceso (grados)")]
        public float recoilPitch = 0.55f;
        public float recoilYaw = 0.22f;
        [Header("Movimiento")]
        [Tooltip("Velocidad al caminar con esta arma en la mano (1 = normal). Las pesadas te frenan")]
        public float moveMultiplier = 1f;
        [Header("Tienda")]
        public int price;

        /// <summary>Multiplicador de daño según la distancia (en metros de este juego).</summary>
        public float RangeFactor(float worldDistance)
        {
            float distance = MilkTuning.ToShopMeters(worldDistance);
            if (distance < effectiveMin) return Mathf.Lerp(0.85f, 1f, distance / Mathf.Max(effectiveMin, 0.01f));
            if (distance <= effectiveRange) return 1f;
            return Mathf.Lerp(1f, longRangeMultiplier, Mathf.InverseLerp(effectiveRange, Mathf.Max(maxRange, effectiveRange + 0.01f), distance));
        }
    }

    /// <summary>Todos los valores que definen la sensación de juego, editables desde el Inspector.</summary>
    [CreateAssetMenu(menuName = "Milk Arena/Ajustes", fileName = "MilkTuning")]
    public class MilkTuning : ScriptableObject
    {
        /// <summary>
        /// Metros de este juego por cada metro que muestra el original. Medido en las fotos: el personaje del original
        /// mide 0.93 de sus metros y el nuestro 1.4, y los metros de la mira coinciden con esta escala.
        /// </summary>
        public const float WorldScale = 1.5f;
        public static float ToShopMeters(float worldDistance) => worldDistance / WorldScale;
        public static float ToWorld(float shopMeters) => shopMeters * WorldScale;

        static MilkTuning instance;
        public static MilkTuning I
        {
            get
            {
                if (instance == null) instance = Resources.Load<MilkTuning>("MilkTuning");
                if (instance == null) instance = CreateInstance<MilkTuning>();
                return instance;
            }
        }

        [Header("Movimiento")]
        public float moveSpeed = 6.4f;
        public float aimSpeedMultiplier = 0.72f;
        public float groundAcceleration = 95f;
        public float airAcceleration = 42f;
        public float gravity = 25f;
        public float jumpSpeed = 8.7f;
        public float coyoteTime = 0.1f;
        public float jumpBuffer = 0.12f;
        [Tooltip("Velocidad al llevar la lechera. En la wiki no se vuelve más lento.")]
        public float carrySpeedMultiplier = 1f;


        [Header("Robar leche")]
        [Tooltip("Al agarrar una lechera, unos segundos de carrera para escapar de la base rival")]
        public float stealBoostSeconds = 2.2f;
        public float stealBoostMultiplier = 1.3f;
        [Tooltip("Si matan a quien la lleva, la lechera queda tirada este tiempo: su equipo puede seguir llevándola y el rival puede devolverla tocándola")]
        public float droppedCanSeconds = 10f;

        [Header("Vida")]
        public float regenDelay = 5f;
        public float regenPerSecond = 7f;
        [Tooltip("La regeneración se detiene al recuperar esta fracción de la vida máxima. Es el tramo cian de la barra.")]
        public float regenCapFraction = 0.12f;
        public float respawnSeconds = 6f;
        public float dummyRespawnSeconds = 3f;

        [Header("Héroes (Asalto, Médico, Artillero)")]
        public HeroDef[] heroes =
        {
            new HeroDef
            {
                displayName = "Asalto", ability = AbilityKind.Roll, abilityName = "Rodar", abilityCooldown = 9f, maxHp = 260f,
                description = "Rueda 1.5 s y la diriges con WASD. Atropellar a un rival le hace 60 y casi no recibe daño.",
            },
            new HeroDef
            {
                displayName = "Médico", ability = AbilityKind.Heal, abilityName = "Curar", abilityCooldown = 8f, maxHp = 260f,
                speedMultiplier = 0.95f, jumpMultiplier = 0.94f, grenadeMultiplier = 1.15f,
                description = "La mira se pone azul: apunta a un aliado o a tu caracol para curarlo 90, a cualquier distancia.",
            },
            new HeroDef
            {
                displayName = "Artillero", ability = AbilityKind.Mortar, abilityName = "Mortero", abilityCooldown = 11f, maxHp = 263f,
                speedMultiplier = 0.97f, grenadeMultiplier = 1.04f,
                description = "Mantén Q para marcar una diana en el piso y suelta para lanzar el mortero.",
            },
        };

        public HeroDef Hero(HeroId id) => (int)id < heroes.Length ? heroes[(int)id] : ExtraHeroes[Mathf.Clamp((int)id - heroes.Length, 0, ExtraHeroes.Length - 1)];

        /// <summary>Héroes nuevos de la biblia de arte (en código: el asset guardado solo tiene los tres primeros).</summary>
        static readonly HeroDef[] ExtraHeroes =
        {
            new HeroDef
            {
                displayName = "Sombra", ability = AbilityKind.Teleport, abilityName = "Salto sombra", abilityCooldown = 12f, maxHp = 220f,
                speedMultiplier = 1.1f, jumpMultiplier = 1.05f,
                description = "Apunta a un piso y pulsa Q: tiembla un instante y aparece ahí (hasta 24 m). Poca vida, muy rápido.",
            },
            new HeroDef
            {
                displayName = "Escudo", ability = AbilityKind.FrontShield, abilityName = "Escudo", abilityCooldown = 12f, maxHp = 280f,
                speedMultiplier = 0.92f, grenadeMultiplier = 0.95f,
                description = "Q levanta un escudo de leche al frente por 4 s: para las balas de adelante, pero no puedes disparar y la espalda queda expuesta.",
            },
            new HeroDef
            {
                displayName = "Bombardero", ability = AbilityKind.GrenadeVolley, abilityName = "Racimo", abilityCooldown = 13f, maxHp = 270f,
                speedMultiplier = 0.95f, grenadeMultiplier = 1.1f,
                description = "Q lanza tres granadas en abanico hacia donde apuntas. Ideal para sacar a los que se esconden detrás de una vaca.",
            },
            new HeroDef
            {
                displayName = "Explorador", ability = AbilityKind.Radar, abilityName = "Radar", abilityCooldown = 14f, maxHp = 240f,
                speedMultiplier = 1.05f,
                description = "Q enciende el radar 6 s: ves la vida y el lugar de todos los rivales, aunque haya paredes en medio.",
            },
            new HeroDef
            {
                displayName = "Saltarín", ability = AbilityKind.RocketJump, abilityName = "Mochila cohete", abilityCooldown = 10f, maxHp = 235f,
                speedMultiplier = 1.02f, jumpMultiplier = 1.08f,
                description = "Q te lanza alto y hacia adelante con la mochila, y bajas planeando despacio. Llega a los techos y cruza el mapa.",
            },
            new HeroDef
            {
                displayName = "Invisible", ability = AbilityKind.Cloak, abilityName = "Camuflaje", abilityCooldown = 15f, maxHp = 225f,
                speedMultiplier = 1.06f,
                description = "Q te vuelve invisible para los rivales 5 s (solo dejas un brillito al moverte). Si disparas, se te cae el camuflaje.",
            },
            new HeroDef
            {
                displayName = "Acero", ability = AbilityKind.Armor, abilityName = "Coraza", abilityCooldown = 14f, maxHp = 290f,
                speedMultiplier = 0.9f, jumpMultiplier = 0.95f, grenadeMultiplier = 0.95f,
                description = "Q endurece su casco y hombreras 5 s: recibe la mitad del daño, pero camina un poco más lento. Ideal para llevar la lechera.",
            },
            new HeroDef
            {
                displayName = "Voltio", ability = AbilityKind.Overcharge, abilityName = "Sobrecarga", abilityCooldown = 13f, maxHp = 240f,
                speedMultiplier = 1.03f,
                description = "Q conecta su batería 5 s: corre un 30 % más rápido y dispara un 40 % más seguido. Las antenas se encienden.",
            },
            new HeroDef
            {
                displayName = "Trampa", ability = AbilityKind.Trap, abilityName = "Trampa de helado", abilityCooldown = 9f, maxHp = 250f,
                grenadeMultiplier = 1.05f,
                description = "Q deja una trampa de helado en el piso (dura 25 s). Si un rival pasa cerca, explota (90) y lo deja pegado en un charco.",
            },
        };

        [Header("Cámara")]
        public float cameraDistance = 4.2f;
        public float cameraHeight = 1.62f;
        public float fieldOfView = 60f;
        public float aimFieldOfView = 46f;
        public float pitchUp = 58f;
        public float pitchDown = 68f;
        [Tooltip("Transparencia de lo que queda entre la cámara y el personaje. Las paredes de enfrente nunca se vuelven transparentes.")]
        public float fadedAlphaBlocking = 0.32f;

        [Header("Armas (equilibradas el 13 nov: escopeta fuerte de cerca, rifle pierde más de lejos, revólver más fuerte)")]
        public WeaponDef rifle = new WeaponDef
        {
            // Rifle: 40 de daño, 140% a la cabeza, 9.5 disparos por segundo (antes 10.8: se moría demasiado rápido),
            // 30 balas. De lejos pierde hasta la mitad, para que campear desde arriba no lo sea todo.
            displayName = "AT-43", id = WeaponId.AT43, category = WeaponCategory.HeavyAuto,
            damageMin = 40f, damageMax = 40f, headMultiplier = 1.4f,
            effectiveMin = 2f, effectiveRange = 8.7f, maxRange = 27.6f, shopMaxRange = 38.3f, longRangeMultiplier = 0.5f,
            fireInterval = 1f / 9.5f, magazine = 30, reloadTime = 2f,
            spreadStill = 0.25f, spreadMoving = 0.9f, spreadAir = 1.7f, spreadPerShot = 0.3f, spreadMax = 3.4f, spreadRecovery = 7f,
            recoilPitch = 0.45f, recoilYaw = 0.2f,
        };
        public WeaponDef shotgun = new WeaponDef
        {
            // Escopeta: 8 perdigones de 26 (208 a quemarropa), daño completo hasta 4 m y baja hasta 11 m.
            // Dos tiros al cuerpo matan; uno a la cabeza de cerca, también. 1.1 disparos por segundo, 9 cartuchos.
            displayName = "SB-18", id = WeaponId.SB18, category = WeaponCategory.Shotgun, price = 900,
            damageMin = 26f, damageMax = 26f, headMultiplier = 1.4f, pellets = 8, pelletSpread = 3f,
            effectiveMin = 0f, effectiveRange = 4f, maxRange = 11f, shopMaxRange = 14f, longRangeMultiplier = 0.3f, range = 60f,
            fireInterval = .78f, magazine = 9, shellReload = true, shellTime = 0.5f, pumpTime = 0.42f, reloadTime = 3.4f,
            spreadStill = 0.5f, spreadMoving = 1.2f, spreadAir = 2.4f, spreadPerShot = 1.2f, spreadMax = 3.5f, spreadRecovery = 4f,
            recoilPitch = 4.2f, recoilYaw = 0.9f,
        };
        public WeaponDef revolver = new WeaponDef
        {
            // Revólver: 55 de daño (77 a la cabeza), 6 balas. Más fuerte que antes porque es el arma de quien lleva la lechera.
            displayName = "Revólver", id = WeaponId.Revolver, category = WeaponCategory.Pistol,
            damageMin = 55f, damageMax = 55f, headMultiplier = 1.4f,
            effectiveMin = 1f, effectiveRange = 10f, maxRange = 22f, shopMaxRange = 30f, longRangeMultiplier = 0.6f,
            fireInterval = 0.28f, magazine = 6, reloadTime = 1.6f,
            spreadStill = 0.12f, spreadMoving = 0.6f, spreadPerShot = 0.9f,
            recoilPitch = 2f, recoilYaw = 0.4f,
        };

        /// <summary>Secundarias nuevas (diseño propio). Usan el modelo del revólver.</summary>
        static readonly WeaponDef[] SecondaryWeapons =
        {
            new WeaponDef
            {
                // Pistola semiautomática: rápida y precisa, menos daño que el revólver
                displayName = "Gotero", id = WeaponId.Gotero, category = WeaponCategory.Pistol,
                damageMin = 34f, damageMax = 34f, headMultiplier = 1.5f,
                effectiveMin = 1f, effectiveRange = 12f, maxRange = 24f, shopMaxRange = 30f, longRangeMultiplier = 0.65f,
                fireInterval = 0.17f, magazine = 12, reloadTime = 1.3f,
                spreadStill = 0.1f, spreadMoving = 0.5f, spreadPerShot = 0.45f, spreadMax = 2.4f,
                recoilPitch = 1.1f, recoilYaw = 0.25f, moveMultiplier = 1.08f, price = 900,
            },
            new WeaponDef
            {
                // Pistola automática: muchas balas chicas de cerca
                displayName = "Chispa", id = WeaponId.Chispa, category = WeaponCategory.Pistol,
                damageMin = 19f, damageMax = 20f, headMultiplier = 1.3f,
                effectiveMin = 0.5f, effectiveRange = 7f, maxRange = 16f, shopMaxRange = 25f, longRangeMultiplier = 0.6f,
                fireInterval = 0.08f, magazine = 20, reloadTime = 1.5f,
                spreadStill = 0.5f, spreadMoving = 1.1f, spreadPerShot = 0.35f, spreadMax = 3.6f,
                recoilPitch = 0.45f, recoilYaw = 0.3f, moveMultiplier = 1.08f, price = 1200,
            },
            new WeaponDef
            {
                // Escopeta de mano: dos tiros fuertes de muy cerca
                displayName = "Mantequera", id = WeaponId.Mantequera, category = WeaponCategory.Shotgun,
                damageMin = 15f, damageMax = 17f, headMultiplier = 1.2f, pellets = 6, pelletSpread = 4.5f,
                effectiveMin = 0f, effectiveRange = 4f, maxRange = 9f, shopMaxRange = 15f, longRangeMultiplier = 0.3f,
                fireInterval = 0.38f, magazine = 2, reloadTime = 1.4f,
                spreadStill = 0.6f, spreadMoving = 1.2f, spreadPerShot = 1f, spreadMax = 3f,
                recoilPitch = 3f, recoilYaw = 0.6f, moveMultiplier = 1.05f, price = 1500,
            },
        };

        /// <summary>Cucharón: golpe en abanico de muy cerca, sin balas ni recarga.</summary>
        static readonly WeaponDef Ladle = new WeaponDef
        {
            displayName = "Cucharón", id = WeaponId.Cucharon, category = WeaponCategory.Melee,
            damageMin = 24f, damageMax = 26f, headMultiplier = 1.3f, pellets = 3, pelletSpread = 22f,
            effectiveMin = 0f, effectiveRange = 2f, maxRange = 2.6f, shopMaxRange = 3f, longRangeMultiplier = 1f,
            fireInterval = 0.45f, magazine = 99, reloadTime = 0.1f,
            spreadStill = 0f, spreadMoving = 0f, spreadPerShot = 0f, spreadMax = 0f,
            recoilPitch = 1.2f, recoilYaw = 0.8f, moveMultiplier = 1.15f, price = 1000,
        };

        /// <summary>
        /// Zoom al apuntar (clic derecho), en grados de campo de visión. 0 = el zoom normal (aimFieldOfView).
        /// Los dos francos tienen mira de verdad: zoom fuerte, cámara en la cabeza y círculo negro.
        /// </summary>
        public static float ScopeFov(WeaponId id)
        {
            switch (id)
            {
                case WeaponId.Sniper: return 14f;     // x4: para cruzar el mapa
                case WeaponId.Catalejo: return 24f;   // x2.5: media y larga distancia
                case WeaponId.M4: return 34f;         // mira de punto: el fusil preciso
                case WeaponId.AT43: case WeaponId.Licuadora: return 40f;
                case WeaponId.MG: return 42f;
                case WeaponId.Revolver: case WeaponId.Gotero: return 40f;
                case WeaponId.SMG: case WeaponId.Galletera: case WeaponId.Chispa: return 48f;
                case WeaponId.SB18: case WeaponId.Trabuco: case WeaponId.Mantequera: return 52f;
                default: return 0f;
            }
        }

        /// <summary>¿Tiene mira telescópica (cámara en primera persona y círculo negro)?</summary>
        public static bool HasScope(WeaponId id) => id == WeaponId.Sniper || id == WeaponId.Catalejo;

        /// <summary>Dispersión extra disparando sin apuntar: los francos sin mira no le pegan a nada lejos.</summary>
        public static float HipSpread(WeaponId id) => id == WeaponId.Sniper ? 7f : id == WeaponId.Catalejo ? 3.5f : 0f;

        /// <summary>Balanceo de la mira (grados): el Franco se mueve más mientras más rato apuntas.</summary>
        public static float ScopeSway(WeaponId id) => id == WeaponId.Sniper ? 0.55f : id == WeaponId.Catalejo ? 0.3f : 0f;

        [System.NonSerialized] bool balanced;
        void OnEnable() { balanced = false; }

        /// <summary>
        /// v3.6: cada arma con un papel claro (buena para algo, mala para otra cosa). Las tres del asset
        /// (rifle, escopeta y revólver) se ajustan aquí para que el código sea la única fuente de verdad.
        /// Velocidad al moverse como en el original: ligeras rápidas, pesadas y francos lentos, pistolas lo más rápido.
        /// </summary>
        void Balance()
        {
            if (balanced) return;
            balanced = true;
            // AT-43 (gratis): todo terreno. Pega fuerte, pero de lejos pierde la mitad
            rifle.moveMultiplier = 0.95f;
            // SB-18 (900): la reina de los pasillos, inútil a más de 11 m
            shotgun.moveMultiplier = 0.97f;
            shotgun.fireInterval = .78f;
            // Revólver (gratis): fuerte y lento, es el de quien lleva la lechera
            revolver.moveMultiplier = 1.1f;
            float[] move = { 0.93f, 1.08f, 0.78f, 0.82f, 1.0f, 0.95f, 1.06f, 0.88f };
            for (int i = 0; i < ExtraWeapons.Length && i < move.Length; i++) ExtraWeapons[i].moveMultiplier = move[i];
            SecondaryWeapons[0].moveMultiplier = 1.12f;
            SecondaryWeapons[1].moveMultiplier = 1.12f;
            SecondaryWeapons[2].moveMultiplier = 1.08f;
        }

        public WeaponDef Weapon(WeaponId id)
        {
            Balance();
            if (id == WeaponId.Cucharon) return Ladle;
            if (id == WeaponId.SB18) return shotgun;
            if (id == WeaponId.Revolver) return revolver;
            if (id == WeaponId.Gotero) return SecondaryWeapons[0];
            if (id == WeaponId.Chispa) return SecondaryWeapons[1];
            if (id == WeaponId.Mantequera) return SecondaryWeapons[2];
            int extra = MilkCatalog.ExtraIndex(id);
            if (extra >= 0 && extra < ExtraWeapons.Length) return ExtraWeapons[extra];
            return rifle;
        }

        /// <summary>
        /// Armas nuevas (modelos de Rodin a partir de las fotos del kit). Nombres propios; cada familia con su papel:
        /// fusil preciso, subfusil para correr y pelear de cerca, franco que mata de un tiro a la cabeza y ametralladora con mucho cargador.
        /// </summary>
        static readonly WeaponDef[] ExtraWeapons =
        {
            new WeaponDef
            {
                displayName = "M4 Nata", id = WeaponId.M4, category = WeaponCategory.HeavyAuto, price = 1600,
                damageMin = 34f, damageMax = 34f, headMultiplier = 1.5f,
                effectiveMin = 2f, effectiveRange = 12f, maxRange = 32f, shopMaxRange = 42f, longRangeMultiplier = 0.6f,
                fireInterval = 1f / 10.5f, magazine = 30, reloadTime = 1.9f,
                spreadStill = 0.15f, spreadMoving = 0.75f, spreadAir = 1.5f, spreadPerShot = 0.22f, spreadMax = 2.6f, spreadRecovery = 8f,
                recoilPitch = 0.38f, recoilYaw = 0.16f,
            },
            new WeaponDef
            {
                displayName = "Batidora", id = WeaponId.SMG, category = WeaponCategory.LightAuto, price = 1400,
                damageMin = 26f, damageMax = 26f, headMultiplier = 1.35f,
                effectiveMin = 1f, effectiveRange = 7f, maxRange = 16f, shopMaxRange = 24f, longRangeMultiplier = 0.4f,
                fireInterval = 1f / 14f, magazine = 36, reloadTime = 1.5f,
                spreadStill = 0.45f, spreadMoving = 0.65f, spreadAir = 1.1f, spreadPerShot = 0.2f, spreadMax = 3.2f, spreadRecovery = 9f,
                recoilPitch = 0.26f, recoilYaw = 0.22f,
            },
            new WeaponDef
            {
                displayName = "Largavista", id = WeaponId.Sniper, category = WeaponCategory.Sniper, price = 2600,
                damageMin = 125f, damageMax = 125f, headMultiplier = 2.02f,
                effectiveMin = 0f, effectiveRange = 60f, maxRange = 140f, shopMaxRange = 140f, longRangeMultiplier = 0.9f, range = 160f,
                fireInterval = 1.4f, magazine = 5, reloadTime = 3.2f,
                spreadStill = 0.0f, spreadMoving = 3.5f, spreadAir = 6f, spreadPerShot = 3f, spreadMax = 7f, spreadRecovery = 3.2f,
                recoilPitch = 5f, recoilYaw = 0.6f,
            },
            new WeaponDef
            {
                displayName = "Ordeñadora", id = WeaponId.MG, category = WeaponCategory.HeavyAuto, price = 2800,
                damageMin = 36f, damageMax = 36f, headMultiplier = 1.3f,
                effectiveMin = 2f, effectiveRange = 9f, maxRange = 28f, shopMaxRange = 36f, longRangeMultiplier = 0.55f,
                fireInterval = 1f / 10f, magazine = 80, reloadTime = 4.4f,
                spreadStill = 0.45f, spreadMoving = 1.5f, spreadAir = 2.2f, spreadPerShot = 0.16f, spreadMax = 4f, spreadRecovery = 5f,
                recoilPitch = 0.42f, recoilYaw = 0.3f,
            },
            // v3.3: cuatro principales nuevas de Rodin (hechas desde texto, estilo juguete)
            new WeaponDef
            {
                // Fusil compacto: menos alcance que el AT-43 pero más rápido y estable al moverse
                displayName = "Licuadora", id = WeaponId.Licuadora, category = WeaponCategory.HeavyAuto, price = 1800,
                damageMin = 32f, damageMax = 32f, headMultiplier = 1.45f,
                effectiveMin = 2f, effectiveRange = 9f, maxRange = 26f, shopMaxRange = 34f, longRangeMultiplier = 0.55f,
                fireInterval = 1f / 11.5f, magazine = 32, reloadTime = 1.8f,
                spreadStill = 0.2f, spreadMoving = 0.55f, spreadAir = 1.4f, spreadPerShot = 0.24f, spreadMax = 2.8f, spreadRecovery = 8.5f,
                recoilPitch = 0.34f, recoilYaw = 0.2f, moveMultiplier = 1.03f,
            },
            new WeaponDef
            {
                // Dos caños: el golpe más fuerte de cerca, pero solo dos tiros
                displayName = "Trabuco", id = WeaponId.Trabuco, category = WeaponCategory.Shotgun, price = 2000,
                damageMin = 23f, damageMax = 23f, headMultiplier = 1.25f, pellets = 9, pelletSpread = 3.8f,
                effectiveMin = 0f, effectiveRange = 4.5f, maxRange = 10f, shopMaxRange = 13f, longRangeMultiplier = 0.3f, range = 60f,
                fireInterval = 0.42f, magazine = 2, reloadTime = 2.1f,
                spreadStill = 0.5f, spreadMoving = 1.1f, spreadAir = 2.2f, spreadPerShot = 1f, spreadMax = 3.2f, spreadRecovery = 4.5f,
                recoilPitch = 5f, recoilYaw = 1.1f,
            },
            new WeaponDef
            {
                // Subfusil de tambor: muchas balas chicas, muy rápido
                displayName = "Galletera", id = WeaponId.Galletera, category = WeaponCategory.LightAuto, price = 1700,
                damageMin = 21f, damageMax = 21f, headMultiplier = 1.3f,
                effectiveMin = 1f, effectiveRange = 6f, maxRange = 16f, shopMaxRange = 22f, longRangeMultiplier = 0.45f,
                fireInterval = 1f / 17f, magazine = 50, reloadTime = 2.4f,
                spreadStill = 0.55f, spreadMoving = 0.75f, spreadAir = 1.2f, spreadPerShot = 0.16f, spreadMax = 3.6f, spreadRecovery = 9f,
                recoilPitch = 0.22f, recoilYaw = 0.26f, moveMultiplier = 1.06f,
            },
            new WeaponDef
            {
                // Catalejo: cuatro aciertos al centro contra Asalto; prima la regularidad.
                displayName = "Catalejo", id = WeaponId.Catalejo, category = WeaponCategory.Sniper, price = 2300,
                damageMin = 66f, damageMax = 66f, headMultiplier = 1.58f,
                effectiveMin = 0f, effectiveRange = 35f, maxRange = 90f, shopMaxRange = 90f, longRangeMultiplier = 0.75f, range = 120f,
                fireInterval = 0.39f, magazine = 8, reloadTime = 2.6f,
                spreadStill = 0.05f, spreadMoving = 2.2f, spreadAir = 4.5f, spreadPerShot = 1.4f, spreadMax = 4.5f, spreadRecovery = 4.5f,
                recoilPitch = 2.4f, recoilYaw = 0.4f,
            },
        };

        [Header("Disparo automático (T)")]
        [Tooltip("Segundos con la mira sobre un rival antes de empezar a disparar solo")]
        public float autoFireDelay = 0.05f;

        [Header("Rodar (Assault)")]
        public float rollDuration = 1.5f;
        public float rollSpeed = 12.5f;
        public float rollDamage = 60f;
        [Tooltip("Grados por segundo que gira la bola hacia donde apuntas con WASD y el mouse")]
        public float rollTurnRate = 260f;
        [Tooltip("Distancia para atropellar a un rival")]
        public float rollHitRadius = 1.35f;
        [Tooltip("Rodando recibe solo esta parte del daño")]
        public float rollDamageTaken = 0.35f;

        [Header("Bombear leche (La Lechería)")]
        public int pumpWinScore = 10;
        public float pumpRoundSeconds = 360f;
        [Tooltip("Segundos para llenar la botella con un solo jugador bombeando")]
        public float pumpFillSeconds = 11f;
        [Tooltip("Cada jugador extra del mismo equipo bombea esta fracción más rápido")]
        public float pumpExtraPlayer = 0.35f;
        [Tooltip("La leche del rival se vacía así de más rápido antes de llenar con la tuya")]
        public float pumpDrainMultiplier = 1.6f;
        [Tooltip("Radio de la zona de bombeo alrededor de la botella, en metros de este juego")]
        public float pumpRadius = 6.6f;

        [Header("Cajas rompibles")]
        public float crateHp = 150f;
        public float crateRespawnSeconds = 25f;

        [Header("Al reaparecer")]
        [Tooltip("Escudo para salir de la base sin que te maten los que campean. Se quita al disparar o agarrar la lechera")]
        public float spawnShieldSeconds = 3f;

        [Header("Llevando la lechera")]
        [Tooltip("Quien lleva la lechera recibe solo esta parte del daño")]
        public float carrierDamageTaken = 0.75f;

        [Header("Cuerpos")]
        [Tooltip("Vida del cuerpo que queda al morir. Los rivales lo pueden destruir a balazos para que el médico no reviva")]
        public float bodyHp = 120f;

        [Header("Curar (Medic)")]
        [Tooltip("También es la vida con la que revive un aliado caído")]
        public float healAmount = 90f;
        public float healSelf = 30f;
        [Tooltip("Segundos que la mira se queda azul esperando un aliado")]
        public float healArmSeconds = 6f;

        [Header("Mortero (Launcher)")]
        public float mortarRange = 32f;
        public float mortarDelay = 0.9f;
        public float mortarRadius = 6f;
        public float mortarDamage = 250f;

        [Header("Granada (G)")]
        public float grenadeCooldown = 9f;
        public float grenadeFuse = 1.5f;
        public float grenadeThrowSpeed = 14f;
        public float grenadeRadius = 5f;
        public float grenadeDamage = 190f;

        [Header("Escolta")]
        [Tooltip("La comunidad calcula unos 2800 de vida: entre 87 y 90 balas")]
        public float snailHp = 2800f;
        [Tooltip("Segundos que tarda un caracol en llegar a su casa")]
        public float snailTravelSeconds = 55f;
        [Tooltip("Puntos que da un caracol rival al morir del todo")]
        public float snailPoints = 25f;
        public int escortWinScore = 100;
        public float escortRoundSeconds = 360f;
        [Tooltip("Cada cuántos segundos sale un caracol nuevo")]
        public float snailInterval = 60f;
        public int snailsPerRound = 5;

        [Header("Muñeco de práctica")]
        public float botShotInterval = 0.15f;
        public float botDamage = 22f;
        public float botSpread = 2.6f;
        public float botMoveSpeed = 4.2f;
    }
}
