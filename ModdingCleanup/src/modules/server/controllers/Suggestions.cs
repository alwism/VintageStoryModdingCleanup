using System;
using System.Collections.Generic;

namespace ModdingCleanup.modules.server.controllers;

/// <summary>Filter autocomplete: case-insensitive "contains" over a list, prefix matches first.</summary>
public static class Suggestions {
    public static List<string> Match(IReadOnlyList<string> source, string text, int max) {
        string t = (text ?? "").Trim();
        var prefix = new List<string>();
        var inner = new List<string>();
        foreach (string value in source) {
            if (value.Length == 0) continue;

            int at = value.IndexOf(t, StringComparison.OrdinalIgnoreCase);
            if (t.Length > 0 && at < 0) continue;

            // "stairs:woodstair" counts as a prefix match for "stairs" and also for "woodstair" (the part after ':')
            bool starts = at == 0 || (at > 0 && value[at - 1] == ':');
            (starts ? prefix : inner).Add(value);
            if (prefix.Count >= max) break;
        }

        var result = new List<string>(prefix);
        foreach (string value in inner) {
            if (result.Count >= max) break;

            result.Add(value);
        }

        return result.Count > max ? result.GetRange(0, max) : result;
    }
}
