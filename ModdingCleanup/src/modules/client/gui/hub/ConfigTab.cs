using System;
using System.Collections.Generic;
using ModdingCleanup.Config;
using ModdingCleanup.modules.client.gui.widgets;
using ModdingCleanup.modules.common;
using ModdingCleanup.modules.common.network;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.client.gui.hub;

/// <summary>
///     Config tab with sub-tabs: Rules, Autofire, Scanner, Advanced (search, storage, general; all server settings,
///     admin only, enforced by the server) and Client (this player's own colors and coordinate preference).
///     Server settings and the rules file are saved to the FILE and go live with "Apply" (or "Save and apply").
///     Client settings are saved to the local file and apply at once. Controls come from <see cref="SettingsSchema" />:
///     switches for yes/no, number selectors with the allowed range for numbers, color pickers for colors.
/// </summary>
public sealed class ConfigTab : HubTabView {
    // order = what a casual admin needs first: the rules, then autofire and scanner, then the rarely touched rest
    private const int Rules = 0, Autofire = 1, Scanner = 2, Advanced = 3, Client = 4;
    private const double RowStep = 32;
    private const int DefaultsPerPage = 6;
    private static readonly string[] SubKeys = {
        "cfg-sub-rules", "cfg-sub-autofire", "cfg-sub-scanner", "cfg-sub-advanced", "cfg-sub-client"
    };
    private static readonly string[] TargetIds = { "Block", "Item" };
    private static readonly string[] MatchIds = { "ModId", "ExactCode" };
    private static readonly string[] ActionIds = { "Skip", "Remove", "Replace" };

    private readonly SettingsForm _client = new();
    private readonly SettingsForm _server = new();
    private readonly List<RuleEdit> _rules = new();
    private readonly int[] _pages = new int[5];
    private bool _expert;
    private readonly HashSet<string> _unapplied = new(); // saved to the file, not live yet (per target)
    private string _rulesSnapshot = "";
    private string _rulesSaving = "";
    private int _rulesPerPage = 7;
    private bool _applyRulesAfterSave;
    private bool _applyServerAfterSave;
    private List<DefaultsItemDto> _defaults = new();
    private bool _defaultsDetails;
    private int _defaultsPage;
    private RuleEdit? _pendingRule;
    private bool _rulesLoaded;
    private string _rulesMessage = "";
    private int _rulePage;
    private int _sub;

    public ConfigTab(ClientContext ctx, HubDialog hub) : base(ctx, hub) { }

    public override HubTab Id => HubTab.Config;

    private string Target => _sub == Rules ? ConfigTargets.Rules : ConfigTargets.Server;

    private static FieldDef[] Fields(int sub) => sub switch {
        Scanner => SettingsSchema.Scanner,
        Autofire => SettingsSchema.Autofire,
        Advanced => SettingsSchema.Advanced,
        _ => SettingsSchema.Client
    };

    // ------------------------------------------------------------------ data in

    public override void OnShow() {
        LoadClient();
        if (!_server.Loaded || !_rulesLoaded) Fetch();
        else Ctx.Send(new DefaultsGetRequest());
    }

    private void Fetch() {
        _server.Message = Msg.T("gui-loading");
        _rulesMessage = _server.Message;
        Ctx.Send(new ConfigGetRequest { Target = ConfigTargets.Server });
        Ctx.Send(new ConfigGetRequest { Target = ConfigTargets.Rules });
        Ctx.Send(new DefaultsGetRequest());
    }

    /// <summary>"Create rule from this cache entry": shows the Rules sub-tab with a new, pre-filled rule.</summary>
    public void OpenWithNewRule(RuleTarget target, RuleMatch match, string code, string modId) {
        _pendingRule = new RuleEdit {
            Target = target.ToString(),
            Match = match.ToString(),
            Value = match == RuleMatch.ModId ? modId : code,
            Action = "Remove"
        };
        _sub = Rules;
        if (_rulesLoaded) AdoptPending();
        Hub.Show(HubTab.Config);
    }

