using System;
using System.Collections.Generic;
using System.Globalization;
using ModdingCleanup.Config;
using ModdingCleanup.modules.client.commands.esp;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModdingCleanup.modules.client.gui.hub;

/// <summary>
///     ESP tab: switch the ESP on or off and manage its filters, mode and limits. ONE rule for every setting on this
///     page: changes are staged and only take effect (and are saved) when you press Apply (or Enter). Only the on/off
///     button acts at once, because it is a button and not a setting. Saved to the client config file (the same path
///     the .mcl esp commands use). Colors are edited in Config &gt; Client.
/// </summary>
public sealed class EspTab : HubTabView {
    private const double LabelW = 330;
    private const double RowStep = 36;
    private static readonly string[] ModeIds = { "Lines", "Highlight" };

    private bool _blocks = true;
    private string _code = "";
    private bool _items = true;
    private string _maxDistance = "0";
    private string _maxHighlights = "1000";
    private string _message = "";
    private string _mode = "Lines";
    private string _mods = "";
    private string _refresh = "5";
    private long _lastTickMs;

    public EspTab(ClientContext ctx, HubDialog hub) : base(ctx, hub) { }

    public override HubTab Id => HubTab.Esp;

    public override void OnShow() => LoadStaged();

    public override void OnEnter() => Apply();

    /// <summary>Refreshes the status line (counts of received / shown entries) every "Update interval" seconds.</summary>
    public override void OnTick(long nowMs) {
        int seconds = Math.Clamp(Ctx.Config.Current.Esp.RefreshSeconds, 1, 600);
        if (nowMs - _lastTickMs < seconds * 1000L) return;

        _lastTickMs = nowMs;
        SetText("esp-status", StatusText());
    }

    private void LoadStaged() {
        EspSettings e = Ctx.Config.Current.Esp;
        _mode = e.Mode;
        _blocks = e.ShowBlocks;
        _items = e.ShowItems;
        _maxDistance = e.MaxDistanceBlocks.ToString(CultureInfo.InvariantCulture);
        _maxHighlights = e.MaxHighlights.ToString(CultureInfo.InvariantCulture);
        _refresh = e.RefreshSeconds.ToString(CultureInfo.InvariantCulture);
        _mods = string.Join(", ", e.ModIdFilter);
        _code = e.CodeFilter;
        _message = "";
    }

    public override void Build(GuiComposer c, double x, double y, double w, double h) {
        double cx = x + LabelW;

        // --- status + toggle
        c.Dyn(StatusText(), UiKit.Font, UiKit.R(x, y + 6, 470, 22), "esp-status");
        c.TextButton(x + 480, y, 130, 30, Msg.T(Ctx.Esp.Enabled ? "esp-turn-off" : "esp-turn-on"), Msg.T("esp-toggle-hover"),
            () => {
                Ctx.Esp.Toggle();
                _message = "";
                Rebuild();
                return true;
            }, Ctx.Esp.Enabled ? EnumButtonStyle.MainMenu : EnumButtonStyle.Normal);
        c.IconButton(x + 620, y, 34, 30, IconKind.Refresh, Icons.White, Msg.T("esp-refresh-hover"), () => {
            SetText("esp-status", StatusText());
            return true;
        });
        y += 46;

        // --- every setting below is staged; Apply saves them all
        // the hint is dim while everything is applied; it turns into an orange warning while staged changes wait
        c.Dyn(Pending() ? "" : Msg.T("esp-staged-hint"), UiKit.Dim, UiKit.R(x, y, w, 22), "esp-hint");
        c.Dyn(Pending() ? Msg.T("esp-pending") : "", UiKit.Colored(Icons.Orange), UiKit.R(x, y, w, 22), "esp-warn");
        y += 28;

        Label(c, x, y, "esp-mode", "esp-mode-hover");
        c.AddChoice("mode", cx, y, 200, ModeIds, new[] { Msg.T("esp-mode-lines"), Msg.T("esp-mode-highlight") }, _mode,
            v => {
                _mode = v;
                Touch();
            });
        y += RowStep;

        Label(c, x, y, "esp-blocks", "esp-blocks-hover");
        c.Switch(on => {
            _blocks = on;
            Touch();
        }, cx, y, "blocks");
        Post.Add(composer => composer.GetSwitch("blocks")?.SetValue(_blocks));
        y += RowStep;

        Label(c, x, y, "esp-items", "esp-items-hover");
        c.Switch(on => {
            _items = on;
            Touch();
        }, cx, y, "items");
        Post.Add(composer => composer.GetSwitch("items")?.SetValue(_items));
        y += RowStep;

        Label(c, x, y, "esp-distance", "esp-distance-hover");
        c.AddNumber(Post, "dist", cx, y, _maxDistance, 0, 100000, 10, false, v => {
            _maxDistance = v;
            Touch();
        });
        y += RowStep;

        Label(c, x, y, "esp-max", "esp-max-hover");
        c.AddNumber(Post, "max", cx, y, _maxHighlights, 1, 20000, 100, false, v => {
            _maxHighlights = v;
            Touch();
        });
        y += RowStep;

        Label(c, x, y, "esp-refresh", "esp-refresh-seconds-hover");
        c.AddNumber(Post, "refresh", cx, y, _refresh, 1, 600, 1, false, v => {
            _refresh = v;
            Touch();
        });
        y += RowStep;

        Label(c, x, y, "esp-mods", "esp-mods-hover");
        c.AddTextInput(UiKit.R(cx, y, 380, 28), t => {
            _mods = t.Trim();
            Touch();
        }, UiKit.Font, "mods");
        Post.Add(composer => composer.GetTextInput("mods")?.SetValue(_mods));
        y += RowStep;

        Label(c, x, y, "esp-code", "esp-code-hover");
        c.AddTextInput(UiKit.R(cx, y, 380, 28), t => {
            _code = t.Trim();
            Touch();
        }, UiKit.Font, "code");
        Post.Add(composer => composer.GetTextInput("code")?.SetValue(_code));
        y += RowStep + 2;

        c.TextButton(x, y, 150, 30, Msg.T("esp-apply"), Msg.T("esp-apply-hover"), () => {
            Apply();
            return true;
        });
        c.TextButton(x + 160, y, 170, 30, Msg.T("esp-reset"), Msg.T("esp-reset-hover"), () => {
            // staged like everything else: clears the fields, Apply saves
            _mods = "";
            _code = "";
            _maxDistance = "0";
            _message = Msg.T("esp-staged-reset");
            Rebuild();
            return true;
        });
        c.Dyn(_message, UiKit.Dim, UiKit.R(x + 345, y + 6, w - 345, 22), "esp-msg");

        // --- color legend (read only): one line per color, so nothing wraps into the next line
        double ly = y + 42;
        c.Txt(Msg.T("esp-legend"), UiKit.Dim, UiKit.R(x, ly + 3, 90, 22));
        Legend(c, x + 96, ly, Ctx.Config.Current.Colors.ContainerWithMissingItems, "esp-legend-containers");
        Legend(c, x + 96, ly + 28, Ctx.Config.Current.Colors.MissingBlock, "esp-legend-blocks");
        Legend(c, x + 96 + 230, ly + 28, Ctx.Config.Current.Colors.PlannedByAutofire, "esp-legend-planned");
        c.Txt(Msg.T("esp-legend-hint"), UiKit.Dim, UiKit.R(x, ly + 58, w, 22));
    }

