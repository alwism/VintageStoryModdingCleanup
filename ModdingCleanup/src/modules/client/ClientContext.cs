using ModdingCleanup.Config;
using ModdingCleanup.modules.client.esp;
using ModdingCleanup.modules.client.gui;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client;

/*
 * Client Context
 */
public sealed class ClientContext {
    // RO
    public ICoreClientAPI Capi { get; }
    public ModLog Log { get; }
    public ConfigFileManager<ClientConfig> Config { get; }
    public EspService Esp { get; }
    public HistoryMarkService Marks { get; }
    public DialogManager Dialogs { get; }
    // RW
    public bool ServerIsAdmin { get; set; }
    public IClientNetworkChannel Channel { get; set; } = null!;
    public bool? ServerAuthorized { get; set; }
    public string? LastServerConfigJson { get; set; }
    public ProgressResponse? LastProgress { get; set; }
    // Helper
    public bool Connected => Channel != null && Channel.Connected;

    /*
     * Constructor
     */
    public ClientContext(ICoreClientAPI capi, ModLog log, ConfigFileManager<ClientConfig> config) {
        Capi = capi;
        Log = log;
        Config = config;
        Esp = new EspService(this);
        Marks = new HistoryMarkService(this);
        Dialogs = new DialogManager(this);
    }

    /*
     * Sends client only chat messages
     */
    public void Say(string message) {
        Capi.ShowChatMessage(message);
    }

    /*
     * Sends a packet if connected; tells the player otherwise. Returns true when sent.
     */
    public bool Send<T>(T packet) where T : class {
        if (!Connected) {
            Say(Msg.T("client-not-connected"));
            return false;
        }

        Channel.SendPacket(packet);
        return true;
    }
}
