using System.IO;
using System.Text;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.db;

/// <summary>
///     Where the mod's SQLite files live. Not configurable (a server restart is the "apply").
///     VintagestoryData/ModData/moddingcleanup/&lt;world-id&gt;/cache.sqlite    (can be deleted any time, it is rebuilt)
///     VintagestoryData/ModData/moddingcleanup/&lt;world-id&gt;/history.sqlite  (permanent change log)
/// </summary>
public static class StoragePaths {
    public static string ForWorld(ICoreServerAPI sapi) {
        string worldId = sapi.WorldManager.SaveGame.SavegameIdentifier;
        string root = sapi.GetOrCreateDataPath("ModData");
        return Path.Combine(root, "moddingcleanup", Sanitize(worldId));
    }

    private static string Sanitize(string name) {
        if (string.IsNullOrWhiteSpace(name)) return "world";

        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
        return sb.ToString();
    }
}
