using System;
using ModdingCleanup.Config;
using ModdingCleanup.modules.client;
using ModdingCleanup.modules.client.hotkeys;
using ModdingCleanup.modules.client.network;
using ModdingCleanup.modules.common;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules;

/*
 * Client Module
 */
public sealed class Client : IDisposable {
    private readonly ICoreClientAPI _capi;
    private readonly ClientContext _ctx;
    private readonly ModLog _log;

    public ConfigFileManager<ClientConfig> Config => _ctx.Config;
    
    /*
     * Init Client
     */
    public Client(ICoreClientAPI capi) {
        _capi = capi;
        _log = new ModLog(capi.Logger, "client");
        var config = 
            new ConfigFileManager<ClientConfig>(
                capi, 
                _log, 
                ModConstants.ClientConfigFile, 
                ConfigValidator.Validate, 
                ClientConfig.CurrentVersion
            );
        _ctx = new ClientContext(capi, _log, config);
    }
    
    /*
     * Self Cleanup
     */
    public void Dispose() {
        _ctx.Esp.Dispose();
    }

    /*
     * Load config, Register Network packets, Dialogs, Client Commands and Hotkeys.
     */
    public void Start() {
        ConfigResult loaded = _ctx.Config.LoadAtStartup();
        if (loaded.Success) {
            _log.Info($"Config loaded from {_ctx.Config.FilePath} (revision {_ctx.Config.Revision}).");
        } else {
            _log.Info($"Config could not be loaded from {_ctx.Config.FilePath}.");
        }

        ClientNetwork.Register(_ctx);
        _ctx.Config.Applied += _ => _ctx.Esp.Refilter();

        foreach (
            GuiDialog dialog in new GuiDialog[] {
                _ctx.Dialogs.Hub,
                _ctx.Dialogs.ItemPicker,
                _ctx.Dialogs.Container
            }
        ) _capi.Gui.RegisterDialog(dialog);

        Commands.Register(_ctx);
        new AfkKeepAlive(_ctx).Start();
        ConfigBridge.AfterSave = () => _ctx.Config.Reload();
        
        new HotkeyManager(_ctx).Register();
        _ctx.Esp.Start();
        _ctx.Marks.Start();

        _log.Info($"Started. Protocol {ModConstants.ProtocolVersion}, command .{ModConstants.CommandRoot}.");
    }
}
