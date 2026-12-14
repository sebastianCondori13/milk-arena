using System;
using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Todo lo que guarda la cuenta de un jugador: monedas, nivel, lo que compró y sus números.
    /// Se guarda como JSON en la nube (Cloud Save) y una copia en la PC.
    /// </summary>
    [Serializable]
    public class MilkProfile
    {
        public int version = 1;
        public string name = "Jugador";
        public int gold = MilkEconomy.StartGold;
        public int diamonds = MilkEconomy.StartDiamonds;
        public int level = 1;
        public int xp;

        // Lo que tiene comprado (números de HeroId y WeaponId)
        public List<int> heroes = new List<int>();
        public List<int> weapons = new List<int>();
        public List<int> grenades = new List<int>();
        /// <summary>Ropa comprada: parte × 32 + pieza.</summary>
        public List<int> wear = new List<int>();

        // Lo que tenía elegido la última vez
        public int hero;
        public int primary;

        // Números de por vida
        public int matches, wins, draws, kills, deaths, firstPlaces, milkDelivered, bestScore;

        // Primera vez: historia animada y partida de enseñanza
        public bool introSeen, tutorialDone;

        // Logros conseguidos (ids de MilkAchievements) y lo que hace falta para algunos de ellos
        public List<string> achievements = new List<string>();
        public List<int> mapsPlayed = new List<int>();
        public List<int> heroesPlayed = new List<int>();

        public long createdUtc, lastPlayedUtc;

        public static MilkProfile New(string name)
        {
            var p = new MilkProfile { name = name, createdUtc = DateTime.UtcNow.Ticks };
            p.EnsureDefaults();
            return p;
        }

        /// <summary>Lo gratis siempre está, aunque el JSON venga de una versión vieja.</summary>
        public void EnsureDefaults()
        {
            if (heroes == null) heroes = new List<int>();
            if (weapons == null) weapons = new List<int>();
            if (grenades == null) grenades = new List<int>();
            if (wear == null) wear = new List<int>();
            if (!grenades.Contains((int)GrenadeKind.Normal)) grenades.Add((int)GrenadeKind.Normal);
            if (achievements == null) achievements = new List<string>();
            if (mapsPlayed == null) mapsPlayed = new List<int>();
            if (heroesPlayed == null) heroesPlayed = new List<int>();
            foreach (var h in MilkEconomy.FreeHeroes) if (!heroes.Contains((int)h)) heroes.Add((int)h);
            foreach (var w in MilkEconomy.FreeWeapons) if (!weapons.Contains((int)w)) weapons.Add((int)w);
            if (level < 1) level = 1;
            if (string.IsNullOrEmpty(name)) name = "Jugador";
        }

        public bool Owns(HeroId h) => heroes.Contains((int)h);
        public bool Owns(WeaponId w) => weapons.Contains((int)w);
        public bool Owns(GrenadeKind g) => grenades.Contains((int)g);

        public float KillsPerDeath => deaths <= 0 ? kills : (float)kills / deaths;
    }

    /// <summary>
    /// Precios y premios. Diseño propio: con unas 6 a 10 partidas se compra la primera arma o héroe.
    /// Todo se gana jugando; no hay compras con dinero real.
    /// </summary>
    public static class MilkEconomy
    {
        public const int StartGold = 300;
        public const int StartDiamonds = 10;

        public static readonly HeroId[] FreeHeroes = { HeroId.Assault };
        public static readonly WeaponId[] FreeWeapons = { WeaponId.AT43, WeaponId.Revolver };

        /// <summary>Precio en oro (0 = gratis).</summary>
        public static int Price(HeroId h)
        {
            switch (h)
            {
                case HeroId.Medic: return 1500;
                case HeroId.Launcher: return 2400;
                case HeroId.Ghost: return 3200;
                case HeroId.Shield: return 3000;
                case HeroId.Bomber: return 2800;
                case HeroId.Recon: return 2000;
                case HeroId.Air: return 2600;
                case HeroId.Invisible: return 3000;
                case HeroId.Armor: return 2800;
                case HeroId.Volt: return 2600;
                case HeroId.Trap: return 2400;
                default: return 0;
            }
        }

        public static int Price(GrenadeKind g) => g switch
        {
            GrenadeKind.Smoke => 600, GrenadeKind.Flash => 900, GrenadeKind.Sticky => 1100, GrenadeKind.Puddle => 800, _ => 0,
        };

        public static int Price(WeaponId w)
        {
            switch (w)
            {
                case WeaponId.SB18: return 1200;
                case WeaponId.SMG: return 1400;
                case WeaponId.M4: return 1600;
                case WeaponId.Sniper: return 2600;
                case WeaponId.MG: return 2800;
                case WeaponId.Gotero: return 900;
                case WeaponId.Chispa: return 1200;
                case WeaponId.Mantequera: return 1500;
                case WeaponId.Cucharon: return 1000;
                case WeaponId.Galletera: return 1800;
                case WeaponId.Trabuco: return 2200;
                case WeaponId.Licuadora: return 3000;
                case WeaponId.Catalejo: return 3200;
                default: return 0;
            }
        }

        // ------------------------------------------------------------ premios de una partida

        public const int GoldFinish = 50;
        public const int GoldWin = 60;
        public const int GoldDraw = 30;
        public const int GoldPerKill = 10;
        /// <summary>Puntos de partida (bajas, objetivo) que equivalen a 1 de oro.</summary>
        public const int ScorePerGold = 20;
        public static readonly int[] GoldPlace = { 70, 40, 20 };
        public const int GoldPracticeCap = 0;

        public const int XpFinish = 25;
        public const int XpWin = 35;
        public const int ScorePerXp = 10;

        public const int LevelUpGold = 100;
        public const int LevelUpDiamonds = 5;

        /// <summary>Experiencia para pasar del nivel n al n+1.</summary>
        public static int XpToNext(int level) => 120 + 60 * (Mathf.Max(1, level) - 1);
    }

    /// <summary>Lo que se ganó en una partida, para mostrarlo en la pantalla de resultados.</summary>
    public struct MatchReward
    {
        public int place;        // 1 = primero
        public int players;
        public int score, kills, deaths;
        public int result;       // 1 ganó, 0 empate, -1 perdió
        public int gold, xp, diamonds;
        public int levelsUp;
        public string breakdown;
    }
}
