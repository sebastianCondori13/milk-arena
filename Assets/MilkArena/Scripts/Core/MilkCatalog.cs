using System;
using UnityEngine;

namespace MilkArena
{
    public enum HeroId : byte { Assault, Medic, Launcher, Ghost, Shield, Bomber, Recon, Air, Invisible, Armor, Volt, Trap }
    public enum AbilityKind : byte { Roll, Heal, Mortar, Teleport, FrontShield, GrenadeVolley, Radar, RocketJump, Cloak, Armor, Overcharge, Trap }
    public enum WeaponId : byte { AT43 = 0, Revolver = 1, SB18 = 2, M4 = 3, SMG = 4, Sniper = 5, MG = 6, Gotero = 7, Chispa = 8, Mantequera = 9, Cucharon = 10, Licuadora = 11, Trabuco = 12, Galletera = 13, Catalejo = 14 }
    /// <summary>Granadas: la normal, humo que tapa la vista, destello que ciega, pegajosa que se queda donde toca y charco que frena.</summary>
    public enum GrenadeKind : byte { Normal, Smoke, Flash, Sticky, Puddle, Trap }
    public enum WeaponCategory : byte { HeavyAuto, LightAuto, Shotgun, Sniper, Crossbow, Pistol, Melee, Grenade }
    public enum GameMode : byte { CaptureMilk, Escort, Pump, Deathmatch }

    /// <summary>Un héroe: su vida, cómo se mueve y su única habilidad (datos de la wiki del juego).</summary>
    [Serializable]
    public class HeroDef
    {
        public string displayName = "Assault";
        public AbilityKind ability = AbilityKind.Roll;
        public string abilityName = "Rodar";
        [TextArea] public string description = "";
        public float maxHp = 260f;
        public float speedMultiplier = 1f;
        public float jumpMultiplier = 1f;
        public float grenadeMultiplier = 1f;
        public float abilityCooldown = 9f;
    }

    public class MapDef
    {
        public string displayName;
        public string sceneName;
        public GameMode mode;
        public string modeName;
        public string goalText;
    }

    public static class MilkCatalog
    {
        public static readonly MapDef[] Maps =
        {
            new MapDef { displayName = "Granja", sceneName = "MilkArena_Granja", mode = GameMode.CaptureMilk, modeName = "Captura la leche", goalText = "Lleva tu lechera al frasco" },
            new MapDef { displayName = "Bosque nocturno", sceneName = "MilkArena_Escolta", mode = GameMode.Escort, modeName = "Escolta", goalText = "Ataca el caracol rival y protege el tuyo" },
            new MapDef { displayName = "La Lechería", sceneName = "MilkArena_Lecheria", mode = GameMode.Pump, modeName = "Bombear leche", goalText = "Quédate junto a la botella gigante para llenarla con tu leche" },
            new MapDef { displayName = "Base Lunar", sceneName = "MilkArena_Luna", mode = GameMode.Deathmatch, modeName = "Batalla", goalText = "Gana el primer equipo en llegar a 30 bajas. Aquí se salta más alto" },
        };

        public static readonly HeroId[] Heroes = { HeroId.Assault, HeroId.Medic, HeroId.Launcher, HeroId.Ghost, HeroId.Shield, HeroId.Bomber, HeroId.Recon, HeroId.Air, HeroId.Invisible, HeroId.Armor, HeroId.Volt, HeroId.Trap };
        public static readonly WeaponId[] Primaries = { WeaponId.AT43, WeaponId.SB18, WeaponId.M4, WeaponId.SMG, WeaponId.Sniper, WeaponId.MG, WeaponId.Licuadora, WeaponId.Trabuco, WeaponId.Galletera, WeaponId.Catalejo };
        /// <summary>Armas secundarias (tecla 2). Todas usan el modelo del revólver.</summary>
        public static readonly WeaponId[] Secondaries = { WeaponId.Revolver, WeaponId.Gotero, WeaponId.Chispa, WeaponId.Mantequera, WeaponId.Cucharon };
        public static readonly GrenadeKind[] Grenades = { GrenadeKind.Normal, GrenadeKind.Smoke, GrenadeKind.Flash, GrenadeKind.Sticky, GrenadeKind.Puddle };

