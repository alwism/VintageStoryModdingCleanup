namespace ModdingCleanup.modules.common;

/// <summary>Identifiers shared by the server and client halves of the mod.</summary>
public static class ModConstants {
    public const string ModId = "moddingcleanup";

    /// <summary>Network channel name. Must be identical on server and client.</summary>
    public const string ChannelName = "moddingcleanup";

    /// <summary>
    ///     Bumped whenever the packet layout changes incompatibly. Reported in the status response
    ///     so a client can warn about a mismatch.
    /// </summary>
    public const int ProtocolVersion = 6;

    /// <summary>Custom privilege. Server admins (controlserver) are always authorized as well.</summary>
    public const string PrivilegeCode = "cleanup";

    public const string ServerConfigFile = "moddingcleanup-server.json";
    public const string RulesConfigFile = "moddingcleanup-rules.json";
    public const string ClientConfigFile = "moddingcleanup-client.json";

    public const string CommandRoot = "mcl";

    public const string LogPrefix = "[mcl] ";
}
