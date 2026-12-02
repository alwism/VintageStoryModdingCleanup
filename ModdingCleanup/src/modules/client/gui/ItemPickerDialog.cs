using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Common;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui;

/// <summary>
///     Picker for replacement targets: search text + a list of existing blocks (and items, when allowed). The list
///     shows the in-game name (as a player knows it) with the code below it; the search matches both, every word of
///     the search text must match. Missing collectibles are never offered. Calls back with the full code "domain:path".
///     Each row is an inventory-style slot with the game's icon, the name and the mod; the whole row is the button (the
///     list is one custom draw with its own hit test, so there are no heavy buttons). The footer says how many entries
///     there are and which ones are shown.
/// </summary>
public sealed class ItemPickerDialog : CleanupDialog {
    private const int PerPage = 8;
    private const double Width = 560;

    private bool _allowItems;
    private List<Entry>? _blocks;
    private List<Entry>? _items;
    private int _hover = -1;
    private ElementBounds? _list;
    private Action<string>? _onPick;
    private int _page;
    private List<Entry> _results = new();
    private string _search = "";
    private string _current = "";
    private List<string> _similar = new();
    private Dictionary<string, string> _tags = new();
    private CodeSimilarity? _simBlocks;
    private CodeSimilarity? _simAll;

    private sealed record Entry(string Code, string Name, string Lower);

    public ItemPickerDialog(ClientContext ctx) : base(ctx) { }

    private string Title => Msg.T("gui-picker-title");

    /// <summary>Row height (design units): the slot plus a little air.</summary>
    private static double RowH => StackIcons.Cell + 8;

    /// <summary>
    ///     Opens the picker. allowItems = false offers blocks only (replacement of a placed block).
    ///     current = the replacement the rule has now: it is the first entry. similarTo = the code the rule matches:
    ///     the registered codes that look most like it follow (same path in another domain first).
    /// </summary>
    public void Pick(bool allowItems, Action<string> onPick, string current = "", string similarTo = "") {
        _allowItems = allowItems;
        _onPick = onPick;
        _search = "";
        _page = 0;
        EnsureCodes();
        _current = current;
        _similar = Similar(allowItems).Best(similarTo, 12);
        _similar.RemoveAll(c => c == current);
        _tags = new Dictionary<string, string>();
        if (current.Length > 0) _tags[current] = Msg.T("picker-tag-current");
        foreach (string c in _similar) _tags[c] = Msg.T("picker-tag-similar");
        Filter();
        if (IsOpened()) TryClose();
        TryOpen();
    }

    /// <summary>The most similar registered code for a missing one, or null. Used to pre-fill a new replacement.</summary>
    public string? BestMatch(bool allowItems, string sourceCode) {
        EnsureCodes();
        List<string> best = Similar(allowItems).Best(sourceCode, 1);
        return best.Count > 0 ? best[0] : null;
    }

    private CodeSimilarity Similar(bool allowItems) =>
        allowItems
            ? _simAll ??= new CodeSimilarity(_items!.Concat(_blocks!).Select(e => e.Code).ToList())
            : _simBlocks ??= new CodeSimilarity(_blocks!.Select(e => e.Code).ToList());

    private void EnsureCodes() {
        _blocks ??= Collect(capi.World.Blocks.Where(b => b != null && !b.IsMissing).Cast<CollectibleObject>());
        _items ??= Collect(capi.World.Items.Where(i => i != null && !i.IsMissing).Cast<CollectibleObject>());
    }

