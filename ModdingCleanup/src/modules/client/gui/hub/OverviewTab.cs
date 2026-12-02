using System;
using System.Collections.Generic;
using Cairo;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.gui.hub;

/// <summary>
///     Overview tab: status indicator, scan and autofire statistics, cache counts. Buttons are in two separate groups:
///     "Information" (refresh, dry run and the scanner, which only gather information) and "Actions" (autofire, which
///     changes the world). The numbers refresh themselves once a second while this tab is showing; the Refresh
///     button asks at once (never more often than every 100 ms).
/// </summary>
public sealed class OverviewTab : HubTabView {
    /// <summary>Shortest time between two requests (not configurable on purpose: it only protects the server).</summary>
    private const long RefreshCooldownMs = 100;

    /// <summary>Automatic refresh while the tab is showing.</summary>
    private const long AutoRefreshMs = 1000;

    private const double ColW = 370;
    private const double LabelW = 150;
    private const double RightLabelW = 215;

    private double _autofireFraction;
    private string _dryRunText = "";
    private long _lastAutoMs;
    private long _lastRefreshMs;
    private double _scanFraction;
    private string _updated = "";

    public OverviewTab(ClientContext ctx, HubDialog hub) : base(ctx, hub) { }

    public override HubTab Id => HubTab.Overview;

    public override void OnShow() {
        _lastAutoMs = Environment.TickCount64;
        Refresh();
    }

    public override void OnTick(long nowMs) {
        if (nowMs - _lastAutoMs < AutoRefreshMs) return;

        _lastAutoMs = nowMs;
        Refresh();
    }

    /// <summary>Asks for fresh numbers. Ignored when called again within the cooldown.</summary>
    public void Refresh() {
        long now = Environment.TickCount64;
        if (now - _lastRefreshMs < RefreshCooldownMs || !Ctx.Connected) return;

        _lastRefreshMs = now;
        Ctx.Channel.SendPacket(new ProgressRequest());
    }

    // ------------------------------------------------------------------ layout

