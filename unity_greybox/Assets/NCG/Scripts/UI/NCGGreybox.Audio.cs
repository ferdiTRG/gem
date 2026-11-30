using UnityEngine;

// Background music controller (WebGL autoplay-safe: only starts after the first user tap/click).
// Plays bgm_sell on hub/sell screens and bgm_battle during boss duels.
public partial class NCGGreybox
{
    const string BgmMutedPrefKey = "NCG_BgmMuted_v1";

    AudioSource bgmSource;
    AudioClip bgmSellClip, bgmBattleClip;
    bool bgmUnlocked;
    bool bgmMuted;
    string activeBgmName = "";

    void InitBgmState()
    {
        bgmMuted = PlayerPrefs.GetInt(BgmMutedPrefKey, 0) == 1;
    }

    void EnsureBgmSource()
    {
        if (bgmSource != null) return;
        GameObject go = new GameObject("NCG_BGM");
        go.transform.SetParent(transform, false);
        bgmSource = go.AddComponent<AudioSource>();
        bgmSource.loop = true;
        bgmSource.playOnAwake = false;
        bgmSource.spatialBlend = 0f;
        bgmSource.volume = 0.42f;
    }

    void UnlockBgmOnFirstTap()
    {
        if (!bgmUnlocked)
        {
            bgmUnlocked = true;
            InitBgmState();
        }
        if (isLoggedIn && !bgmMuted)
        {
            if (string.IsNullOrEmpty(activeBgmName)) PlaySellBgm();
            else if (bgmSource != null && !bgmSource.isPlaying && bgmSource.clip != null) bgmSource.Play();
        }
    }

    void PlayBgmClip(string name, AudioClip clip)
    {
        activeBgmName = name;
        if (!bgmUnlocked || bgmMuted || clip == null) return;
        EnsureBgmSource();
        if (bgmSource.clip == clip && bgmSource.isPlaying) return;
        bgmSource.clip = clip;
        bgmSource.Play();
    }

    void PlaySellBgm()
    {
        if (bgmSellClip == null) bgmSellClip = Resources.Load<AudioClip>("NCGAudio/bgm_sell");
        PlayBgmClip("sell", bgmSellClip);
    }

    void PlayBattleBgm()
    {
        if (bgmBattleClip == null) bgmBattleClip = Resources.Load<AudioClip>("NCGAudio/bgm_battle");
        PlayBgmClip("battle", bgmBattleClip);
    }

    void StopBgm()
    {
        activeBgmName = "";
        if (bgmSource != null && bgmSource.isPlaying) bgmSource.Stop();
    }

    bool IsBgmMuted() { return bgmMuted; }

    void ToggleBgmMute()
    {
        bgmUnlocked = true;
        bgmMuted = !bgmMuted;
        PlayerPrefs.SetInt(BgmMutedPrefKey, bgmMuted ? 1 : 0);
        PlayerPrefs.Save();
        if (bgmMuted)
        {
            if (bgmSource != null && bgmSource.isPlaying) bgmSource.Pause();
        }
        else
        {
            if (activeBgmName == "battle") PlayBattleBgm();
            else PlaySellBgm();
        }
    }
}