    /// <summary>
    ///     Adds the accepted suggestions as ExactCode / Replace rules (skips a code that already has such a rule).
    ///     Returns how many were added, or -1 when the rules are not loaded yet. Nothing is saved: the rules are shown
    ///     in the list and need "Save and apply" like every other edit.
    /// </summary>
    public int AddSuggestedRules(IEnumerable<(bool IsItem, string Code, string Replace)> suggestions) {
        if (!_rulesLoaded) return -1;

        int added = 0;
        foreach ((bool isItem, string code, string replace) in suggestions) {
            string target = isItem ? "Item" : "Block";
            if (_rules.Exists(r => r.Target == target && r.Match == "ExactCode" &&
                                   string.Equals(r.Value, code, StringComparison.OrdinalIgnoreCase)))
                continue;

            _rules.Add(new RuleEdit {
                Target = target,
                Match = "ExactCode",
                Value = code,
                Action = "Replace",
                ReplaceWith = replace,
                Comment = "suggested"
            });
            added++;
        }

        _sub = Rules;
        if (added > 0) _rulePage = (_rules.Count - 1) / _rulesPerPage;
        Hub.Show(HubTab.Config);
        return added;
    }

    private void AdoptPending() {
        if (_pendingRule == null) return;

        _rules.Add(_pendingRule);
        _pendingRule = null;
        _rulePage = (_rules.Count - 1) / _rulesPerPage;
    }

    public void OnConfig(ConfigGetResponse r) {
        if (ConfigTargets.Normalize(r.Target) == ConfigTargets.Rules) OnRules(r);
        else OnServer(r);
    }

    private void OnServer(ConfigGetResponse r) {
        if (!r.Ok) {
            _server.Clear(r.Message);
        } else if (!_server.TryLoad(r.Json, out string? error)) {
            _server.Clear(error ?? "");
        } else {
            _server.Message = Msg.T("gui-config-loaded", r.Revision);
        }

        Rebuild();
    }

    private void OnRules(ConfigGetResponse r) {
        _rulesLoaded = false;
        if (!r.Ok) {
            _rulesMessage = r.Message;
            Rebuild();
            return;
        }

        JArray? array;
        try {
            array = JObject.Parse(r.Json)["Rules"] as JArray;
        } catch (JsonException ex) {
            _rulesMessage = ex.Message;
            Rebuild();
            return;
        }

        _rules.Clear();
        if (array != null)
            foreach (JToken token in array)
                _rules.Add(new RuleEdit {
                    Enabled = token.Value<bool?>("Enabled") ?? true,
                    Target = token.Value<string>("Target") ?? "Block",
                    Match = token.Value<string>("Match") ?? "ModId",
                    Value = token.Value<string>("Value") ?? "",
                    Action = token.Value<string>("Action") ?? "Skip",
                    ReplaceWith = token.Value<string>("ReplaceWith") ?? "",
                    Comment = token.Value<string>("Comment") ?? ""
                });

        _rulesLoaded = true;
        _rulesSnapshot = RulesJson();
        AdoptPending();
        _rulesMessage = Msg.T("gui-rules-loaded", r.Revision);
        Rebuild();
    }

    /// <summary>The new-defaults list (admins only; for everyone else the list stays empty and nothing is shown).</summary>
    public void OnDefaults(DefaultsResponse r) {
        if (r.Ok) _defaults = r.Items;
        else if (r.Operation == "get") _defaults = new List<DefaultsItemDto>();

        if (_defaults.Count == 0) _defaultsDetails = false;
        _defaultsPage = Math.Clamp(_defaultsPage, 0, Math.Max(0, (_defaults.Count - 1) / DefaultsPerPage));

        // All answers were written to the server config file and applied: show the new values.
        if (r.Committed) Fetch();
        Rebuild();
    }

