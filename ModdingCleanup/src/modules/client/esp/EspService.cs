using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModdingCleanup.modules.client.esp;

/*
 * ESP Logic
 */
public sealed class EspService(ClientContext ctx) {
    private const int HighlightSlotId = 77310;

    private readonly List<EspEntry> _incoming = [];
    private List<EspEntry> _all = [];
    private bool _highlightActive;
    private long _lastRefilterMs;
    private double _lastFilterX = double.NaN, _lastFilterY, _lastFilterZ;
    private long _lastRequestMs;
    private long _listenerId;
    private EspRenderer? _renderer;
    private int _sequence;
    private List<EspEntry> _visible = [];

    public bool Enabled { get; private set; }
    public int TotalReceived => _all.Count;
    public IReadOnlyList<EspEntry> Visible => _visible;
    public IReadOnlyList<EspEntry> All => _all;

    public void Start() {
        _renderer = new EspRenderer(ctx);
        ctx.Capi.Event.RegisterRenderer(_renderer, EnumRenderStage.AfterBlit, "mcl-esp");
        _listenerId = ctx.Capi.Event.RegisterGameTickListener(OnTick, 250);
        if (ctx.Config.Current.Esp.Enabled) SetEnabled(true);
    }

    public void Dispose() {
        if (_listenerId != 0) ctx.Capi.Event.UnregisterGameTickListener(_listenerId);
        _renderer?.Dispose();
        ClearHighlights();
    }

    private void SetEnabled(bool on) {
        Enabled = on;
        if (!on) {
            _all = [];
            _visible = [];
            ClearHighlights();
            return;
        }

        _lastRequestMs = 0;
    }

    public void Toggle() {
        SetEnabled(!Enabled);
        ctx.Say(Msg.T(Enabled ? "esp-on" : "esp-off"));
    }

    /// <summary>Re-applies filters after a setting changed (commands, config reload).</summary>
    public void Refilter() {
        _forceHighlights = true; // colors or mode may have changed even when the list is the same
        ApplyFilters();
    }

    private void OnTick(float dt) {
        if (!Enabled || !ctx.Connected) return;

        long now = Environment.TickCount64;
        EspSettings s = ctx.Config.Current.Esp;
        if (now - _lastRequestMs >= s.RefreshSeconds * 1000L) {
            _lastRequestMs = now;
            _sequence++;
            ctx.Channel.SendPacket(new EspRequest {
                Sequence = _sequence
            });
        }

        // The player moves: re-sort the nearest-first cap, but only when he moved a few blocks since the last pass.
        if (now - _lastRefilterMs >= 1000 && MovedSinceFilter()) ApplyFilters();
    }

    public void OnResponse(EspResponse response) {
        if (!Enabled || response.Sequence != _sequence) return;

        if (!response.Ok) {
            if (ctx.ServerAuthorized == false) SetEnabled(false);
            return;
        }

        if (response.First) _incoming.Clear();
        foreach (EspEntryDto e in response.Entries) _incoming.Add(new EspEntry(e.X, e.Y, e.Z, e.Kind, e.ModId, e.Code, e.Planned));

        if (!response.Last) return;
        _all = [.. _incoming];
        _forceHighlights = true;
        ApplyFilters();
    }

    private bool MovedSinceFilter() {
        EntityPlayer? player = ctx.Capi.World.Player?.Entity;
        if (player == null) return false;
        if (double.IsNaN(_lastFilterX)) return true;

        double dx = player.Pos.X - _lastFilterX, dy = player.Pos.Y - _lastFilterY, dz = player.Pos.Z - _lastFilterZ;
        return dx * dx + dy * dy + dz * dz >= 9; // 3 blocks
    }

    private void ApplyFilters() {
        _lastRefilterMs = Environment.TickCount64;
        EntityPlayer? player = ctx.Capi.World.Player?.Entity;
        if (player == null) return;

        EspSettings s = ctx.Config.Current.Esp;
        Vec3d pos = player.Pos.XYZ;
        _lastFilterX = pos.X;
        _lastFilterY = pos.Y;
        _lastFilterZ = pos.Z;

        var scored = new List<(double Dist, EspEntry Entry)>(Math.Min(_all.Count, 4096));
        foreach (EspEntry e in _all) {
            double dx = e.X + 0.5 - pos.X, dy = e.Y + 0.5 - pos.Y, dz = e.Z + 0.5 - pos.Z;
            double d = dx * dx + dy * dy + dz * dz;
            if (EspFilter.Pass(e, s, d)) scored.Add((d, e));
        }

        // Nearest first, cut at the highlight limit. No sorting at all when everything fits.
        int max = Math.Max(1, s.MaxHighlights);
        if (scored.Count > max) scored.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        int take = Math.Min(max, scored.Count);
        var next = new List<EspEntry>(take);
        for (int i = 0; i < take; i++) next.Add(scored[i].Entry);

        bool same = next.Count == _visible.Count;
        for (int i = 0; same && i < next.Count; i++) same = ReferenceEquals(next[i], _visible[i]);
        if (same && !_forceHighlights) return; // nothing changed: do not rebuild the highlight list

        _forceHighlights = false;
        _visible = next;
        UpdateHighlights();
    }

    private bool _forceHighlights;

    // ------------------------------------------------------------------ "Highlight" mode

    private void UpdateHighlights() {
        EspSettings s = ctx.Config.Current.Esp;
        if (s.Mode != "Highlight" || !Enabled) {
            ClearHighlights();
            return;
        }

        IClientPlayer? player = ctx.Capi.World.Player;
        if (player == null) return;

        var positions = new List<BlockPos>(_visible.Count);
        var colors = new List<int>(_visible.Count);
        int blockColor = ColourHelper.ToArgb(ctx.Config.Current.Colors.MissingBlock);
        int containerColor = ColourHelper.ToArgb(ctx.Config.Current.Colors.ContainerWithMissingItems);
        int plannedColor = ColourHelper.ToArgb(ctx.Config.Current.Colors.PlannedByAutofire);
        foreach (EspEntry e in _visible) {
            positions.Add(new BlockPos(e.X, e.Y, e.Z));
            colors.Add(e.Planned ? plannedColor : e.Kind == EspEntry.KindContainer ? containerColor : blockColor);
        }

        ctx.Capi.World.HighlightBlocks(player, HighlightSlotId, positions, colors);
        _highlightActive = true;
    }

    private void ClearHighlights() {
        if (!_highlightActive) return;

        IClientPlayer? player = ctx.Capi.World.Player;
        if (player != null)
            ctx.Capi.World.HighlightBlocks(player, HighlightSlotId, new List<BlockPos>(), new List<int>());
        _highlightActive = false;
    }
}
