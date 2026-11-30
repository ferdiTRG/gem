using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Login & Registration overlay shown after the startup loading screen.
// Stores accounts locally in PlayerPrefs and isolates save data per username.
// Asset-ready: drop optional PNGs into Assets/Resources/NCGLogin/
// (login_bg, login_panel, login_logo, login_btn) to skin this screen automatically.
public partial class NCGGreybox
{
    const string AccountsKey = "NCG_Accounts_v1";
    const string LastUserKey = "NCG_LastUser_v1";
    const string LoginResourceDir = "NCGLogin/";

    [Serializable] class AccountRecord { public string username, passwordHash; }
    [Serializable] class AccountStore { public List<AccountRecord> accounts = new List<AccountRecord>(); }

    GameObject loginRoot;
    InputField loginUserInput, loginPassInput;
    Text loginModeTitle, loginErrorText, loginPrimaryBtnText, loginSwitchBtnText;
    bool loginRegisterMode;
    bool isLoggedIn;
    string currentUser = "";

    string ActiveSaveKey()
    {
        return string.IsNullOrEmpty(currentUser) ? SaveKey : SaveKey + "_" + currentUser.ToLowerInvariant();
    }

    static Sprite LoadLoginSprite(string name)
    {
        Texture2D t = Resources.Load<Texture2D>(LoginResourceDir + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 16f);
    }

