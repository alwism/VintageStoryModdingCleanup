using System;
using System.Collections.Generic;
using Cairo;
using ModdingCleanup.modules.client.esp;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.gui;

/// <summary>
///     Admin container view. Looks like a container: a grid of slots with the game's own item icons and stack sizes.
///     A click selects a slot; the panel on the right shows it large and offers the edits (stack size, replace,
///     remove). Slots that hold a missing item cannot be drawn by the game (the mod is gone), so they are drawn as
///     orange "?" slots (the "broken slot" color). Edits are sent to the server, which writes them at data level (no
///     player interaction flow) and records them in the history table.
/// </summary>
public sealed class ContainerDialog : CleanupDialog {
    private const int Cols = 8;
    private const int RowsPerPage = 4;
    private const int PerPage = Cols * RowsPerPage;
    private const double Cell = 48;
    private const double Gap = 4;
    private const double PanelX = 436;
    private const double PanelW = 300;
    private const double BodyH = 300;

    private readonly List<ContainerSlotDto> _noSlots = new();
    private ElementBounds? _grid;
    private string _message = "";
    private int _page;
    private int _selected = -1;
    private List<ContainerSlotDto> _slots = new();
    private string _type = "";
    private string _typed = "";

    private int _x, _y, _z;

    public ContainerDialog(ClientContext ctx) : base(ctx) { }

    private string Title => Msg.T("gui-container-title", _x, _y, _z);

    public void RequestOpen(int x, int y, int z, int targetType) {
        _x = x;
        _y = y;
        _z = z;
        Ctx.Send(new ContainerOpenRequest {
            X = x,
            Y = y,
            Z = z,
            TargetType = targetType
        });
    }

    public void OnOpen(ContainerOpenResponse r) {
        if (!r.Ok) {
            Ctx.Say(r.Message);
            return;
        }

        bool samePlace = IsOpened() && r.X == _x && r.Y == _y && r.Z == _z;
        _x = r.X;
        _y = r.Y;
        _z = r.Z;
        _type = r.ContainerType;
        _slots = r.Slots ?? _noSlots;
        _message = "";
        _typed = "";
        if (!samePlace) {
            _page = 0;
            _selected = FirstInteresting();
        } else if (_slots.FindIndex(s => s.Index == _selected) < 0) {
            _selected = FirstInteresting();
        }

        if (IsOpened()) Build();
        else TryOpen();
    }

    public void OnEdit(ContainerEditResponse r) {
        if (!r.Ok) {
            _message = r.Message;
            Ctx.Say(r.Message);
        } else {
            int i = _slots.FindIndex(s => s.Index == r.Slot.Index);
            if (i >= 0) _slots[i] = r.Slot;
            _typed = "";
            _message = Msg.T("gui-container-saved", r.Slot.Index);
        }

        RebuildIfOpen();
    }

    /// <summary>The first broken slot, else the first filled one, else the first slot.</summary>
    private int FirstInteresting() {
        foreach (ContainerSlotDto s in _slots)
            if (s.Missing) return s.Index;

        foreach (ContainerSlotDto s in _slots)
            if (!s.Empty) return s.Index;

        return _slots.Count > 0 ? _slots[0].Index : -1;
    }

    private ContainerSlotDto? Selected => _slots.Find(s => s.Index == _selected);

    // ------------------------------------------------------------------ layout

    protected override void Build() {
        GuiComposer c = Begin("moddingcleanup-container", Title);

        // fixed size: the dialog does not jump when the page or the selection changes
        c.AddStaticCustomDraw(R(0, 0, PanelX + PanelW, Top + BodyH), (_, _, _) => { });

        double y = Top;
        c.Txt(Msg.T("gui-container-info", _type, _slots.Count), Text, R(0, y + 2, 520, 24));
        c.Btn(Msg.T("gui-reload"), () => {
            Ctx.Send(new ContainerOpenRequest {
                X = _x,
                Y = _y,
                Z = _z,
                TargetType = EspTargeting.TypeLineOfSight
            });
            return true;
        }, R(PanelX + PanelW - 110, y - 2, 110, 26));
        y += 36;

        string broken = Ctx.Config.Current.Colors.BrokenSlot;
        double[] brokenRgb = Icons.Hex(broken);
        int pages = Math.Max(1, (_slots.Count + PerPage - 1) / PerPage);
        _page = Math.Clamp(_page, 0, pages - 1);
        int first = _page * PerPage;
        int onPage = Math.Max(0, Math.Min(PerPage, _slots.Count - first));
        int rows = Math.Max(1, (onPage + Cols - 1) / Cols);

        // --- the grid: backgrounds and broken slots drawn here, working items by the game's own slot element
        _grid = R(0, y, Cols * (Cell + Gap) - Gap, rows * (Cell + Gap) - Gap);
        List<ContainerSlotDto> shown = _slots.GetRange(first, onPage);
        int selected = _selected;
        c.AddStaticCustomDraw(_grid, (cr, _, b) => DrawGrid(cr, b, shown, selected, brokenRgb));

        var icons = new StackIcons(Ctx.Capi, PerPage + 1, this);
        for (int n = 0; n < shown.Count; n++) {
            ContainerSlotDto slot = shown[n];
            double cx = n % Cols * (Cell + Gap);
            double cy = y + n / Cols * (Cell + Gap);
            if (slot.Empty) continue;

            if (!slot.Missing && icons.Add(c, cx + Cell / 2, cy + Cell / 2, slot.Code, slot.StackSize, slot.ItemClass, Cell * 0.78, true)) continue;

            // broken (or unknown to this client): the game cannot show it, say what it is instead
            c.Hover(Msg.T("container-slot-missing-hover", slot.Code, slot.ModId, slot.StackSize), cx, cy, Cell, Cell, 360);
        }

        double below = y + rows * (Cell + Gap) + 6;
        if (pages > 1)
            c.Pager(0, below, Cols * (Cell + Gap) - Gap, Msg.T("gui-page-simple", _page + 1, pages, _slots.Count), d => {
                _page = Math.Clamp(_page + d, 0, pages - 1);
                Build();
                return true;
            });
        c.Txt(_message, UiKit.Dim, R(0, Top + BodyH - 26, PanelX - 10, 22));

        BuildPanel(c, y, icons, brokenRgb);

        End(c);
        SingleComposer.GetTextInput("count")?.SetValue(_typed.Length > 0 ? _typed : CurrentCount());
    }

