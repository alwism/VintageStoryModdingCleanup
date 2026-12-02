using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.hub;

/// <summary>
///     Cache tab: ONE table with the missing blocks and the broken container slots of the whole map (not only the
///     loaded chunks). Sort by clicking a column header, filter with the text box (autocomplete drop-down next to it).
///     Rows that no rule handles are sorted to the top by default. Coordinates are in-game (relative to the world spawn)
///     unless "Absolute coordinates" is on in Config > My settings; the tooltip of a coordinate shows the other form.
///     The table body is one custom draw: every text is cut to its column, so nothing runs into the next column or row.
/// </summary>
public sealed class CacheTab : HubTabView {
    private const int PageSize = 14;
    private const double RowH = 26;

    // columns: x, width
    private const double XRule = 0, WRule = 30;
    private const double XKind = 34, WKind = 30;
    private const double XPos = 68, WPos = 170;
    private const double XCode = 244, WCode = 230;
    private const double XMod = 480, WMod = 100;
    private const double XDetail = 584, WDetail = 106;
    private const double XMake = 694, WMake = 30;

    private readonly FilterField _filter;
    private readonly SortState _sort = new();
    private int _kinds;
    private string _message = "";
    private int _page;
    private int _pageSize = PageSize;
    private List<CacheRowDto> _rows = new();
    private long _total;

    public CacheTab(ClientContext ctx, HubDialog hub) : base(ctx, hub) {
        _filter = new FilterField(ctx, 0);
    }

    public override HubTab Id => HubTab.Cache;

    private long PageCount => Math.Max(1, (_total + _pageSize - 1) / _pageSize);

    public override void OnShow() {
        Request();
        _filter.Prime();
    }

    public override void OnEnter() {
        _page = 0;
        Request();
    }

    private long _lastAutoReloadMs;
    private long _lastPollMs;

    /// <summary>While the cache table is open, ask for the progress counters every 5 s; a change reloads the page.</summary>
    public override void OnTick(long nowMs) {
        if (nowMs - _lastPollMs < 5000 || !Ctx.Connected) return;

        _lastPollMs = nowMs;
        Ctx.Channel.SendPacket(new ProgressRequest());
    }

    /// <summary>The server cache changed (counters differ): reload the current page, at most every 2 seconds.</summary>
    public void OnCacheChanged() {
        if (!Hub.IsShowing(HubTab.Cache)) return;

        long now = Environment.TickCount64;
        if (now - _lastAutoReloadMs < 2000) return;

        _lastAutoReloadMs = now;
        Request();
        _filter.Refresh(); // the suggestions follow the growing cache
    }

    public void OnSuggest(SuggestResponse r, GuiComposer? composer) =>
        _filter.OnResponse(r, Hub.IsShowing(HubTab.Cache) ? composer : null);

    public void OnPage(CachePageResponse r) {
        if (!r.Ok) {
            _message = r.Message;
            _rows = new List<CacheRowDto>();
            _total = 0;
        } else {
            _message = "";
            _page = r.Page;
            _pageSize = Math.Max(1, r.PageSize);
            _total = r.Total;
            _rows = r.Rows;
        }

        Rebuild();
    }

    private void Request() {
        _message = Msg.T("gui-loading");
        _filter.Sync();
        Ctx.Send(new CachePageRequest {
            Kinds = _kinds,
            Page = _page,
            PageSize = PageSize,
            Filter = _filter.Text,
            SortColumn = _sort.ServerColumn(0),
            SortDescending = _sort.Descending
        });
        Rebuild();
    }

    // ------------------------------------------------------------------ layout

