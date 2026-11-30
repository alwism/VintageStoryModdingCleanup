using System;
using System.Collections.Generic;
using System.Globalization;
using ModdingCleanup.modules.common;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ModdingCleanup.modules.client.gui.hub;

/// <summary>
///     One editable JSON document (server settings or the client file): the parsed JSON, the pending edits as text and
///     the status line. Settings the schema does not list stay in the document untouched.
/// </summary>
public sealed class SettingsForm {
    private readonly Dictionary<string, string> _edits = new();

    public string Message = "";
    public JObject? Root;

    public bool Loaded => Root != null;

    /// <summary>True after the edits were written into the document until the server confirmed the save.</summary>
    public bool PendingSave;

    /// <summary>Anything changed that is not saved yet (a real edit, or a save that was not confirmed).</summary>
    public bool Dirty {
        get {
            if (PendingSave) return true;
            foreach (string path in _edits.Keys)
                if (IsEdited(path)) return true;
            return false;
        }
    }

    /// <summary>The path has an edit that differs from the document value (typing the same value back is no change).</summary>
    public bool IsEdited(string path) {
        if (!_edits.TryGetValue(path, out string? edited)) return false;

        string? original = Original(path);
        if (original == null) return false;
        if (string.Equals(original, edited, StringComparison.OrdinalIgnoreCase)) return false;

        return !(double.TryParse(original, NumberStyles.Float, CultureInfo.InvariantCulture, out double a) &&
                 double.TryParse(edited, NumberStyles.Float, CultureInfo.InvariantCulture, out double b) && a == b);
    }

    public bool AnyEdited(IEnumerable<string> paths) {
        foreach (string path in paths)
            if (IsEdited(path))
                return true;
        return false;
    }

    private string? Original(string path) {
        JToken? token = Root?.SelectToken(path);
        if (token == null) return null;

        return token.Type switch {
            JTokenType.Boolean => token.Value<bool>() ? "true" : "false",
            JTokenType.Float => token.Value<double>().ToString("R", CultureInfo.InvariantCulture),
            _ => token.ToString()
        };
    }

    public void Clear(string message) {
        Root = null;
        _edits.Clear();
        PendingSave = false;
        Message = message;
    }

    public bool TryLoad(string json, out string? error) {
        try {
            Root = JObject.Parse(json);
        } catch (JsonException ex) {
            error = ex.Message;
            return false;
        }

        error = null;
        _edits.Clear();
        PendingSave = false;
        return true;
    }

    /// <summary>The value to show: the pending edit if there is one, else the document value. Null when the path does not exist.</summary>
    public string? Current(string path) {
        if (_edits.TryGetValue(path, out string? edited)) return edited;

        JToken? token = Root?.SelectToken(path);
        if (token == null) return null;

        return token.Type switch {
            JTokenType.Boolean => token.Value<bool>() ? "true" : "false",
            JTokenType.Float => token.Value<double>().ToString("R", CultureInfo.InvariantCulture),
            _ => token.ToString()
        };
    }

    public bool Has(string path) => Root?.SelectToken(path) != null;

    public void Set(string path, string text) => _edits[path] = text;

    /// <summary>Writes the pending edits into the document. On a bad value nothing is half-applied.</summary>
    public bool ApplyEdits(out string? error) {
        var replacements = new List<(JToken Token, JToken Value)>();
        foreach ((string path, string text) in _edits) {
            JToken? token = Root!.SelectToken(path);
            if (token == null) continue;

            try {
                JToken replacement = token.Type switch {
                    JTokenType.Boolean => new JValue(bool.Parse(text)),
                    JTokenType.Integer => new JValue(long.Parse(text, CultureInfo.InvariantCulture)),
                    JTokenType.Float => new JValue(double.Parse(text, CultureInfo.InvariantCulture)),
                    _ => new JValue(text)
                };
                replacements.Add((token, replacement));
            } catch (FormatException) {
                error = Msg.T("gui-config-bad-value", path, text);
                return false;
            }
        }

        bool changed = false;
        foreach (string path in _edits.Keys)
            if (IsEdited(path))
                changed = true;

        foreach ((JToken token, JToken value) in replacements) token.Replace(value);
        if (changed) PendingSave = true;
        _edits.Clear();
        error = null;
        return true;
    }
}
