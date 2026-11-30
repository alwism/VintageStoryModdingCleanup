using System;
using System.Collections.Generic;
using System.Linq;

namespace ModdingCleanup.Config;

/// <summary>
///     The table of default changes between releases. A server whose config acknowledged an older defaults revision is
///     asked once what to do with every entry that is newer and whose current value differs from the new default
///     (see DefaultsService).
///     To change a default in a release: change it in ServerConfig AND append an entry here with the next revision
///     number. Never edit or remove released entries.
/// </summary>
public static partial class DefaultChanges {
    private static readonly Lazy<IReadOnlyList<DefaultChange>> Table = new(Build);

    /// <summary>Released changes (none yet: revision 1 is the first release).</summary>
    private static IEnumerable<DefaultChange> Released() => Array.Empty<DefaultChange>();

    public static IReadOnlyList<DefaultChange> All => Table.Value;

    /// <summary>The defaults revision of this build. A new or fully answered config stores this number.</summary>
    public static int Current => Math.Max(1, All.Count == 0 ? 1 : All.Max(c => c.Version));

    private static IReadOnlyList<DefaultChange> Build() {
        var list = new List<DefaultChange>(Released());
        AddTestEntries(list);
        return list;
    }

    /// <summary>Hook for a local test file (see DefaultChangesTest.cs). Not implemented in release builds.</summary>
    static partial void AddTestEntries(List<DefaultChange> list);
}
