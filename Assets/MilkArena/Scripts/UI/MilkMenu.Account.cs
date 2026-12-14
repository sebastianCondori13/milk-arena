using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MilkArena.MilkUi;

namespace MilkArena
{
    /// <summary>
    /// Cuentas en el menú v2: pantalla de acceso (U04), ventana de compra y ventana de ajustes
    /// (nombre, sensibilidad, volumen, gráficos, cuenta y salir).
    /// </summary>
    public partial class MilkMenu
    {
        GameObject loginRoot, buyRoot, settingsRoot;
        TMP_InputField userField, passField, nameEdit;
        TextMeshProUGUI loginStatus, buyText, buyStatus;
        GameObject loginButtons;
        Toggle rememberToggle;
        Action buyAction;

        const string RememberKey = "milk.account.remember";

        // ------------------------------------------------------------ arranque

        async void BootAccount()
        {
            MilkAccount.Changed += OnAccountChanged;
            if (MilkAccount.SignedIn)
            {
                OnAccountChanged();
                return;
            }
            if (MilkAccount.IsAutoTest())
            {
                MilkAccount.StartTest(PlayerPrefs.GetString(NameKey, "Test"));
                return;
            }
            ShowLogin("Conectando...", false);
            bool inside = false;
            try { inside = await MilkAccount.TryRestore(); }
            catch (Exception e) { Debug.LogWarning("[Cuenta] " + e.Message); }
            if (this == null) return;
            if (inside) HideLogin();
            else ShowLogin("", true);
        }

        void OnAccountChanged()
        {
            if (this == null || root == null) return;
            if (MilkAccount.Profile == null) ShowLogin("Saliste de tu cuenta.", true);
            RefreshAll();
            if (page == Page.Profile) RefreshProfilePage();
        }

        void BuildAccountUi(Transform canvas)
        {
            BuildBuy(canvas);
            BuildLogin(canvas);
        }

        void SelectHero(HeroId hero)
        {
            if (MilkAccount.Owns(hero)) { MilkLoadout.Hero = hero; return; }
            var def = MilkTuning.I.Hero(hero);
            AskBuy("¿Comprar a <b>" + def.displayName + "</b>?", def.abilityName + ": " + def.description, MilkEconomy.Price(hero),
                () => MilkAccount.Buy(hero), () => MilkLoadout.Hero = hero);
        }

        void SelectWeapon(WeaponId weapon)
        {
            if (MilkAccount.Owns(weapon)) { MilkLoadout.Primary = weapon; return; }
            var def = MilkTuning.I.Weapon(weapon);
            AskBuy("¿Comprar <b>" + def.displayName + "</b>?", MilkCatalog.Family(weapon), MilkEconomy.Price(weapon),
                () => MilkAccount.Buy(weapon), () => MilkLoadout.Primary = weapon);
        }

        // ------------------------------------------------------------ acceso (U04)

