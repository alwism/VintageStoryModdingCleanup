namespace ModdingCleanup.Config;

/// <summary>
///     One changed default of the server config, introduced in defaults revision <see cref="Version" />.
///     <see cref="Path" /> is the JSON path of the setting (for example "Scanner.ScanAreaRadiusBlocks"). Values are the
///     plain CLR values (int, double, bool, string).
/// </summary>
public sealed record DefaultChange(int Version, string Path, object OldDefault, object NewDefault);
