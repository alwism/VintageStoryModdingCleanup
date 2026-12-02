using System.Collections.Generic;
using ProtoBuf;
using Vintagestory.API.Client;

namespace ModdingCleanup.modules.common.network;

// ---------------------------------------------------------------------------------------------
// Network packets of channel "moddingcleanup".
//
// RULES
//  * Message types are identified by REGISTRATION ORDER, which must be identical on both sides.
//    Only ever APPEND new types at the end of PacketRegistry.Register. Never reorder or delete.
//  * Never change a [ProtoMember] number once released. Add new members with new numbers.
//  * The server never trusts anything in a request. Permission, rate limit and bounds are checked
//    server-side for every single packet (see Server/Server.cs).
//
// Packets 1-9: ping, status, server config get / save / apply.
// Packets 10-23: cache pages, ESP, progress, autofire control, dry run, container view.
// Packets 24-26: new-defaults prompt.
// ---------------------------------------------------------------------------------------------

/// <summary>Connectivity test. Allowed for every player (rate limited).</summary>
[ProtoContract]
public sealed class PingRequest {
    /// <summary>Echoed back unchanged so the client can compute the round-trip time.</summary>
    [ProtoMember(1)] public long ClientTimeMs {
        get;
        set;
    }

    [ProtoMember(2)] public int ProtocolVersion {
        get;
        set;
    }
}

[ProtoContract]
public sealed class PingResponse {
    [ProtoMember(1)] public long ClientTimeMs {
        get;
        set;
    }
    [ProtoMember(2)] public int ProtocolVersion {
        get;
        set;
    }
    [ProtoMember(3)] public bool Authorized {
        get;
        set;
    }
    [ProtoMember(4)] public bool IsAdmin {
        get;
        set;
    }
}

/// <summary>Asks for the server-side status. Details are only returned to authorized players.</summary>
[ProtoContract]
public sealed class StatusRequest { }

[ProtoContract]
public sealed class StatusResponse {
    [ProtoMember(1)] public int ProtocolVersion {
        get;
        set;
    }
    [ProtoMember(2)] public bool Authorized {
        get;
        set;
    }
    [ProtoMember(3)] public bool IsAdmin {
        get;
        set;
    }

    // Everything below is only filled when Authorized is true.
    [ProtoMember(4)] public string ModVersion {
        get;
        set;
    } = "";
    [ProtoMember(5)] public int ConfigRevision {
        get;
        set;
    }
    [ProtoMember(6)] public bool ConfigUsingFallbackDefaults {
        get;
        set;
    }
    [ProtoMember(7)] public long ConfigLastAppliedUtcMs {
        get;
        set;
    }
}

/// <summary>Admin only. Returns the current LIVE server configuration as JSON.</summary>
[ProtoContract]
public sealed class ConfigGetRequest {
    /// <summary>"server" (default) or "rules". See ConfigTargets.</summary>
    [ProtoMember(1)] public string Target {
        get;
        set;
    } = "";
}

[ProtoContract]
public sealed class ConfigGetResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(3)] public int Revision {
        get;
        set;
    }
    [ProtoMember(4)] public string Json {
        get;
        set;
    } = "";
    [ProtoMember(5)] public string Target {
        get;
        set;
    } = "";
}

/// <summary>
///     Admin only. Validates the JSON and writes it to the server config FILE. Does NOT apply it;
///     the admin must send ConfigApplyRequest (or run /mcl config reload) afterwards.
/// </summary>
[ProtoContract]
public sealed class ConfigSaveRequest {
    [ProtoMember(1)] public string Json {
        get;
        set;
    } = "";

    /// <summary>"server" (default) or "rules".</summary>
    [ProtoMember(2)] public string Target {
        get;
        set;
    } = "";
}

/// <summary>Admin only. Re-reads the config file, validates it and swaps the live configuration.</summary>
[ProtoContract]
public sealed class ConfigApplyRequest {
    /// <summary>"server" (default), "rules" or "all".</summary>
    [ProtoMember(1)] public string Target {
        get;
        set;
    } = "";
}

