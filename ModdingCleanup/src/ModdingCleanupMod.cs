using ModdingCleanup.modules;
using ModdingCleanup.modules.client;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModdingCleanup;

public sealed class ModdingCleanup : ModSystem {
    private Client? _client;
    private Server? _server;

    public override void StartPre(ICoreAPI api) {
        // Config Lib / ConfigKit want registrations before assets load; client settings only.
        if (api.Side == EnumAppSide.Client) ConfigBridge.Register(api);
    }

    public override void StartServerSide(ICoreServerAPI api) {
        _server = new Server(api, Mod.Info.Version);
        _server.Start();
    }

    public override void StartClientSide(ICoreClientAPI api) {
        _client = new Client(api);
        _client.Start();
    }

    public override void Dispose() {
        _server?.Dispose();
        _client?.Dispose();
        ConfigBridge.Reset();
        base.Dispose();
    }
}