    private string CurrentCount() => Selected is { Empty: false } s ? s.StackSize.ToString() : "";

    private void BuildPanel(GuiComposer c, double y, StackIcons icons, double[] brokenRgb) {
        c.Box(PanelX, y, PanelW, Top + BodyH - y - 8);
        ContainerSlotDto? slot = Selected;
        double px = PanelX + 12;
        double py = y + 10;

        if (slot == null) {
            c.Txt(Msg.T("container-select-hint"), UiKit.Dim, R(px, py, PanelW - 24, 44));
            return;
        }

        c.Txt(Msg.T("container-slot-title", slot.Index), UiKit.Scaled(CairoFont.WhiteSmallishText()), R(px, py, PanelW - 24, 24));
        py += 32;

        if (slot.Empty) {
            c.Txt(Msg.T("container-panel-empty"), UiKit.Dim, R(px, py, PanelW - 24, 44));
            c.TextButton(px, py + 52, 140, 28, Msg.T("gui-container-replace"), Msg.T("container-add-hover"), () => Replace(slot.Index));
            return;
        }

        // large icon (or the orange placeholder) with the code next to it
        const double big = 56;
        bool shownIcon = !slot.Missing && icons.Add(c, px + big / 2, py + big / 2, slot.Code, slot.StackSize, slot.ItemClass, big * 0.78, true);
        if (!shownIcon) {
            c.AddStaticCustomDraw(R(px, py, big, big), (cr, _, b) => {
                Gfx.Begin(cr, b);
                Gfx.RoundRect(cr, 0, 0, big, big, 5);
                cr.SetSourceRGBA(brokenRgb[0], brokenRgb[1], brokenRgb[2], 0.25);
                cr.FillPreserve();
                cr.SetSourceRGBA(brokenRgb[0], brokenRgb[1], brokenRgb[2], 1);
                cr.LineWidth = 2;
                cr.Stroke();
                Icons.Draw(cr, IconKind.Question, 30, 30, brokenRgb, 13, 13);
                Gfx.End(cr);
            });
        }

        string shortCode = slot.Code.Contains(':') ? slot.Code.Substring(slot.Code.IndexOf(':') + 1) : slot.Code;
        c.Txt(UiKit.Clip(shortCode, 26), slot.Missing ? Colored(Ctx.Config.Current.Colors.BrokenSlot) : Text,
            R(px + big + 10, py + 2, PanelW - big - 34, 24));
        c.Hover(slot.Code, px + big + 10, py, PanelW - big - 34, 28, 420);
        c.Txt(Msg.T("container-mod", slot.ModId), UiKit.Dim, R(px + big + 10, py + 30, PanelW - big - 34, 22));
        py += big + 10;

        ItemStack? stack = slot.Missing ? null : StackIcons.Resolve(Ctx.Capi, slot.Code, slot.StackSize, slot.ItemClass);
        int max = stack?.Collectible?.MaxStackSize ?? 0;
        c.Txt(max > 0
                ? Msg.T("container-stack", slot.StackSize, max)
                : Msg.T("container-stack-unknown", slot.StackSize),
            Text, R(px, py, PanelW - 24, 22));
        py += 26;

        if (slot.Missing) {
            c.Txt(Msg.T("container-broken-note"), Colored(Ctx.Config.Current.Colors.BrokenSlot), R(px, py, PanelW - 24, 44));
        }

        py = y + 10 + 32 + big + 10 + 26 + 46;

        // stack size controls: [-] [number] [+] [Set]  and  [Max]
        int index = slot.Index;
        c.Btn("-", () => Step(index, -1), R(px, py, 30, 28));
        c.AddTextInput(R(px + 34, py, 70, 28), t => _typed = t.Trim(), Text, "count");
        c.Btn("+", () => Step(index, 1), R(px + 108, py, 30, 28));
        c.Btn(Msg.T("gui-container-set"), () => SetCount(index), R(px + 144, py, 60, 28));
        if (max > 0)
            c.TextButton(px + 208, py, 68, 28, Msg.T("container-max"), Msg.T("container-max-hover", max), () => {
                Send(index, "count", "", max);
                return true;
            });
        py += 38;

        c.TextButton(px, py, 130, 28, Msg.T("gui-container-replace"), Msg.T("container-replace-hover"), () => Replace(index));
        c.TextButton(px + 138, py, 130, 28, Msg.T("gui-container-remove"), Msg.T("container-remove-hover"), () => Remove(index));
    }