    public void OnResult(ConfigResultResponse r) {
        string target = ConfigTargets.Normalize(r.Target) ?? ConfigTargets.Server;
        string text = r.Message + (r.Errors.Count > 0 ? " | " + string.Join(" | ", r.Errors) : "");
        if (target == ConfigTargets.Rules) _rulesMessage = text;
        else _server.Message = text;

        if (r.Ok) {
            if (r.Operation == "save") {
                _unapplied.Add(target);
                if (target == ConfigTargets.Rules) _rulesSnapshot = _rulesSaving;
                else _server.PendingSave = false;
            } else if (r.Operation == "apply") {
                if (r.Target == ConfigTargets.All) _unapplied.Clear();
                else _unapplied.Remove(target);
            }
        }

        // "Save and apply": apply only when the save was accepted (otherwise the old file would be applied again).
        if (r.Operation == "save") {
            bool apply = target == ConfigTargets.Rules ? _applyRulesAfterSave : _applyServerAfterSave;
            if (target == ConfigTargets.Rules) _applyRulesAfterSave = false;
            else _applyServerAfterSave = false;
            if (apply && r.Ok) Ctx.Send(new ConfigApplyRequest { Target = target });
        }

        Rebuild();
    }

    // ------------------------------------------------------------------ layout

    public override void Build(GuiComposer c, double x, double y, double w, double h) {
        string[] labels = new string[SubKeys.Length];
        var icons = new IconKind?[SubKeys.Length];
        for (int i = 0; i < labels.Length; i++) {
            labels[i] = Msg.T(SubKeys[i]) + (NeedsAttention(i) ? " *" : "");
            icons[i] = i == Client ? IconKind.Monitor : IconKind.Server; // marks where the setting is stored
        }

        Hub.AddSubTabs(c, x, y, w, labels, icons, _sub, index => {
            _sub = index;
            Rebuild();
        });
        double top = y + HubDialog.SubHeight + 8;

        if (_sub == Client) {
            BuildClient(c, x, top, w, h, y + h);
            return;
        }

        // every server page says so: these settings live in the server's config file, not on this computer
        c.AddIcon(IconKind.Server, UiKit.R(x, top + 3, 16, 16), Icons.Blue);
        c.Txt(Msg.T(_sub == Rules ? "cfg-scope-rules" : "cfg-scope-server"), UiKit.Dim, UiKit.R(x + 24, top, w - 24, 22));
        top += 28;

        bool loaded = _sub == Rules ? _rulesLoaded : _server.Loaded;
        string status = _sub == Rules ? _rulesMessage : _server.Message;
        if (!loaded) {
            c.Txt(status.Length > 0 ? status : Msg.T("gui-loading"), UiKit.Font, UiKit.R(x, top, w, 60));
            c.TextButton(x, top + 70, 160, 28, Msg.T("gui-reload"), Msg.T("cfg-reload-hover"), () => {
                Fetch();
                Rebuild();
                return true;
            });
            return;
        }

        bool banner = _sub != Rules && _defaults.Count > 0;
        if (banner) {
            top = BuildDefaultsBanner(c, x, top, w);
            if (_defaultsDetails) {
                BuildDefaultsList(c, x, top, w, y + h);
                return;
            }
        }

        if (_sub == Rules) BuildRules(c, x, top, w, y + h);
        else BuildSettings(c, _server, Fields(_sub), x, top, w, y + h, banner ? 9 : 10, 380, _sub);

        BuildBar(c, x, y + h - 72, w, y + h - 38, status, false);
    }

