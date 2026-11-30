using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Animasi pelanggan (NPC) untuk layar Sell, berbasis UI (RectTransform + Image).
/// Tiap tap: NPC datang dari kiri/kanan layar, jalan ke counter, "beli", lalu pergi.
///
/// SPRITE SHEET: Assets/Resources/NCGUI/npc_gerak.png  (320 x 576)
///   - Sel 16 x 24 px, 20 kolom x 24 baris.
///   - Satu karakter = blok 4 kolom x 4 baris  -> 5 x 6 = 30 karakter.
///   - Baris dalam blok : 0 = hadap depan, 1 = kiri, 2 = kanan, 3 = belakang.
///   - Kolom dalam blok : 4 frame jalan.
/// Kalau sheet tidak ditemukan, otomatis pakai kotak berwarna (graybox).
///
/// Import setting sheet di Unity (PENTING):
///   Texture Type = Sprite (2D and UI), Sprite Mode = Single,
///   Filter Mode = Point (no filter), Compression = None.
/// Kalau Texture Type = Default, Unity bisa me-resize gambar ke ukuran pangkat dua
/// (320x576 jadi 256x512) dan sprite jadi rusak.
/// </summary>
public sealed class NCGTapCustomerAnimator : MonoBehaviour
{
    [Header("Sprite sheet")]
    public string sheetResource = "NCGUI/npc_gerak"; // tanpa ekstensi, relatif ke Resources/
    public int sheetColumns = 20;                    // jumlah sel mendatar (320 px / 16)
    public int sheetRows = 24;                       // jumlah sel menurun (576 px / 24)
    public int framesPerDirection = 4;
    public int directionsPerCharacter = 4;           // depan, kiri, kanan, belakang
    public float walkFps = 8f;
    [Tooltip("Nomor karakter yang boleh muncul (0-29). Kosong = semua karakter.")]
    public int[] allowedCharacters;

    [Header("Layout (anchor 0..1 dari panel Sell)")]
    public Vector2 counterAnchor = new Vector2(.5f, .40f); // posisi tempat penjualan (kaki NPC)
    public float[] slotOffsets = { -.15f, -.05f, .05f, .15f }; // posisi berdiri di counter, juga batas NPC aktif
    public float spawnMargin = .12f;                           // jarak spawn di luar layar
    public Vector2 npcSize = new Vector2(128, 192);            // 8x ukuran asli 16x24 (pixel rapi)

    [Header("Timing (detik)")]
    public float walkInSeconds = .9f;
    public float buySeconds = .5f;
    public float walkOutSeconds = .8f;
    public bool exitSameSide = false; // false = keluar lewat sisi berlawanan

    [Header("Tampilan")]
    public float buyHop = 12f;    // loncat kecil saat membeli
    public float bobHeight = 10f; // hanya dipakai pada mode kotak (tanpa sheet)
    public float bobSpeed = 14f;

    const int Down = 0, Left = 1, Right = 2; // urutan baris pada sheet (3 = belakang, tidak dipakai)

    sealed class Npc
    {
        public RectTransform rt;
        public Image img;
        public Sprite[] frames; // null = mode kotak
        public float facing = 1f;
    }

    RectTransform container;
    readonly Queue<Npc> pool = new Queue<Npc>();
    readonly Dictionary<int, Sprite[]> frameCache = new Dictionary<int, Sprite[]>();
    bool[] slotUsed;
    Texture2D sheet;
    int charsPerRow, characterCount;
    Sprite[] coinSpinFrames;
    Sprite billSprite, buyBubbleSprite;

    static readonly Color[] fallbackColors =
    {
        new Color(.85f,.55f,.35f), new Color(.45f,.70f,.85f),
        new Color(.60f,.80f,.50f), new Color(.80f,.60f,.80f)
    };