    private void DrawGrid(Context cr, ElementBounds b, List<ContainerSlotDto> shown, int selected, double[] broken) {
        Gfx.Begin(cr, b);
        for (int n = 0; n < shown.Count; n++) {
            ContainerSlotDto slot = shown[n];
            double x = n % Cols * (Cell + Gap);
            double y = n / Cols * (Cell + Gap);

            Gfx.RoundRect(cr, x, y, Cell, Cell, 4);
            if (slot.Missing) cr.SetSourceRGBA(broken[0], broken[1], broken[2], 0.28);
            else cr.SetSourceRGBA(0, 0, 0, 0.38);
            cr.FillPreserve();
            if (slot.Missing) {
                cr.SetSourceRGBA(broken[0], broken[1], broken[2], 1);
                cr.LineWidth = 2;
            } else {
                cr.SetSourceRGBA(0.62, 0.50, 0.32, 0.55);
                cr.LineWidth = 1;
            }

            cr.Stroke();
            cr.NewPath();

            if (slot.Missing) {
                Icons.Draw(cr, IconKind.Question, 24, 24, broken, x + 12, y + 8);
                string count = slot.StackSize.ToString();
                Gfx.Text(cr, UiKit.Font, count, x + Cell - 4 - Gfx.Width(UiKit.Font, count), y + Cell - 4 - Gfx.LineHeight(UiKit.Font));
            }

            if (slot.Index == selected) {
                Gfx.RoundRect(cr, x - 1, y - 1, Cell + 2, Cell + 2, 5);
                cr.SetSourceRGBA(0.97, 0.85, 0.25, 1);
                cr.LineWidth = 2.5;
                cr.Stroke();
                cr.NewPath();
            }
        }

        Gfx.End(cr);
    }

    // ------------------------------------------------------------------ mouse

    public override void OnMouseDown(MouseEvent args) {
        NoteClick(args);
        if (IsOpened() && _grid != null && _grid.PointInside(args.X, args.Y)) {
            double s = Gfx.Scale;
            double lx = (args.X - _grid.absX) / s;
            double ly = (args.Y - _grid.absY) / s;
            int col = (int) Math.Floor(lx / (Cell + Gap));
            int row = (int) Math.Floor(ly / (Cell + Gap));
            bool inCell = lx - col * (Cell + Gap) <= Cell && ly - row * (Cell + Gap) <= Cell;
            int n = _page * PerPage + row * Cols + col;
            if (col >= 0 && col < Cols && row >= 0 && row < RowsPerPage && inCell && n < _slots.Count) {
                _selected = _slots[n].Index;
                _typed = "";
                _message = "";
                args.Handled = true;
                Build();
                return;
            }
        }

        base.OnMouseDown(args);
    }

    // ------------------------------------------------------------------ edits (all go to the server)

    private bool Step(int index, int delta) {
        ContainerSlotDto? slot = _slots.Find(s => s.Index == index);
        if (slot == null || slot.Empty) return true;

        int next = Math.Max(1, slot.StackSize + delta);
        if (next != slot.StackSize) Send(index, "count", "", next);
        return true;
    }

    private bool SetCount(int index) {
        string text = _typed.Length > 0 ? _typed : CurrentCount();
        if (!int.TryParse(text, out int count) || count < 1) {
            _message = Msg.T("container-bad-count");
            Build();
            return true;
        }

        Send(index, "count", "", count);
        return true;
    }

    private bool Remove(int index) {
        Send(index, "remove", "", 0);
        return true;
    }

    private bool Replace(int index) {
        ContainerSlotDto? slot = _slots.Find(s => s.Index == index);
        int count = slot is { Empty: false } ? slot.StackSize : 1;
        // Replacement may be an item or a block: the server resolves the code.
        Ctx.Dialogs.ItemPicker.Pick(true, code => Send(index, "replace", code, count));
        return true;
    }

    private void Send(int index, string operation, string code, int count) =>
        Ctx.Send(new ContainerEditRequest {
            X = _x,
            Y = _y,
            Z = _z,
            SlotIndex = index,
            Operation = operation,
            Code = code,
            Count = count
        });
}