    /// <summary>
    ///     The buttons under a page. Casual use needs two: "Save and apply" (the main button) and "Discard changes". The
    ///     step-by-step buttons (save only, apply what is saved, apply everything) sit behind "More".
    /// </summary>
    private void BuildBar(GuiComposer c, double x, double barY, double w, double statusY, string status, bool clientBar) {
        if (clientBar) {
            c.TextButton(x, barY, 210, 30, Msg.T("gui-config-save-apply"), Msg.T("cfg-client-save-hover"), SaveClient,
                EnumButtonStyle.MainMenu);
            c.TextButton(x + 220, barY, 130, 30, Msg.T("cfg-btn-discard"), Msg.T("cfg-client-reload-hover"), () => {
                LoadClient();
                Rebuild();
                return true;
            });
        } else {
            c.TextButton(x, barY, 210, 30, Msg.T("gui-config-save-apply"), Msg.T("cfg-save-apply-hover"), () => Save(true),
                EnumButtonStyle.MainMenu);
            c.TextButton(x + 220, barY, 130, 30, Msg.T("cfg-btn-discard"), Msg.T("cfg-reload-hover"), () => {
                Fetch();
                Rebuild();
                return true;
            });

            double ex = x + 360;
            c.TextButton(ex, barY, _expert ? 70 : 90, 30, Msg.T(_expert ? "cfg-btn-less" : "cfg-btn-more"),
                Msg.T("cfg-btn-more-hover"), () => {
                    _expert = !_expert;
                    Rebuild();
                    return true;
                });
            if (_expert) {
                ex += 76;
                c.TextButton(ex, barY, 100, 30, Msg.T("gui-config-save"), Msg.T("cfg-save-hover"), () => Save(false));
                c.TextButton(ex + 106, barY, 100, 30, Msg.T("gui-config-apply"), Msg.T("cfg-apply-hover"), () => {
                    Ctx.Send(new ConfigApplyRequest { Target = Target });
                    return true;
                });
                c.TextButton(ex + 212, barY, 110, 30, Msg.T("gui-config-apply-all"), Msg.T("cfg-apply-all-hover"), () => {
                    Ctx.Send(new ConfigApplyRequest { Target = ConfigTargets.All });
                    return true;
                });
            }
        }

        // first line: what still needs doing (orange); second line: the last message
        c.Dyn(Banner(), UiKit.Colored(Icons.Orange), UiKit.R(x, statusY, w, 18), "st-warn");
        c.Dyn(UiKit.Clip(status, 110), UiKit.Dim, UiKit.R(x, statusY + 18, w, 18), "st-msg");
    }

    // ------------------------------------------------------------------ unsaved / not applied

    private string CurrentTarget => _sub == Rules ? ConfigTargets.Rules : ConfigTargets.Server;

    private bool UnsavedHere() => _sub switch {
        Rules => RulesDirty(),
        Client => _client.Dirty,
        _ => _server.Dirty
    };

    /// <summary>Does this sub-tab show something that is not saved or not live yet? Marked with * in its label.</summary>
    private bool NeedsAttention(int sub) {
        if (sub == Client) return _client.Dirty;
        if (sub == Rules) return RulesDirty() || _unapplied.Contains(ConfigTargets.Rules);

        var paths = new List<string>();
        foreach (FieldDef f in Fields(sub)) paths.Add(f.Path);
        return _server.AnyEdited(paths) || _server.PendingSave || _unapplied.Contains(ConfigTargets.Server);
    }

    /// <summary>Orange line under the bar. Empty when everything on this page is saved and live.</summary>
    private string Banner() {
        if (UnsavedHere()) return Msg.T("cfg-unsaved");
        if (_sub != Client && _unapplied.Contains(CurrentTarget)) return Msg.T("cfg-unapplied");
        return "";
    }

    /// <summary>Called when a value changes: updates the orange line without rebuilding the page.</summary>
    private void Touch() => UiKit.SetDyn(Hub.Composer, "st-warn", Banner());

    private bool RulesDirty() => _rulesLoaded && RulesJson() != _rulesSnapshot;

    private string RulesJson() {
        var rules = new JArray();
        foreach (RuleEdit r in _rules)
            rules.Add(new JObject {
                ["Enabled"] = r.Enabled,
                ["Target"] = r.Target,
                ["Match"] = r.Match,
                ["Value"] = r.Value,
                ["Action"] = r.Action,
                // Only Replace rules carry a replacement (the server rejects anything else).
                ["ReplaceWith"] = r.Action == "Replace" ? r.ReplaceWith : "",
                ["Comment"] = r.Comment
            });
        return new JObject { ["Rules"] = rules }.ToString(Formatting.None);
    }

    // ------------------------------------------------------------------ settings pages

