using System;
using ModdingCleanup.modules.client.esp;
using ModdingCleanup.modules.common;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.hotkeys;

/*
 * Manage hotkeys
 */
public sealed class HotkeyManager {
    private readonly ClientContext _ctx;
    public HotkeyManager(ClientContext ctx) { _ctx = ctx; }
    
    public void Register() {
        Bind(
            "mcl-hub", 
            "Modding Cleanup: hub (progress, cache, history, config)", 
            GlKeys.F6,
            () => _ctx.Dialogs.ToggleHub()
        );
        Bind(
            "mcl-esp-toggle", 
            "Modding Cleanup: toggle ESP", 
            GlKeys.F7,
            () => _ctx.Esp.Toggle()
        );
        Bind(
            "mcl-container-remote",
            "Modding Cleanup: open container remotely",
            GlKeys.F8,
            OpenRemoteContainer
        );
    }

    // ------------------------------------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------------------------------------
    /*
     * Handle target priority on Remote Open
     */
    public void OpenRemoteContainer() {
        EspTargeting.Target? target = EspTargeting.Pick(_ctx);
        if (target == null) {
            _ctx.Say(Msg.T("container-no-target"));
            return;
        }
        _ctx.Dialogs.Container.RequestOpen(target.X, target.Y, target.Z, target.TargetType);
    }

    private void Bind(string code, string description, GlKeys defaultKey, Action action) {
        _ctx.Capi.Input.RegisterHotKey(code, description, defaultKey, HotkeyType.GUIOrOtherControls);
        _ctx.Capi.Input.SetHotKeyHandler(code, _ => {
            action();
            return true;
        });
    }
}
