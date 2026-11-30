using System;
using System.Collections.Generic;
using Cairo;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.hub;

/// <summary>
///     History tab: read-only table of everything this mod changed in the save. Same sorting, filtering and
///     coordinate behaviour as the Cache tab. Columns: who (person = a player, gear = the system / autofire), what
///     (ONE action icon with a small cube badge for blocks or a falx badge for items, plus the action name), where,
///     and Before / After. Every column has its own tooltip: names, time and rule, the other coordinate form, the full
///     before / after text. Default order: newest first; page 1 is the newest page and the right arrow goes further
///     back in time. The server decides who may read the history on every request.
/// </summary>
public sealed class HistoryTab : HubTabView {
    private const int PageSize = 14;
    private const double RowH = 26;

    private const double XActor = 0, WActor = 30;
    private const double XAction = 34, WAction = 156;
    private const double XPos = 194, WPos = 180;
    private const double XBefore = 378, WBefore = 150;
    private const double XAfter = 552, WAfter = 138;
    private const double XChange = 378, WChange = 312;
    private const double XMark = 694, WMark = 30;

    private readonly FilterField _filter;
    private readonly SortState _sort = new();
    private string _message = "";
    private int _page;
    private int _pageSize = PageSize;
    private List<HistoryRowDto> _rows = new();
    private long _total;

    public HistoryTab(ClientContext ctx, HubDialog hub) : base(ctx, hub) {
        _filter = new FilterField(ctx, 1);
    }

    public override HubTab Id => HubTab.History;

    private long PageCount => Math.Max(1, (_total + _pageSize - 1) / _pageSize);

    /// <summary>Default order (no header sort): time, newest first.</summary>
    private bool TimeOrder => _sort.Column < 0;

    public override void OnShow() {
        Request();
        _filter.Prime();
    }

    public override void OnEnter() {
        _page = 0;
        Request();
    }

    public void OnSuggest(SuggestResponse r, GuiComposer? composer) =>
        _filter.OnResponse(r, Hub.IsShowing(HubTab.History) ? composer : null);