/// <summary>Reply to ConfigSaveRequest and ConfigApplyRequest.</summary>
[ProtoContract]
public sealed class ConfigResultResponse {
    /// <summary>"save" or "apply".</summary>
    [ProtoMember(1)] public string Operation {
        get;
        set;
    } = "";

    [ProtoMember(2)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(3)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(4)] public List<string> Errors {
        get;
        set;
    } = new();
    [ProtoMember(5)] public int Revision {
        get;
        set;
    }
    [ProtoMember(6)] public string Target {
        get;
        set;
    } = "";
}

// ============================================================================================
// Packets 10+: cache viewer, ESP, progress, autofire control, dry run, container view, map layer.
// Every request is validated server-side (rate limit -> permission -> bounds). Responses are small and paged.
// ============================================================================================

/// <summary>One row of the cache table. Kind: 0 = missing block, 1 = broken slot in a container.</summary>
[ProtoContract]
public sealed class CacheRowDto {
    [ProtoMember(10)] public int Kind {
        get;
        set;
    }
    [ProtoMember(1)] public int X {
        get;
        set;
    }
    [ProtoMember(2)] public int Y {
        get;
        set;
    }
    [ProtoMember(3)] public int Z {
        get;
        set;
    }
    [ProtoMember(4)] public string Code {
        get;
        set;
    } = "";
    [ProtoMember(5)] public string ModId {
        get;
        set;
    } = "";
    [ProtoMember(6)] public string ContainerType {
        get;
        set;
    } = "";
    [ProtoMember(7)] public int Slot {
        get;
        set;
    }
    [ProtoMember(8)] public int StackSize {
        get;
        set;
    }
    [ProtoMember(9)] public int ItemClass {
        get;
        set;
    }
    [ProtoMember(11)] public string RuleText {
        get;
        set;
    } = "";
    [ProtoMember(12)] public string RuleAction {
        get;
        set;
    } = "";
}

/// <summary>
///     One page of the cache table (blocks and broken slots in ONE list). Kinds: 0 = all, 1 = blocks, 2 = items in
///     containers. Filter = case-insensitive "contains" on code and mod id. SortColumn: see CacheSort on the server
///     (0 rule state, 1 kind, 2 position, 3 code, 4 mod, 5 detail).
/// </summary>
[ProtoContract]
public sealed class CachePageRequest {
    [ProtoMember(1)] public int Kinds {
        get;
        set;
    }
    [ProtoMember(2)] public int Page {
        get;
        set;
    }
    [ProtoMember(3)] public int PageSize {
        get;
        set;
    }
    [ProtoMember(4)] public string Filter {
        get;
        set;
    } = "";
    [ProtoMember(5)] public int SortColumn {
        get;
        set;
    }
    [ProtoMember(6)] public bool SortDescending {
        get;
        set;
    }
}

[ProtoContract]
public sealed class CachePageResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(4)] public int Page {
        get;
        set;
    }
    [ProtoMember(5)] public int PageSize {
        get;
        set;
    }
    [ProtoMember(6)] public long Total {
        get;
        set;
    }
    [ProtoMember(7)] public List<CacheRowDto> Rows {
        get;
        set;
    } = new();
}

/// <summary>Asks for the cache entries inside the chunks that are loaded around the requesting player.</summary>
[ProtoContract]
public sealed class EspRequest {
    [ProtoMember(1)] public int Sequence {
        get;
        set;
    }
}

/// <summary>Kind: 0 = missing block, 1 = container with missing items.</summary>
[ProtoContract]
public sealed class EspEntryDto {
    [ProtoMember(1)] public int X {
        get;
        set;
    }
    [ProtoMember(2)] public int Y {
        get;
        set;
    }
    [ProtoMember(3)] public int Z {
        get;
        set;
    }
    [ProtoMember(4)] public int Kind {
        get;
        set;
    }
    [ProtoMember(5)] public string ModId {
        get;
        set;
    } = "";
    [ProtoMember(6)] public string Code {
        get;
        set;
    } = "";
    /// <summary>An enabled autofire rule would remove or replace this entry.</summary>
    [ProtoMember(7)] public bool Planned {
        get;
        set;
    }
}

