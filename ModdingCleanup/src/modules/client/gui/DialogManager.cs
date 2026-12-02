namespace ModdingCleanup.modules.client.gui;

/// <summary>Creates the dialogs once and gives the rest of the client access to them.</summary>
public sealed class DialogManager {
    public DialogManager(ClientContext ctx) {
        Hub = new HubDialog(ctx);
        ItemPicker = new ItemPickerDialog(ctx);
        Container = new ContainerDialog(ctx);
        DryRun = new DryRunDialog(ctx);
        Suggest = new SuggestDialog(ctx);
        // windows can be moved over each other: keep the icon visibility up to date
        ctx.Capi.Event.RegisterGameTickListener(_ => RefreshIcons(), 150);
    }

    private int _counter;

    /// <summary>Marks a window as the most recently used one (it is in front of the others).</summary>
    public void Activate(CleanupDialog dialog) {
        dialog.Activated = ++_counter;
        RefreshIcons();
    }

    /// <summary>A window draws its item icons only while no open window that is in front of it overlaps it.</summary>
    public void RefreshIcons() {
        CleanupDialog[] all = { Hub, ItemPicker, Container, DryRun, Suggest };
        foreach (CleanupDialog d in all) {
            if (!d.IsOpened() || !d.TryGetRect(out double x, out double y, out double w, out double h)) continue;

            bool covered = false;
            foreach (CleanupDialog e in all) {
                if (e == d || !e.IsOpened() || e.Activated <= d.Activated || !e.TryGetRect(out double ex, out double ey, out double ew, out double eh))
                    continue;

                if (x < ex + ew && ex < x + w && y < ey + eh && ey < y + h) covered = true;
            }

            d.IconsVisible = !covered;
        }
    }

    /// <summary>The admin window: Overview, ESP, Cache, History and Config tabs.</summary>
    public HubDialog Hub {
        get;
    }
    public ItemPickerDialog ItemPicker {
        get;
    }
    public ContainerDialog Container {
        get;
    }
    public DryRunDialog DryRun {
        get;
    }
    public SuggestDialog Suggest {
        get;
    }

    /// <summary>Hub hotkey: closes the hub when open, otherwise opens the last used tab.</summary>
    public void ToggleHub() => Hub.Toggle();

    /// <summary>Toggles one specific tab (commands).</summary>
    public void ToggleHub(HubTab tab) => Hub.Toggle(tab);
}