    private void BuildSettings(GuiComposer c, SettingsForm form, FieldDef[] all, double x, double y, double w,
        double bottom, int perPage, double controlX, int pageSlot) {
        var shown = new List<FieldDef>();
        foreach (FieldDef f in all)
            if (form.Has(f.Path))
                shown.Add(f);

        int pages = Math.Max(1, (shown.Count + perPage - 1) / perPage);
        _pages[pageSlot] = Math.Clamp(_pages[pageSlot], 0, pages - 1);

        for (int i = _pages[pageSlot] * perPage; i < Math.Min(shown.Count, (_pages[pageSlot] + 1) * perPage); i++) {
            FieldDef f = shown[i];
            string key = "f" + i;
            double rowH = f.Kind == FieldKind.Color ? 36 : RowStep;
            bool edited = form.IsEdited(f.Path);
            c.Txt(Msg.T(f.LabelKey) + (edited ? " *" : ""), edited ? UiKit.Colored(Icons.Orange) : UiKit.Font,
                UiKit.R(x, y + 4, controlX - 10, 22));
            c.Hover(Msg.T(f.HintKey), x, y, controlX - 10, 28, 360);

            string current = form.Current(f.Path) ?? "";
            string path = f.Path;
            switch (f.Kind) {
                case FieldKind.Bool:
                    c.Switch(on => {
                        form.Set(path, on ? "true" : "false");
                        Touch();
                    }, x + controlX, y, key);
                    Post.Add(composer => composer.GetSwitch(key)?.SetValue(current == "true"));
                    break;
                case FieldKind.Choice: {
                    string[] ids = SettingsSchema.Choices[path];
                    var names = new string[ids.Length];
                    for (int n = 0; n < ids.Length; n++) names[n] = Msg.T(f.LabelKey + "-" + ids[n].ToLowerInvariant());
                    c.AddChoice(key, x + controlX, y, 220, ids, names, current, v => {
                        form.Set(path, v);
                        Touch();
                    });
                    break;
                }
                case FieldKind.Color:
                    c.AddColor(Post, key, x + controlX, y, current, v => {
                        form.Set(path, v);
                        Touch();
                    });
                    break;
                default:
                    c.AddNumber(Post, key, x + controlX, y, current, f.Min, f.Max, f.Step, f.Kind == FieldKind.Double,
                        v => {
                            form.Set(path, v);
                            Touch();
                        });
                    c.Hover(Msg.T("cfg-range", f.Min, f.Max), x + controlX, y, FormWidgets.NumberWidth, 28);
                    break;
            }

            y += rowH;
        }

        if (pages > 1)
            c.Pager(x, bottom - 108, 360, Msg.T("gui-page-simple", _pages[pageSlot] + 1, pages, shown.Count), d => {
                _pages[pageSlot] = Math.Clamp(_pages[pageSlot] + d, 0, pages - 1);
                Rebuild();
                return true;
            });
    }

    private void BuildClient(GuiComposer c, double x, double top, double w, double h, double bottom) {
        c.AddIcon(IconKind.Monitor, UiKit.R(x, top + 3, 16, 16), Icons.Green);
        c.Txt(Msg.T("gui-client-hint"), UiKit.Dim, UiKit.R(x + 24, top, w - 24, 22));
        BuildSettings(c, _client, SettingsSchema.Client, x, top + 30, w, bottom, 10, 230, Client);
        BuildBar(c, x, bottom - 72, w, bottom - 38, _client.Message, true);
    }

    // ------------------------------------------------------------------ rules page