    public void OnPage(HistoryPageResponse r) {
        if (!r.Ok) {
            _message = r.Message;
            _rows = new List<HistoryRowDto>();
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
        Ctx.Send(new HistoryPageRequest {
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
        // --- toolbar
        c.Txt(Msg.T("history-filter"), UiKit.Font, UiKit.R(x, y + 4, 80, 22));
        _filter.Build(c, x + 84, y, 300, 190, () => {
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

        // --- sortable header (the default order is time: three clicks on a column return to it)
        Header(c, x + XActor, y, WActor, 1, null, IconKind.Person, "history-col-actor-hover");
        Header(c, x + XAction, y, WAction, 2, "history-col-action", null, "history-col-action-hover");
        Header(c, x + XPos, y, WPos, 3, "history-col-pos", null, "history-col-pos-hover");
        Header(c, x + XChange, y, WChange, 4, "history-col-change", null, "history-col-change-hover");
        c.AddIcon(IconKind.Pin, UiKit.R(x + XMark + 5, y + 4, 20, 18), Icons.Grey);
        c.Hover(Msg.T("history-col-mark-hover"), x + XMark, y, WMark, 26);
        y += 30;

        // --- rows
        bool absolute = Ctx.Config.Current.Ui.AbsoluteCoordinates;
        if (_message.Length > 0) {
            c.Txt(_message, UiKit.Dim, UiKit.R(x, y + 4, w, 22));
        } else if (_rows.Count == 0) {
            c.Txt(Msg.T("history-empty"), UiKit.Dim, UiKit.R(x, y + 4, w, 22));
        } else {
            AddTable(c, x, y, absolute);
            double rowY = y;
            foreach (HistoryRowDto row in _rows) {
                AddRowControls(c, x, rowY, row, absolute);
                rowY += RowH;
            }
        }

        // --- footer
        double fy = y + PageSize * RowH + 8;
        c.Pager(x, fy, 300, Msg.T("gui-page", _page + 1, PageCount, _total), Page);
        c.TextButton(x + 312, fy, 180, 26, Msg.T("history-clear-marks", Ctx.Marks.Count), Msg.T("history-clear-marks-hover"),
            () => {
                Ctx.Marks.Clear();
                Rebuild();
                return true;
            });
        // the order hint: gray, one line, under the pager
        if (TimeOrder) c.Txt(Msg.T("history-order-hint"), UiKit.Dim, UiKit.R(x, fy + 32, w, 22));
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

    /// <summary>The whole table body in one draw: stripes, icons and every text cut to its column.</summary>
    private void AddTable(GuiComposer c, double x, double y, bool absolute) {
        List<HistoryRowDto> rows = _rows;
        c.AddStaticCustomDraw(UiKit.R(x, y, HubDialog.Width, rows.Count * RowH), (cr, _, b) => {
            Gfx.Begin(cr, b);
            for (int i = 0; i < rows.Count; i++) {
                HistoryRowDto row = rows[i];
                double ry = i * RowH;
                double cy = ry + RowH / 2;
                if (i % 2 == 0) Gfx.Rect(cr, 0, ry, HubDialog.Width - 4, RowH - 2, new[] { 0.0, 0.0, 0.0, 0.12 });

                // who
                Icons.Draw(cr, row.IsSystem ? IconKind.Gear : IconKind.Person, 18, 18,
                    row.IsSystem ? Icons.Orange : Icons.Blue, XActor + 6, cy - 9);

                // what: ONE action icon, the cube / falx badge at its bottom right tells block or item
                Icons.Draw(cr, ActionIcon(row.Action), 18, 18, ActionColor(row.Action), XAction + 4, cy - 10);
                Badge(cr, IsBlockAction(row.Action) ? IconKind.Cube : IconKind.Falx, XAction + 4 + 18, cy + 4);
                Gfx.TextCell(cr, UiKit.Font, ActionName(row.Action), XAction + 32, cy, WAction - 36);

                // where
                if (row.HasPosition) {
                    Gfx.RoundRect(cr, XPos, ry + 2, WPos, RowH - 6, 4);
                    cr.SetSourceRGBA(0, 0, 0, 0.35);
                    cr.Fill();
                    cr.NewPath();
                    string coords = Coords.Text(Ctx, row.X, row.Y, row.Z, absolute);
                    double used = Gfx.Width(UiKit.Font, coords);
                    Gfx.TextCell(cr, UiKit.Font, coords, XPos + 8, cy, WPos - 14);
                    if (row.Slot >= 0 && used + 8 + 36 < WPos)
                        Gfx.TextMid(cr, UiKit.Dim, $"#{row.Slot}", XPos + 8 + used + 8, cy);
                } else {
                    Gfx.TextMid(cr, UiKit.Dim, "-", XPos + 8, cy);
                }

                // before / after
                Gfx.TextCell(cr, UiKit.Font, ShortValue(row.Was), XBefore, cy, WBefore);
                Icons.Draw(cr, IconKind.ArrowRight, 14, 14, Icons.Grey, XBefore + WBefore + 6, cy - 7);
                Gfx.TextCell(cr, UiKit.Font, ShortValue(row.Now), XAfter, cy, WAfter);
            }

            Gfx.End(cr);
        });
    }

    /// <summary>Tooltips of every column and the mark button of one row (texts and icons are drawn by <see cref="AddTable" />).</summary>
    private void AddRowControls(GuiComposer c, double x, double y, HistoryRowDto row, bool absolute) {
        c.Hover(ActorHover(row), x + XActor, y, WActor, RowH);
        c.Hover(ActionHover(row), x + XAction, y, WAction, RowH, 380);

        if (row.HasPosition) {
            string other = Coords.Text(Ctx, row.X, row.Y, row.Z, !absolute);
            string slot = row.Slot >= 0 ? "\n" + Msg.T("history-slot", row.Slot) : "";
            c.Hover(Msg.T("cache-pos-hover", other, Msg.T(absolute ? "gui-coords-ingame" : "gui-coords-world")) + slot,
                x + XPos, y, WPos, RowH);
        }

        if (row.Was.Length > 0) c.Hover(Msg.T("history-before", row.Was), x + XBefore, y, WBefore + 22, RowH, 460);
        if (row.Now.Length > 0) c.Hover(Msg.T("history-after", row.Now), x + XAfter, y, WAfter, RowH, 460);

        if (row.HasPosition) {
            // the pin is a switch: yellow = this position is marked in the world (click to unmark), grey = not marked
            bool marked = Ctx.Marks.Has(row.X, row.Y, row.Z);
            // marked = bright yellow pin on a gold button (hard to miss); not marked = dim pin on a plain button
            c.IconButton(x + XMark, y + 1, WMark, 24, IconKind.Pin, marked ? new[] { 1.0, 0.92, 0.1, 1.0 } : Icons.Grey,
                Msg.T(marked ? "history-unmark-hover" : "history-mark-hover"), () => Mark(row),
                marked ? EnumButtonStyle.MainMenu : EnumButtonStyle.Normal);
        }
    }

    /// <summary>Small round badge with an icon, centered on (cx, cy).</summary>
    private static void Badge(Context cr, IconKind kind, double cx, double cy) {
        cr.NewPath();
        cr.Arc(cx, cy, 6.5, 0, Math.PI * 2);
        cr.SetSourceRGBA(0.08, 0.06, 0.04, 0.92);
        cr.Fill();
        cr.NewPath();
        Icons.Draw(cr, kind, 10, 10, Icons.White, cx - 5, cy - 5);
    }

    private static string ActorHover(HistoryRowDto r) {
        if (r.IsSystem)
            return Msg.T("history-actor-system", Msg.TOr("history-actor-" + r.Actor.ToLowerInvariant(), r.Actor));

        // A player. Rows written before the actor id was recorded have no id: only the recorded name is known.
        if (r.ActorUid.Length == 0) return Msg.T("history-actor-legacy", r.Actor);

        string text = Msg.T("history-actor-then", r.Actor);
        if (r.ActorCurrentName.Length > 0)
            text += "\n" + Msg.T(string.Equals(r.ActorCurrentName, r.Actor, StringComparison.Ordinal)
                ? "history-actor-same"
                : "history-actor-now", r.ActorCurrentName);
        return text;
    }

    private static string ActionHover(HistoryRowDto r) {
        string time = DateTimeOffset.FromUnixTimeSeconds(r.TsUtc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        string text = Msg.T("history-row-time", time, r.Id);
        if (r.Rule.Length > 0) text += "\n" + Msg.T("history-row-rule", r.Rule);
        return text;
    }

    /// <summary>"stairs:woodstair-pine x64" -> "woodstair-pine x64" (the full text is in the tooltip).</summary>
    private static string ShortValue(string value) {
        if (value.Length == 0) return "-";

        int colon = value.IndexOf(':');
        int space = value.IndexOf(' ');
        return colon >= 0 && colon < value.Length - 1 && (space < 0 || colon < space) ? value.Substring(colon + 1) : value;
    }

    private static string ActionName(string action) => Msg.TOr("history-action-" + action, action);

    private static bool IsBlockAction(string action) => action.EndsWith("_block", StringComparison.Ordinal);

    private static IconKind ActionIcon(string action) =>
        action.StartsWith("remove", StringComparison.Ordinal) ? IconKind.Cross
        : action.StartsWith("replace", StringComparison.Ordinal) ? IconKind.Swap
        : IconKind.Pencil;

    private static double[] ActionColor(string action) =>
        action.StartsWith("remove", StringComparison.Ordinal) ? Icons.Red
        : action.StartsWith("replace", StringComparison.Ordinal) ? Icons.Yellow
        : Icons.White;

    /// <summary>Left button (-1): newer page, right button (+1): older page. Page 1 is the newest in time order.</summary>
    private bool Page(int delta) {
        long next = Math.Clamp(_page + delta, 0, PageCount - 1);
        if (next == _page) return true;

        _page = (int) next;
        Request();
        return true;
    }

    private bool Mark(HistoryRowDto row) {
        if (Ctx.ServerAuthorized == false) {
            Ctx.Say(Msg.T("no-permission", ModConstants.PrivilegeCode));
            return true;
        }

        if (Ctx.Marks.Has(row.X, row.Y, row.Z)) {
            Ctx.Marks.Remove(row.X, row.Y, row.Z);
            Ctx.Say(Msg.T("history-unmarked", row.X, row.Y, row.Z, Ctx.Marks.Count));
            Rebuild();
            return true;
        }

        bool added = Ctx.Marks.Add(row.X, row.Y, row.Z);
        Ctx.Say(added
            ? Msg.T("history-marked", row.X, row.Y, row.Z, Ctx.Marks.Count)
            : Msg.T("history-mark-limit", Ctx.Config.Current.Esp.MaxHighlights));
        Rebuild();
        return true;
    }
}