/// <summary>The answer is split into several packets (First ... Last) that share a Sequence.</summary>
[ProtoContract]
public sealed class EspResponse {
    [ProtoMember(1)] public int Sequence {
        get;
        set;
    }
    [ProtoMember(2)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(3)] public bool First {
        get;
        set;
    }
    [ProtoMember(4)] public bool Last {
        get;
        set;
    }
    [ProtoMember(5)] public bool Truncated {
        get;
        set;
    }
    [ProtoMember(6)] public List<EspEntryDto> Entries {
        get;
        set;
    } = new();
}

[ProtoContract]
public sealed class ProgressRequest { }

[ProtoContract]
public sealed class ProgressResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";

    [ProtoMember(3)] public string ScanState {
        get;
        set;
    } = "";
    [ProtoMember(4)] public long ScanColumnsDone {
        get;
        set;
    }
    [ProtoMember(5)] public long ScanColumnsTotal {
        get;
        set;
    }
    [ProtoMember(6)] public double ScanColumnsPerSecond {
        get;
        set;
    }
    [ProtoMember(7)] public long ScanEtaSeconds {
        get;
        set;
    }
    [ProtoMember(8)] public long ScanBacklog {
        get;
        set;
    }
    [ProtoMember(9)] public int ScanInFlight {
        get;
        set;
    }

    [ProtoMember(10)] public string AutofireState {
        get;
        set;
    } = "";
    [ProtoMember(11)] public string AutofirePhase {
        get;
        set;
    } = "";
    [ProtoMember(12)] public long AutofireBatchIndex {
        get;
        set;
    }
    [ProtoMember(13)] public long AutofireBatchTotal {
        get;
        set;
    }
    [ProtoMember(14)] public long AutofireColumnsPlanned {
        get;
        set;
    }
    [ProtoMember(15)] public long AutofireColumnsDone {
        get;
        set;
    }
    [ProtoMember(16)] public long AutofireChangesPlanned {
        get;
        set;
    }
    [ProtoMember(17)] public long AutofireChangesDone {
        get;
        set;
    }
    [ProtoMember(18)] public long AutofireChangesSkipped {
        get;
        set;
    }
    [ProtoMember(19)] public long AutofireChangesFailed {
        get;
        set;
    }
    [ProtoMember(20)] public long AutofireEtaSeconds {
        get;
        set;
    }

    [ProtoMember(21)] public long CacheMissingBlocks {
        get;
        set;
    }
    [ProtoMember(22)] public long CacheBrokenSlots {
        get;
        set;
    }
    [ProtoMember(24)] public bool AutofireArmed {
        get;
        set;
    }
    [ProtoMember(23)] public bool IsAdmin {
        get;
        set;
    }
}

/// <summary>Autofire control. Action: "start", "stop", "pause", "resume". Authorized players only.</summary>
[ProtoContract]
public sealed class ActionRequest {
    [ProtoMember(1)] public string Action {
        get;
        set;
    } = "";
}

[ProtoContract]
public sealed class ActionResponse {
    [ProtoMember(1)] public string Action {
        get;
        set;
    } = "";
    [ProtoMember(2)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(3)] public string Message {
        get;
        set;
    } = "";
}

[ProtoContract]
public sealed class DryRunRequest { }

[ProtoContract]
public sealed class DryRunResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(3)] public List<string> Lines {
        get;
        set;
    } = new();
    [ProtoMember(4)] public long EstimatedSeconds {
        get;
        set;
    }
    [ProtoMember(5)] public long Batches {
        get;
        set;
    }
    [ProtoMember(6)] public bool EstimateMeasured {
        get;
        set;
    }
    [ProtoMember(7)] public long Blocks {
        get;
        set;
    }
    [ProtoMember(8)] public long Items {
        get;
        set;
    }
    [ProtoMember(9)] public long Columns {
        get;
        set;
    }
    [ProtoMember(10)] public long Removes {
        get;
        set;
    }
    [ProtoMember(11)] public long Replaces {
        get;
        set;
    }
    [ProtoMember(12)] public long Skips {
        get;
        set;
    }
    [ProtoMember(13)] public long Unmatched {
        get;
        set;
    }
}