    public override void Build(GuiComposer c, double x, double y, double w, double h) {
        // ---- status header: dot (drawn), verdict and detail (real text elements), time of the last update
        var (_, title, detail) = Status(Ctx.LastProgress);
        c.AddDynamicCustomDraw(UiKit.R(x, y, 52, 52), DrawDot, "status");
        // tall enough for the big title font (a 28 high box cut the bottom of letters like "All Done")
        c.Dyn(title, UiKit.Scaled(CairoFont.WhiteMediumText()), UiKit.R(x + 62, y - 2, 440, 38), "status-title");
        c.Dyn(detail, UiKit.Dim, UiKit.R(x + 62, y + 36, 440, 22), "status-detail");
        c.Dyn("", UiKit.Dim, UiKit.R(x + 510, y + 18, 250, 22), "updated");

        double top = y + 70;

        // ---- left column: scan and autofire
        Section(c, x, top, Msg.T("ov-scan"), IconKind.Eye);
        c.AddDynamicCustomDraw(UiKit.R(x, top + 26, ColW, 14), (cr, _, _) => Bar(cr, _scanFraction, Icons.Blue), "scan-bar");
        string[] scanRows = { "scan-state", "scan-cols", "scan-speed", "scan-eta", "scan-backlog" };
        for (int i = 0; i < scanRows.Length; i++) Row(c, x, top + 48 + i * 22, scanRows[i], ColW, LabelW);

        double af = top + 48 + scanRows.Length * 22 + 14;
        Section(c, x, af, Msg.T("ov-autofire"), IconKind.Gear);
        c.AddDynamicCustomDraw(UiKit.R(x, af + 26, ColW, 14), (cr, _, _) => Bar(cr, _autofireFraction, Icons.Yellow),
            "af-bar");
        string[] afRows = { "af-state", "af-phase", "af-batch", "af-cols", "af-done", "af-skipped", "af-failed", "af-eta" };
        for (int i = 0; i < afRows.Length; i++) Row(c, x, af + 48 + i * 22, afRows[i], ColW, LabelW);

        // ---- right column: cache counts, information group, actions group
        double rx = x + ColW + 20;
        double rw = w - ColW - 20;
        Section(c, rx, top, Msg.T("ov-cache"), IconKind.List, rw);
        Row(c, rx, top + 28, "c-blocks", rw, RightLabelW);
        Row(c, rx, top + 50, "c-slots", rw, RightLabelW);

        // Three boxes, each with a title that says what its buttons do and ONE row of equally wide buttons:
        // Information (reads only), Scanner (reads the save, fills the cache), Autofire (changes the world).
        double by = top + 76;

        double ih = 140;
        Box(c, rx, by, rw, ih, IconKind.Info, Icons.Blue, Msg.T("ov-group-info"), null);
        ButtonRow(c, rx, by + 34, rw, new (string, string, ActionConsumable)[] {
            (Msg.T("ov-refresh"), Msg.T("ov-refresh-hover"), () => {
                Refresh();
                return true;
            }),
            (Msg.T("ov-dryrun"), Msg.T("ov-dryrun-hover"), () => {
                _dryRunText = Msg.T("gui-loading");
                UiKit.SetDyn(Hub.Composer, "dryrun", _dryRunText);
                Ctx.Send(new DryRunRequest());
                return true;
            }),
            (Msg.T("ov-dryrun-report"), Msg.T("ov-dryrun-report-hover"), () => {
                if (!Ctx.Dialogs.DryRun.Reopen()) _dryRunText = Msg.T("ov-dryrun-none");
                SetText("dryrun", _dryRunText);
                return true;
            })
        });
        c.Dyn(_dryRunText, UiKit.Dim, UiKit.R(rx + 10, by + 72, rw - 20, ih - 76), "dryrun");
        by += ih + 10;

        double sh = 80;
        Box(c, rx, by, rw, sh, IconKind.Eye, Icons.Blue, Msg.T("ov-group-scan"), Msg.T("ov-group-scan-hover"));
        ButtonRow(c, rx, by + 34, rw, new (string, string, ActionConsumable)[] {
            (Msg.T("ov-start"), Msg.T("ov-scan-start-hover"), () => Do("scan-start")),
            (Msg.T("ov-stop"), Msg.T("ov-scan-stop-hover"), () => Do("scan-stop")),
            (Msg.T("ov-area"), Msg.T("ov-scan-area-hover"), () => Do("scan-area"))
        });
        by += sh + 10;

        // Autofire changes the world: tinted so it cannot be mistaken for the boxes above.
        double ah = 80;
        double ay = by;
        c.AddStaticCustomDraw(UiKit.R(rx, ay, rw, ah), (cr, _, b) => {
            Gfx.Begin(cr, b);
            Gfx.Rect(cr, 0, 0, Gfx.W(b), Gfx.H(b), new[] { 0.75, 0.20, 0.15, 0.16 });
            Gfx.End(cr);
        });
        Box(c, rx, ay, rw, ah, IconKind.Warning, Icons.Orange, Msg.T("ov-group-actions"), Msg.T("ov-group-actions-hover"));
        ButtonRow(c, rx, ay + 34, rw, new (string, string, ActionConsumable)[] {
            (Msg.T("ov-start"), Msg.T("ov-af-start-hover"), () => Do("autofire-start")),
            (Msg.T("ov-pause"), Msg.T("ov-af-pause-hover"), () => Do("autofire-pause")),
            (Msg.T("ov-resume"), Msg.T("ov-af-resume-hover"), () => Do("autofire-resume")),
            (Msg.T("ov-stop"), Msg.T("ov-af-stop-hover"), () => Do("autofire-stop"))
        });
    }

    /// <summary>A bordered box with an icon and a one-line title.</summary>
    private static void Box(GuiComposer c, double x, double y, double w, double h, IconKind icon, double[] color,
        string title, string? hover) {
        c.Box(x, y, w, h);
        c.AddIcon(icon, UiKit.R(x + 10, y + 8, 16, 16), color);
        // one line only: cut to the box so a long title can never run into the buttons
        c.Txt(Gfx.Cut(UiKit.Font, title, w - 48), UiKit.Font, UiKit.R(x + 34, y + 8, w - 44, 20));
        if (!string.IsNullOrEmpty(hover)) c.Hover(hover, x, y, w, 30, 320);
    }

