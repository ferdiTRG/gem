using System.Collections.Generic;
using UnityEngine;

// Loads card / album art from Assets/Resources/NCGAlbum and caches the sprites.
// File names: c_<id> = full card (320x448), t_<id> = album HD thumbnail (80x112), l_<id> = locked thumbnail (40x56).
public static class NCGCardArt
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string name)
    {
        Sprite s;
        if (cache.TryGetValue(name, out s) && s != null) return s;
        Texture2D t = Resources.Load<Texture2D>("NCGAlbum/" + name);
        if (t == null) { Debug.LogWarning("NCGAlbum/" + name + " not found in Resources."); return null; }
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100f);
        cache[name] = s;
        return s;
    }

    public static Sprite Full(string cardId) { return Get("c_" + cardId); }
    public static Sprite Thumb(string cardId, bool locked) { return Get((locked ? "l_" : "t_") + cardId); }
}