        void BuildLogin(Transform canvas)
        {
            loginRoot = Fill(Rect(canvas, "Cuenta", CC, Vector2.zero, Vector2.zero)).gameObject;
            var bg = Img(loginRoot.transform, "bg_login", CC, Vector2.zero, new Vector2(1672f, 941f) * 0.625f, null, true);
            bg.preserveAspect = false;
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1672f / 941f;

            var card = Panel(loginRoot.transform, "panel", MR, new Vector2(-224f, 0f), new Vector2(412f, 566f));
            card.name = "Tarjeta";
            var c = card.transform;
            Img(c, "logo", CC, new Vector2(0f, 196f), new Vector2(270f, 135f));
            Img(c, "pill_teal", CC, new Vector2(-142f, 108f), new Vector2(40f, 8f));
            Img(c, "pill_teal", CC, new Vector2(142f, 108f), new Vector2(40f, 8f));
            Text(c, "Bienvenido", 42f, Brown, true, CC, new Vector2(0f, 110f), new Vector2(240f, 50f));

            userField = Field(c, "Usuario", "person", new Vector2(0f, 52f), new Vector2(348f, 46f));
            userField.text = MilkAccount.LastUser;
            passField = Field(c, "Contraseña", "lock", new Vector2(0f, -4f), new Vector2(348f, 46f));
            passField.characterLimit = 24;
            passField.contentType = TMP_InputField.ContentType.Password;
            passField.asteriskChar = '•';
            passField.onSubmit.AddListener(_ => OnLogin());
            // Ojito para ver la contraseña
            var eye = Img(passField.transform, "i_eye", CC, new Vector2(146f, 0f), new Vector2(28f, 28f), Brown, true);
            var eyeBtn = eye.gameObject.AddComponent<Button>();
            eyeBtn.onClick.AddListener(() =>
            {
                bool hidden = passField.contentType == TMP_InputField.ContentType.Password;
                passField.contentType = hidden ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
                passField.ForceLabelUpdate();
                eye.color = hidden ? Teal : Brown;
            });
            var area = passField.textViewport;
            area.offsetMax = new Vector2(-40f, area.offsetMax.y);

            rememberToggle = Check(c, "Recordarme", new Vector2(-112f, -46f), PlayerPrefs.GetInt(RememberKey, 1) == 1,
                v => PlayerPrefs.SetInt(RememberKey, v ? 1 : 0));

            var buttons = Rect(c, "Botones", CC, new Vector2(0f, -150f), new Vector2(400f, 160f));
            loginButtons = buttons.gameObject;
            Button(buttons, "teal", "Entrar", "play", CC, new Vector2(0f, 52f), new Vector2(292f, 56f), OnLogin, 30f);
            Sparkles(buttons, new Vector2(0f, 52f), 146f, Teal);
            Button(buttons, "cream", "Crear cuenta", "user_plus", CC, new Vector2(0f, -10f), new Vector2(278f, 44f), OnSignUp, 22f);
            var guest = Text(buttons, "<u>Jugar como invitado</u>", 20f, Teal, true, CC, new Vector2(0f, -56f), new Vector2(260f, 28f));
            guest.raycastTarget = true;
            var gb = guest.gameObject.AddComponent<Button>();
            gb.targetGraphic = guest;
            gb.onClick.AddListener(OnGuest);
            guest.gameObject.AddComponent<MilkPress>();

            loginStatus = Text(c, "", 14f, Coral, true, CC, new Vector2(0f, -232f), new Vector2(370f, 20f));
            loginStatus.overflowMode = TextOverflowModes.Ellipsis;
            Img(c, "dot", CC, new Vector2(0f, -246f), new Vector2(360f, 2f), new Color(0.6f, 0.45f, 0.36f, 0.35f)).preserveAspect = false;
            var settingsLink = Text(c, "Ajustes", 19f, Brown, true, CC, new Vector2(-62f, -265f), new Vector2(110f, 26f));
            LinkWithIcon(settingsLink, "gear", OpenSettings);
            Img(c, "dot", CC, new Vector2(16f, -265f), new Vector2(2f, 24f), new Color(0.6f, 0.45f, 0.36f, 0.5f)).preserveAspect = false;
            var quit = Text(c, "Salir", 19f, Brown, true, CC, new Vector2(84f, -265f), new Vector2(80f, 26f));
            LinkWithIcon(quit, "power", MilkGame.QuitGame);
            loginRoot.SetActive(false);
        }

        void LinkWithIcon(TextMeshProUGUI t, string icon, UnityEngine.Events.UnityAction action)
        {
            t.raycastTarget = true;
            var b = t.gameObject.AddComponent<Button>();
            b.targetGraphic = t;
            b.onClick.AddListener(action);
            t.gameObject.AddComponent<MilkPress>();
            t.ForceMeshUpdate();
            Icon(t.transform, icon, new Vector2(-t.preferredWidth * 0.5f - 18f, 0f), 24f, Brown);
        }

