using System;
using System.Collections.Generic;
using System.Linq;

namespace ModdingCleanup.modules.client.gui.widgets;

/// <summary>
///     Finds the registered code that looks most like a (missing) one: "bdcrop:crop-potato-7" -> "game:crop-potato-7".
///     1. Same path in another domain wins outright (a dictionary lookup, instant).
///     2. Otherwise the codes are compared by their words (split at '-' and '_'). A word counts more the rarer it is in
///        the registry ("turnip" says a lot, "crop" and "1" little), a word that is part of another one counts half
///        ("stubbleturnip" ~ "turnip"). At least one rare word of the source must match, so "crop-potato-1" is never
///        offered for "crop-stubbleturnip-1" just because both start with "crop" and end with "1".
/// </summary>
public sealed class CodeSimilarity {
    private const int RareMax = 60;
    private const int MinFuzzyLength = 4;

    private readonly Dictionary<string, int> _freq = new();
    private readonly Dictionary<string, List<string>> _byPath = new();
    private readonly int _n;

    public CodeSimilarity(IReadOnlyCollection<string> codes) {
        _n = codes.Count;
        foreach (string code in codes) {
            foreach (string t in Tokens(code).Distinct()) _freq[t] = _freq.GetValueOrDefault(t) + 1;

            string path = PathOf(code);
            if (!_byPath.TryGetValue(path, out List<string>? list)) _byPath[path] = list = new List<string>();
            list.Add(code);
        }
    }

    private static string PathOf(string code) {
        int i = code.IndexOf(':');
        return (i >= 0 ? code.Substring(i + 1) : code).ToLowerInvariant();
    }

    private static string[] Tokens(string code) =>
        PathOf(code).Split(new[] { '-', '_', '/', '.' }, StringSplitOptions.RemoveEmptyEntries);

    private double Weight(string t) => Math.Log((_n + 1.0) / (_freq.GetValueOrDefault(t) + 1.0));
    private bool Rare(string t) => _freq.GetValueOrDefault(t) <= RareMax;

    /// <summary>The best matches for a source code, best first (at most max). Empty when nothing is similar enough.</summary>
    public List<string> Best(string source, int max) {
        var result = new List<string>();
        if (source.Length == 0) return result;

        // 1. same path, other domain
        if (_byPath.TryGetValue(PathOf(source), out List<string>? same))
            foreach (string code in same)
                if (!string.Equals(code, source, StringComparison.OrdinalIgnoreCase))
                    result.Add(code);

        if (result.Count >= max) return result.GetRange(0, max);

        // 2. word similarity
        string[] st = Tokens(source);
        if (st.Length == 0) return result;

        var scored = new List<(string Code, double Score)>();
        foreach ((string path, List<string> codes) in _byPath) {
            if (path == PathOf(source)) continue;

            string[] ct = path.Split(new[] { '-', '_', '/', '.' }, StringSplitOptions.RemoveEmptyEntries);
            double s = 0;
            bool rare = false;
            foreach (string t in st) {
                if (ct.Contains(t)) {
                    s += Weight(t);
                    rare |= Rare(t);
                } else if (t.Length >= MinFuzzyLength &&
                           ct.Any(c => c.Length >= MinFuzzyLength && (c.Contains(t) || t.Contains(c)))) {
                    s += Weight(t) * 0.5;
                    rare |= Rare(t);
                }
            }

            if (!rare) continue;

            s -= 0.3 * Math.Max(0, ct.Length - st.Length);
            if (s > 0) scored.Add((codes[0], s));
        }

        foreach ((string code, double _) in scored.OrderByDescending(x => x.Score).ThenBy(x => x.Code, StringComparer.Ordinal)) {
            if (result.Count >= max) break;

            result.Add(code);
        }

        return result;
    }
}
