using System;
using ModdingCleanup.modules.client.gui.hub;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui;

/// <summary>The tabs of the hub, in display order.</summary>
public enum HubTab {
    Overview,
    Esp,
    Cache,
    History,
    Config
}

/// <summary>
///     The one admin window: a fixed-size dialog with five tabs (Overview, ESP, Cache, History, Config). The size never
///     changes between tabs. Each tab is one view class in gui/hub; this class owns the frame, the tab strips and the
///     routing of server packets and of the refresh tick to the right tab.
/// </summary>
public sealed class HubDialog : CleanupDialog {
    /// <summary>Content size of the window (below the title bar). Baseline: the former Progress window.</summary>
    public const double Width = 760;
    public const double Height = 560;
    private const double TabH = 36;
    private const double TabW = 140;
    private const double TabGap = 4;
    private const double SubH = 30;
    private const int TickMs = 250;

    private static readonly IconKind?[] TabIcons = { IconKind.Info, IconKind.Eye, IconKind.List, IconKind.Clock, IconKind.Gear };

    private readonly long _tickListener;
    private readonly HubTabView[] _tabs;
    private Action<int>? _subSelect;
    private TabStrip? _subStrip;
    private TabStrip? _mainStrip;

    public HubDialog(ClientContext ctx) : base(ctx) {
        Overview = new OverviewTab(ctx, this);
        Esp = new EspTab(ctx, this);
        Cache = new CacheTab(ctx, this);
        History = new HistoryTab(ctx, this);
        Config = new ConfigTab(ctx, this);
        _tabs = new HubTabView[] { Overview, Esp, Cache, History, Config };
        _tickListener = ctx.Capi.Event.RegisterGameTickListener(_ => OnTick(), TickMs);
    }

    public OverviewTab Overview { get; }
    public EspTab Esp { get; }
    public CacheTab Cache { get; }
    public HistoryTab History { get; }
    public ConfigTab Config { get; }

    /// <summary>The tab shown now (or last shown); the hub hotkey reopens it.</summary>
    public HubTab Current { get; private set; } = HubTab.Overview;

    private HubTabView Active => _tabs[(int) Current];

    /// <summary>The composed elements (null while the dialog was never built). Tabs use it to update texts in place.</summary>
    public GuiComposer? Composer => SingleComposer;

    public bool IsComposed => SingleComposer != null;

    public bool IsShowing(HubTab tab) => IsOpened() && Current == tab;

    public override void Dispose() {
        Ctx.Capi.Event.UnregisterGameTickListener(_tickListener);
        base.Dispose();
    }

    private void OnTick() {
        if (IsOpened()) Active.OnTick(Environment.TickCount64);
    }

    // ------------------------------------------------------------------ open / close / switch

    /// <summary>Opens the hub on a tab (or switches to it when it is already open).</summary>
    public void Show(HubTab tab) {
        bool wasOpen = IsOpened();
        Current = tab;
        if (wasOpen) {
            Build();
            Active.OnShow();
        } else {
            TryOpen();
        }
    }

    /// <summary>Hub hotkey: closes when open, otherwise opens the last used tab.</summary>
    public override void Toggle() {
        if (IsOpened()) TryClose();
        else Show(Current);
    }

    /// <summary>Command for one tab: closes the hub when that tab is showing, otherwise shows it.</summary>
    public void Toggle(HubTab tab) {
        if (IsShowing(tab)) TryClose();
        else Show(tab);
    }

    public override bool TryOpen() {
        bool opened = base.TryOpen();
        Active.OnShow();
        return opened;
    }

    protected override void OnEnter() => Active.OnEnter();

    /// <summary>Rebuilds the window when this tab is the one being shown.</summary>
    public void RebuildIf(HubTabView tab) {
        if (IsOpened() && ReferenceEquals(tab, Active)) Build();
    }

    // ------------------------------------------------------------------ frame

    protected override void Build() {
        GuiComposer c = Begin("moddingcleanup-hub", Msg.T("gui-hub-title"));

        // Invisible full-size element: the dialog background fits its children, so this keeps one size for every tab.
        c.AddStaticCustomDraw(UiKit.R(0, 0, Width, Top + Height), (_, _, _) => { });

        _subStrip = null;
        _subSelect = null;

        string[] labels = new string[_tabs.Length];
        for (int i = 0; i < labels.Length; i++)
            labels[i] = Msg.T("gui-tab-" + _tabs[i].Id.ToString().ToLowerInvariant());
        _mainStrip = new TabStrip(labels, TabIcons, Width, TabH, TabW, TabGap) { Selected = (int) Current };
        _mainStrip.Add(c, 0, Top);
        for (int i = 0; i < _tabs.Length; i++)
            c.Hover(Msg.T("gui-tab-" + _tabs[i].Id.ToString().ToLowerInvariant() + "-hover"),
                i * (TabW + TabGap), Top, TabW, TabH);

        double contentY = Top + TabH + 10;
        Active.Build(c, 0, contentY, Width, Top + Height - contentY);

        End(c);
        Active.AfterCompose(SingleComposer);
    }

    /// <summary>
    ///     A second, smaller row of tabs inside a tab (used by the Config tab). Drawn like the main tabs; the hub
    ///     handles the mouse and calls <paramref name="onSelect" /> with the clicked index. The strip is
    ///     <see cref="SubHeight" /> high.
    /// </summary>
    public void AddSubTabs(GuiComposer c, double x, double y, double w, string[] labels, IconKind?[] icons, int selected,
        Action<int> onSelect) {
        _subSelect = onSelect;
        double gap = 3;
        double tabW = Math.Floor((w - (labels.Length - 1) * gap) / labels.Length);
        _subStrip = new TabStrip(labels, icons, w, SubH, tabW, gap) { Selected = selected };
        _subStrip.Add(c, x, y);
    }

    /// <summary>Height of the sub-tab strip.</summary>
    public static double SubHeight => SubH;

    public override void OnMouseDown(MouseEvent args) {
        NoteClick(args);
        if (IsOpened() && _mainStrip != null) {
            int index = _mainStrip.HitTest(args.X, args.Y);
            if (index >= 0) {
                if (index != (int) Current) Show((HubTab) index);
                args.Handled = true;
                return;
            }
        }

        if (IsOpened() && _subStrip != null && _subSelect != null) {
            int index = _subStrip.HitTest(args.X, args.Y);
            if (index >= 0) {
                _subSelect(index);
                args.Handled = true;
                return;
            }
        }

        base.OnMouseDown(args);
    }

    // ------------------------------------------------------------------ packets (routed to the owning tab)

    public void OnProgress(ProgressResponse r) => Overview.OnProgress(r);
    public void OnDryRun(DryRunResponse r) => Overview.OnDryRun(r);
    public void OnCachePage(CachePageResponse r) => Cache.OnPage(r);
    public void OnHistoryPage(HistoryPageResponse r) => History.OnPage(r);

    public void OnSuggest(SuggestResponse r) {
        if (r.Scope == 0) Cache.OnSuggest(r, SingleComposer);
        else History.OnSuggest(r, SingleComposer);
    }
}
