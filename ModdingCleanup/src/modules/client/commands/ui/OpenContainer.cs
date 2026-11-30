using ModdingCleanup.modules.client.esp;
using ModdingCleanup.modules.common;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.ui;

public static class OpenContainer {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        EspTargeting.Target? target = EspTargeting.Pick(ctx);
        if (target == null) return TextCommandResult.Error(Msg.T("container-no-target"));

        ctx.Dialogs.Container.RequestOpen(target.X, target.Y, target.Z, target.TargetType);
        return TextCommandResult.Success();
    }
}
