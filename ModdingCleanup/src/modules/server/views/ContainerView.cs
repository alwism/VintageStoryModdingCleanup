using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.server.views;

public static class ContainerView {
    public static ContainerOpenResponse OpenError(int x, int y, int z, string message) =>
        new() {
            Ok = false,
            Message = message,
            X = x,
            Y = y,
            Z = z
        };

    public static ContainerEditResponse EditError(ContainerEditRequest r, string message) =>
        new() {
            Ok = false,
            Message = message,
            X = r.X,
            Y = r.Y,
            Z = r.Z
        };
}
