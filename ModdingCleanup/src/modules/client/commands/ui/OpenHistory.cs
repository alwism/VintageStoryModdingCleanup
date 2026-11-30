using ModdingCleanup.modules.client.gui;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.ui;

public static class OpenHistory {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        ctx.Dialogs.ToggleHub(HubTab.History);
        return TextCommandResult.Success();
    }
}