/// <summary>TargetType: 0 = ESP target, 1 = line-of-sight target. The server re-validates everything.</summary>
[ProtoContract]
public sealed class ContainerOpenRequest {
    [ProtoMember(1)] public int X {
        get;
        set;
    }
    [ProtoMember(2)] public int Y {
        get;
        set;
    }
    [ProtoMember(3)] public int Z {
        get;
        set;
    }
    [ProtoMember(4)] public int TargetType {
        get;
        set;
    }
}

[ProtoContract]
public sealed class ContainerSlotDto {
    [ProtoMember(1)] public int Index {
        get;
        set;
    }
    [ProtoMember(2)] public string Code {
        get;
        set;
    } = "";
    [ProtoMember(3)] public int ItemClass {
        get;
        set;
    }
    [ProtoMember(4)] public int StackSize {
        get;
        set;
    }
    [ProtoMember(5)] public string ModId {
        get;
        set;
    } = "";
    [ProtoMember(6)] public bool Missing {
        get;
        set;
    }
    [ProtoMember(7)] public bool Empty {
        get;
        set;
    }
}

[ProtoContract]
public sealed class ContainerOpenResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(3)] public int X {
        get;
        set;
    }
    [ProtoMember(4)] public int Y {
        get;
        set;
    }
    [ProtoMember(5)] public int Z {
        get;
        set;
    }
    [ProtoMember(6)] public string ContainerType {
        get;
        set;
    } = "";
    [ProtoMember(7)] public List<ContainerSlotDto> Slots {
        get;
        set;
    } = new();
}

/// <summary>Operation: "remove", "replace" (Code, keeps the stack size unless Count is given) or "count" (Count).</summary>
[ProtoContract]
public sealed class ContainerEditRequest {
    [ProtoMember(1)] public int X {
        get;
        set;
    }
    [ProtoMember(2)] public int Y {
        get;
        set;
    }
    [ProtoMember(3)] public int Z {
        get;
        set;
    }
    [ProtoMember(4)] public int SlotIndex {
        get;
        set;
    }
    [ProtoMember(5)] public string Operation {
        get;
        set;
    } = "";
    [ProtoMember(6)] public string Code {
        get;
        set;
    } = "";
    [ProtoMember(7)] public int Count {
        get;
        set;
    }
}

[ProtoContract]
public sealed class ContainerEditResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(3)] public int X {
        get;
        set;
    }
    [ProtoMember(4)] public int Y {
        get;
        set;
    }
    [ProtoMember(5)] public int Z {
        get;
        set;
    }
    [ProtoMember(6)] public ContainerSlotDto Slot {
        get;
        set;
    } = new();
}

// ---------------------------------------------------------------------------------------------
// New-defaults prompt (admin only). The server keeps the pending list and the staged decisions.
// ---------------------------------------------------------------------------------------------

[ProtoContract]
public sealed class DefaultsGetRequest { }

/// <summary>Decide one pending default (Path) or every undecided one (empty Path): use the new default or keep.</summary>
[ProtoContract]
public sealed class DefaultsDecideRequest {
    [ProtoMember(1)] public string Path {
        get;
        set;
    } = "";

    /// <summary>True = use the new default, false = keep the current value.</summary>
    [ProtoMember(2)] public bool Apply {
        get;
        set;
    }
}

[ProtoContract]
public sealed class DefaultsItemDto {
    [ProtoMember(1)] public string Path {
        get;
        set;
    } = "";
    [ProtoMember(2)] public string Current {
        get;
        set;
    } = "";
    [ProtoMember(3)] public string NewDefault {
        get;
        set;
    } = "";

    /// <summary>The current value differs from the old default: the admin changed it.</summary>
    [ProtoMember(4)] public bool Customized {
        get;
        set;
    }

