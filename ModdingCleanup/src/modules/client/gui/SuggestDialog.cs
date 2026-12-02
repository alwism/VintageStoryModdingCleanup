using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui;

/// <summary>
///     "Suggest replacements": the missing block and item codes of the cache that no rule handles yet, each with the most
///     similar loaded block or item (same path in another mod first, else the best word match). The admin unticks what
///     is wrong and adds the rest as ExactCode / Replace rules in one go. Nothing is saved or applied here: the new rules
///     show up in Config > Rules like hand-made ones and still need "Save and apply". The matching runs in small slices
///     per tick, so a big cache does not freeze the game.
/// </summary>
public sealed class SuggestDialog : CleanupDialog {
    private const int PerPage = 9;
    private const double Width = 740;
    private const double RowH = 30;
    private const int SliceMs = 12;

    private readonly List<Row> _rows = new();
    private List<MissingCodeDto> _pending = new();
    private int _analyzed;
    private long _lastBuildMs;
    private long _listener;
    private string _message = "";
    private int _noMatch;
    private int _page;
    private bool _truncated;

    public SuggestDialog(ClientContext ctx) : base(ctx) { }

    private sealed class Row {
        public string Code = "";
        public long Count;
        public bool IsItem;
        public bool On = true;
        public string Replace = "";
    }

    /// <summary>Opens the window and asks the server for the missing codes without a rule.</summary>
    public void Open() {
        StopAnalysis();
        _rows.Clear();
        _pending = new List<MissingCodeDto>();
        _analyzed = 0;
        _noMatch = 0;
        _page = 0;
        _truncated = false;
        _message = Msg.T("gui-loading");
        Ctx.Send(new MissingCodesRequest());
        if (IsOpened()) Build();
        else TryOpen();
    }

    public void OnCodes(MissingCodesResponse r) {
        StopAnalysis();
        _rows.Clear();
        _noMatch = 0;
        _analyzed = 0;
        _page = 0;
        if (!r.Ok) {
            _message = r.Message;
            _pending = new List<MissingCodeDto>();
            RebuildIfOpen();
            return;
        }

        _truncated = r.Truncated;
        _pending = r.Codes.OrderByDescending(c => c.Count).ThenBy(c => c.Code, StringComparer.Ordinal).ToList();
        _message = _pending.Count == 0 ? Msg.T("suggest-none") : "";
        if (_pending.Count > 0) _listener = Ctx.Capi.Event.RegisterGameTickListener(OnTick, 30);
        RebuildIfOpen();
    }

    public override bool TryClose() {
        StopAnalysis();
        return base.TryClose();
    }

    private void StopAnalysis() {
        if (_listener != 0) Ctx.Capi.Event.UnregisterGameTickListener(_listener);
        _listener = 0;
    }

    private void OnTick(float dt) {
        var clock = Stopwatch.StartNew();
        while (_analyzed < _pending.Count && clock.ElapsedMilliseconds < SliceMs) {
            MissingCodeDto code = _pending[_analyzed++];
            bool isItem = code.Kind == 1;
            string? best = Ctx.Dialogs.ItemPicker.BestMatch(isItem, code.Code);
            if (best == null || best == code.Code) {
                _noMatch++;
                continue;
            }

            _rows.Add(new Row {
                Code = code.Code,
                Count = code.Count,
                IsItem = isItem,
                Replace = best
            });
        }

        bool done = _analyzed >= _pending.Count;
        if (done) StopAnalysis();

        long now = Environment.TickCount64;
        if (IsOpened() && (done || now - _lastBuildMs > 700)) {
            _lastBuildMs = now;
            Build();
        }
    }

