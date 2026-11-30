using System;
using System.Collections.Generic;
using System.Linq;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui;

/// <summary>
///     The dry run report in its own window: the numbers that matter as a table with large values (changes, skipped,
///     not matched, estimated time), below them the per-rule and per-mod lines, paged. Changes nothing in the world.
/// </summary>
public sealed class DryRunDialog : CleanupDialog {
    private const int PerPage = 8;
    private const double Width = 560;

    private List<string> _detail = new();
    private int _page;
    private DryRunResponse? _report;

    public DryRunDialog(ClientContext ctx) : base(ctx) { }

    public bool HasReport => _report is { Ok: true };

    /// <summary>Shows a report (opens the window, or refreshes it when it is already open).</summary>
    public void Show(DryRunResponse report) {
        _report = report;
        _page = 0;
        // lines: header, totals, actions, [per rule...], [per mod...], estimate, "nothing was changed"
        _detail = report.Ok ? report.Lines.Skip(3).Take(Math.Max(0, report.Lines.Count - 5)).ToList() : new List<string>();
        if (IsOpened()) Build();
        else TryOpen();
    }

    /// <summary>Opens the last report again (false when there is none).</summary>
    public bool Reopen() {
        if (_report == null) return false;

        _page = 0;
        if (!IsOpened()) TryOpen();
        return true;
    }

    protected override void Build() {
        GuiComposer c = Begin("moddingcleanup-dryrun", Msg.T("dryrun-title"));
        double y = Top;

        if (_report == null || !_report.Ok) {
            c.Txt(_report?.Message ?? Msg.T("gui-loading"), UiKit.Font, R(0, y, Width, 40));
            End(c);
            return;
        }

        DryRunResponse r = _report;
        // One short value per row (a value never wraps into the next row); label left, value right.
        CairoFont value = UiKit.Scaled(CairoFont.WhiteSmallishText());
        (string, string)[] stats = {
            (Msg.T("dryrun-stat-changes"), (r.Removes + r.Replaces).ToString()),
            (Msg.T("dryrun-stat-split"), Msg.T("dryrun-stat-split-value", r.Removes, r.Replaces)),
            (Msg.T("dryrun-stat-skipped"), r.Skips.ToString()),
            (Msg.T("dryrun-stat-unmatched"), r.Unmatched.ToString()),
            (Msg.T("dryrun-stat-time"), UiKit.Duration(r.EstimatedSeconds)),
            (Msg.T("dryrun-stat-batches"), Msg.T("dryrun-stat-batches-value", r.Batches,
                Msg.T(r.EstimateMeasured ? "dryrun-measured" : "dryrun-rough"))),
            (Msg.T("dryrun-stat-found"), Msg.T("dryrun-stat-found-value", r.Blocks, r.Items, r.Columns))
        };
        const double rowH = 28;
        c.Box(0, y, Width, stats.Length * rowH + 8);
        for (int i = 0; i < stats.Length; i++) {
            double ry = y + 4 + i * rowH;
            c.Txt(stats[i].Item1, UiKit.Dim, R(12, ry + 3, 250, 24));
            c.Txt(stats[i].Item2, value, R(270, ry + 2, Width - 282, 26));
        }

        y += stats.Length * rowH + 20;

        int pages = Math.Max(1, (_detail.Count + PerPage - 1) / PerPage);
        _page = Math.Clamp(_page, 0, pages - 1);
        List<string> shown = _detail.Skip(_page * PerPage).Take(PerPage).ToList();
        for (int i = 0; i < PerPage; i++) {
            string line = i < shown.Count ? shown[i] : "";
            // section headings ("Per rule:", "Per mod:") are lines without the two-space indent
            bool heading = line.Length > 0 && !line.StartsWith("  ");
            // one line per row: long rule texts are cut (they would wrap into the next row), the full text is the tooltip
            c.Txt(UiKit.Clip(line, 66), heading ? UiKit.Font : UiKit.Dim, R(0, y + i * 22, Width, 22));
            if (line.Length > 66) c.Hover(line.Trim(), 0, y + i * 22, Width, 22, 520);
        }

        y += PerPage * 22 + 8;
        c.Pager(0, y, Width, Msg.T("gui-page-simple", _page + 1, pages, _detail.Count), delta => {
            _page = Math.Clamp(_page + delta, 0, pages - 1);
            Build();
            return true;
        });
        c.Txt(Msg.T("dryrun-nothing-changed"), UiKit.Dim, R(0, y + 36, Width, 22));
        End(c);
    }
}
