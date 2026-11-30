using System;
using System.Collections.Generic;
using ModdingCleanup.modules.client.gui;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.hub;

/// <summary>Base of one tab of the hub: it builds its content into the hub's composer and receives its data packets.</summary>
public abstract class HubTabView {
    /// <summary>Actions that give controls their start value; they can only run after the composer exists.</summary>
    protected readonly List<Action<GuiComposer>> Post = new();

    protected HubTabView(ClientContext ctx, HubDialog hub) {
        Ctx = ctx;
        Hub = hub;
    }

    protected ClientContext Ctx { get; }
    protected HubDialog Hub { get; }

    public abstract HubTab Id { get; }

    /// <summary>The tab was selected or the hub opened on it: ask the server for what it shows.</summary>
    public virtual void OnShow() { }

    /// <summary>Enter was pressed while the hub is open on this tab.</summary>
    public virtual void OnEnter() { }

    /// <summary>
    ///     Called about four times a second while the hub is open on this tab (never while it is closed or another
    ///     tab shows). <paramref name="nowMs" /> is a monotonic millisecond clock. Tabs that refresh themselves use it.
    /// </summary>
    public virtual void OnTick(long nowMs) { }

    /// <summary>Adds the tab's elements. (x, y) is the top-left corner of the content area, w and h its size.</summary>
    public abstract void Build(GuiComposer c, double x, double y, double w, double h);

    /// <summary>Runs after Compose: sets the start values of inputs and switches.</summary>
    public void AfterCompose(GuiComposer c) {
        foreach (Action<GuiComposer> action in Post) action(c);
        Post.Clear();
        AfterBuilt(c);
    }

    protected virtual void AfterBuilt(GuiComposer c) { }

    protected void Rebuild() => Hub.RebuildIf(this);
}