    public override void Build(GuiComposer c, double x, double y, double w, double h) {
        // --- toolbar: type filter, text filter with suggestions, reload, clear
        string[] kindKeys = { "cache-kind-all", "cache-kind-blocks", "cache-kind-items" };
        double[] kindW = { 70, 90, 90 };
        double kx = x;
        for (int i = 0; i < 3; i++) {
            int kind = i;
            c.Btn(Msg.T(kindKeys[i]), () => {
                _kinds = kind;
                _page = 0;
                Request();
                return true;
            }, UiKit.R(kx, y, kindW[i], 28), _kinds == i ? EnumButtonStyle.MainMenu : EnumButtonStyle.Normal);
            kx += kindW[i] + 4;
        }

        _filter.Build(c, x + 262, y, 230, 150, () => {
            _page = 0;
            Request();
        });
        c.IconButton(x + 656, y, 32, 28, IconKind.Refresh, Icons.White, Msg.T("gui-reload-hover"), () => {
            Request();
            return true;
        });
        c.IconButton(x + 692, y, 32, 28, IconKind.Cross, Icons.Red, Msg.T("gui-filter-clear-hover"), () => {
            _filter.SetText("");
            _page = 0;
            Request();
            return true;
        });
        y += 36;

        // --- sortable header
        Header(c, x + XRule, y, WRule, 0, null, IconKind.Check, "cache-col-rule-hover");
        Header(c, x + XKind, y, WKind, 1, null, IconKind.Block, "cache-col-kind-hover");
        Header(c, x + XPos, y, WPos, 2, "cache-col-pos", null, "cache-col-pos-hover");
        Header(c, x + XCode, y, WCode, 3, "cache-col-code", null, "cache-col-code-hover");
        Header(c, x + XMod, y, WMod, 4, "cache-col-mod", null, "cache-col-mod-hover");
        Header(c, x + XDetail, y, WDetail, 5, "cache-col-detail", null, "cache-col-detail-hover");
        y += 30;

        // --- rows
        bool absolute = Ctx.Config.Current.Ui.AbsoluteCoordinates;
        if (_message.Length > 0) {
            c.Txt(_message, UiKit.Dim, UiKit.R(x, y + 4, w, 22));
        } else if (_rows.Count == 0) {
            c.Txt(Msg.T("cache-empty"), UiKit.Dim, UiKit.R(x, y + 4, w, 22));
        } else {
            AddTable(c, x, y, absolute);
            double rowY = y;
            foreach (CacheRowDto row in _rows) {
                AddRowControls(c, x, rowY, row, absolute);
                rowY += RowH;
            }
        }

        // --- footer
        double fy = y + PageSize * RowH + 8;
        c.Pager(x, fy, 470, Msg.T("gui-page", _page + 1, PageCount, _total), Page);
    }

    protected override void AfterBuilt(GuiComposer c) => _filter.AfterCompose(c);

    private void Header(GuiComposer c, double x, double y, double w, int column, string? labelKey, IconKind? icon,
        string hoverKey) {
        bool active = _sort.Column == column;
        c.Btn(labelKey == null ? "" : Msg.T(labelKey), () => {
            _sort.Click(column);
            _page = 0;
            Request();
            return true;
        }, UiKit.R(x, y, w, 26), active ? EnumButtonStyle.MainMenu : EnumButtonStyle.Normal);
        if (icon != null) c.AddIcon(icon.Value, UiKit.R(x + 5, y + 4, w - 10 - (active ? 8 : 0), 18), Icons.White);
        if (active)
            c.AddIcon(_sort.Descending ? IconKind.ArrowDown : IconKind.ArrowUp, UiKit.R(x + w - 18, y + 5, 14, 16),
                Icons.Yellow);
        c.Hover(Msg.T(hoverKey), x, y, w, 26);
    }