    protected override void Build() {
        GuiComposer c = Begin("moddingcleanup-suggest", Msg.T("suggest-title"));
        double y = Top;
        c.Txt(Msg.T("suggest-info"), UiKit.Dim, R(0, y, Width, 22));
        y += 28;

        bool analyzing = _analyzed < _pending.Count;
        int pages = Math.Max(1, (_rows.Count + PerPage - 1) / PerPage);
        _page = Math.Clamp(_page, 0, pages - 1);

        if (_message.Length > 0 && _rows.Count == 0) {
            c.Txt(_message, UiKit.Font, R(0, y + 4, Width, 22));
        } else {
            // column captions
            c.Txt(Msg.T("suggest-col-count"), UiKit.Dim, R(40, y, 70, 20));
            c.Txt(Msg.T("suggest-col-missing"), UiKit.Dim, R(112, y, 250, 20));
            c.Txt(Msg.T("suggest-col-replace"), UiKit.Dim, R(396, y, 300, 20));
            y += 22;

            for (int i = 0; i < PerPage; i++) {
                int index = _page * PerPage + i;
                if (index >= _rows.Count) break;

                Row row = _rows[index];
                double ry = y + i * RowH;
                c.IconButton(0, ry, 32, 26, row.On ? IconKind.Check : IconKind.Circle, row.On ? Icons.Green : Icons.Grey,
                    Msg.T(row.On ? "suggest-untick-hover" : "suggest-tick-hover"), () => {
                        row.On = !row.On;
                        Build();
                        return true;
                    });
                c.AddIcon(row.IsItem ? IconKind.Falx : IconKind.Cube, R(40, ry + 4, 18, 18), Icons.White);
                c.Txt("x" + row.Count, UiKit.Dim, R(62, ry + 4, 60, 22));
                c.Txt(UiKit.Clip(ShortCode(row.Code), 34), UiKit.Font, R(122, ry + 4, 250, 22));
                c.Hover(row.Code, 122, ry, 250, 26, 460);
                c.AddIcon(IconKind.ArrowRight, R(372, ry + 6, 14, 14), Icons.Grey);
                c.Txt(UiKit.Clip(row.Replace, 38), UiKit.Font, R(396, ry + 4, 330, 22));
                c.Hover(row.Replace, 396, ry, 330, 26, 460);
            }
        }

        double fy = y + PerPage * RowH + 6;
        c.Pager(0, fy, 360, Msg.T("gui-page-simple", _page + 1, pages, _rows.Count), d => {
            _page = Math.Clamp(_page + d, 0, pages - 1);
            Build();
            return true;
        });

        int selected = _rows.Count(r => r.On);
        c.TextButton(380, fy, 90, 26, Msg.T("suggest-all"), "", () => SetAll(true));
        c.TextButton(474, fy, 90, 26, Msg.T("suggest-none-btn"), "", () => SetAll(false));
        c.TextButton(570, fy, 170, 26, Msg.T("suggest-add", selected), Msg.T("suggest-add-hover"), AddRules,
            EnumButtonStyle.MainMenu);

        string status = analyzing
            ? Msg.T("suggest-analyzing", _analyzed, _pending.Count)
            : Msg.T("suggest-summary", _rows.Count, _noMatch) + (_truncated ? " " + Msg.T("suggest-truncated") : "");
        c.Txt(UiKit.Clip(status, 100), UiKit.Dim, R(0, fy + 34, Width, 22));
        End(c);
    }

    private bool SetAll(bool on) {
        foreach (Row r in _rows) r.On = on;
        Build();
        return true;
    }

    private bool AddRules() {
        List<(bool IsItem, string Code, string Replace)> picked =
            _rows.Where(r => r.On).Select(r => (r.IsItem, r.Code, r.Replace)).ToList();
        if (picked.Count == 0) return true;

        int added = Ctx.Dialogs.Hub.Config.AddSuggestedRules(picked);
        if (added < 0) {
            Ctx.Say(Msg.T("suggest-not-ready"));
            return true;
        }

        Ctx.Say(Msg.T("suggest-added", added, picked.Count - added));
        TryClose();
        return true;
    }

    private static string ShortCode(string code) {
        int at = code.IndexOf(':');
        return at > 0 ? code.Substring(at + 1) + "  (" + code.Substring(0, at) + ")" : code;
    }
}
