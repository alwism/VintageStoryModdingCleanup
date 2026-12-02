using System;
using ModdingCleanup.modules.client.gui;
using ModdingCleanup.modules.common.network;

namespace ModdingCleanup.modules.client;

/*
 * Tells the server "I am working here" while one of this mod's windows is open and the mouse is being used, so the
 * server's AFK kick does not hit an admin who is busy in the rule editor or the config. Sent at most every 30 s.
 * The server decides: permission, rate limit and the Network.KeepAliveWhileUiOpen setting are checked there.
 */
public sealed class AfkKeepAlive(ClientContext ctx) {
    private const int TickMs = 1000;
    private const long ActiveWindowMs = 120_000; // no mouse movement for this long = not working, stop pinging
    private const long PingEveryMs = 30_000;

    private int _lastX = -1, _lastY = -1;
    private long _lastActive, _lastPing;

    public void Start() => ctx.Capi.Event.RegisterGameTickListener(_ => Tick(), TickMs);

    private void Tick() {
        if (!ctx.Connected || ctx.ServerAuthorized != true) return;

        DialogManager d = ctx.Dialogs;
        if (!(d.Hub.IsOpened() || d.ItemPicker.IsOpened() || d.Container.IsOpened() || d.DryRun.IsOpened())) {
            _lastX = _lastY = -1;
            return;
        }

        long now = Environment.TickCount64;
        int x = ctx.Capi.Input.MouseX, y = ctx.Capi.Input.MouseY;
        if (x != _lastX || y != _lastY) {
            _lastX = x;
            _lastY = y;
            _lastActive = now;
        }

        if (now - _lastActive > ActiveWindowMs || now - _lastPing < PingEveryMs) return;

        _lastPing = now;
        ctx.Channel.SendPacket(new ActivityPingRequest());
    }
}
