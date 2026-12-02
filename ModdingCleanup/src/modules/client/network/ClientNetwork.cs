using ModdingCleanup.modules.client.network.handlers;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.network;

/*
 * Registers the channel and routes every response to its handler class
 */
public static class ClientNetwork {
    public static void Register(ClientContext ctx) {
        IClientNetworkChannel channel = ctx.Capi.Network.RegisterChannel(ModConstants.ChannelName);
        PacketRegistry.Register(channel);
        ctx.Channel = channel;

        // Network
        channel.SetMessageHandler<ActionResponse>(r => ActionResponseHandler.Handle(ctx, r));
        channel.SetMessageHandler<ConfigGetResponse>(r => ConfigGetResponseHandler.Handle(ctx, r));
        channel.SetMessageHandler<ConfigResultResponse>(r => ConfigResultResponseHandler.Handle(ctx, r));
        channel.SetMessageHandler<DefaultsResponse>(r => DefaultsResponseHandler.Handle(ctx, r));
        channel.SetMessageHandler<PingResponse>(r => PingResponseHandler.Handle(ctx, r));
        channel.SetMessageHandler<ProgressResponse>(r => ProgressResponseHandler.Handle(ctx, r));
        channel.SetMessageHandler<StatusResponse>(r => StatusResponseHandler.Handle(ctx, r));
        
        // Dialogs
        channel.SetMessageHandler<CachePageResponse>(r => ctx.Dialogs.Hub.OnCachePage(r));
        channel.SetMessageHandler<DryRunResponse>(r => ctx.Dialogs.Hub.OnDryRun(r));
        channel.SetMessageHandler<ContainerOpenResponse>(r => ctx.Dialogs.Container.OnOpen(r));
        channel.SetMessageHandler<ContainerEditResponse>(r => ctx.Dialogs.Container.OnEdit(r));
        channel.SetMessageHandler<HistoryPageResponse>(r => ctx.Dialogs.Hub.OnHistoryPage(r));
        channel.SetMessageHandler<MissingCodesResponse>(r => ctx.Dialogs.Suggest.OnCodes(r));
        channel.SetMessageHandler<SuggestResponse>(r => ctx.Dialogs.Hub.OnSuggest(r));
        
        // ESP
        channel.SetMessageHandler<EspResponse>(r => ctx.Esp.OnResponse(r));
    }
}