    /// <summary>Dipanggil dari BuildUI. Aman dipanggil ulang kalau UI dibangun ulang.</summary>
    public void Init(RectTransform parent)
    {
        StopAllCoroutines();
        pool.Clear();

        GameObject go = new GameObject("CustomerLayer", typeof(RectTransform));
        container = (RectTransform)go.transform;
        container.SetParent(parent, false);
        container.anchorMin = Vector2.zero;
        container.anchorMax = Vector2.one;
        container.offsetMin = Vector2.zero;
        container.offsetMax = Vector2.zero;
        container.SetAsFirstSibling(); // di belakang tombol/teks lain

        slotUsed = new bool[slotOffsets.Length];
        LoadSheet();
    }

    /// <summary>Tampilkan/sembunyikan layer. NPC yang sedang jalan tetap selesai sendiri.</summary>
    public void SetVisible(bool visible)
    {
        if (container != null) container.gameObject.SetActive(visible);
    }

    /// <summary>Panggil tiap tap. Return false kalau tidak ada slot kosong (NPC penuh).</summary>
    public bool Spawn() { return Spawn(0); }

    /// <summary>Panggil tiap tap dengan nominal uang yang dibayar pelanggan.</summary>
    public bool Spawn(int payout)
    {
        if (container == null || !container.gameObject.activeInHierarchy) return false;

        List<int> free = new List<int>();
        for (int i = 0; i < slotUsed.Length; i++) if (!slotUsed[i]) free.Add(i);
        if (free.Count == 0) return false;

        int slot = free[Random.Range(0, free.Count)];
        slotUsed[slot] = true;
        StartCoroutine(Run(GetNpc(), slot, payout));
        return true;
    }

    // ---------------------------------------------------------------- sheet

    void LoadBuyMoneySprites()
    {
        if (coinSpinFrames == null)
        {
            Texture2D ct = Resources.Load<Texture2D>("NCGArt/coin_buy_spin");
            if (ct != null)
            {
                ct.filterMode = FilterMode.Point;
                float fw = ct.width / 4f;
                coinSpinFrames = new Sprite[4];
                for (int i = 0; i < 4; i++)
                    coinSpinFrames[i] = Sprite.Create(ct, new Rect(i * fw, 0, fw, ct.height), new Vector2(.5f, .5f), 16f);
            }
        }
        if (billSprite == null)
        {
            Texture2D bt = Resources.Load<Texture2D>("NCGArt/money_bill_float");
            if (bt != null) { bt.filterMode = FilterMode.Point; billSprite = Sprite.Create(bt, new Rect(0, 0, bt.width, bt.height), new Vector2(.5f, .5f), 16f); }
        }
        if (buyBubbleSprite == null)
        {
            Texture2D bub = Resources.Load<Texture2D>("NCGArt/buy_bubble_money");
            if (bub != null) { bub.filterMode = FilterMode.Point; buyBubbleSprite = Sprite.Create(bub, new Rect(0, 0, bub.width, bub.height), new Vector2(.5f, 0f), 16f); }
        }
    }

    void LoadSheet()
    {
        LoadBuyMoneySprites();
        if (sheet != null) return; // sudah termuat
        sheet = Resources.Load<Texture2D>(sheetResource);
        if (sheet == null)
        {
            characterCount = 0;
            Debug.LogWarning("NCGTapCustomerAnimator: sheet tidak ditemukan di Resources/" + sheetResource + ". Memakai kotak berwarna.");
            return;
        }

        sheet.filterMode = FilterMode.Point; // pixel art tetap tajam
        if (sheet.width % sheetColumns != 0 || sheet.height % sheetRows != 0)
            Debug.LogWarning("NCGTapCustomerAnimator: ukuran sheet " + sheet.width + "x" + sheet.height +
                " tidak pas dengan grid " + sheetColumns + "x" + sheetRows + " (seharusnya 320x576). " +
                "Kemungkinan Unity me-resize gambar: set Texture Type = Sprite (2D and UI), atau Non-Power of 2 = None.");

        charsPerRow = Mathf.Max(1, sheetColumns / framesPerDirection);
        int charRows = Mathf.Max(1, sheetRows / directionsPerCharacter);
        characterCount = charsPerRow * charRows;
    }

