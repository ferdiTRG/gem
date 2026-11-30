using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Layered, animated daytime campus background for the Sell screen.
// Assets live in Assets/Resources/NCGBackground/ (synced from Assets/NCG/background/).
// Canvas space: 640 x 200 pixel-art scene, EnvelopeParent-fitted to fill Panel_Jualan.
public partial class NCGGreybox
{
    const float BgW = 640f, BgH = 200f;

    RawImage bgCloudsRaw;
    Image bgFlagImg;
    Sprite[] bgFlagFrames;
    readonly List<Image> bgTreeImgs = new List<Image>();
    Sprite[] bgTreeFrames;
    readonly List<Image> bgLampImgs = new List<Image>();
    Sprite[] bgLampFrames;

    class BgBird
    {
        public RectTransform rt;
        public Image img;
        public float x;
        public float y;
        public float speed;
        public float phase;
    }
    readonly List<BgBird> bgBirds = new List<BgBird>();
    Sprite[] bgBirdFrames;

    static Texture2D LoadBgTex(string name, bool repeat = false)
    {
        Texture2D t = Resources.Load<Texture2D>("NCGBackground/" + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        if (repeat) t.wrapMode = TextureWrapMode.Repeat;
        return t;
    }

    static Sprite LoadBgSprite(string name)
    {
        Texture2D t = LoadBgTex(name, false);
        if (t == null) return null;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 16f);
    }

    static Sprite[] LoadBgSheet(string name, int frames)
    {
        Texture2D t = LoadBgTex(name, false);
        if (t == null || frames <= 0) return null;
        float fw = t.width / (float)frames;
        Sprite[] list = new Sprite[frames];
        for (int i = 0; i < frames; i++)
            list[i] = Sprite.Create(t, new Rect(i * fw, 0, fw, t.height), new Vector2(.5f, .5f), 16f);
        return list;
    }

    bool TryBuildLayeredDayBackground(RectTransform parentMask)
    {
        Sprite skySpr = LoadBgSprite("layer0_sky");
        Sprite campusSpr = LoadBgSprite("layer3_campus_static");
        Sprite groundSpr = LoadBgSprite("layer4_ground");
        if (skySpr == null || campusSpr == null || groundSpr == null) return false;

        bgTreeImgs.Clear();
        bgLampImgs.Clear();
        bgBirds.Clear();

        // Aspect-locked 640x200 container that fills parentMask without stretching
        RectTransform scene = AlbumAspect(parentMask, "LayeredBgScene", BgW / BgH, AspectRatioFitter.AspectMode.EnvelopeParent);

        // Layer 0: Sky (fills 640x200)
        Image sky = AlbumImage(AlbumChild(scene, "Layer0_Sky", 0f, 0f, BgW, BgH, BgW, BgH), skySpr, false);
        sky.preserveAspect = false;

        // Layer 1: Scrolling Clouds (640x80 at top y=0..80)
        Texture2D cloudsTex = LoadBgTex("layer1_clouds", true);
        if (cloudsTex != null)
        {
            RectTransform cr = AlbumChild(scene, "Layer1_Clouds", 0f, 0f, BgW, 80f, BgW, BgH);
            bgCloudsRaw = cr.gameObject.AddComponent<RawImage>();
            bgCloudsRaw.texture = cloudsTex;
            bgCloudsRaw.uvRect = new Rect(0f, 0f, 1f, 1f);
            bgCloudsRaw.raycastTarget = false;
        }

        // Flying birds in the sky (8 frames of 12x10)
        bgBirdFrames = LoadBgSheet("bird_fly", 8);
        if (bgBirdFrames != null && bgBirdFrames.Length > 0)
        {
            float[] startXs = { 120f, 360f, 520f };
            float[] startYs = { 18f, 32f, 24f };
            float[] speeds = { 14f, 11f, 16f };
            for (int i = 0; i < 3; i++)
            {
                RectTransform br = AlbumChild(scene, "Bird_" + i, startXs[i], startYs[i], 12f, 10f, BgW, BgH);
                Image bim = AlbumImage(br, bgBirdFrames[0], false);
                bgBirds.Add(new BgBird { rt = br, img = bim, x = startXs[i], y = startYs[i], speed = speeds[i], phase = i * 2.1f });
            }
        }

        // Layer 2: Distant City Skyline (640x70 at y=52..122)
        Sprite citySpr = LoadBgSprite("layer2_city");
        if (citySpr != null)
        {
            Image city = AlbumImage(AlbumChild(scene, "Layer2_City", 0f, 52f, BgW, 70f, BgW, BgH), citySpr, false);
            city.preserveAspect = false;
        }

        // Layer 3: Campus Gate & Brick Buildings (640x100 at y=20..120)
        Image campus = AlbumImage(AlbumChild(scene, "Layer3_Campus", 0f, 20f, BgW, 100f, BgW, BgH), campusSpr, false);
        campus.preserveAspect = false;

        // Animated Indonesian Flag waving on the gate flagpole (x=366, y=27, size 17x14, 6 frames)
        bgFlagFrames = LoadBgSheet("flag_wave", 6);
        if (bgFlagFrames != null && bgFlagFrames.Length > 0)
            bgFlagImg = AlbumImage(AlbumChild(scene, "FlagWave", 366f, 27f, 17f, 14f, BgW, BgH), bgFlagFrames[0], false);

        // Animated Lamp Glows on both campus street lamps (18x18, 4 frames)
        bgLampFrames = LoadBgSheet("lamp_glow", 4);
        if (bgLampFrames != null && bgLampFrames.Length > 0)
        {
            float[] lampXs = { 163.5f, 395.5f };
            for (int i = 0; i < lampXs.Length; i++)
                bgLampImgs.Add(AlbumImage(AlbumChild(scene, "LampGlow_" + i, lampXs[i], 71f, 18f, 18f, BgW, BgH), bgLampFrames[0], false));
        }

        // Animated Swaying Trees along the campus lawn (26x35, 6 frames, feet at y=120)
        bgTreeFrames = LoadBgSheet("tree_sway", 6);
        if (bgTreeFrames != null && bgTreeFrames.Length > 0)
        {
            float[] treeXs = { 184f, 416f };
            for (int i = 0; i < treeXs.Length; i++)
                bgTreeImgs.Add(AlbumImage(AlbumChild(scene, "TreeSway_" + i, treeXs[i], 85f, 26f, 35f, BgW, BgH), bgTreeFrames[0], false));
        }

        // Layer 4: Grass, Sidewalk & Road (640x80 at bottom y=120..200)
        Image ground = AlbumImage(AlbumChild(scene, "Layer4_Ground", 0f, 120f, BgW, 80f, BgW, BgH), groundSpr, false);
        ground.preserveAspect = false;

        return true;
    }

