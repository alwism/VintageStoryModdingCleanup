using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using ModdingCleanup.modules.server.network.handlers;
using Vintagestory.API.Server;

namespace ModdingCleanup.modules.server.network;

/// <summary>Registers the channel and routes every packet to its handler class.</summary>
public static class ServerNetwork {
    public static void Register(ServerContext ctx) {
        IServerNetworkChannel channel = ctx.Sapi.Network.RegisterChannel(ModConstants.ChannelName);
        PacketRegistry.Register(channel);
        ctx.Channel = channel;

        channel.SetMessageHandler<PingRequest>((from, r) => PingHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<StatusRequest>((from, r) => StatusHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ConfigGetRequest>((from, r) => ConfigGetHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ConfigSaveRequest>((from, r) => ConfigSaveHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ConfigApplyRequest>((from, r) => ConfigApplyHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<CachePageRequest>((from, r) => CachePageHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<EspRequest>((from, r) => EspHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ProgressRequest>((from, r) => ProgressHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ActionRequest>((from, r) => ActionHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<DryRunRequest>((from, r) => DryRunHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ContainerOpenRequest>((from, r) => ContainerOpenHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ContainerEditRequest>((from, r) => ContainerEditHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<DefaultsGetRequest>((from, r) => DefaultsHandler.Get(ctx, from));
        channel.SetMessageHandler<DefaultsDecideRequest>((from, r) => DefaultsHandler.Decide(ctx, from, r));
        channel.SetMessageHandler<HistoryPageRequest>((from, r) => HistoryPageHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<ActivityPingRequest>((from, r) => ActivityPingHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<MissingCodesRequest>((from, r) => MissingCodesHandler.Handle(ctx, from, r));
        channel.SetMessageHandler<SuggestRequest>((from, r) => SuggestHandler.Handle(ctx, from, r));
    }
}
