using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Startup loading screen using the 320x200 pixel-art parallax scene from Assets/NCG/loading_assets/.
// Coordinates follow loading_layout.json: scrolling sky/clouds/city/campus/ground, animated van + smoke,
// flanking card spinners, logo, progress bar with moving van marker, and "TAP TO START" on completion.
public partial class NCGGreybox
{
    const string LoadingResourceDir = "NCGLoading/";
    const float LoadW = 320f, LoadH = 200f;
    const float LoadingMinDuration = 2.0f;
    const float LoadingFadeDuration = 0.35f;

    GameObject loadingRoot;
    CanvasGroup loadingGroup;
    bool isLoading;
    bool loadingReadyToStart;
    bool loadingTapReceived;

    // Animated scene elements
    RawImage[] loadParallaxLayers;
    float[] loadParallaxSpeeds;
    float[] loadParallaxOffsets;
    Image loadVanImg, loadSmokeImg, loadCardLeftImg, loadCardRightImg;
    Image loadStatusImg, loadBarFillImg;
    RectTransform loadBarFillClip, loadBarMarker;
    Sprite[] loadVanFrames, loadSmokeFrames, loadCardFrames, loadTextLoadingFrames, loadTextTapFrames, loadBarFillFrames;
    float loadAnimTime;

    static Sprite LoadLoadingSprite(string name)
    {
        Texture2D t = Resources.Load<Texture2D>(LoadingResourceDir + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 16f);
    }