    /// <summary>0 = undecided, 1 = use new default, 2 = keep.</summary>
    [ProtoMember(5)] public int Decision {
        get;
        set;
    }
}

/// <summary>Reply to DefaultsGetRequest ("get") and DefaultsDecideRequest ("decide").</summary>
[ProtoContract]
public sealed class DefaultsResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";

    /// <summary>All answers were given and written to the config file (and applied).</summary>
    [ProtoMember(3)] public bool Committed {
        get;
        set;
    }
    [ProtoMember(4)] public List<DefaultsItemDto> Items {
        get;
        set;
    } = new();
    [ProtoMember(5)] public string Operation {
        get;
        set;
    } = "get";
}

/// <summary>One history line for the history table. Position is only valid when HasPosition is true.</summary>
[ProtoContract]
public sealed class HistoryRowDto {
    [ProtoMember(1)] public long Id {
        get;
        set;
    }
    [ProtoMember(2)] public long TsUtc {
        get;
        set;
    }
    [ProtoMember(3)] public string Actor {
        get;
        set;
    } = "";
    [ProtoMember(4)] public string Action {
        get;
        set;
    } = "";
    [ProtoMember(5)] public bool HasPosition {
        get;
        set;
    }
    [ProtoMember(6)] public int X {
        get;
        set;
    }
    [ProtoMember(7)] public int Y {
        get;
        set;
    }
    [ProtoMember(8)] public int Z {
        get;
        set;
    }
    [ProtoMember(9)] public int Slot {
        get;
        set;
    } = -1;
    [ProtoMember(10)] public string Was {
        get;
        set;
    } = "";
    [ProtoMember(11)] public string Now {
        get;
        set;
    } = "";
    [ProtoMember(12)] public string Rule {
        get;
        set;
    } = "";
    [ProtoMember(13)] public string ActorUid {
        get;
        set;
    } = "";
    [ProtoMember(14)] public string ActorCurrentName {
        get;
        set;
    } = "";
    [ProtoMember(15)] public bool IsSystem {
        get;
        set;
    }
}

/// <summary>
///     One page of the history. Page 0 is the NEWEST page. SortColumn 0 = time (rows of the page oldest first, so the
///     newest row is the last one), 1 = actor, 2 = action, 3 = position, 4 = change. Filter = case-insensitive
///     "contains" on actor, action, rule and the old/new value.
/// </summary>
[ProtoContract]
public sealed class HistoryPageRequest {
    [ProtoMember(1)] public int Page {
        get;
        set;
    }
    [ProtoMember(2)] public int PageSize {
        get;
        set;
    }
    [ProtoMember(3)] public string Filter {
        get;
        set;
    } = "";
    [ProtoMember(4)] public int SortColumn {
        get;
        set;
    }
    [ProtoMember(5)] public bool SortDescending {
        get;
        set;
    }
}

[ProtoContract]
public sealed class HistoryPageResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(3)] public int Page {
        get;
        set;
    }
    [ProtoMember(4)] public int PageSize {
        get;
        set;
    }
    [ProtoMember(5)] public long Total {
        get;
        set;
    }
    [ProtoMember(6)] public List<HistoryRowDto> Rows {
        get;
        set;
    } = new();
}

/// <summary>Autocomplete for the table filters. Scope: 0 = cache (mod ids and codes), 1 = history (actors, actions, rules).</summary>
[ProtoContract]
public sealed class SuggestRequest {
    [ProtoMember(1)] public int Scope {
        get;
        set;
    }
    [ProtoMember(2)] public string Text {
        get;
        set;
    } = "";
}

[ProtoContract]
public sealed class SuggestResponse {
    [ProtoMember(1)] public int Scope {
        get;
        set;
    }
    [ProtoMember(2)] public string Text {
        get;
        set;
    } = "";
    [ProtoMember(3)] public List<string> Items {
        get;
        set;
    } = new();
}

