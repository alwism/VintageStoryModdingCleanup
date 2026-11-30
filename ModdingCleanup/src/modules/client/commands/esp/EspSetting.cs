using System;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp;

/*
 * Changes one ESP preference, writes the client config file, applies it and refreshes the ESP.
 */
public static class EspSetting {
    public static TextCommandResult Change(ClientContext ctx, Action<EspSettings> change) {
        ClientConfig copy = ctx.Config.Current.Clone();
        change(copy.Esp);

        ConfigResult saved = ctx.Config.Save(copy);
        if (!saved.Success)
            return TextCommandResult.Error(string.Join("\n", saved.Errors.Count > 0
                ? saved.Errors
                : [
                    saved.Message
                ]));

        ConfigResult applied = ctx.Config.Reload();
        if (!applied.Success) return TextCommandResult.Error(applied.Message);

        ctx.Esp.Refilter();
        return TextCommandResult.Success(Msg.T("esp-setting-saved"));
    }
}
