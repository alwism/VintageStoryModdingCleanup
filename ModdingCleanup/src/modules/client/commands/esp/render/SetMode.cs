using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp.render;

public static class SetMode {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        string mode = (string) args[0];
        switch (mode.ToLowerInvariant()) {
            case "lines":
                mode = "Lines";
                break;
            case "highlight":
                mode = "Highlight";
                break;
            default:
                return TextCommandResult.Error(Msg.T("esp-mode-invalid"));
        }
        return EspSetting.Change(ctx, s => s.Mode = mode);
    }
}
