using System;
using System.Collections.Generic;
using ModdingCleanup.modules.common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     Shows the game's own icon of a block or item in a dialog. One instance per dialog
///     build: it owns a small dummy inventory with one slot per icon. Missing collectibles (no longer installed) cannot
///     be shown, <see cref="Resolve" /> returns null for them and the caller draws a placeholder.
/// </summary>
public sealed class StackIcons {
    private readonly ICoreClientAPI _capi;
    private readonly DummyInventory _inventory;
    private readonly int _capacity;
    private int _next;

    /// <summary>Creates the icon set of one dialog build; the owner draws it (<see cref="Render" />) while it is visible.</summary>
    public StackIcons(ICoreClientAPI capi, int capacity, CleanupDialog? owner = null) {
        owner?.Track(this);
        _capi = capi;
        _capacity = System.Math.Max(1, capacity);
        _inventory = new DummyInventory(capi, _capacity);
    }

    /// <summary>The stack for a code ("game:rock-granite"), or null when no such block or item exists any more.</summary>
    public static ItemStack? Resolve(ICoreClientAPI capi, string code, int count = 1, int itemClass = -1) {
        if (string.IsNullOrWhiteSpace(code)) return null;

        AssetLocation location;
        try {
            location = new AssetLocation(code.Trim());
        } catch (System.Exception) {
            return null;
        }

        if (itemClass != 1) {
            Block? block = capi.World.GetBlock(location);
            if (block != null && block.Id != 0 && !block.IsMissing) return new ItemStack(block, count);
        }

        if (itemClass != 0) {
            Item? item = capi.World.GetItem(location);
            if (item != null && item.Id != 0 && !item.IsMissing) return new ItemStack(item, count);
        }

        return null;
    }

    /// <summary>Room (design units) of one icon cell: a slot background of this size holds an icon of <see cref="DefaultSize" />.</summary>
    public const double Cell = 40;

    /// <summary>Icon size (design units) inside a <see cref="Cell" />.</summary>
    public const double DefaultSize = 32;

    /// <summary>
    ///     Adds the icon of a code centered at (cx, cy) (design units), drawn at <paramref name="size" /> design units (so
    ///     it follows the interface scale). False (nothing added) when the code does not resolve.
    /// </summary>
    public bool Add(GuiComposer c, double cx, double cy, string code, int count = 1, int itemClass = -1,
        double size = DefaultSize, bool showCount = false) {
        ItemStack? stack = Resolve(_capi, code, count, itemClass);
        return stack != null && Add(c, cx, cy, stack, size, showCount);
    }

    public bool Add(GuiComposer c, double cx, double cy, ItemStack stack, double size = DefaultSize, bool showCount = false) {
        if (_next >= _capacity) return false;

        ItemSlot slot = _inventory[_next++];
        slot.Itemstack = stack;

        // A 2 x 2 marker element: the composer calculates its position, the icon is drawn around that point in Render.
        ElementBounds marker = UiKit.R(cx - 1, cy - 1, 2, 2);
        c.AddStaticCustomDraw(marker, (_, _, _) => { });
        _icons.Add(new Icon(slot, marker, size, showCount));
        return true;
    }

    /// <summary>
    ///     Draws all icons (call from the dialog's OnRenderGUI). We draw them ourselves instead of using the game's
    ///     passive item slot because that one has a fixed size (cannot follow the interface scale) and is always drawn
    ///     above every window.
    /// </summary>
    public void Render() {
        double scale = Gfx.Scale;
        foreach (Icon i in _icons) {
            double cx = i.Marker.renderX + i.Marker.OuterWidth / 2;
            double cy = i.Marker.renderY + i.Marker.OuterHeight / 2;

            // Some blocks (ladders, beds) bring their own offset and scale and would stick out of the slot: clip every
            // icon to its cell. The game's scissor origin is the bottom left corner.
            double half = (System.Math.Max(Cell, i.Size + 4) - 2) * scale / 2;
            _capi.Render.GlScissor((int) (cx - half), (int) (_capi.Render.FrameHeight - (cy + half)), (int) (half * 2), (int) (half * 2));
            _capi.Render.GlScissorFlag(true);
            _capi.Render.RenderItemstackToGui(i.Slot, cx, cy, 100, (float) (i.Size * scale * Fit), ColorUtil.WhiteArgb, true, false,
                i.ShowCount);
            _capi.Render.GlScissorFlag(false);
        }
    }

    /// <summary>
    ///     The game draws an item about 1.25 times wider than the size it is given (measured in-game: size 32 filled a 40
    ///     cell; 0.74 leaves a little air so that bigger models fit). The sizes in design units are the VISIBLE size, so Render divides that out.
    /// </summary>
    private const double Fit = 0.74;

    private readonly List<Icon> _icons = new();

    private sealed record Icon(ItemSlot Slot, ElementBounds Marker, double Size, bool ShowCount);

    /// <summary>An inventory-slot look (dark rounded square with a light border) behind an icon; design units.</summary>
    public static void SlotBackground(GuiComposer c, double x, double y, double size, double[]? border = null) {
        double[] edge = border ?? new[] { 0.62, 0.50, 0.32, 0.55 };
        c.AddStaticCustomDraw(UiKit.R(x, y, size, size), (cr, _, b) => {
            Gfx.Begin(cr, b);
            Gfx.RoundRect(cr, 0.5, 0.5, size - 1, size - 1, 4);
            cr.SetSourceRGBA(0, 0, 0, 0.40);
            cr.FillPreserve();
            cr.SetSourceRGBA(edge[0], edge[1], edge[2], edge.Length > 3 ? edge[3] : 1);
            cr.LineWidth = 1;
            cr.Stroke();
            Gfx.End(cr);
        });
    }
}