    static string HashPassword(string username, string password)
    {
        string salted = "NCG_SALT::" + username.Trim().ToLowerInvariant() + "::" + password;
        using (SHA256 sha = SHA256.Create())
        {
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(salted));
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }
    }

    AccountStore LoadAccounts()
    {
        if (!PlayerPrefs.HasKey(AccountsKey)) return new AccountStore();
        try
        {
            AccountStore store = JsonUtility.FromJson<AccountStore>(PlayerPrefs.GetString(AccountsKey));
            if (store != null && store.accounts != null) return store;
        }
        catch (Exception) { }
        return new AccountStore();
    }

    void SaveAccounts(AccountStore store)
    {
        PlayerPrefs.SetString(AccountsKey, JsonUtility.ToJson(store));
        PlayerPrefs.Save();
    }

    void ShowLoginScreen()
    {
        isLoggedIn = false;
        loginRegisterMode = false;
        if (loginRoot != null) Destroy(loginRoot);

        loginRoot = new GameObject("LoginScreen", typeof(RectTransform));
        RectTransform root = (RectTransform)loginRoot.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        Image bg = loginRoot.AddComponent<Image>();
        bg.color = new Color(.10f, .08f, .16f, .98f);
        bg.raycastTarget = true;

        Sprite bgSprite = LoadLoginSprite("login_bg");
        if (bgSprite != null)
        {
            RectTransform bgMask = AlbumArea(root, "LoginBgMask", 0f, 0f, 1f, 1f);
            bgMask.gameObject.AddComponent<RectMask2D>();
            RectTransform bgFit = AlbumAspect(bgMask, "LoginBgArt", bgSprite.rect.width / bgSprite.rect.height, AspectRatioFitter.AspectMode.EnvelopeParent);
            AlbumImage(bgFit, bgSprite, false);
        }

        // Logo / header
        Sprite logoSprite = LoadLoginSprite("login_logo");
        if (logoSprite != null)
        {
            RectTransform logoArea = AlbumArea(root, "LoginLogoArea", .30f, .76f, .70f, .95f);
            RectTransform logoFit = AlbumAspect(logoArea, "LoginLogo", logoSprite.rect.width / logoSprite.rect.height, AspectRatioFitter.AspectMode.FitInParent);
            AlbumImage(logoFit, logoSprite, false);
        }
        else
        {
            Text hdr = MakeText(root, "NCG", 60, TextAnchor.MiddleCenter, new Vector2(.25f, .80f), new Vector2(.75f, .95f), new Color(1f, .86f, .35f, 1f));
            hdr.fontStyle = FontStyle.Bold;
            Outline o = hdr.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(.05f, .02f, .10f, 1f);
            o.effectDistance = new Vector2(2, -2);
        }

        // Center card panel
        RectTransform card = AlbumArea(root, "LoginCard", .30f, .14f, .70f, .77f);
        Image cardImg = card.gameObject.AddComponent<Image>();
        Sprite panelSprite = LoadLoginSprite("login_panel");
        if (panelSprite != null)
        {
            cardImg.sprite = panelSprite;
            cardImg.color = Color.white;
        }
        else
        {
            cardImg.color = new Color(.16f, .14f, .25f, .98f);
            Outline cardOut = card.gameObject.AddComponent<Outline>();
            cardOut.effectColor = new Color(.92f, .74f, .26f, 1f);
            cardOut.effectDistance = new Vector2(3, -3);
        }
        cardImg.raycastTarget = true;

        loginModeTitle = MakeText(card, "PLAYER LOGIN", 26, TextAnchor.MiddleCenter, new Vector2(.08f, .84f), new Vector2(.92f, .95f), Color.white);
        loginModeTitle.fontStyle = FontStyle.Bold;

        MakeText(card, "Username", 16, TextAnchor.MiddleLeft, new Vector2(.10f, .74f), new Vector2(.90f, .81f), new Color(.85f, .84f, .94f, 1f));
        loginUserInput = MakeInputField(card, "Enter username...", new Vector2(.10f, .62f), new Vector2(.90f, .73f), false);
        string lastUser = PlayerPrefs.GetString(LastUserKey, "");
        if (!string.IsNullOrEmpty(lastUser)) loginUserInput.text = lastUser;

        MakeText(card, "Password", 16, TextAnchor.MiddleLeft, new Vector2(.10f, .52f), new Vector2(.90f, .59f), new Color(.85f, .84f, .94f, 1f));
        loginPassInput = MakeInputField(card, "Enter password...", new Vector2(.10f, .40f), new Vector2(.90f, .51f), true);

        loginErrorText = MakeText(card, "", 15, TextAnchor.MiddleCenter, new Vector2(.08f, .32f), new Vector2(.92f, .39f), new Color(1f, .46f, .46f, 1f));

        Sprite btnSprite = LoadLoginSprite("login_btn");

        Button primaryBtn = MakeStyledLoginButton(card, "LOGIN", new Vector2(.10f, .20f), new Vector2(.90f, .31f), new Color(.95f, .74f, .20f, 1f), ink, btnSprite);
        loginPrimaryBtnText = primaryBtn.GetComponentInChildren<Text>();
        primaryBtn.onClick.AddListener(SubmitLoginOrRegister);

        Button switchBtn = MakeStyledLoginButton(card, "NEW PLAYER? REGISTER", new Vector2(.10f, .09f), new Vector2(.56f, .18f), new Color(.26f, .24f, .38f, 1f), Color.white, null);
        loginSwitchBtnText = switchBtn.GetComponentInChildren<Text>();
        switchBtn.onClick.AddListener(ToggleLoginMode);

        Button guestBtn = MakeStyledLoginButton(card, "PLAY AS GUEST", new Vector2(.59f, .09f), new Vector2(.90f, .18f), new Color(.24f, .40f, .34f, 1f), Color.white, null);
        guestBtn.onClick.AddListener(() => CompleteLogin(""));

        UpdateLoginModeLabels();
    }

    InputField MakeInputField(Transform parent, string placeholder, Vector2 a, Vector2 b, bool isPassword)
    {
        GameObject o = new GameObject("InputField", typeof(RectTransform));
        o.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)o.transform;
        r.anchorMin = a;
        r.anchorMax = b;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        Image bg = o.AddComponent<Image>();
        bg.color = new Color(.09f, .08f, .15f, 1f);
        Outline outline = o.AddComponent<Outline>();
        outline.effectColor = new Color(.45f, .42f, .60f, 1f);
        outline.effectDistance = new Vector2(2, -2);

        Text ph = MakeText(o.transform, placeholder, 18, TextAnchor.MiddleLeft, new Vector2(.04f, .08f), new Vector2(.96f, .92f), new Color(.55f, .54f, .64f, 1f));
        ph.resizeTextForBestFit = false;

        Text tx = MakeText(o.transform, "", 18, TextAnchor.MiddleLeft, new Vector2(.04f, .08f), new Vector2(.96f, .92f), Color.white);
        tx.resizeTextForBestFit = false;
        tx.supportRichText = false;

        InputField field = o.AddComponent<InputField>();
        field.textComponent = tx;
        field.placeholder = ph;
        field.characterLimit = 24;
        field.contentType = isPassword ? InputField.ContentType.Password : InputField.ContentType.Standard;
        return field;
    }

    Button MakeStyledLoginButton(Transform parent, string label, Vector2 a, Vector2 b, Color bgColor, Color textColor, Sprite sprite)
    {
        GameObject o = new GameObject("Btn_" + label, typeof(RectTransform));
        o.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)o.transform;
        r.anchorMin = a;
        r.anchorMax = b;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        Image im = o.AddComponent<Image>();
        if (sprite != null) { im.sprite = sprite; im.color = Color.white; }
        else im.color = bgColor;
        im.raycastTarget = true;

        Button bt = o.AddComponent<Button>();
        bt.targetGraphic = im;
        ColorBlock cb = bt.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        cb.pressedColor = new Color(.82f, .82f, .82f, 1f);
        cb.fadeDuration = .08f;
        bt.colors = cb;

        Text t = MakeText(o.transform, label, 18, TextAnchor.MiddleCenter, new Vector2(.04f, .06f), new Vector2(.96f, .94f), textColor);
        t.fontStyle = FontStyle.Bold;
        return bt;
    }

    void ToggleLoginMode()
    {
        loginRegisterMode = !loginRegisterMode;
        if (loginErrorText != null) loginErrorText.text = "";
        UpdateLoginModeLabels();
    }

    void UpdateLoginModeLabels()
    {
        if (loginModeTitle != null) loginModeTitle.text = loginRegisterMode ? "CREATE ACCOUNT" : "PLAYER LOGIN";
        if (loginPrimaryBtnText != null) loginPrimaryBtnText.text = loginRegisterMode ? "REGISTER & PLAY" : "LOGIN";
        if (loginSwitchBtnText != null) loginSwitchBtnText.text = loginRegisterMode ? "HAVE ACCOUNT? LOGIN" : "NEW PLAYER? REGISTER";
    }

    void SetLoginError(string msg)
    {
        if (loginErrorText != null) loginErrorText.text = msg;
    }

    static bool IsValidUsername(string user)
    {
        if (string.IsNullOrEmpty(user) || user.Length < 3 || user.Length > 20) return false;
        for (int i = 0; i < user.Length; i++)
        {
            char c = user[i];
            bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
            if (!ok) return false;
        }
        return true;
    }

    void SubmitLoginOrRegister()
    {
        string user = loginUserInput != null ? loginUserInput.text.Trim() : "";
        string pass = loginPassInput != null ? loginPassInput.text : "";

        if (!IsValidUsername(user)) { SetLoginError("Username must be 3-20 letters, numbers, or underscore (_)."); return; }
        int minPass = loginRegisterMode ? 6 : 4;
        if (pass.Length < minPass) { SetLoginError("Password must be at least " + minPass + " characters."); return; }

        AccountStore store = LoadAccounts();
        AccountRecord existing = store.accounts.Find(a => string.Equals(a.username, user, StringComparison.OrdinalIgnoreCase));
        string hash = HashPassword(user, pass);

        if (loginRegisterMode)
        {
            if (existing != null) { SetLoginError("Username already exists. Please log in."); return; }
            store.accounts.Add(new AccountRecord { username = user, passwordHash = hash });
            SaveAccounts(store);
            PlayerPrefs.SetString(LastUserKey, user);
            PlayerPrefs.Save();
            CompleteLogin(user);
        }
        else
        {
            if (existing == null) { SetLoginError("Account not found. Click Register to create one."); return; }
            if (existing.passwordHash != hash) { SetLoginError("Incorrect password."); return; }
            PlayerPrefs.SetString(LastUserKey, existing.username);
            PlayerPrefs.Save();
            CompleteLogin(existing.username);
        }
    }

    void CompleteLogin(string username)
    {
        currentUser = username ?? "";
        isLoggedIn = true;
        if (loginRoot != null) { Destroy(loginRoot); loginRoot = null; }

        ResetRuntimeState();
        LoadGame();
        ShowSell();
        SetScreenArt(true);
        SetNavActive("Sell");
        RefreshHud();
        lastPassive = Time.time;

        string who = string.IsNullOrEmpty(currentUser) ? "Guest" : currentUser;
        SetNotice("Welcome, " + who + "!");
        UnlockBgmOnFirstTap();
        PlaySellBgm();
        RestorePendingOrderIfAny(false);
    }

    void LogoutAccount()
    {
        SaveGame();
        StopBgm();
        CloseDuel();
        ClosePackOpen();
        CloseCelebrationModal();
        ClosePurchaseStore();
        ShowLoginScreen();
    }

    void ResetRuntimeState()
    {
        money = 0;
        tapLevel = 1;
        vanLevel = 0;
        stage = 1;
        fragments = 0;
        ending = false;
        secretStage = false;
        tradeDueAt = -1;
        tradeExpiresAt = -1;
        collection.Clear();
        deck.Clear();
        defeated.Clear();
        traded.Clear();
        orphanIds.Clear();
        purchasedBundles.Clear();
    }
}