    /// <summary>The whole table body in one draw: row stripes, icons, and every text cut to its column.</summary>
    private void AddTable(GuiComposer c, double x, double y, bool absolute) {
        List<CacheRowDto> rows = _rows;
        c.AddStaticCustomDraw(UiKit.R(x, y, HubDialog.Width, rows.Count * RowH), (cr, _, b) => {
            Gfx.Begin(cr, b);
            for (int i = 0; i < rows.Count; i++) {
                CacheRowDto row = rows[i];
                double ry = i * RowH;
                double cy = ry + RowH / 2;
                bool hasRule = row.RuleText.Length > 0;
                bool isBlock = row.Kind == 0;

                if (i % 2 == 0) Gfx.Rect(cr, 0, ry, HubDialog.Width - 4, RowH - 2, new[] { 0.0, 0.0, 0.0, 0.12 });

                Icons.Draw(cr, hasRule ? IconKind.Check : IconKind.Circle, 18, 18, hasRule ? Icons.Green : Icons.Grey,
                    XRule + 6, cy - 9);
                Icons.Draw(cr, isBlock ? IconKind.Cube : IconKind.Falx, 18, 18, Icons.White, XKind + 6, cy - 9);

                // coordinates: a dark plate so they stand out from the other cells
                Gfx.RoundRect(cr, XPos, ry + 2, WPos, RowH - 6, 4);
                cr.SetSourceRGBA(0, 0, 0, 0.35);
                cr.Fill();
                cr.NewPath();
                Gfx.TextCell(cr, UiKit.Font, Coords.Text(Ctx, row.X, row.Y, row.Z, absolute), XPos + 8, cy, WPos - 14);

                Gfx.TextCell(cr, UiKit.Font, ShortCode(row.Code), XCode + 2, cy, WCode - 8);
                Gfx.TextCell(cr, UiKit.Dim, row.ModId, XMod + 2, cy, WMod - 8);
                Gfx.TextCell(cr, UiKit.Dim, isBlock ? "-" : $"#{row.Slot}  x{row.StackSize}", XDetail + 2, cy, WDetail - 8);
            }

            Gfx.End(cr);
        });
    }

    /// <summary>Tooltips and the "create rule" button of one row (the texts are drawn by <see cref="AddTable" />).</summary>
    private void AddRowControls(GuiComposer c, double x, double y, CacheRowDto row, bool absolute) {
        bool hasRule = row.RuleText.Length > 0;
        bool isBlock = row.Kind == 0;

        c.Hover(hasRule ? row.RuleText : Msg.T("cache-no-rule"), x + XRule, y, WRule, RowH, 360);
        c.Hover(isBlock ? Msg.T("cache-kind-block") : Msg.T("cache-kind-item", ShortContainerType(row.ContainerType)),
            x + XKind, y, WKind, RowH);
        c.Hover(Msg.T("cache-pos-hover", Coords.Text(Ctx, row.X, row.Y, row.Z, !absolute),
            Msg.T(absolute ? "gui-coords-ingame" : "gui-coords-world")), x + XPos, y, WPos, RowH);
        c.Hover(row.Code, x + XCode, y, WCode, RowH, 420);
        c.Hover(row.ModId, x + XMod, y, WMod, RowH);
        if (!isBlock)
            c.Hover(Msg.T("cache-detail-hover", row.Slot, row.StackSize, ShortContainerType(row.ContainerType)),
                x + XDetail, y, WDetail, RowH);

        c.IconButton(x + XMake, y + 1, WMake, 24, IconKind.Plus, Icons.Green,
            Msg.T(hasRule ? "cache-make-rule-exists" : "cache-make-rule"), () => MakeRule(row));
    }

    /// <summary>"stairs:woodstair-pine" -> "woodstair-pine" (the mod has its own column).</summary>
    private static string ShortCode(string code) {
        int at = code.IndexOf(':');
        return at >= 0 && at < code.Length - 1 ? code.Substring(at + 1) : code;
    }

    /// <summary>"BlockEntityGenericTypedContainer" -> "Container", "BlockEntityBarrel" -> "Barrel".</summary>
    private static string ShortContainerType(string? type) {
        if (string.IsNullOrEmpty(type)) return "?";
        string t = type.Replace("BlockEntity", "").Replace("GenericTyped", "");
        return t.Length == 0 ? type : t;
    }

    private bool Page(int delta) {
        long next = Math.Clamp(_page + delta, 0, PageCount - 1);
        if (next == _page) return true;

        _page = (int) next;
        Request();
        return true;
    }

    private bool MakeRule(CacheRowDto row) {
        string mod = row.Code.Contains(':') ? row.Code.Substring(0, row.Code.IndexOf(':')) : row.ModId;
        Hub.Config.OpenWithNewRule(row.Kind == 0 ? RuleTarget.Block : RuleTarget.Item, RuleMatch.ExactCode, row.Code, mod);
        return true;
    }
}