    /// <summary>One row of equally wide buttons that fills the box (10 px margin, 6 px gaps).</summary>
    private static void ButtonRow(GuiComposer c, double x, double y, double w,
        (string Text, string Hover, ActionConsumable Click)[] buttons) {
        const double margin = 10, gap = 6;
        double bw = (w - 2 * margin - (buttons.Length - 1) * gap) / buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
            c.TextButton(x + margin + i * (bw + gap), y, bw, 30, buttons[i].Text, buttons[i].Hover, buttons[i].Click);
    }

    protected override void AfterBuilt(GuiComposer c) {
        if (Ctx.LastProgress != null) Apply(Ctx.LastProgress);
        else SetText("updated", "");
    }

    private static void Section(GuiComposer c, double x, double y, string title, IconKind icon, double w = ColW) {
        c.AddIcon(icon, UiKit.R(x, y + 3, 18, 18), Icons.White);
        c.Txt(title, UiKit.Scaled(CairoFont.WhiteSmallishText()), UiKit.R(x + 26, y, w - 26, 24));
    }

    private static void Row(GuiComposer c, double x, double y, string key, double w, double labelW) {
        c.Txt(Msg.T("ov-" + key), UiKit.Dim, UiKit.R(x, y, labelW, 20));
        c.Dyn("", UiKit.Font, UiKit.R(x + labelW + 6, y, w - labelW - 6, 20), key);
    }

    private bool Do(string action) {
        Ctx.Send(new ActionRequest {
            Action = action
        });
        return true;
    }

    // ------------------------------------------------------------------ data

    public void OnProgress(ProgressResponse r) {
        _updated = Msg.T("ov-updated", DateTime.Now.ToString("HH:mm:ss"));
        if (Hub.IsShowing(HubTab.Overview) && Hub.IsComposed) Apply(r);
    }

    public void OnDryRun(DryRunResponse r) {
        // The box keeps the two numbers that matter; the full report opens in its own window.
        _dryRunText = r.Ok
            ? Msg.T("ov-dryrun-summary", r.Removes + r.Replaces, r.Skips, r.Unmatched) + "\n" +
              Msg.T("ov-dryrun-time", UiKit.Duration(r.EstimatedSeconds))
            : r.Message;
        SetText("dryrun", _dryRunText);
        Ctx.Dialogs.DryRun.Show(r);
    }

    private void Apply(ProgressResponse r) {
        if (Hub.Composer == null) return;

        SetText("updated", _updated);
        if (!r.Ok) {
            SetText("scan-state", r.Message);
            ShowStatus(r);
            return;
        }

        string scan = r.ScanState ?? "";
        string af = r.AutofireState ?? "";
        _scanFraction = r.ScanColumnsTotal > 0 ? Math.Clamp((double) r.ScanColumnsDone / r.ScanColumnsTotal, 0, 1) : 0;
        _autofireFraction = r.AutofireColumnsPlanned > 0
            ? Math.Clamp((double) r.AutofireColumnsDone / r.AutofireColumnsPlanned, 0, 1)
            : 0;

        SetText("scan-state", StateText("state-scan-", scan));
        SetText("scan-cols", r.ScanColumnsTotal > 0
            ? $"{r.ScanColumnsDone} / {r.ScanColumnsTotal} ({_scanFraction * 100:F1}%)"
            : r.ScanColumnsDone.ToString());
        SetText("scan-speed", Msg.T("ov-per-second", r.ScanColumnsPerSecond.ToString("F1")));
        SetText("scan-eta", Eta(r.ScanEtaSeconds, scan == "Running"));
        SetText("scan-backlog", $"{r.ScanBacklog} / {r.ScanInFlight}");

        string phase = r.AutofirePhase ?? "";
        SetText("af-state", StateText("state-af-", af));
        SetText("af-phase", phase.Length == 0 || phase == af ? "-" : UiKit.Clip(phase, 34));
        SetText("af-batch", r.AutofireBatchIndex.ToString());
        SetText("af-cols", r.AutofireColumnsPlanned > 0
            ? $"{r.AutofireColumnsDone} / {r.AutofireColumnsPlanned}"
            : r.AutofireColumnsDone.ToString());
        SetText("af-done", r.AutofireChangesDone.ToString());
        SetText("af-skipped", r.AutofireChangesSkipped.ToString());
        SetText("af-failed", r.AutofireChangesFailed.ToString());
        SetText("af-eta", Eta(r.AutofireEtaSeconds, af is "Running" or "Planning"));
        SetText("c-blocks", r.CacheMissingBlocks.ToString());
        SetText("c-slots", r.CacheBrokenSlots.ToString());

        ShowStatus(r);
        Redraw("scan-bar");
        Redraw("af-bar");
    }