        Toggle Check(Transform parent, string label, Vector2 pos, bool value, Action<bool> changed)
        {
            var r = Rect(parent, label, CC, pos, new Vector2(150f, 28f));
            var box = Img(r, "field", ML, new Vector2(12f, 0f), new Vector2(26f, 26f), null, true);
            box.type = Image.Type.Simple;
            box.preserveAspect = false;
            var mark = Icon(box.transform, "check", Vector2.zero, 18f, Teal);
            var t = Text(r, label, 17f, Brown, true, ML, new Vector2(88f, 0f), new Vector2(120f, 24f), TextAlignmentOptions.Left);
            var toggle = r.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = mark;
            toggle.isOn = value;
            toggle.onValueChanged.AddListener(v => changed(v));
            return toggle;
        }

        void ShowLogin(string message, bool interactive)
        {
            loginRoot.SetActive(true);
            loginRoot.transform.SetAsLastSibling();
            loginStatus.text = message;
            loginStatus.color = interactive ? Coral : Teal;
            loginButtons.SetActive(interactive);
            userField.interactable = passField.interactable = interactive;
            MilkShowcase.Suppressed = true;
        }

        void HideLogin()
        {
            loginRoot.SetActive(false);
            MilkShowcase.Suppressed = false;
            passField.text = "";
            RefreshAll();
            TryShowStoryFirstTime();
        }

        bool loginBusy;

        async void OnLogin()
        {
            if (loginBusy) return;
            loginBusy = true;
            ShowLogin("Entrando...", false);
            string error = await MilkAccount.SignIn(userField.text, passField.text);
            loginBusy = false;
            if (this == null) return;
            if (error == null) AfterLogin();
            else ShowLogin(error, true);
        }

        async void OnSignUp()
        {
            if (loginBusy) return;
            loginBusy = true;
            ShowLogin("Creando tu cuenta...", false);
            string error = await MilkAccount.SignUp(userField.text, passField.text);
            loginBusy = false;
            if (this == null) return;
            if (error == null)
            {
                AfterLogin();
                SetStatus(MilkAccount.Mode == MilkAccount.Kind.Local
                    ? "Sin conexión con la nube: tu cuenta quedó guardada en esta PC."
                    : "¡Cuenta creada! Empiezas con " + MilkEconomy.StartGold + " de oro.");
            }
            else ShowLogin(error, true);
        }

        void AfterLogin()
        {
            // Sin "Recordarme" no se guarda el usuario para la próxima vez
            if (rememberToggle != null && !rememberToggle.isOn) PlayerPrefs.DeleteKey("milk.account.user");
            HideLogin();
        }

        void OnGuest()
        {
            if (loginBusy) return;
            MilkAccount.PlayAsGuest(PlayerPrefs.GetString(NameKey, "Invitado"));
            HideLogin();
            SetStatus("Invitado: todas las armas, granadas y saldo para la tienda.");
        }

        // ------------------------------------------------------------ comprar

        TextMeshProUGUI buyDetail, buyPrice;

        void BuildBuy(Transform canvas)
        {
            buyRoot = Overlay(canvas, "Comprar");
            var card = Panel(buyRoot.transform, "panel", CC, Vector2.zero, new Vector2(440f, 300f));
            WindowTitle(card.transform, "Comprar", "cart", 190f);
            buyText = Text(card.transform, "", 26f, Brown, true, CC, new Vector2(0f, 82f), new Vector2(400f, 36f));
            buyDetail = Text(card.transform, "", 15f, BrownSoft, false, CC, new Vector2(0f, 38f), new Vector2(390f, 46f));
            buyDetail.textWrappingMode = TextWrappingModes.Normal;
            var price = Img(card.transform, "pill_cream", CC, new Vector2(0f, -10f), new Vector2(170f, 40f));
            buyCoin = Icon(price.transform, "coin", new Vector2(-56f, 1f), 36f, Color.white);
            buyPrice = Text(price.transform, "", 26f, Brown, true, CC, new Vector2(16f, 2f), new Vector2(120f, 34f));
            buyStatus = Text(card.transform, "", 14f, BrownSoft, true, CC, new Vector2(0f, -46f), new Vector2(390f, 22f));
            Button(card.transform, "gold", "Comprar", "check", CC, new Vector2(-96f, -100f), new Vector2(170f, 52f), () => buyAction?.Invoke(), 22f);
            Button(card.transform, "cream", "Cancelar", null, CC, new Vector2(96f, -100f), new Vector2(160f, 52f), () => buyRoot.SetActive(false), 20f);
            buyRoot.SetActive(false);
        }

