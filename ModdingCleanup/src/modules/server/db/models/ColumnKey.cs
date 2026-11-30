namespace ModdingCleanup.modules.server.db.models;

/// <summary>Packs a chunk column (chunkX, chunkZ >= 0) into one long and back.</summary>
public static class ColumnKey {
    public static long Pack(int cx, int cz) => (uint) cx | (long) (uint) cz << 32;
    public static int X(long key) => (int) (key & 0xFFFFFFFF);
    public static int Z(long key) => (int) (key >> 32 & 0xFFFFFFFF);
}
