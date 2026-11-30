using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.commands.esp.filter;

public static class SetMod {
    public static TextCommandResult Execute(TextCommandCallingArgs args, ClientContext ctx) {
        // "clear" removes the filter; otherwise the mod id is added (or removed when already listed).
        string mod = ((string) args[0]).ToLowerInvariant();
        return EspSetting.Change(ctx, s => {
            if (mod == "clear") s.ModIdFilter.Clear();
            else if (!s.ModIdFilter.Remove(mod)) s.ModIdFilter.Add(mod);
        });
    }
}