    /// <summary>16 sprite per karakter: index = arah * framesPerDirection + frame.</summary>
    Sprite[] GetFrames(int character)
    {
        Sprite[] list;
        if (frameCache.TryGetValue(character, out list)) return list;

        list = new Sprite[directionsPerCharacter * framesPerDirection];
        int blockCol = character % charsPerRow;
        int blockRow = character / charsPerRow;
        for (int d = 0; d < directionsPerCharacter; d++)
        {
            for (int f = 0; f < framesPerDirection; f++)
            {
                int col = blockCol * framesPerDirection + f;
                int rowFromTop = blockRow * directionsPerCharacter + d;
                // Sprite.Create memakai origin kiri-bawah, sheet dihitung dari kiri-atas.
                // Ukuran sel dihitung dari jumlah kolom/baris, jadi tetap pas walau gambar di-resize.
                float cw = sheet.width / (float)sheetColumns;
                float ch = sheet.height / (float)sheetRows;
                Rect r = new Rect(col * cw, sheet.height - (rowFromTop + 1) * ch, cw, ch);
                list[d * framesPerDirection + f] =
                    Sprite.Create(sheet, r, new Vector2(.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
            }
        }
        frameCache[character] = list;
        return list;
    }

    int PickCharacter()
    {
        if (allowedCharacters != null && allowedCharacters.Length > 0)
        {
            List<int> valid = new List<int>();
            foreach (int c in allowedCharacters) if (c >= 0 && c < characterCount) valid.Add(c);
            if (valid.Count > 0) return valid[Random.Range(0, valid.Count)];
        }
        return Random.Range(0, characterCount);
    }

    static void SetFrame(Npc n, int direction, int frame, int framesPerDir)
    {
        if (n.frames != null) n.img.sprite = n.frames[direction * framesPerDir + frame];
    }

    // ------------------------------------------------------------ animation

    IEnumerator Run(Npc n, int slot, int payout)
    {
        bool fromLeft = Random.value < .5f;
        float startX = fromLeft ? -spawnMargin : 1f + spawnMargin;
        float exitX = exitSameSide ? startX : (fromLeft ? 1f + spawnMargin : -spawnMargin);
        float counterX = counterAnchor.x + slotOffsets[slot];
        float y = counterAnchor.y;

        Place(n, startX, y, 0f);
        n.rt.gameObject.SetActive(true);

        yield return Walk(n, startX, counterX, y, walkInSeconds, true);    // 1. datang
        yield return Buy(n, counterX, y, payout);                         // 2. beli + bayar
        yield return Walk(n, counterX, exitX, y, walkOutSeconds, false);  // 3. pergi

        n.rt.gameObject.SetActive(false);
        slotUsed[slot] = false;
        pool.Enqueue(n);
    }

    IEnumerator Walk(Npc n, float fromX, float toX, float y, float duration, bool easeOut)
    {
        bool goingRight = toX >= fromX;
        n.facing = goingRight ? 1f : -1f;
        int dir = goingRight ? Right : Left;
        // Mode kotak tidak punya arah kiri/kanan, jadi dibalik lewat scale.
        n.rt.localScale = n.frames != null ? Vector3.one : new Vector3(n.facing, 1f, 1f);

        float t = 0f, anim = 0f;
        while (t < 1f)
        {
            float dt = Time.deltaTime;
            t += dt / Mathf.Max(.01f, duration);
            anim += dt;
            float k = Mathf.Clamp01(t);
            float e = easeOut ? 1f - (1f - k) * (1f - k) : k;

            float bob = 0f;
            if (n.frames != null)
                SetFrame(n, dir, (int)(anim * walkFps) % framesPerDirection, framesPerDirection);
            else
                bob = Mathf.Abs(Mathf.Sin(Time.time * bobSpeed)) * bobHeight;

            Place(n, Mathf.Lerp(fromX, toX, e), y, bob);
            yield return null;
        }
    }

    IEnumerator Buy(Npc n, float x, float y, int payout)
    {
        // Berhenti, menghadap pemain (depan), loncat kecil + animasi koin & uang pembayaran.
        SetFrame(n, Down, 0, framesPerDirection);
        n.rt.localScale = n.frames != null ? Vector3.one : new Vector3(n.facing, 1f, 1f);
        StartCoroutine(AnimateBuyMoney(x, y, payout));

        float t = 0f;
        while (t < buySeconds)
        {
            t += Time.deltaTime;
            float p = Mathf.Sin(Mathf.Clamp01(t / buySeconds) * Mathf.PI);
            Place(n, x, y, buyHop * p);
            yield return null;
        }
        Place(n, x, y, 0f);
    }

    IEnumerator AnimateBuyMoney(float ax, float ay, int payout)
    {
        if (container == null) yield break;

        GameObject fx = new GameObject("BuyMoneyFX", typeof(RectTransform));
        RectTransform fxRt = (RectTransform)fx.transform;
        fxRt.SetParent(container, false);
        fxRt.anchorMin = fxRt.anchorMax = new Vector2(ax, ay);
        fxRt.pivot = new Vector2(.5f, 0f);
        fxRt.anchoredPosition = new Vector2(0f, npcSize.y * .92f);
        fxRt.sizeDelta = Vector2.zero;

        // 1. Speech bubble pembayaran di atas kepala pelanggan
        Image bubbleImg = null;
        RectTransform bubbleRt = null;
        if (buyBubbleSprite != null)
        {
            GameObject bGo = new GameObject("Bubble", typeof(RectTransform));
            bubbleRt = (RectTransform)bGo.transform;
            bubbleRt.SetParent(fxRt, false);
            bubbleRt.anchorMin = bubbleRt.anchorMax = new Vector2(.5f, .5f);
            bubbleRt.pivot = new Vector2(.5f, 0f);
            bubbleRt.sizeDelta = new Vector2(84f, 72f);
            bubbleRt.anchoredPosition = new Vector2(0f, 6f);
            bubbleImg = bGo.AddComponent<Image>();
            bubbleImg.sprite = buyBubbleSprite;
            bubbleImg.preserveAspect = true;
            bubbleImg.raycastTarget = false;
        }

        // 2. Koin emas berputar & uang kertas melayang naik
        RectTransform[] coinRts = new RectTransform[2];
        Image[] coinImgs = new Image[2];
        float[] coinVx = { -38f, 40f };
        if (coinSpinFrames != null && coinSpinFrames.Length > 0)
        {
            for (int i = 0; i < 2; i++)
            {
                GameObject cGo = new GameObject("Coin" + i, typeof(RectTransform));
                coinRts[i] = (RectTransform)cGo.transform;
                coinRts[i].SetParent(fxRt, false);
                coinRts[i].anchorMin = coinRts[i].anchorMax = new Vector2(.5f, .5f);
                coinRts[i].sizeDelta = new Vector2(36f, 36f);
                coinImgs[i] = cGo.AddComponent<Image>();
                coinImgs[i].sprite = coinSpinFrames[0];
                coinImgs[i].preserveAspect = true;
                coinImgs[i].raycastTarget = false;
            }
        }

        RectTransform billRt = null;
        Image billImg = null;
        if (billSprite != null)
        {
            GameObject mGo = new GameObject("Bill", typeof(RectTransform));
            billRt = (RectTransform)mGo.transform;
            billRt.SetParent(fxRt, false);
            billRt.anchorMin = billRt.anchorMax = new Vector2(.5f, .5f);
            billRt.sizeDelta = new Vector2(44f, 33f);
            billImg = mGo.AddComponent<Image>();
            billImg.sprite = billSprite;
            billImg.preserveAspect = true;
            billImg.raycastTarget = false;
        }

        // 3. Teks "+Rp X" melayang naik
        Text payTxt = null;
        RectTransform payRt = null;
        if (payout > 0)
        {
            GameObject tGo = new GameObject("PayText", typeof(RectTransform));
            payRt = (RectTransform)tGo.transform;
            payRt.SetParent(fxRt, false);
            payRt.anchorMin = payRt.anchorMax = new Vector2(.5f, .5f);
            payRt.sizeDelta = new Vector2(180f, 34f);
            payRt.anchoredPosition = new Vector2(0f, 78f);
            payTxt = tGo.AddComponent<Text>();
            payTxt.text = "+Rp " + payout.ToString("N0");
            payTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            payTxt.fontSize = 20;
            payTxt.fontStyle = FontStyle.Bold;
            payTxt.alignment = TextAnchor.MiddleCenter;
            payTxt.color = new Color(1f, .92f, .30f, 1f);
            payTxt.raycastTarget = false;
            Outline ol = tGo.AddComponent<Outline>();
            ol.effectColor = new Color(.10f, .06f, .02f, .95f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
        }

        const float dur = 0.78f;
        float t = 0f;
        while (t < dur && fx != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float fade = u < 0.65f ? 1f : Mathf.Clamp01(1f - (u - 0.65f) / 0.35f);

            if (bubbleRt != null && bubbleImg != null)
            {
                float pop = u < 0.18f ? Mathf.Lerp(.4f, 1.12f, u / 0.18f) : (u < 0.30f ? Mathf.Lerp(1.12f, 1f, (u - 0.18f) / 0.12f) : 1f);
                bubbleRt.localScale = new Vector3(pop, pop, 1f);
                bubbleRt.anchoredPosition = new Vector2(0f, 6f + u * 26f);
                bubbleImg.color = new Color(1f, 1f, 1f, fade);
            }

            if (coinSpinFrames != null && coinSpinFrames.Length > 0)
            {
                int cf = ((int)(t * 12f)) % coinSpinFrames.Length;
                for (int i = 0; i < 2; i++)
                {
                    if (coinRts[i] == null || coinImgs[i] == null) continue;
                    float arcY = 20f + u * 115f - (u * u * 35f);
                    coinRts[i].anchoredPosition = new Vector2(coinVx[i] * u, arcY);
                    coinImgs[i].sprite = coinSpinFrames[(cf + i * 2) % coinSpinFrames.Length];
                    coinImgs[i].color = new Color(1f, 1f, 1f, fade);
                }
            }

            if (billRt != null && billImg != null)
            {
                float swayX = Mathf.Sin(t * 10f) * 14f;
                billRt.anchoredPosition = new Vector2(swayX, 26f + u * 105f);
                billRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 9f) * 16f);
                billImg.color = new Color(1f, 1f, 1f, fade);
            }

            if (payRt != null && payTxt != null)
            {
                payRt.anchoredPosition = new Vector2(0f, 78f + u * 64f);
                payTxt.color = new Color(1f, .92f, .30f, fade);
            }

            yield return null;
        }

        if (fx != null) Destroy(fx);
    }

    static void Place(Npc n, float ax, float ay, float bob)
    {
        n.rt.anchorMin = n.rt.anchorMax = new Vector2(ax, ay);
        n.rt.anchoredPosition = new Vector2(0f, bob);
    }

    Npc GetNpc()
    {
        Npc n = null;
        while (pool.Count > 0 && n == null)
        {
            Npc candidate = pool.Dequeue();
            if (candidate.rt != null) n = candidate;
        }
        if (n == null)
        {
            GameObject go = new GameObject("Customer", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(container, false);
            rt.pivot = new Vector2(.5f, 0f); // pivot di kaki
            rt.sizeDelta = npcSize;
            Image img = go.AddComponent<Image>();
            img.raycastTarget = false; // jangan menghalangi tap
            img.preserveAspect = true;
            n = new Npc { rt = rt, img = img };
        }

        if (sheet != null && characterCount > 0)
        {
            n.frames = GetFrames(PickCharacter());
            n.img.color = Color.white;
            n.img.sprite = n.frames[Down * framesPerDirection];
        }
        else
        {
            n.frames = null;
            n.img.sprite = null;
            n.img.color = fallbackColors[Random.Range(0, fallbackColors.Length)];
        }
        n.rt.localScale = Vector3.one;
        return n;
    }
}