    /// <summary>Entries with the in-game name, sorted by name. Built once (a few thousand names).</summary>
    private static List<Entry> Collect(IEnumerable<CollectibleObject> source) {
        var seen = new HashSet<string>();
        var list = new List<Entry>();
        foreach (CollectibleObject c in source) {
            if (c.Id == 0 || c.Code == null) continue;

            string code = c.Code.ToString();
            if (!seen.Add(code)) continue;

            string name = NameOf(c, code);
            list.Add(new Entry(code, name, (name + " " + code).ToLowerInvariant()));
        }

        return list.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(e => e.Code, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The name the game shows for the collectible (its tooltip title); the code when that cannot be asked.</summary>
    private static string NameOf(CollectibleObject c, string fallback) {
        try {
            ItemStack stack = c is Block block ? new ItemStack(block) : new ItemStack((Item) c);
            string name = stack.GetName();
            return string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();
        } catch (Exception) {
            return fallback;
        }
    }

    private void Filter() {
        IEnumerable<Entry> source = _allowItems ? _items!.Concat(_blocks!).OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase) : _blocks!;
        string[] words = _search.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        List<Entry> matched = words.Length == 0 ? source.ToList() : source.Where(e => words.All(w => e.Lower.Contains(w))).ToList();

        // current replacement first, then the similar codes, then everything else (in name order)
        var top = new List<Entry>();
        var byCode = new Dictionary<string, Entry>();
        foreach (Entry e in matched) byCode.TryAdd(e.Code, e);
        if (_current.Length > 0 && byCode.TryGetValue(_current, out Entry? cur)) top.Add(cur);
        foreach (string code in _similar)
            if (byCode.TryGetValue(code, out Entry? e)) top.Add(e);

        _results = top.Count == 0 ? matched : top.Concat(matched.Where(e => !top.Contains(e))).ToList();
        _page = 0;
    }

    protected override void OnEnter() {
        Filter();
        Build();
    }

    protected override void Build() {
        GuiComposer c = Begin("moddingcleanup-picker", Title);
        double y = Top;

        c.Txt(Msg.T("picker-search-label"), UiKit.Dim, R(0, y + 5, 70, 24));
        c.Hover(Msg.T("picker-search-hover"), 0, y, 420, 28, 340);
        c.AddTextInput(R(75, y, 340, 28), t => _search = t.Trim(), Text, "search");
        c.Btn(Msg.T("gui-apply"), () => {
            Filter();
            Build();
            return true;
        }, R(430, y, 130, 28));
        y += 40;

        double rowH = RowH;
        double cell = StackIcons.Cell;
        List<Entry> shown = _results.Skip(_page * PerPage).Take(PerPage).ToList();

        // The list has the full height of a page, so the window keeps its size on the last (short) page.
        _list = R(0, y, Width, PerPage * rowH);
        c.AddStaticCustomDraw(_list, (cr, _, b) => DrawList(cr, shown, rowH, cell));

        // hover highlight: its own dynamic layer, redrawn when the mouse moves to another row
        c.AddDynamicCustomDraw(R(0, y, Width, PerPage * rowH), (cr, _, _) => DrawHover(cr, rowH), "hover");

        // the game's own icons, centered in the slot backgrounds drawn above
        var icons = new StackIcons(capi, PerPage, this);
        for (int i = 0; i < shown.Count; i++) {
            icons.Add(c, 4 + cell / 2, y + i * rowH + rowH / 2, shown[i].Code);
            c.Hover(shown[i].Name + "\n" + shown[i].Code, 0, y + i * rowH, Width, rowH, 420);
        }

        y += PerPage * rowH + 8;
        string info = _results.Count == 0
            ? Msg.T("picker-none")
            : Msg.T("picker-showing", _page * PerPage + 1, _page * PerPage + shown.Count, _results.Count);
        c.Txt(info, UiKit.Dim, R(0, y + 3, Width - 100, 22));
        int pages = Math.Max(1, (_results.Count + PerPage - 1) / PerPage);
        c.Btn("<", () => Move(-1, pages), R(Width - 88, y, 40, 24));
        c.Btn(">", () => Move(1, pages), R(Width - 44, y, 40, 24));

        End(c);
        SingleComposer.GetTextInput("search").SetValue(_search);
        _hover = -1;
    }

    private void DrawList(Context cr, List<Entry> shown, double rowH, double cell) {
        Gfx.Begin(cr, _list!);
        for (int i = 0; i < shown.Count; i++) {
            double ry = i * rowH;
            if (i % 2 == 0) Gfx.Rect(cr, 0, ry, Width - 4, rowH - 2, new[] { 0.0, 0.0, 0.0, 0.14 });

            // slot background (the game's icon is drawn on top of it)
            Gfx.RoundRect(cr, 4.5, ry + 4.5, cell - 1, cell - 1, 4);
            cr.SetSourceRGBA(0, 0, 0, 0.40);
            cr.FillPreserve();
            cr.SetSourceRGBA(0.62, 0.50, 0.32, 0.55);
            cr.LineWidth = 1;
            cr.Stroke();
            cr.NewPath();

            // in-game name on top, the code (what rules store) below it
            double textX = 4 + cell + 12;
            bool tagged = _tags.TryGetValue(shown[i].Code, out string? tag);
            double textW = Width - textX - 12 - (tagged ? 96 : 0);
            if (tagged) Gfx.TextCell(cr, UiKit.Dim, tag!, Width - 108, ry + rowH / 2 - 9, 96);
            Gfx.TextCell(cr, UiKit.Font, shown[i].Name, textX, ry + rowH / 2 - 9, textW);
            Gfx.TextCell(cr, UiKit.Dim, shown[i].Code, textX, ry + rowH / 2 + 10, textW);
        }

        Gfx.End(cr);
    }

    private void DrawHover(Context cr, double rowH) {
        if (_hover < 0) return;

        Gfx.BeginDynamic(cr);
        Gfx.Rect(cr, 0, _hover * rowH, Width - 4, rowH - 2, new[] { 1.0, 1.0, 1.0, 0.10 });
        Gfx.Rect(cr, 0, _hover * rowH, 3, rowH - 2, new[] { 0.97, 0.85, 0.25, 0.9 });
        Gfx.End(cr);
    }

    // ------------------------------------------------------------------ mouse

    /// <summary>Row under the mouse (index on this page) or -1.</summary>
    private int RowAt(int mouseX, int mouseY) {
        if (_list == null || !_list.PointInside(mouseX, mouseY)) return -1;

        double ly = (mouseY - _list.absY) / Gfx.Scale;
        int row = (int) Math.Floor(ly / RowH);
        return row >= 0 && row < PerPage && _page * PerPage + row < _results.Count ? row : -1;
    }

    public override void OnMouseMove(MouseEvent args) {
        base.OnMouseMove(args);
        if (!IsOpened()) return;

        int row = RowAt(args.X, args.Y);
        if (row == _hover) return;

        _hover = row;
        (SingleComposer?.GetElement("hover") as GuiElementCustomDraw)?.Redraw();
    }

    public override void OnMouseDown(MouseEvent args) {
        NoteClick(args);
        int row = IsOpened() ? RowAt(args.X, args.Y) : -1;
        if (row >= 0) {
            string code = _results[_page * PerPage + row].Code;
            Action<string>? cb = _onPick;
            args.Handled = true;
            TryClose();
            cb?.Invoke(code);
            return;
        }

        base.OnMouseDown(args);
    }

    private bool Move(int delta, int pages) {
        _page = Math.Clamp(_page + delta, 0, pages - 1);
        Build();
        return true;
    }
}
