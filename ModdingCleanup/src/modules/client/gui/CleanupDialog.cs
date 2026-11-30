using System.Collections.Generic;
using ModdingCleanup.modules.client.esp;
using ModdingCleanup.modules.client.gui.widgets;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.gui;

/// <summary>Shared plumbing of all dialogs: centered dialog with a title bar and fixed-layout children.</summary>
public abstract class CleanupDialog(ClientContext ctx) : GuiDialog(ctx.Capi) {
    /// <summary>First child row below the title bar.</summary>
    protected const double Top = UiScale.TitleH;

    protected readonly ClientContext Ctx = ctx;

    public override string ToggleKeyCombinationCode => null!;

    public override bool PrefersUngrabbedMouse => true;

    protected static CairoFont Text => UiKit.Font;

    public override void Toggle() {
        if (IsOpened()) TryClose();
        else TryOpen();
    }

    public override bool TryOpen() {
        Build();
        bool opened = base.TryOpen();
        Ctx.Dialogs.Activate(this);
        return opened;
    }

    // ------------------------------------------------------------------ item icons

    private readonly List<StackIcons> _iconSets = new();

    /// <summary>Order in which the windows were last opened or clicked (higher = in front). Set by <see cref="DialogManager" />.</summary>
    public int Activated { get; set; }

    /// <summary>
    ///     False while another of our windows that is in front covers this one: the game's item rendering has no notion of
    ///     windows (icons would show through the window in front), so a covered window simply draws no icons.
    /// </summary>
    public bool IconsVisible { get; set; } = true;

    /// <summary>Registers the icon set built for the current composer (dropped again on the next build).</summary>
    public void Track(StackIcons icons) => _iconSets.Add(icons);

    public override void OnRenderGUI(float deltaTime) {
        base.OnRenderGUI(deltaTime);
        if (!IconsVisible || !IsOpened()) return;

        foreach (StackIcons icons in _iconSets) icons.Render();
    }

    /// <summary>The window's rectangle in pixels (false while it has no composer).</summary>
    public bool TryGetRect(out double x, out double y, out double w, out double h) {
        ElementBounds? b = SingleComposer?.Bounds;
        x = b?.absX ?? 0;
        y = b?.absY ?? 0;
        w = b?.OuterWidth ?? 0;
        h = b?.OuterHeight ?? 0;
        return b != null && w > 0 && h > 0;
    }

    /// <summary>A click inside an unhandled window brings it to the front of the icon order.</summary>
    protected void NoteClick(MouseEvent args) {
        if (args.Handled || !IsOpened() || !TryGetRect(out double x, out double y, out double w, out double h)) return;

        if (args.X >= x && args.X <= x + w && args.Y >= y && args.Y <= y + h) Ctx.Dialogs.Activate(this);
    }

    /// <summary>Called when Enter is pressed while the dialog has the focus (used by the search fields).</summary>
    protected virtual void OnEnter() { }

    public override void OnKeyDown(KeyEvent args) {
        base.OnKeyDown(args);
        if (IsOpened() && (args.KeyCode == (int) GlKeys.Enter || args.KeyCode == (int) GlKeys.KeypadEnter)) OnEnter();
    }

    /// <summary>(Re)composes the dialog contents. Called on open and whenever the data changed.</summary>
    protected abstract void Build();

    /// <summary>Rebuilds while open, keeps closed dialogs closed.</summary>
    protected void RebuildIfOpen() {
        if (IsOpened()) Build();
    }

    protected GuiComposer Begin(string name, string title) {
        _iconSets.Clear();
        UiScale.Update(Ctx); // the player's interface scale (and the screen size) may have changed since the last build
        ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
        ElementBounds bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
        bg.BothSizing = ElementSizing.FitToChildren;

        return capi.Gui.CreateCompo(name, dialogBounds)
            .AddShadedDialogBG(bg)
            .AddDialogTitleBar(title, () => TryClose())
            .BeginChildElements(bg);
    }

    protected void End(GuiComposer composer) {
        SingleComposer?.Dispose();
        SingleComposer = composer.EndChildElements().Compose();
    }

    protected static ElementBounds R(double x, double y, double w, double h) => UiKit.R(x, y, w, h);

    protected static CairoFont Colored(string hex) => UiKit.Colored(ColourHelper.ToDoubles(hex));
}