    static Sprite[] LoadLoadingSheet(string name, int frames)
    {
        Texture2D t = Resources.Load<Texture2D>(LoadingResourceDir + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        int fw = t.width / frames;
        Sprite[] list = new Sprite[frames];
        for (int i = 0; i < frames; i++)
            list[i] = Sprite.Create(t, new Rect(i * fw, 0, fw, t.height), new Vector2(.5f, .5f), 16f);
        return list;
    }

    void StartWithLoadingScreen()
    {
        isLoading = true;
        loadingReadyToStart = false;
        loadingTapReceived = false;
        loadAnimTime = 0f;
        BuildUI();
        BuildLoadingOverlay();
        StartCoroutine(RunLoadingSequence());
    }

    void BuildLoadingOverlay()
    {
        if (loadingRoot != null) Destroy(loadingRoot);

        loadingRoot = new GameObject("LoadingScreen", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform root = (RectTransform)loadingRoot.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        loadingGroup = loadingRoot.GetComponent<CanvasGroup>();
        loadingGroup.alpha = 1f;
        loadingGroup.interactable = true;
        loadingGroup.blocksRaycasts = true;

        // Sky-blue/night backdrop behind the 320x200 aspect-fitted scene + click target for "TAP TO START".
        Image bg = loadingRoot.AddComponent<Image>();
        bg.color = new Color(.22f, .44f, .78f, 1f);
        bg.raycastTarget = true;
        Button tapAnywhere = loadingRoot.AddComponent<Button>();
        tapAnywhere.transition = Selectable.Transition.None;
        tapAnywhere.onClick.AddListener(() => { UnlockBgmOnFirstTap(); if (loadingReadyToStart) loadingTapReceived = true; });

        // 320x200 aspect container covering the viewport cleanly (EnvelopeParent or FitInParent; FitInParent keeps full bar & logo visible).
        RectTransform sceneMask = AlbumArea(root, "LoadingSceneMask", 0f, 0f, 1f, 1f);
        sceneMask.gameObject.AddComponent<RectMask2D>();
        RectTransform scene = AlbumAspect(sceneMask, "LoadingScene", LoadW / LoadH, AspectRatioFitter.AspectMode.FitInParent);

        // Layer 0: static sky (320x200)
        AlbumImage(AlbumChild(scene, "Layer0_Sky", 0f, 0f, LoadW, LoadH, LoadW, LoadH), LoadLoadingSprite("layer0_sky"), false);

        // Layers 1..4: horizontal tileable parallax layers (640 wide; show 320px window via RawImage uvRect width = 0.5)
        string[] layerFiles = { "layer1_clouds", "layer2_city", "layer3_campus", "layer4_ground" };
        float[] layerYs = { 10f, 58f, 20f, 120f };
        float[] layerHs = { 80f, 70f, 100f, 80f };
        loadParallaxSpeeds = new float[] { 15f, 30f, 60f, 120f }; // 0.5, 1, 2, 4 px/frame @ 30fps
        loadParallaxOffsets = new float[4];
        loadParallaxLayers = new RawImage[4];

        for (int i = 0; i < 4; i++)
        {
            Texture2D tex = Resources.Load<Texture2D>(LoadingResourceDir + layerFiles[i]);
            if (tex == null) continue;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            RectTransform lr = AlbumChild(scene, "Layer" + (i + 1), 0f, layerYs[i], LoadW, layerHs[i], LoadW, LoadH);
            RawImage raw = lr.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.uvRect = new Rect(0f, 0f, 0.5f, 1f);
            raw.raycastTarget = false;
            loadParallaxLayers[i] = raw;
        }

        // Van + exhaust smoke
        loadSmokeFrames = LoadLoadingSheet("van_smoke", 4);
        loadSmokeImg = AlbumImage(AlbumChild(scene, "VanSmoke", 112f, 150f, 12f, 12f, LoadW, LoadH), loadSmokeFrames != null ? loadSmokeFrames[0] : null, false);

        loadVanFrames = LoadLoadingSheet("van_drive", 4);
        loadVanImg = AlbumImage(AlbumChild(scene, "VanDrive", 122f, 129f, 76f, 44f, LoadW, LoadH), loadVanFrames != null ? loadVanFrames[0] : null, false);

        // Logo (192x72 at 64, 8)
        AlbumImage(AlbumChild(scene, "Logo", 64f, 8f, 192f, 72f, LoadW, LoadH), LoadLoadingSprite("logo"), false);

        // Flanking card spinners (24x34, 6 frames)
        loadCardFrames = LoadLoadingSheet("card_flip", 6);
        Sprite card0 = loadCardFrames != null ? loadCardFrames[0] : null;
        loadCardLeftImg = AlbumImage(AlbumChild(scene, "CardSpinnerL", 28f, 20f, 24f, 34f, LoadW, LoadH), card0, false);
        loadCardRightImg = AlbumImage(AlbumChild(scene, "CardSpinnerR", 268f, 20f, 24f, 34f, LoadW, LoadH), card0, false);

        // Status text ("LOADING..." 70x16 -> "TAP TO START" 94x16 at y=171)
        loadTextLoadingFrames = LoadLoadingSheet("text_loading", 4);
        loadTextTapFrames = LoadLoadingSheet("text_tap_to_start", 2);
        loadStatusImg = AlbumImage(AlbumChild(scene, "StatusText", 125f, 171f, 70f, 16f, LoadW, LoadH), loadTextLoadingFrames != null ? loadTextLoadingFrames[0] : null, false);

        // Progress bar frame (200x14 at 60, 184)
        AlbumImage(AlbumChild(scene, "BarFrame", 60f, 184f, 200f, 14f, LoadW, LoadH), LoadLoadingSprite("bar_frame_200"), false);

        // Progress bar inner area (194x8 at 63, 187), clipped by RectMask2D as width grows from 0 to 1
        RectTransform barTrack = AlbumChild(scene, "BarTrack", 63f, 187f, 194f, 8f, LoadW, LoadH);
        GameObject clipObj = new GameObject("BarFillClip", typeof(RectTransform), typeof(RectMask2D));
        loadBarFillClip = (RectTransform)clipObj.transform;
        loadBarFillClip.SetParent(barTrack, false);
        loadBarFillClip.anchorMin = Vector2.zero;
        loadBarFillClip.anchorMax = new Vector2(0f, 1f);
        loadBarFillClip.offsetMin = Vector2.zero;
        loadBarFillClip.offsetMax = Vector2.zero;

        loadBarFillFrames = LoadLoadingSheet("bar_fill", 4);
        GameObject fillObj = new GameObject("BarFill", typeof(RectTransform));
        RectTransform fillRect = (RectTransform)fillObj.transform;
        fillRect.SetParent(loadBarFillClip, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        loadBarFillImg = fillObj.AddComponent<Image>();
        if (loadBarFillFrames != null && loadBarFillFrames.Length > 0)
        {
            loadBarFillImg.sprite = loadBarFillFrames[0];
            loadBarFillImg.type = Image.Type.Tiled;
            loadBarFillImg.pixelsPerUnitMultiplier = 0.25f;
        }
        else
        {
            loadBarFillImg.color = new Color(.35f, .88f, .32f, 1f);
        }
        loadBarFillImg.raycastTarget = false;

        // Mini van marker riding the leading edge of the progress bar (24x8 inside 194x8 track)
        Sprite markerSprite = LoadLoadingSprite("bar_van_marker");
        loadBarMarker = AlbumChild(barTrack, "BarVanMarker", 0f, 0f, 24f, 8f, 194f, 8f);
        AlbumImage(loadBarMarker, markerSprite, false);
        SetLoadingProgress(0f);
    }

    void SetLoadingProgress(float progress)
    {
        float p = Mathf.Clamp01(progress);
        if (loadBarFillClip != null)
            loadBarFillClip.anchorMax = new Vector2(p, 1f);
        if (loadBarMarker != null)
        {
            float markerNormW = 24f / 194f;
            float maxX = Mathf.Clamp(p, markerNormW, 1f);
            loadBarMarker.anchorMin = new Vector2(maxX - markerNormW, 0f);
            loadBarMarker.anchorMax = new Vector2(maxX, 1f);
            loadBarMarker.offsetMin = Vector2.zero;
            loadBarMarker.offsetMax = Vector2.zero;
        }
    }

    void TickLoadingAnimations(float dt)
    {
        loadAnimTime += dt;

        // Scroll parallax layers
        if (loadParallaxLayers != null)
        {
            for (int i = 0; i < loadParallaxLayers.Length; i++)
            {
                if (loadParallaxLayers[i] == null) continue;
                loadParallaxOffsets[i] = (loadParallaxOffsets[i] + loadParallaxSpeeds[i] * dt) % 640f;
                loadParallaxLayers[i].uvRect = new Rect(loadParallaxOffsets[i] / 640f, 0f, 0.5f, 1f);
            }
        }

        // Van (10 fps), smoke (8 fps), card spinners (10 fps), bar fill shimmer (10 fps)
        if (loadVanImg != null && loadVanFrames != null)
            loadVanImg.sprite = loadVanFrames[(int)(loadAnimTime * 10f) % loadVanFrames.Length];
        if (loadSmokeImg != null && loadSmokeFrames != null)
            loadSmokeImg.sprite = loadSmokeFrames[(int)(loadAnimTime * 8f) % loadSmokeFrames.Length];
        if (loadCardFrames != null)
        {
            int cf = (int)(loadAnimTime * 10f) % loadCardFrames.Length;
            if (loadCardLeftImg != null) loadCardLeftImg.sprite = loadCardFrames[cf];
            if (loadCardRightImg != null) loadCardRightImg.sprite = loadCardFrames[(cf + 3) % loadCardFrames.Length];
        }
        if (loadBarFillImg != null && loadBarFillFrames != null)
            loadBarFillImg.sprite = loadBarFillFrames[(int)(loadAnimTime * 10f) % loadBarFillFrames.Length];

        // Status text sprite: LOADING... (4 frames @ 3 fps) vs TAP TO START (2 frames @ 2.5 fps)
        if (loadStatusImg != null)
        {
            if (loadingReadyToStart && loadTextTapFrames != null)
                loadStatusImg.sprite = loadTextTapFrames[(int)(loadAnimTime * 2.5f) % loadTextTapFrames.Length];
            else if (loadTextLoadingFrames != null)
                loadStatusImg.sprite = loadTextLoadingFrames[(int)(loadAnimTime * 3f) % loadTextLoadingFrames.Length];
        }
    }

    IEnumerator AnimateLoadingTo(float from, float to, float duration)
    {
        float elapsed = 0f;
        SetLoadingProgress(from);
        while (elapsed < duration)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            TickLoadingAnimations(dt);
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float eased = t * t * (3f - 2f * t);
            SetLoadingProgress(Mathf.Lerp(from, to, eased));
            yield return null;
        }
        SetLoadingProgress(to);
    }

    IEnumerator RunLoadingSequence()
    {
        float stepTime = LoadingMinDuration / 3f;

        // Stage 1: Load config
        SetLoadingProgress(0f);
        yield return null;
        LoadConfig();
        yield return StartCoroutine(AnimateLoadingTo(0f, .35f, stepTime));

        // Stage 2: Build initial Sell screen behind the overlay
        ShowSell();
        SetScreenArt(true);
        SetNavActive("Sell");
        RefreshHud();
        if (loadingRoot != null) loadingRoot.transform.SetAsLastSibling();
        yield return StartCoroutine(AnimateLoadingTo(.35f, .75f, stepTime));

        // Stage 3: Fill to 100%
        yield return StartCoroutine(AnimateLoadingTo(.75f, 1f, stepTime));

        // Switch status banner from "LOADING..." (70x16) to "TAP TO START" (94x16) and wait for tap/click
        loadingReadyToStart = true;
        if (loadStatusImg != null)
        {
            RectTransform sr = loadStatusImg.rectTransform;
            sr.anchorMin = new Vector2(113f / LoadW, 1f - (171f + 16f) / LoadH);
            sr.anchorMax = new Vector2((113f + 94f) / LoadW, 1f - 171f / LoadH);
            sr.offsetMin = Vector2.zero;
            sr.offsetMax = Vector2.zero;
        }

        while (!loadingTapReceived)
        {
            TickLoadingAnimations(Time.unscaledDeltaTime);
            yield return null;
        }

        // Smooth fade-out into Login screen
        if (loadingGroup != null)
        {
            loadingGroup.blocksRaycasts = false;
            loadingGroup.interactable = false;
            float elapsed = 0f;
            while (elapsed < LoadingFadeDuration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                TickLoadingAnimations(dt);
                loadingGroup.alpha = 1f - Mathf.Clamp01(elapsed / LoadingFadeDuration);
                yield return null;
            }
        }

        if (loadingRoot != null)
        {
            Destroy(loadingRoot);
            loadingRoot = null;
        }
        loadingGroup = null;
        loadParallaxLayers = null;
        loadVanImg = null;
        loadSmokeImg = null;
        loadCardLeftImg = null;
        loadCardRightImg = null;
        loadStatusImg = null;
        loadBarFillImg = null;
        loadBarFillClip = null;
        loadBarMarker = null;
        isLoading = false;
        ShowLoginScreen();
    }
}