        Image buyCoin;

        void AskBuy(string question, string detail, int price, Func<string> buy, Action equip, bool gems = false)
        {
            buyText.text = question;
            buyDetail.text = detail;
            buyPrice.text = price.ToString("N0");
            buyCoin.sprite = S(gems ? "gem" : "coin");
            var prof = MilkAccount.Profile;
            int have = prof == null ? 0 : gems ? prof.diamonds : prof.gold;
            buyStatus.text = "Tienes " + have.ToString("N0") + (gems ? " diamantes" : " de oro");
            buyStatus.color = have >= price ? BrownSoft : Coral;
            buyAction = () =>
            {
                string error = buy();
                if (error != null)
                {
                    buyStatus.text = error;
                    buyStatus.color = Coral;
                    return;
                }
                equip();
                buyRoot.SetActive(false);
                SetStatus("¡Comprado! Ya lo tienes equipado.");
                Sfx.PlayOr("Ui_Buy", Sfx.Id.Pickup, 0.8f);
                RefreshAll();
            };
            buyRoot.SetActive(true);
            buyRoot.transform.SetAsLastSibling();
        }

        // ------------------------------------------------------------ ajustes

        TextMeshProUGUI setSens, setVolume, setQuality, setSync, setAuto, setCrossColor, setCrossSize;
        Button setAccount;

        void BuildSettings(Transform canvas)
        {
            settingsRoot = Overlay(canvas, "Ajustes");
            var card = Panel(settingsRoot.transform, "panel", CC, new Vector2(0f, -14f), new Vector2(520f, 560f));
            var c = card.transform;
            WindowTitle(c, "Ajustes", "gear", 180f);
            CloseButton(c, () => settingsRoot.SetActive(false));

            Text(c, "Tu nombre", 18f, Brown, true, CC, new Vector2(-150f, 218f), new Vector2(160f, 26f), TextAlignmentOptions.Left);
            nameEdit = Field(c, "Tu nombre", "person", new Vector2(70f, 218f), new Vector2(280f, 42f));
            nameEdit.characterLimit = 15;
            nameEdit.onEndEdit.AddListener(text =>
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                PlayerPrefs.SetString(NameKey, text.Trim());
                if (MilkAccount.Mode == MilkAccount.Kind.Guest && MilkAccount.Profile != null)
                {
                    MilkAccount.Profile.name = text.Trim();
                    MilkAccount.Save();
                }
                RefreshAll();
            });

            setSens = SettingRow(c, "mouse", "Sensibilidad", 168f, () => { MilkInput.Sensitivity -= 0.1f; }, () => { MilkInput.Sensitivity += 0.1f; });
            setVolume = SettingRow(c, "sound", "Volumen", 122f, () => { MilkInput.Volume -= 0.1f; }, () => { MilkInput.Volume += 0.1f; });
            setQuality = SettingRow(c, "monitor", "Gráficos", 76f, () => MilkQuality.Current = (MilkQuality.Mode)(((int)MilkQuality.Current + 2) % 3),
                () => MilkQuality.Current = (MilkQuality.Mode)(((int)MilkQuality.Current + 1) % 3));
            setSync = SettingRow(c, "monitor", "V-Sync", 30f, ToggleSync, ToggleSync);
            setCrossColor = SettingRow(c, "crosshair", "Color de mira", -62f, () => MilkInput.CrosshairColor--, () => MilkInput.CrosshairColor++);
            setCrossSize = SettingRow(c, "crosshair", "Tamaño de mira", -108f, () => MilkInput.CrosshairSize -= 0.1f, () => MilkInput.CrosshairSize += 0.1f);
            setAuto = SettingRow(c, "crosshair", "Auto disparo", -16f, () => MilkInput.AutoFire = !MilkInput.AutoFire, () => MilkInput.AutoFire = !MilkInput.AutoFire);