    void UpdateDayBackground()
    {
        if (dayBg == null || !dayBg.activeSelf) return;
        float t = Time.time;
        float dt = Time.deltaTime;

        // Drift clouds smoothly to the right
        if (bgCloudsRaw != null)
        {
            Rect r = bgCloudsRaw.uvRect;
            r.x = (r.x - dt * 0.012f) % 1f;
            bgCloudsRaw.uvRect = r;
        }

        // Flag waving at ~6.5 FPS
        if (bgFlagImg != null && bgFlagFrames != null && bgFlagFrames.Length > 0)
            bgFlagImg.sprite = bgFlagFrames[((int)(t * 6.5f)) % bgFlagFrames.Length];

        // Swaying trees at ~3.5 FPS (gentle breeze)
        if (bgTreeFrames != null && bgTreeFrames.Length > 0)
        {
            for (int i = 0; i < bgTreeImgs.Count; i++)
            {
                if (bgTreeImgs[i] != null)
                    bgTreeImgs[i].sprite = bgTreeFrames[((int)(t * 3.5f) + i * 2) % bgTreeFrames.Length];
            }
        }

        // Pulsing lamp glows at ~3 FPS
        if (bgLampFrames != null && bgLampFrames.Length > 0)
        {
            int lf = ((int)(t * 3f)) % bgLampFrames.Length;
            for (int i = 0; i < bgLampImgs.Count; i++)
                if (bgLampImgs[i] != null) bgLampImgs[i].sprite = bgLampFrames[lf];
        }

        // Flying birds across the sky
        if (bgBirdFrames != null && bgBirdFrames.Length > 0)
        {
            for (int i = 0; i < bgBirds.Count; i++)
            {
                BgBird b = bgBirds[i];
                if (b.rt == null || b.img == null) continue;
                b.x += b.speed * dt;
                if (b.x > BgW + 16f) b.x = -16f;
                float by = b.y + Mathf.Sin(t * 2.2f + b.phase) * 2.5f;
                b.rt.anchorMin = new Vector2(b.x / BgW, 1f - (by + 10f) / BgH);
                b.rt.anchorMax = new Vector2((b.x + 12f) / BgW, 1f - by / BgH);
                b.img.sprite = bgBirdFrames[((int)(t * 8f + b.phase * 3f)) % bgBirdFrames.Length];
            }
        }
    }
}