        public static bool IsSecondary(WeaponId id) => Array.IndexOf(Secondaries, id) >= 0;
        public static WeaponId ValidSecondary(int value) => value >= 0 && value < 256 && IsSecondary((WeaponId)value) ? (WeaponId)value : WeaponId.Revolver;
        public static int SecondaryIndex(WeaponId id) => Mathf.Max(0, Array.IndexOf(Secondaries, id));

        public static string GrenadeName(GrenadeKind k) => k switch
        {
            GrenadeKind.Smoke => "Humo de cacao",
            GrenadeKind.Flash => "Destello",
            GrenadeKind.Sticky => "Pegajosa",
            GrenadeKind.Puddle => "Charco de leche",
            GrenadeKind.Trap => "Trampa de helado",
            _ => "Granada",
        };

        public static string GrenadeDescription(GrenadeKind k) => k switch
        {
            GrenadeKind.Smoke => "Una nube espesa que tapa la vista 9 s. No hace daño: sirve para cruzar o robar la lechera.",
            GrenadeKind.Flash => "Destello blanco: ciega y frena 3 s a los rivales que la miran. Daño bajo.",
            GrenadeKind.Sticky => "Se pega a lo primero que toca (¡también a un rival!) y explota al segundo.",
            GrenadeKind.Puddle => "Deja un charco resbaloso 7 s: los rivales que lo pisan van a la mitad de rápido.",
            _ => "La de siempre: rebota y explota a los 1,5 s.",
        };

        /// <summary>Daño, radio y segundos que dura el efecto de cada granada.</summary>
        public static (float damage, float radius, float seconds) GrenadeStats(GrenadeKind k) => k switch
        {
            GrenadeKind.Smoke => (0f, 6.5f, 9f),
            GrenadeKind.Flash => (35f, 9f, 3f),
            GrenadeKind.Sticky => (175f, 3.6f, 0f),
            GrenadeKind.Puddle => (45f, 4.5f, 7f),
            GrenadeKind.Trap => (90f, 3.2f, 3.5f),
            _ => (MilkTuning.I.grenadeDamage, MilkTuning.I.grenadeRadius, 0f),
        };

        public static string GrenadeIcon(GrenadeKind k) => k switch
        {
            GrenadeKind.Smoke => "ghost", GrenadeKind.Flash => "star", GrenadeKind.Sticky => "pin", GrenadeKind.Puddle => "drop", _ => "bomb",
        };

        public static Color GrenadeTint(GrenadeKind k) => k switch
        {
            GrenadeKind.Smoke => new Color(0.62f, 0.5f, 0.44f),
            GrenadeKind.Flash => new Color(1f, 0.95f, 0.55f),
            GrenadeKind.Sticky => new Color(0.55f, 0.85f, 0.45f),
            GrenadeKind.Puddle => new Color(0.75f, 0.92f, 1f),
            GrenadeKind.Trap => new Color(1f, 0.72f, 0.84f),
            _ => Color.white,
        };

        /// <summary>Un número guardado o recibido por red, convertido en arma principal válida (si no, el AT-43).</summary>
        public static WeaponId ValidPrimary(int value)
        {
            for (int i = 0; i < Primaries.Length; i++)
                if ((int)Primaries[i] == value) return Primaries[i];
            return WeaponId.AT43;
        }

        /// <summary>Armas nuevas de Rodin (M4, subfusil, franco, ametralladora): su modelo va en ChibiRig.extraGuns.</summary>
        public static int ExtraIndex(WeaponId id) => id >= WeaponId.M4 && id <= WeaponId.MG ? (int)id - (int)WeaponId.M4
            : id >= WeaponId.Licuadora && id <= WeaponId.Catalejo ? 4 + (int)id - (int)WeaponId.Licuadora : -1;
        public static bool IsPrimary(WeaponId id) => Array.IndexOf(Primaries, id) >= 0;