    private static void Label(GuiComposer c, double x, double y, string key, string hoverKey) {
        c.Txt(Msg.T(key), UiKit.Font, UiKit.R(x, y + 4, LabelW - 10, 22));
        c.Hover(Msg.T(hoverKey), x, y, LabelW - 10, 28);
    }

    private static void Legend(GuiComposer c, double x, double y, string hex, string key) {
        double[] rgb = Icons.Hex(hex);
        c.AddStaticCustomDraw(UiKit.R(x, y, 24, 20), (cr, _, b) => {
            Gfx.Begin(cr, b);
            Gfx.Rect(cr, 0, 0, 24, 20, new[] { 0.0, 0.0, 0.0, 0.8 });
            Gfx.Rect(cr, 2, 2, 20, 16, new[] { rgb[0], rgb[1], rgb[2], 1.0 });
            Gfx.End(cr);
        });
        c.Txt(Msg.T(key), UiKit.Font, UiKit.R(x + 32, y, 400, 22));
    }

    /// <summary>Staged values that differ from what is saved and live (compared as the Apply step would store them).</summary>
    private bool Pending() {
        EspSettings e = Ctx.Config.Current.Esp;
        static string N(string s) => s.Trim();
        var mods = new List<string>(_mods.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return _mode != e.Mode || _blocks != e.ShowBlocks || _items != e.ShowItems ||
               N(_maxDistance) != e.MaxDistanceBlocks.ToString(CultureInfo.InvariantCulture) ||
               N(_maxHighlights) != e.MaxHighlights.ToString(CultureInfo.InvariantCulture) ||
               N(_refresh) != e.RefreshSeconds.ToString(CultureInfo.InvariantCulture) ||
               N(_code) != N(e.CodeFilter) || !string.Join(",", mods).Equals(string.Join(",", e.ModIdFilter));
    }

    private void Touch() {
        bool pending = Pending();
        SetText("esp-hint", pending ? "" : Msg.T("esp-staged-hint"));
        SetText("esp-warn", pending ? Msg.T("esp-pending") : "");
    }

    private string StatusText() => Msg.T(Ctx.Esp.Enabled ? "esp-status-on" : "esp-status-off", Ctx.Esp.TotalReceived,
        Ctx.Esp.Visible.Count);

    private void SetText(string key, string text) => UiKit.SetDyn(Hub.Composer, key, text);

    /// <summary>Saves the staged numbers and filters (validated against the same ranges as the config validator).</summary>
    private void Apply() {
        if (!int.TryParse(_maxDistance, NumberStyles.Integer, CultureInfo.InvariantCulture, out int distance) ||
            !int.TryParse(_maxHighlights, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max) ||
            !int.TryParse(_refresh, NumberStyles.Integer, CultureInfo.InvariantCulture, out int refresh)) {
            _message = Msg.T("esp-bad-number");
            Rebuild();
            return;
        }

        distance = Math.Clamp(distance, 0, 100000);
        max = Math.Clamp(max, 1, 20000);
        refresh = Math.Clamp(refresh, 1, 600);
        var mods = new List<string>();
        foreach (string part in _mods.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            mods.Add(part);
        string code = _code;

        string mode = _mode;
        bool blocks = _blocks, items = _items;
        Change(s => {
            s.Mode = mode;
            s.ShowBlocks = blocks;
            s.ShowItems = items;
            s.MaxDistanceBlocks = distance;
            s.MaxHighlights = max;
            s.RefreshSeconds = refresh;
            s.ModIdFilter = mods;
            s.CodeFilter = code;
        });
        LoadStaged();
        _message = Msg.T("esp-setting-saved");
        Rebuild();
    }

    private void Change(Action<EspSettings> change) {
        TextCommandResult result = EspSetting.Change(Ctx, change);
        _message = result.Status == EnumCommandStatus.Success ? Msg.T("esp-setting-saved") : result.StatusMessage ?? "";
        SetText("esp-status", StatusText());
        SetText("esp-msg", _message);
    }
}
