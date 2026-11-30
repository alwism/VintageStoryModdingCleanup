using Vintagestory.API.Config;

namespace ModdingCleanup.modules.common;

/// <summary>Language helper. Keys live in assets/moddingcleanup/lang/en.json.</summary>
public static class Msg {
    /// <summary>
    ///     Translates a mod key (without the domain prefix). If you see a raw
    ///     "moddingcleanup:..." string in chat, the lang file was not loaded (check the assets origin).
    /// </summary>
    public static string T(string key, params object[] args) => Lang.Get(ModConstants.ModId + ":" + key, args);

    /// <summary>True when the lang file has this key.</summary>
    public static bool Has(string key) => Lang.HasTranslation(ModConstants.ModId + ":" + key);

    /// <summary>Translation of the key, or <paramref name="fallback" /> when the key does not exist (new ids from other versions).</summary>
    public static string TOr(string key, string fallback) => Has(key) ? T(key) : fallback;
}