/// <summary>
///     "I am working in the mod's windows" signal. Resets the server's AFK timer for this player (only honoured for
///     authorized players and only when Network.KeepAliveWhileUiOpen is on).
/// </summary>
[ProtoContract]
public sealed class ActivityPingRequest {
    [ProtoMember(1)] public int Reserved {
        get;
        set;
    }
}

/// <summary>One missing block or item code of the cache that no enabled rule handles yet. Kind: 0 = block, 1 = item.</summary>
[ProtoContract]
public sealed class MissingCodeDto {
    [ProtoMember(1)] public int Kind {
        get;
        set;
    }
    [ProtoMember(2)] public string Code {
        get;
        set;
    } = "";
    [ProtoMember(3)] public string ModId {
        get;
        set;
    } = "";
    [ProtoMember(4)] public long Count {
        get;
        set;
    }
}

/// <summary>Asks for the missing codes without a rule (for "Suggest replacements"). Admin only.</summary>
[ProtoContract]
public sealed class MissingCodesRequest {
    [ProtoMember(1)] public int Reserved {
        get;
        set;
    }
}

[ProtoContract]
public sealed class MissingCodesResponse {
    [ProtoMember(1)] public bool Ok {
        get;
        set;
    }
    [ProtoMember(2)] public string Message {
        get;
        set;
    } = "";
    [ProtoMember(3)] public List<MissingCodeDto> Codes {
        get;
        set;
    } = new();
    /// <summary>True when the cache has more codes than were sent.</summary>
    [ProtoMember(4)] public bool Truncated {
        get;
        set;
    }
}

/// <summary>Registers all message types in the one fixed order. Used by server AND client.</summary>
public static class PacketRegistry {
    /// <summary>Hard upper bound for a config JSON string accepted from a client (characters).</summary>
    public const int MaxConfigJsonLength = 100_000;

    public static void Register(INetworkChannel channel) {
        channel
            .RegisterMessageType<PingRequest>()           // 1
            .RegisterMessageType<PingResponse>()          // 2
            .RegisterMessageType<StatusRequest>()         // 3
            .RegisterMessageType<StatusResponse>()        // 4
            .RegisterMessageType<ConfigGetRequest>()      // 5
            .RegisterMessageType<ConfigGetResponse>()     // 6
            .RegisterMessageType<ConfigSaveRequest>()     // 7
            .RegisterMessageType<ConfigApplyRequest>()    // 8
            .RegisterMessageType<ConfigResultResponse>()  // 9
            // APPEND NEW MESSAGE TYPES BELOW THIS LINE ONLY.
            .RegisterMessageType<CachePageRequest>()      // 10
            .RegisterMessageType<CachePageResponse>()     // 11
            .RegisterMessageType<EspRequest>()            // 12
            .RegisterMessageType<EspResponse>()           // 13
            .RegisterMessageType<ProgressRequest>()       // 14
            .RegisterMessageType<ProgressResponse>()      // 15
            .RegisterMessageType<ActionRequest>()         // 16
            .RegisterMessageType<ActionResponse>()        // 17
            .RegisterMessageType<DryRunRequest>()         // 18
            .RegisterMessageType<DryRunResponse>()        // 19
            .RegisterMessageType<ContainerOpenRequest>()  // 20
            .RegisterMessageType<ContainerOpenResponse>() // 21
            .RegisterMessageType<ContainerEditRequest>()  // 22
            .RegisterMessageType<ContainerEditResponse>() // 23
            .RegisterMessageType<DefaultsGetRequest>()    // 24
            .RegisterMessageType<DefaultsDecideRequest>() // 25
            .RegisterMessageType<DefaultsResponse>()      // 26
            .RegisterMessageType<HistoryPageRequest>()    // 27
            .RegisterMessageType<HistoryPageResponse>()   // 28
            .RegisterMessageType<SuggestRequest>()        // 29
            .RegisterMessageType<SuggestResponse>()      // 30
            .RegisterMessageType<ActivityPingRequest>()   // 31
            .RegisterMessageType<MissingCodesRequest>()   // 32
            .RegisterMessageType<MissingCodesResponse>(); // 33
    }
}
