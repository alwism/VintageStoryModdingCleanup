using System;
using System.Collections.Generic;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     Filter text box with server-side autocomplete: while typing, the server is asked (at most every 250 ms) for
///     matching codes, mod ids or actors; the matches fill a drop-down next to the box. Picking one applies the
///     filter. The game's GUI toolkit has no inline completion list, so the drop-down is the closest thing.
///     The drop-down's first entry is the heading "Suggestions (n)". It always shows the number of entries that are
///     really in the list: the list is replaced and the selection reset to the heading whenever an answer arrives,
///     answers for a text that is no longer in the box are dropped, and every table request asks again (<see cref="Sync" />).
/// </summary>
public sealed class FilterField {
    private const string InputKey = "filter";
    private const string DropKey = "suggest";
    private const int DelayMs = 250;
    private const int ServerMaxText = 64;

    private readonly ClientContext _ctx;
    private readonly int _scope;
    private long _callback;
    private List<string> _items = new();
    private string _requested = "\u0001";

    public FilterField(ClientContext ctx, int scope) {
        _ctx = ctx;
        _scope = scope;
    }

    /// <summary>The text the table is filtered with.</summary>
    public string Text { get; set; } = "";

    public void Build(GuiComposer c, double x, double y, double inputW, double dropW, Action apply) {
        c.AddTextInput(UiKit.R(x, y, inputW, 28), t => OnTyped(t.Trim()), UiKit.Font, InputKey);
        string[] values = new string[_items.Count + 1];
        string[] names = new string[_items.Count + 1];
        Fill(values, names);
        c.AddDropDown(values, names, 0, (code, _) => {
            if (code.Length == 0) return;

            Text = code;
            Sync();
            apply();
        }, UiKit.R(x + inputW + 6, y, dropW, 28), DropKey);
    }

    /// <summary>Call after the composer was composed: puts the text into the box.</summary>
    public void AfterCompose(GuiComposer c) => c.GetTextInput(InputKey)?.SetValue(Text);

    /// <summary>First request when the tab opens.</summary>
    public void Prime() => Send(Text);

    /// <summary>Asks for the suggestions of the current text (no-op when that text was already asked for).</summary>
    public void Sync() => Send(Text);

    /// <summary>Asks again even for the same text: the cache grows while the scan runs, so the answer changes.</summary>
    public void Refresh() {
        _requested = "\u0001";
        Send(Text);
    }

    /// <summary>Sets the text from code (the clear button) and asks for matching suggestions at once.</summary>
    public void SetText(string text) {
        Text = text;
        Send(text);
    }

    public void OnResponse(SuggestResponse r, GuiComposer? composer) {
        if (r.Scope != _scope) return;

        // The answer belongs to an older text: the box moved on, a newer answer follows.
        string expected = _requested.Length > ServerMaxText ? _requested.Substring(0, ServerMaxText) : _requested;
        if (r.Text != expected) return;

        _items = r.Items;
        GuiElementDropDown? drop = composer?.GetDropDown(DropKey);
        if (drop == null) return;

        string[] values = new string[_items.Count + 1];
        string[] names = new string[_items.Count + 1];
        Fill(values, names);
        drop.SetList(values, names);
        drop.SetSelectedIndex(0); // shows the new heading "Suggestions (n)"
    }

    private void Fill(string[] values, string[] names) {
        values[0] = "";
        names[0] = _items.Count == 0 ? Msg.T("gui-suggest-none") : Msg.T("gui-suggest-count", _items.Count);
        for (int i = 0; i < _items.Count; i++) {
            values[i + 1] = _items[i];
            names[i + 1] = UiKit.Clip(_items[i], 38);
        }
    }

    private void OnTyped(string text) {
        Text = text;
        if (_callback != 0) return;

        _callback = _ctx.Capi.Event.RegisterCallback(_ => {
            _callback = 0;
            Send(Text);
        }, DelayMs);
    }

    private void Send(string text) {
        if (text == _requested || !_ctx.Connected) return;

        _requested = text;
        _ctx.Channel.SendPacket(new SuggestRequest {
            Scope = _scope,
            Text = text
        });
    }
}