            setAccount = Button(c, "cream", "Crear cuenta", "user_plus", CC, new Vector2(-122f, -164f), new Vector2(222f, 46f), OnAccountButton, 19f);
            Button(c, "coral", "Salir del juego", "power", CC, new Vector2(122f, -164f), new Vector2(222f, 46f), MilkGame.QuitGame, 19f);
            Button(c, "teal", "Listo", "check", CC, new Vector2(0f, -224f), new Vector2(200f, 52f), () => settingsRoot.SetActive(false), 24f);
            settingsRoot.SetActive(false);
        }

        void ToggleSync()
        {
            MilkInput.VSync = !MilkInput.VSync;
            MilkGame.ApplyFrameSync();
        }

        TextMeshProUGUI SettingRow(Transform c, string icon, string label, float y, Action minus, Action plus)
        {
            var row = Panel(c, "slot", CC, new Vector2(0f, y), new Vector2(470f, 42f), false);
            Icon(row.transform, icon, new Vector2(-206f, 0f), 24f, Teal);
            Text(row.transform, label, 18f, Brown, true, CC, new Vector2(-118f, 1f), new Vector2(150f, 26f), TextAlignmentOptions.Left);
            var value = Text(row.transform, "", 17f, Brown, true, CC, new Vector2(92f, 1f), new Vector2(190f, 26f));
            Button(row.transform, "brown", "−", null, CC, new Vector2(-24f, 0f), new Vector2(42f, 38f), () => { minus(); RefreshSettings(); }, 22f);
            Button(row.transform, "brown", "+", null, CC, new Vector2(208f, 0f), new Vector2(42f, 38f), () => { plus(); RefreshSettings(); }, 22f);
            return value;
        }

        void OpenSettings()
        {
            settingsRoot.SetActive(true);
            settingsRoot.transform.SetAsLastSibling();
            RefreshSettings();
        }

        void RefreshSettings()
        {
            var p = MilkAccount.Profile;
            bool guest = MilkAccount.Mode == MilkAccount.Kind.Guest || p == null;
            if (!nameEdit.isFocused) nameEdit.text = p != null ? p.name : PlayerPrefs.GetString(NameKey, "Jugador");
            nameEdit.interactable = guest;
            setSens.text = MilkInput.Sensitivity.ToString("0.0");
            setVolume.text = Mathf.RoundToInt(MilkInput.Volume * 100f) + "%";
            setQuality.text = MilkQuality.Label.Replace("Gráficos: ", "");
            setSync.text = MilkInput.VSync ? "Activado" : "Apagado";
            setAuto.text = MilkInput.AutoFire ? "Activado" : "Apagado";
            setCrossColor.text = "<color=#" + ColorUtility.ToHtmlStringRGB(MilkInput.CrosshairColors[MilkInput.CrosshairColor] * 0.8f) + ">✚</color> " + MilkInput.CrosshairColorNames[MilkInput.CrosshairColor];
            setCrossSize.text = Mathf.RoundToInt(MilkInput.CrosshairSize * 100f) + "%";
            SetLabel(setAccount, p == null ? "Entrar" : guest ? "Crear cuenta" : "Cerrar sesión");
        }

        void OnAccountButton()
        {
            settingsRoot.SetActive(false);
            if (MilkAccount.Profile == null || MilkAccount.Mode == MilkAccount.Kind.Guest)
            {
                // Del invitado a una cuenta: se muestra la pantalla de entrar (lo del invitado queda en la PC)
                ShowLogin("Crea tu cuenta para guardar lo que ganes.", true);
                return;
            }
            MilkAccount.SignOut();
        }
    }
}
