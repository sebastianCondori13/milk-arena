using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models;
using Unity.Services.Core;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Cuentas de jugador.
    /// - En la nube: usuario y contraseña de Unity Authentication; el perfil va a Cloud Save, así que se
    ///   entra con la misma cuenta desde cualquier PC. Al volver a abrir el juego entra solo.
    /// - Local: si la nube no responde (sin internet, o el proveedor de usuario y contraseña apagado en el
    ///   panel de Unity), la cuenta se guarda solo en esta PC con la contraseña cifrada (SHA-256 con sal).
    /// - Invitado: un perfil por PC, sin contraseña.
    /// Las partidas por Relay y las salas públicas siguen funcionando igual con cualquiera de las tres.
    /// </summary>
    public static class MilkAccount
    {
        public enum Kind { None, Guest, Local, Cloud }

        const string LastUserKey = "milk.account.user";
        const string LastKindKey = "milk.account.kind";
        const string CloudKey = "profile";
        static readonly Regex UserRule = new Regex("^[A-Za-z0-9._@-]{3,20}$");

        public static Kind Mode { get; private set; }
        public static MilkProfile Profile { get; private set; }
        public static string User { get; private set; }
        public static bool SignedIn => Profile != null;
        /// <summary>Pruebas automáticas con dos exe: todo desbloqueado y sin guardar.</summary>
        public static bool TestUnlockAll { get; private set; }
        public static string LastUser => PlayerPrefs.GetString(LastUserKey, "");
        /// <summary>Solo para pruebas: no toca la nube (prueba las cuentas locales sin crear cuentas reales).</summary>
        public static bool ForceOffline;

        public static event Action Changed;

        static string Root => Path.Combine(Application.persistentDataPath, "cuentas");

        // ------------------------------------------------------------ arranque

        /// <summary>¿Lo abrió una prueba automática (net_two_exe, perf_exe...)?</summary>
        /// <summary>Cuentas de administrador (pruebas): todo desbloqueado.</summary>
        /// <summary>
        /// Versión de prueba (entrega al inge, v3.6): todos, invitados y cuentas nuevas, tienen oro y diamantes sin fin para
        /// probar la tienda, las armas y la ropa. Comprar sigue siendo necesario (así se prueba la tienda), pero nunca falta plata.
        /// Para la versión normal basta con poner false.
        /// </summary>
        public const bool InfiniteMoney = true;
        public const int InfiniteGold = 999999, InfiniteDiamonds = 99999;

        static void TopUp(MilkProfile p)
        {
            if (!InfiniteMoney || p == null) return;
            p.gold = Mathf.Max(p.gold, InfiniteGold);
            p.diamonds = Mathf.Max(p.diamonds, InfiniteDiamonds);
        }

        public static bool IsAdmin(string user) => !string.IsNullOrEmpty(user) && user.Trim().ToLowerInvariant() == "sebas";

        public static bool IsAutoTest()
        {
            foreach (string a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-milk", StringComparison.Ordinal)) return true;
            return false;
        }

        public static void StartTest(string name)
        {
            TestUnlockAll = true;
            Mode = Kind.Guest;
            User = name;
            Profile = MilkProfile.New(name);
            MilkLoadout.ResetCache();
            Changed?.Invoke();
        }

        /// <summary>
        /// Inicia los servicios de Unity con el perfil del último usuario y, si su sesión sigue guardada,
        /// entra sin pedir la contraseña. Devuelve true si quedó adentro.
        /// </summary>
        public static async Task<bool> TryRestore()
        {
            string last = LastUser;
            var kind = (Kind)PlayerPrefs.GetInt(LastKindKey, 0);
            try
            {
                await EnsureServices(kind == Kind.Cloud && last.Length > 0 ? ProfileFor(last) : RandomProfile());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Cuenta] Sin servicios de Unity: " + e.Message);
            }

            if (kind == Kind.Cloud && last.Length > 0 && UnityServices.State == ServicesInitializationState.Initialized)
            {
                var auth = AuthenticationService.Instance;
                if (auth.IsSignedIn || auth.SessionTokenExists)
                {
                    try
                    {
                        // Con la sesión guardada en este perfil, "anónimo" devuelve al mismo jugador de la cuenta
                        if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
                        await LoadCloud(last);
                        Debug.Log("[Cuenta] Sesión recuperada: " + last);
                        return true;
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[Cuenta] No se pudo recuperar la sesión: " + e.Message);
                        SafeSignOut(true);
                    }
                }
            }
            if (kind == Kind.Guest)
            {
                PlayAsGuest(PlayerPrefs.GetString("milk.name", "Invitado"));
                return true;
            }
            return false;
        }

        static string ProfileFor(string user)
        {
            var sb = new StringBuilder("u_");
            foreach (char c in user.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString();
        }

        static string RandomProfile() => "p" + UnityEngine.Random.Range(0, 1000000);

        static async Task EnsureServices(string profile)
        {
            if (UnityServices.State == ServicesInitializationState.Initialized) return;
            var options = new InitializationOptions();
            options.SetProfile(profile);
            await UnityServices.InitializeAsync(options);
        }

        /// <summary>Cambia el perfil de sesión (solo se puede sin sesión abierta).</summary>
        static void UseProfile(string profile)
        {
            var auth = AuthenticationService.Instance;
            if (auth.IsSignedIn) auth.SignOut(false);
            if (auth.Profile != profile) auth.SwitchProfile(profile);
        }

        static void SafeSignOut(bool clear)
        {
            try
            {
                if (UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn)
                    AuthenticationService.Instance.SignOut(clear);
            }
            catch (Exception e) { Debug.LogWarning("[Cuenta] " + e.Message); }
        }

        // ------------------------------------------------------------ entrar y crear

        public static string CheckUser(string user)
        {
            if (string.IsNullOrWhiteSpace(user)) return "Escribe tu usuario.";
            if (!UserRule.IsMatch(user.Trim())) return "El usuario debe tener de 3 a 20 letras o números (sin espacios; también sirven . - _ @).";
            return null;
        }

        public static string CheckPassword(string pass)
        {
            if (string.IsNullOrEmpty(pass) || pass.Length < 6) return "La contraseña necesita 6 caracteres o más.";
            if (pass.Length > 24) return "La contraseña puede tener hasta 24 caracteres.";
            return null;
        }

        /// <summary>
        /// Unity pide contraseñas con mayúscula, minúscula, número y símbolo. Para no obligar a tus amigos a eso,
        /// se le agregan esas piezas fijas a la que escriben. No la debilita: sigue mandando lo que escribiste.
        /// </summary>
        static string CloudPassword(string pass) => "Mk-" + pass + "-9z";

        /// <summary>Crea la cuenta. Devuelve null si salió bien o el mensaje para el jugador.</summary>
        public static async Task<string> SignUp(string user, string pass)
        {
            user = (user ?? "").Trim();
            string bad = CheckUser(user) ?? CheckPassword(pass);
            if (bad != null) return bad;

            string cloudError = null;
            if (!ForceOffline) try
            {
                await EnsureServices(ProfileFor(user));
                UseProfile(ProfileFor(user));
                await AuthenticationService.Instance.SignUpWithUsernamePasswordAsync(user, CloudPassword(pass));
                // Si antes tenía cuenta local con ese nombre, se lleva lo que ganó
                var profile = LoadLocalProfile(user, pass) ?? MilkProfile.New(user);
                await BecomeCloud(user, profile, true);
                return null;
            }
            catch (Exception e)
            {
                cloudError = Explain(e, true);
                if (cloudError != null) return cloudError;
                Debug.LogWarning("[Cuenta] La nube no respondió al crear la cuenta: " + e.Message);
            }

            // Sin nube: cuenta local en esta PC
            if (File.Exists(LocalPath(user))) return "Ya hay una cuenta local con ese usuario en esta PC. Usa Entrar.";
            var local = MilkProfile.New(user);
            WriteLocal(user, pass, local);
            Become(Kind.Local, user, local);
            return null;
        }

        /// <summary>Entra con usuario y contraseña. Devuelve null si salió bien o el mensaje para el jugador.</summary>
        public static async Task<string> SignIn(string user, string pass)
        {
            user = (user ?? "").Trim();
            string bad = CheckUser(user) ?? CheckPassword(pass);
            if (bad != null) return bad;

            if (!ForceOffline) try
            {
                await EnsureServices(ProfileFor(user));
                UseProfile(ProfileFor(user));
                await AuthenticationService.Instance.SignInWithUsernamePasswordAsync(user, CloudPassword(pass));
                await LoadCloud(user);
                return null;
            }
            catch (Exception e)
            {
                string msg = Explain(e, false);
                // Si la nube dice "contraseña mala" pero existe una cuenta local, se prueba esa
                if (msg != null && !File.Exists(LocalPath(user))) return msg;
                Debug.LogWarning("[Cuenta] Entrar en la nube falló, se prueba la cuenta local: " + e.Message);
            }

            if (!File.Exists(LocalPath(user))) return "No se pudo conectar con la nube y no hay cuenta local con ese usuario. Revisa tu internet.";
            var profile = LoadLocalProfile(user, pass);
            if (profile == null) return "Usuario o contraseña incorrectos.";
            Become(Kind.Local, user, profile);
            return null;
        }

        public static void PlayAsGuest(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) name = "Invitado";
            try { if (UnityServices.State == ServicesInitializationState.Initialized) UseProfile(RandomProfile()); }
            catch (Exception e) { Debug.LogWarning("[Cuenta] " + e.Message); }
            MilkProfile profile = null;
            string path = Path.Combine(Root, "invitado.json");
            try { if (File.Exists(path)) profile = JsonUtility.FromJson<MilkProfile>(File.ReadAllText(path)); }
            catch (Exception e) { Debug.LogWarning("[Cuenta] Perfil de invitado dañado: " + e.Message); }
            profile = profile ?? MilkProfile.New(name);
            profile.name = name;
            Become(Kind.Guest, name, profile);
        }

        public static void SignOut()
        {
            FlushNow();
            SafeSignOut(true);
            try { if (UnityServices.State == ServicesInitializationState.Initialized) AuthenticationService.Instance.SwitchProfile(RandomProfile()); }
            catch (Exception e) { Debug.LogWarning("[Cuenta] " + e.Message); }
            PlayerPrefs.SetInt(LastKindKey, 0);
            Mode = Kind.None;
            Profile = null;
            User = null;
            MilkLoadout.ResetCache();
            Changed?.Invoke();
        }

        /// <summary>Traduce un error de la nube. null = no es culpa del jugador (sin red o proveedor apagado).</summary>
        static string Explain(Exception e, bool creating)
        {
            string m = (e.Message ?? "").ToLowerInvariant();
            if (e is AuthenticationException || e is RequestFailedException)
            {
                if (m.Contains("exist") || m.Contains("taken") || m.Contains("already")) return "Ese usuario ya existe. Elige otro o usa Entrar.";
                if (!creating && (m.Contains("password") || m.Contains("credential") || m.Contains("unauthorized") || m.Contains("not found") || m.Contains("invalid username")))
                    return "Usuario o contraseña incorrectos.";
            }
            return null;
        }

        // ------------------------------------------------------------ nube

        static async Task LoadCloud(string user)
        {
            MilkProfile profile = null;
            try
            {
                var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { CloudKey });
                if (data.TryGetValue(CloudKey, out Item item))
                    profile = JsonUtility.FromJson<MilkProfile>(item.Value.GetAs<string>());
            }
            catch (Exception e)
            {
                // Sin Cloud Save se juega con la copia de la PC y se sube después
                Debug.LogWarning("[Cuenta] Cloud Save no respondió, se usa la copia local: " + e.Message);
                profile = ReadCache(user);
            }
            await BecomeCloud(user, profile ?? ReadCache(user) ?? MilkProfile.New(user), profile == null);
        }

        static async Task BecomeCloud(string user, MilkProfile profile, bool upload)
        {
            Become(Kind.Cloud, user, profile);
            if (upload) await PushCloud();
        }

        static async Task PushCloud()
        {
            if (Mode != Kind.Cloud || Profile == null) return;
            try
            {
                string json = JsonUtility.ToJson(Profile);
                await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { CloudKey, json } });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Cuenta] No se pudo guardar en la nube (queda en la PC): " + e.Message);
            }
        }

        // ------------------------------------------------------------ archivos de la PC

        [Serializable]
        class LocalAccount
        {
            public string user, salt, hash;
            public MilkProfile profile;
        }

        static string LocalPath(string user) => Path.Combine(Root, "local_" + ProfileFor(user) + ".json");
        static string CachePath(string user) => Path.Combine(Root, "nube_" + ProfileFor(user) + ".json");

        static string Hash(string salt, string pass)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(salt + "|" + pass)));
        }

        static void WriteLocal(string user, string pass, MilkProfile profile)
        {
            Directory.CreateDirectory(Root);
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            string salt = Convert.ToBase64String(bytes);
            var acc = new LocalAccount { user = user, salt = salt, hash = Hash(salt, pass), profile = profile };
            File.WriteAllText(LocalPath(user), JsonUtility.ToJson(acc));
        }

        static MilkProfile LoadLocalProfile(string user, string pass)
        {
            try
            {
                string path = LocalPath(user);
                if (!File.Exists(path)) return null;
                var acc = JsonUtility.FromJson<LocalAccount>(File.ReadAllText(path));
                if (acc == null || acc.hash != Hash(acc.salt, pass)) return null;
                return acc.profile;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Cuenta] Cuenta local dañada: " + e.Message);
                return null;
            }
        }

        static MilkProfile ReadCache(string user)
        {
            try
            {
                string path = CachePath(user);
                return File.Exists(path) ? JsonUtility.FromJson<MilkProfile>(File.ReadAllText(path)) : null;
            }
            catch { return null; }
        }

        static void WriteFiles()
        {
            if (Profile == null || TestUnlockAll) return;
            try
            {
                Directory.CreateDirectory(Root);
                switch (Mode)
                {
                    case Kind.Guest:
                        File.WriteAllText(Path.Combine(Root, "invitado.json"), JsonUtility.ToJson(Profile));
                        break;
                    case Kind.Cloud:
                        File.WriteAllText(CachePath(User), JsonUtility.ToJson(Profile));
                        break;
                    case Kind.Local:
                        string path = LocalPath(User);
                        var acc = File.Exists(path) ? JsonUtility.FromJson<LocalAccount>(File.ReadAllText(path)) : null;
                        if (acc == null) return;
                        acc.profile = Profile;
                        File.WriteAllText(path, JsonUtility.ToJson(acc));
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Cuenta] No se pudo guardar en la PC: " + e.Message);
            }
        }

        // ------------------------------------------------------------ guardar

        static bool dirty;
        static float saveAt;

        // Misma política al entrar por primera vez y al recuperar un invitado anterior.
        // Trap es un poder, no una granada equipable. No se regalan los cosméticos.
        static void EquipGuest(MilkProfile p)
        {
            foreach (WeaponId w in Enum.GetValues(typeof(WeaponId)))
                if (!p.weapons.Contains((int)w)) p.weapons.Add((int)w);
            foreach (var g in MilkCatalog.Grenades)
                if (!p.grenades.Contains((int)g)) p.grenades.Add((int)g);
            TopUp(p);
        }

        static void Become(Kind kind, string user, MilkProfile profile)
        {
            profile.EnsureDefaults();
            if (kind == Kind.Guest) EquipGuest(profile);
            else profile.name = user;
            // Cuenta de pruebas del creador del juego: todo desbloqueado y monedas de sobra
            if (kind != Kind.Guest && IsAdmin(user))
            {
                foreach (HeroId h in Enum.GetValues(typeof(HeroId))) if (!profile.heroes.Contains((int)h)) profile.heroes.Add((int)h);
                foreach (WeaponId w in Enum.GetValues(typeof(WeaponId))) if (!profile.weapons.Contains((int)w)) profile.weapons.Add((int)w);
                foreach (GrenadeKind g in Enum.GetValues(typeof(GrenadeKind))) if (!profile.grenades.Contains((int)g)) profile.grenades.Add((int)g);
                for (int s = 0; s < MilkWear.Slots; s++)
                    for (int i = 1; i < MilkWear.Items[s].Length; i++) if (!profile.wear.Contains(MilkWear.Code((WearSlot)s, i))) profile.wear.Add(MilkWear.Code((WearSlot)s, i));
                profile.gold = Mathf.Max(profile.gold, 999999);
                profile.diamonds = Mathf.Max(profile.diamonds, 99999);
            }
            TopUp(profile);
            profile.lastPlayedUtc = DateTime.UtcNow.Ticks;
            Mode = kind;
            User = user;
            Profile = profile;
            TestUnlockAll = false;
            PlayerPrefs.SetString(LastUserKey, kind == Kind.Guest ? LastUser : user);
            PlayerPrefs.SetInt(LastKindKey, (int)kind);
            PlayerPrefs.SetString("milk.name", profile.name);
            MilkLoadout.ResetCache();
            Runner.Ensure();
            WriteFiles();
            Debug.Log("[Cuenta] Adentro como " + user + " (" + kind + "), oro " + profile.gold + ", nivel " + profile.level);
            Changed?.Invoke();
        }

        /// <summary>Marca el perfil para guardarse en un momento (junta varios cambios en una sola subida).</summary>
        public static void Save()
        {
            if (Profile == null || TestUnlockAll) return;
            dirty = true;
            saveAt = Time.unscaledTime + 1.5f;
            Changed?.Invoke();
        }

        public static void FlushNow()
        {
            if (!dirty) return;
            dirty = false;
            WriteFiles();
            _ = PushCloud();
        }

        class Runner : MonoBehaviour
        {
            static Runner instance;

            public static void Ensure()
            {
                if (instance != null) return;
                var go = new GameObject("Cuenta (guardado)");
                DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideInHierarchy;
                instance = go.AddComponent<Runner>();
            }

            void Update()
            {
                if (dirty && Time.unscaledTime >= saveAt) FlushNow();
            }

            void OnApplicationQuit() => FlushNow();
        }

        // ------------------------------------------------------------ tienda

        public static bool Owns(HeroId h) => TestUnlockAll || (Profile != null ? Profile.Owns(h) : Array.IndexOf(MilkEconomy.FreeHeroes, h) >= 0);
        public static bool Owns(WeaponId w) => TestUnlockAll || (Profile != null ? Profile.Owns(w) : Array.IndexOf(MilkEconomy.FreeWeapons, w) >= 0);

        /// <summary>Compra con oro. Devuelve null si salió bien o el motivo.</summary>
        public static string Buy(HeroId h) => AfterBuy(Spend(MilkEconomy.Price(h), () => Profile.heroes.Add((int)h), Owns(h)));
        public static bool Owns(WearSlot slot, int item) => item <= 0 || TestUnlockAll || (Profile != null && Profile.wear.Contains(MilkWear.Code(slot, item)));

        /// <summary>Ropa: unas piezas se pagan con oro y otras con diamantes.</summary>
        public static string Buy(WearSlot slot, int item)
        {
            var it = MilkWear.Items[(int)slot][item];
            if (Profile == null) return "Primero entra a tu cuenta.";
            if (Owns(slot, item)) return "Ya lo tienes.";
            if (it.gems > 0)
            {
                if (Profile.diamonds < it.gems) return "Te faltan " + (it.gems - Profile.diamonds) + " diamantes. Se ganan con logros y subiendo de nivel.";
                Profile.diamonds -= it.gems;
                TopUp(Profile);
                Profile.wear.Add(MilkWear.Code(slot, item));
                Save();
                FlushNow();
                return AfterBuy(null);
            }
            return AfterBuy(Spend(it.gold, () => Profile.wear.Add(MilkWear.Code(slot, item)), false));
        }

        public static bool Owns(GrenadeKind g) => TestUnlockAll || g == GrenadeKind.Normal || (Profile != null && Profile.Owns(g));
        public static string Buy(GrenadeKind g) => AfterBuy(Spend(MilkEconomy.Price(g), () => Profile.grenades.Add((int)g), Owns(g)));
        public static string Buy(WeaponId w) => AfterBuy(Spend(MilkEconomy.Price(w), () => Profile.weapons.Add((int)w), Owns(w)));

        /// <summary>Después de comprar se revisan los logros de colección.</summary>
        static string AfterBuy(string error)
        {
            if (error == null) MilkAchievements.Check();
            return error;
        }

        static string Spend(int price, Action give, bool already)
        {
            if (Profile == null) return "Primero entra a tu cuenta.";
            if (already) return "Ya lo tienes.";
            if (Profile.gold < price) return "Te faltan " + (price - Profile.gold) + " de oro. ¡Juega unas partidas más!";
            Profile.gold -= price;
            give();
            TopUp(Profile);
            Save();
            FlushNow();
            return null;
        }

        /// <summary>Guarda el héroe y el arma elegidos para la próxima vez.</summary>
        public static void RememberLoadout(HeroId hero, WeaponId primary)
        {
            if (Profile == null || (Profile.hero == (int)hero && Profile.primary == (int)primary)) return;
            Profile.hero = (int)hero;
            Profile.primary = (int)primary;
            Save();
        }

        // ------------------------------------------------------------ premios

        /// <summary>Suma lo ganado en una partida: oro, experiencia, niveles y números de por vida.</summary>
        public static MatchReward Grant(MatchReward r, bool practice, int milkDelivered)
        {
            if (Profile == null) return r;
            var p = Profile;
            if (practice)
            {
                r.gold = r.xp = 0;
                r.breakdown = "La práctica no da oro: ¡juega con amigos para ganar!";
                return r;
            }

            var parts = new List<string>();
            int gold = MilkEconomy.GoldFinish;
            parts.Add("partida +" + MilkEconomy.GoldFinish);
            if (r.result > 0) { gold += MilkEconomy.GoldWin; parts.Add("victoria +" + MilkEconomy.GoldWin); }
            else if (r.result == 0) { gold += MilkEconomy.GoldDraw; parts.Add("empate +" + MilkEconomy.GoldDraw); }
            if (r.kills > 0) { gold += r.kills * MilkEconomy.GoldPerKill; parts.Add("bajas +" + r.kills * MilkEconomy.GoldPerKill); }
            int fromScore = r.score / MilkEconomy.ScorePerGold;
            if (fromScore > 0) { gold += fromScore; parts.Add("puntos +" + fromScore); }
            if (r.players >= 2 && r.place >= 1 && r.place <= MilkEconomy.GoldPlace.Length)
            {
                int bonus = MilkEconomy.GoldPlace[r.place - 1];
                gold += bonus;
                parts.Add(r.place + ".º lugar +" + bonus);
            }

            int xp = MilkEconomy.XpFinish + (r.result > 0 ? MilkEconomy.XpWin : 0) + r.score / MilkEconomy.ScorePerXp;
            r.gold = gold;
            r.xp = xp;
            p.gold += gold;
            p.xp += xp;
            while (p.xp >= MilkEconomy.XpToNext(p.level))
            {
                p.xp -= MilkEconomy.XpToNext(p.level);
                p.level++;
                r.levelsUp++;
                p.gold += MilkEconomy.LevelUpGold;
                p.diamonds += MilkEconomy.LevelUpDiamonds;
                r.gold += MilkEconomy.LevelUpGold;
                r.diamonds += MilkEconomy.LevelUpDiamonds;
            }
            if (r.levelsUp > 0) parts.Add("¡subiste de nivel! +" + MilkEconomy.LevelUpGold * r.levelsUp);

            p.matches++;
            if (r.result > 0) p.wins++;
            else if (r.result == 0) p.draws++;
            if (r.place == 1 && r.players >= 2) p.firstPlaces++;
            p.kills += r.kills;
            p.deaths += r.deaths;
            p.milkDelivered += milkDelivered;
            p.bestScore = Mathf.Max(p.bestScore, r.score);
            p.lastPlayedUtc = DateTime.UtcNow.Ticks;
            r.breakdown = string.Join("  ·  ", parts);
            Save();
            FlushNow();
            return r;
        }
    }
}
