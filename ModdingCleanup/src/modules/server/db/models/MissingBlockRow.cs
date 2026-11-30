namespace ModdingCleanup.modules.server.db.models;

/// <summary>A block in the world whose block id belongs to a missing (removed) block.</summary>
public sealed record MissingBlockRow(int X, int Y, int Z, string BlockCode, string ModId);