        /// <summary>Texto corto de la familia, para el menú.</summary>
        public static string Family(WeaponId id)
        {
            switch (id)
            {
                case WeaponId.SB18: return "escopeta";
                case WeaponId.M4: return "fusil";
                case WeaponId.SMG: return "subfusil";
                case WeaponId.Sniper: return "francotirador";
                case WeaponId.MG: return "ametralladora";
                case WeaponId.Revolver: return "revólver";
                case WeaponId.Gotero: return "pistola";
                case WeaponId.Chispa: return "pistola automática";
                case WeaponId.Mantequera: return "escopeta de mano";
                case WeaponId.Cucharon: return "cuerpo a cuerpo";
                case WeaponId.Licuadora: return "fusil";
                case WeaponId.Trabuco: return "escopeta";
                case WeaponId.Galletera: return "subfusil";
                case WeaponId.Catalejo: return "tirador";
                default: return "rifle";
            }
        }

        public static MapDef Map(int index) => Maps[Mathf.Clamp(index, 0, Maps.Length - 1)];
    }

    /// <summary>
    /// Lo que eligió este jugador. Se guarda en su PC y se aplica al entrar o reaparecer.
    /// Se lee una sola vez: si hay dos copias del juego en la misma PC, cada una conserva su elección.
    /// </summary>
    public static class MilkLoadout
    {
        const string HeroKey = "milk.hero";
        const string PrimaryKey = "milk.primary";
        const string MapKey = "milk.map";
        const string TeamKey = "milk.team";
        const string SecondaryKey = "milk.secondary";
        const string GrenadeKey = "milk.grenade";
        const string BadgeKey = "milk.badge";
        const string WearKey = "milk.wear";
        const string FlagKey = "milk.flag";
        const string NameColorKey = "milk.namecolor";

        /// <summary>Ropa puesta (5 partes en un número). Lo que no tengas comprado no se pone.</summary>
        public static uint Wear
        {
            get
            {
                uint w = (uint)PlayerPrefs.GetInt(WearKey, 0);
                for (int s = 0; s < MilkWear.Slots; s++)
                {
                    int item = MilkWear.Pick(w, (WearSlot)s);
                    if (item > 0 && !MilkAccount.Owns((WearSlot)s, item)) w = MilkWear.With(w, (WearSlot)s, 0);
                }
                return w;
            }
        }

        public static void SetWear(WearSlot slot, int item)
        {
            if (item > 0 && !MilkAccount.Owns(slot, item)) return;
            PlayerPrefs.SetInt(WearKey, (int)MilkWear.With((uint)PlayerPrefs.GetInt(WearKey, 0), slot, item));
            Changed?.Invoke();
        }