    private void BuildRules(GuiComposer c, double x, double y, double w, double bottom) {
        // Rows are as high as the icon cell, so the page size follows.
        double cell = StackIcons.Cell;
        double rowH = cell + 4;
        _rulesPerPage = Math.Max(3, (int) ((bottom - 108 - (y + 48) - 4) / rowH));
        int pages = Math.Max(1, (_rules.Count + _rulesPerPage - 1) / _rulesPerPage);
        _rulePage = Math.Clamp(_rulePage, 0, pages - 1);

        c.Txt(Msg.T("gui-rules-hint"), UiKit.Dim, UiKit.R(x, y, w, 22));
        y += 26;

        // column captions
        c.Txt(Msg.T("rules-col-target"), UiKit.Dim, UiKit.R(x + 40, y, 80, 20));
        c.Txt(Msg.T("rules-col-match"), UiKit.Dim, UiKit.R(x + 124, y, 104, 20));
        c.Txt(Msg.T("rules-col-value"), UiKit.Dim, UiKit.R(x + 232, y, 200, 20));
        c.Txt(Msg.T("rules-col-action"), UiKit.Dim, UiKit.R(x + 436, y, 84, 20));
        c.Txt(Msg.T("rules-col-replace"), UiKit.Dim, UiKit.R(x + 524, y, 130, 20));
        y += 22;

        var icons = new StackIcons(Ctx.Capi, _rulesPerPage, Hub);
        string[] targetNames = { Msg.T("rule-target-block"), Msg.T("rule-target-item") };
        string[] matchNames = { Msg.T("rule-match-modid"), Msg.T("rule-match-exactcode") };
        string[] actionNames = { Msg.T("rule-action-skip"), Msg.T("rule-action-remove"), Msg.T("rule-action-replace") };

        for (int i = _rulePage * _rulesPerPage; i < Math.Min(_rules.Count, (_rulePage + 1) * _rulesPerPage); i++) {
            RuleEdit rule = _rules[i];
            int index = i;
            double cy = y + (rowH - 28) / 2; // top of the 28 high controls, centered in the row

            c.Switch(on => {
                rule.Enabled = on;
                Touch();
            }, x, cy - 1, "re" + i);
            Post.Add(composer => composer.GetSwitch("re" + index)?.SetValue(rule.Enabled));
            c.Hover(Msg.T("rules-enabled-hover"), x, cy, 34, 30);

            c.AddChoice("rt" + i, x + 40, cy, 80, TargetIds, targetNames, rule.Target, v => {
                rule.Target = v;
                Touch();
            });
            c.AddChoice("rm" + i, x + 124, cy, 104, MatchIds, matchNames, rule.Match, v => {
                rule.Match = v;
                // keep the value consistent: a mod id rule needs the domain only
                if (v == "ModId" && rule.Value.Contains(':')) rule.Value = rule.Value.Substring(0, rule.Value.IndexOf(':'));
                Rebuild();
            });
            c.AddTextInput(UiKit.R(x + 232, cy, 200, 28), t => {
                rule.Value = t.Trim();
                Touch();
            }, UiKit.Font, "rv" + i);
            c.Hover(rule.Value, x + 232, cy, 200, 28, 480); // the box is narrow: the full text is in the tooltip
            Post.Add(composer => composer.GetTextInput("rv" + index)?.SetValue(rule.Value));
            c.AddChoice("ra" + i, x + 436, cy, 84, ActionIds, actionNames, rule.Action, v => {
                rule.Action = v;
                // a new replacement: offer the most similar registered code (same path in another domain first)
                if (v == "Replace" && rule.ReplaceWith.Length == 0 && rule.Match == "ExactCode") {
                    string? best = Ctx.Dialogs.ItemPicker.BestMatch(rule.Target == "Item", rule.Value);
                    if (best != null) rule.ReplaceWith = best;
                }

                Rebuild();
            });

            if (rule.Action == "Replace") {
                // the replacement in an inventory-style slot with the game's own icon, so it is recognizable without reading
                double sx = x + 524;
                StackIcons.SlotBackground(c, sx, y + 2, cell);
                bool known = icons.Add(c, sx + cell / 2, y + 2 + cell / 2, rule.ReplaceWith, 1, rule.Target == "Item" ? -1 : 0);
                if (!known && rule.ReplaceWith.Length > 0) {
                    c.AddIcon(IconKind.Question, UiKit.R(sx + cell / 2 - 10, y + 2 + cell / 2 - 10, 20, 20), Icons.Grey);
                    c.Hover(Msg.T("rules-replace-unknown"), sx, y + 2, cell, cell);
                }

                double tx = sx + cell + 4;
                c.AddTextInput(UiKit.R(tx, cy, 100, 28), t => {
                    rule.ReplaceWith = t.Trim();
                    Touch();
                }, UiKit.Font, "rr" + i);
                c.Hover(rule.ReplaceWith, tx, cy, 100, 28, 480);
                Post.Add(composer => composer.GetTextInput("rr" + index)?.SetValue(rule.ReplaceWith));
                c.IconButton(tx + 104, cy, 28, 28, IconKind.List, Icons.White, Msg.T("rules-pick-hover"), () => {
                    // A placed block can only be replaced by a block; a stack in a container by an item or a block.
                    Ctx.Dialogs.ItemPicker.Pick(rule.Target == "Item", code => {
                        rule.ReplaceWith = code;
                        rule.Action = "Replace";
                        Rebuild();
                    }, rule.ReplaceWith, rule.Match == "ExactCode" ? rule.Value : "");
                    return true;
                });
            }

            string problem = Problem(rule);
            if (problem.Length > 0) {
                c.AddIcon(IconKind.Warning, UiKit.R(x + 704, cy + 4, 20, 20), Icons.Orange);
                c.Hover(problem, x + 702, cy, 24, 30);
            }

            c.IconButton(x + 724, cy, 28, 28, IconKind.Trash, Icons.Red, Msg.T("rules-delete-hover"), () => {
                _rules.RemoveAt(index);
                Rebuild();
                return true;
            });
            y += rowH;
        }

        double fy = bottom - 108;
        c.TextButton(x, fy, 170, 28, Msg.T("gui-rules-add"), Msg.T("rules-add-hover"), () => {
            _rules.Add(new RuleEdit());
            _rulePage = (_rules.Count - 1) / _rulesPerPage;
            Rebuild();
            return true;
        });
        c.TextButton(x + 176, fy, 196, 28, Msg.T("gui-rules-suggest"), Msg.T("rules-suggest-hover"), () => {
            Ctx.Dialogs.Suggest.Open();
            return true;
        });
        c.Pager(x + 380, fy, 360, Msg.T("gui-page-simple", _rulePage + 1, pages, _rules.Count), d => {
            _rulePage = Math.Clamp(_rulePage + d, 0, pages - 1);
            Rebuild();
            return true;
        });
    }