    private void ShowStatus(ProgressResponse r) {
        var (_, title, detail) = Status(r);
        SetText("status-title", title);
        SetText("status-detail", detail);
        Redraw("status");
    }

    private static string StateText(string prefix, string state) =>
        state.Length == 0 ? "-" : Msg.TOr(prefix + state.ToLowerInvariant(), state);

    private static string Eta(long seconds, bool running) => running && seconds > 0 ? UiKit.Duration(seconds) : "-";

    private void SetText(string key, string text) => UiKit.SetDyn(Hub.Composer, key, text);

    private void Redraw(string key) => (Hub.Composer?.GetElement(key) as GuiElementCustomDraw)?.Redraw();

    // ------------------------------------------------------------------ drawing

    private static void Bar(Context cr, double fraction, double[] color) {
        const double w = ColW;
        Gfx.BeginDynamic(cr);
        Gfx.Rect(cr, 0, 0, w, 14, new[] { 0.0, 0.0, 0.0, 0.55 });
        Gfx.Rect(cr, 1, 1, Math.Max(0, (w - 2) * fraction), 12, new[] { color[0], color[1], color[2], 0.9 });
        Gfx.End(cr);
    }

    /// <summary>The big status dot. Colors: grey idle, blue scanning, yellow autofire, orange paused, green done, red error.</summary>
    private void DrawDot(Context cr, ImageSurface surface, ElementBounds bounds) {
        var (color, _, _) = Status(Ctx.LastProgress);
        Gfx.BeginDynamic(cr);
        cr.SetSourceRGBA(color[0], color[1], color[2], 0.25);
        cr.Arc(26, 26, 24, 0, Math.PI * 2);
        cr.Fill();
        cr.NewPath();
        cr.SetSourceRGBA(color[0], color[1], color[2], 1);
        cr.Arc(26, 26, 15, 0, Math.PI * 2);
        cr.Fill();
        cr.NewPath();
        cr.SetSourceRGBA(0, 0, 0, 0.6);
        cr.LineWidth = 2;
        cr.Arc(26, 26, 15, 0, Math.PI * 2);
        cr.Stroke();
        Gfx.End(cr);
    }

    private static (double[] Color, string Title, string Detail) Status(ProgressResponse? r) {
        if (r == null) return (Icons.Grey, Msg.T("ov-status-unknown"), Msg.T("ov-status-unknown-detail"));
        if (!r.Ok) return (Icons.Grey, Msg.T("ov-status-denied"), UiKit.Clip(r.Message, 70));

        string scan = r.ScanState ?? "";
        string af = r.AutofireState ?? "";
        if (scan == "Failed" || af == "Failed") return (Icons.Red, Msg.T("ov-status-error"), Msg.T("ov-status-error-detail"));
        if (af is "Running" or "Planning" or "WaitingForBackup")
            return (Icons.Yellow, Msg.T("ov-status-autofire"), Msg.T("ov-status-autofire-detail", r.AutofireChangesDone));
        if (af == "Paused") return (Icons.Orange, Msg.T("ov-status-paused"), Msg.T("ov-status-paused-detail"));
        if (scan == "Running")
            return (Icons.Blue, Msg.T("ov-status-scanning"),
                Msg.T("ov-status-scanning-detail", r.ScanColumnsDone, r.ScanColumnsTotal));
        if (af == "WaitingForScan") return (Icons.Blue, Msg.T("ov-status-waiting"), Msg.T("ov-status-waiting-detail"));
        if (r.AutofireArmed && af is "Finished" or "Idle" or "WaitingForScan")
            return (Icons.Green, Msg.T("ov-status-armed"), Msg.T("ov-status-armed-detail"));
        if (scan == "Done" && af == "Finished")
            return (Icons.Green, Msg.T("ov-status-all-done"), Msg.T("ov-status-all-done-detail"));
        if (scan == "Done") return (Icons.Green, Msg.T("ov-status-scan-done"), Msg.T("ov-status-scan-done-detail"));
        return (Icons.Grey, Msg.T("ov-status-idle"), Msg.T("ov-status-idle-detail"));
    }
}