        /// <summary>Bandera junto al nombre (0 = ninguna).</summary>
        public static int Flag
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(FlagKey, 0), 0, MilkFlags.Count - 1);
            set { PlayerPrefs.SetInt(FlagKey, ((value % MilkFlags.Count) + MilkFlags.Count) % MilkFlags.Count); Changed?.Invoke(); }
        }

        /// <summary>Color del nombre en la partida.</summary>
        public static int NameColor
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(NameColorKey, 0), 0, MilkFlags.NameColors.Length - 1);
            set { PlayerPrefs.SetInt(NameColorKey, ((value % MilkFlags.NameColors.Length) + MilkFlags.NameColors.Length) % MilkFlags.NameColors.Length); Changed?.Invoke(); }
        }

        /// <summary>Bandera (5 bits) y color del nombre (3 bits) en un número, para la red.</summary>
        public static ushort Style => (ushort)(Flag | (NameColor << 5));

        /// <summary>Arma secundaria elegida (si no la tienes comprada, el revólver).</summary>
        public static WeaponId Secondary
        {
            get
            {
                var w = MilkCatalog.ValidSecondary(PlayerPrefs.GetInt(SecondaryKey, (int)WeaponId.Revolver));
                return MilkAccount.Owns(w) ? w : WeaponId.Revolver;
            }
            set { if (!MilkAccount.Owns(value) || !MilkCatalog.IsSecondary(value)) return; PlayerPrefs.SetInt(SecondaryKey, (int)value); Changed?.Invoke(); }
        }

        public static GrenadeKind Grenade
        {
            get
            {
                int v = Mathf.Clamp(PlayerPrefs.GetInt(GrenadeKey, 0), 0, MilkCatalog.Grenades.Length - 1);
                return MilkAccount.Owns((GrenadeKind)v) ? (GrenadeKind)v : GrenadeKind.Normal;
            }
            set { if (!MilkAccount.Owns(value)) return; PlayerPrefs.SetInt(GrenadeKey, (int)value); Changed?.Invoke(); }
        }

        /// <summary>Secundaria y granada en un byte, para la red: secundaria abajo, granada arriba.</summary>
        public static byte Gear => (byte)(MilkCatalog.SecondaryIndex(Secondary) | ((int)Grenade << 4));

        /// <summary>Insignia que se ve bajo tu nombre: el número de un logro conseguido, o -1 sin insignia.</summary>
        public static int Badge
        {
            get
            {
                int b = PlayerPrefs.GetInt(BadgeKey, -1);
                if (b < 0 || b >= MilkAchievements.All.Length) return -1;
                return MilkAchievements.Has(MilkAccount.Profile, MilkAchievements.All[b].id) ? b : -1;
            }
            set { PlayerPrefs.SetInt(BadgeKey, value); Changed?.Invoke(); }
        }

        /// <summary>Con quién juegas: 0 automático (equipos parejos), 1 Leche, 2 Chocolate, 3 todos contra todos.</summary>
        public const int TeamAuto = 0, TeamMilk = 1, TeamChoco = 2, TeamFreeForAll = 3;
        public static readonly string[] TeamPrefNames = { "Equipos parejos", "Equipo Leche", "Equipo Chocolate", "Todos contra todos" };

        public static int TeamPref
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(TeamKey, TeamAuto), 0, 3);
            set { PlayerPrefs.SetInt(TeamKey, Mathf.Clamp(value, 0, 3)); Changed?.Invoke(); }
        }

        public static event Action Changed;

        static int hero = -1, primary = -1, map = -1;

        /// <summary>Al entrar o salir de una cuenta: se vuelve a leer lo elegido y se descarta lo que no tenga comprado.</summary>
        public static void ResetCache()
        {
            hero = primary = -1;
            var p = MilkAccount.Profile;
            if (p != null)
            {
                if (MilkAccount.Owns((HeroId)p.hero)) PlayerPrefs.SetInt(HeroKey, p.hero);
                if (MilkAccount.Owns((WeaponId)p.primary)) PlayerPrefs.SetInt(PrimaryKey, p.primary);
            }
            Changed?.Invoke();
        }

        public static HeroId Hero
        {
            get
            {
                if (hero < 0) hero = Mathf.Clamp(PlayerPrefs.GetInt(HeroKey, 0), 0, MilkCatalog.Heroes.Length - 1);
                // Lo que no está comprado no se puede usar: vuelve al héroe gratis
                if (!MilkAccount.Owns((HeroId)hero)) hero = (int)MilkEconomy.FreeHeroes[0];
                return (HeroId)hero;
            }
            set
            {
                if (!MilkAccount.Owns(value)) return;
                hero = Mathf.Clamp((int)value, 0, MilkCatalog.Heroes.Length - 1);
                PlayerPrefs.SetInt(HeroKey, hero);
                MilkAccount.RememberLoadout((HeroId)hero, Primary);
                Changed?.Invoke();
            }
        }

        public static WeaponId Primary
        {
            get
            {
                if (primary < 0) primary = (int)MilkCatalog.ValidPrimary(PlayerPrefs.GetInt(PrimaryKey, 0));
                if (!MilkAccount.Owns((WeaponId)primary)) primary = (int)WeaponId.AT43;
                return (WeaponId)primary;
            }
            set
            {
                if (!MilkAccount.Owns(value)) return;
                primary = (int)MilkCatalog.ValidPrimary((int)value);
                PlayerPrefs.SetInt(PrimaryKey, primary);
                MilkAccount.RememberLoadout(Hero, (WeaponId)primary);
                Changed?.Invoke();
            }
        }

        // Una ejecución automatizada no modifica el mapa que elegiste en el menú.
        internal static void SetTestMap(int value)
        {
            if (MilkAccount.TestUnlockAll) map = Mathf.Clamp(value, 0, MilkCatalog.Maps.Length-1);
        }

        public static int Map
        {
            get
            {
                if (map < 0) map = Mathf.Clamp(PlayerPrefs.GetInt(MapKey, 0), 0, MilkCatalog.Maps.Length - 1);
                return map;
            }
            set
            {
                map = Mathf.Clamp(value, 0, MilkCatalog.Maps.Length - 1);
                PlayerPrefs.SetInt(MapKey, map);
                Changed?.Invoke();
            }
        }
    }
}