    /// <summary>What is wrong with a rule (empty = fine). The server validates again on save and apply.</summary>
    private static string Problem(RuleEdit r) {
        if (r.Value.Length == 0) return Msg.T("rules-problem-empty");
        if (r.Match == "ModId" && r.Value.Contains(':')) return Msg.T("rules-problem-modid");
        if (r.Match == "ExactCode" && !r.Value.Contains(':')) return Msg.T("rules-problem-code");
        if (r.Action == "Replace" && r.ReplaceWith.Length == 0) return Msg.T("rules-problem-replace");
        return "";
    }

    // ------------------------------------------------------------------ new defaults

    private double BuildDefaultsBanner(GuiComposer c, double x, double y, double w) {
        c.AddIcon(IconKind.Info, UiKit.R(x, y + 5, 18, 18), Icons.Yellow);
        c.Txt(Msg.T("gui-defaults-banner", _defaults.Count), UiKit.Font, UiKit.R(x + 24, y + 5, 330, 22));
        c.TextButton(x + 360, y, 130, 28, Msg.T("gui-defaults-apply-all"), "", () => DecideDefault("", true));
        c.TextButton(x + 496, y, 120, 28, Msg.T("gui-defaults-keep-all"), "", () => DecideDefault("", false));
        c.TextButton(x + 622, y, 138, 28, Msg.T(_defaultsDetails ? "gui-defaults-hide" : "gui-defaults-details"), "", () => {
            _defaultsDetails = !_defaultsDetails;
            Rebuild();
            return true;
        });
        return y + 36;
    }

    /// <summary>One row per pending default: what you have, what the new default is, and a choice per setting.</summary>
    private void BuildDefaultsList(GuiComposer c, double x, double y, double w, double bottom) {
        int pages = Math.Max(1, (_defaults.Count + DefaultsPerPage - 1) / DefaultsPerPage);
        _defaultsPage = Math.Clamp(_defaultsPage, 0, pages - 1);

        for (int i = _defaultsPage * DefaultsPerPage; i < Math.Min(_defaults.Count, (_defaultsPage + 1) * DefaultsPerPage); i++) {
            DefaultsItemDto item = _defaults[i];
            string path = item.Path;
            string staged = item.Decision switch {
                1 => Msg.T("gui-defaults-staged-apply"),
                2 => Msg.T("gui-defaults-staged-keep"),
                _ => ""
            };
            c.Txt(path + (item.Customized ? Msg.T("gui-defaults-changed") : ""), UiKit.Font, UiKit.R(x, y, 560, 24));
            c.Txt(Msg.T("gui-defaults-values", item.Current, item.NewDefault, staged), UiKit.Dim,
                UiKit.R(x, y + 24, 560, 24));
            c.TextButton(x + 580, y + 8, 100, 28, Msg.T("gui-defaults-use"), "", () => DecideDefault(path, true));
            c.TextButton(x + 686, y + 8, 74, 28, Msg.T("gui-defaults-keep"), "", () => DecideDefault(path, false));
            y += 56;
        }

        c.Pager(x, bottom - 108, 360, Msg.T("gui-page-simple", _defaultsPage + 1, pages, _defaults.Count), d => {
            _defaultsPage = Math.Clamp(_defaultsPage + d, 0, pages - 1);
            Rebuild();
            return true;
        });
    }

    private bool DecideDefault(string path, bool apply) {
        Ctx.Send(new DefaultsDecideRequest {
            Path = path,
            Apply = apply
        });
        return true;
    }

    // ------------------------------------------------------------------ save

    private bool Save(bool thenApply) => _sub == Rules ? SaveRules(thenApply) : SaveServer(thenApply);

    private bool SaveServer(bool thenApply) {
        if (!_server.Loaded) return true;

        if (!_server.ApplyEdits(out string? bad)) {
            _server.Message = bad ?? "";
            Rebuild();
            return true;
        }

        _applyServerAfterSave = thenApply;
        Ctx.Send(new ConfigSaveRequest {
            Target = ConfigTargets.Server,
            Json = _server.Root!.ToString(Formatting.None)
        });
        return true;
    }

    private bool SaveRules(bool thenApply) {
        if (!_rulesLoaded) return true;

        _rulesSaving = RulesJson();
        _applyRulesAfterSave = thenApply;
        Ctx.Send(new ConfigSaveRequest {
            Target = ConfigTargets.Rules,
            Json = _rulesSaving
        });
        return true;
    }

    /// <summary>Validates the edited client settings, writes the local file and applies it. Nothing is sent.</summary>
    private bool SaveClient() {
        if (!_client.Loaded) return true;

        if (!_client.ApplyEdits(out string? bad)) {
            _client.Message = bad ?? "";
            Rebuild();
            return true;
        }

        ClientConfig? edited;
        try {
            edited = _client.Root!.ToObject<ClientConfig>();
        } catch (JsonException ex) {
            _client.Message = ex.Message;
            Rebuild();
            return true;
        }

        ConfigResult saved = edited == null ? ConfigResult.Fail("Client settings are empty.") : Ctx.Config.Save(edited);
        ConfigResult applied = saved.Success ? Ctx.Config.Reload() : saved;
        if (!applied.Success) {
            _client.Message = applied.Message + (applied.Errors.Count > 0 ? " | " + string.Join(" | ", applied.Errors) : "");
            Rebuild();
            return true;
        }

        // Show what the file now holds (the values are normalized by the load).
        LoadClient();
        _client.Message = Msg.T("gui-client-saved", Ctx.Config.Revision);
        Rebuild();
        return true;
    }

    /// <summary>(Re)reads the live client config into the form. Pending edits are dropped.</summary>
    private void LoadClient() {
        _client.TryLoad(JsonConvert.SerializeObject(Ctx.Config.Current), out _);
        _client.Message = Msg.T("gui-client-loaded", Ctx.Config.Revision);
    }

    private sealed class RuleEdit {
        public string Action = "Remove";
        public string Comment = "";
        public bool Enabled = true;
        public string Match = "ModId";
        public string ReplaceWith = "";
        public string Target = "Block";
        public string Value = "";
    }
}
