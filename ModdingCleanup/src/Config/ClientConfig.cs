using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace ModdingCleanup.Config;

// ---------------------------------------------------------------------------------------------
// Client configuration: file "ModConfig/moddingcleanup-client.json" on the PLAYER's machine.
// Personal preferences only. Everything that affects the world lives in the server config.
// Hotkeys are NOT stored here: they are registered with the game and changed in its Controls menu.
// ---------------------------------------------------------------------------------------------

public sealed class ClientConfig : IVersionedConfig {
    public const int CurrentVersion = 6;

    public ColorSettings Colors {
        get;
        set;
    } = new();
    public EspSettings Esp {
        get;
        set;
    } = new();
    public UiSettings Ui {
        get;
        set;
    } = new();

    public int ConfigVersion {
        get;
        set;
    } = CurrentVersion;

    /// <summary>
    ///     Independent deep copy. Edit the copy, validate and save it; the live config object is only replaced by a
    ///     successful reload, so a rejected edit never leaks into the running client.
    /// </summary>
    public ClientConfig Clone() =>
        JsonConvert.DeserializeObject<ClientConfig>(JsonConvert.SerializeObject(this)) ?? new ClientConfig();
}

/// <summary>Colors as "#RRGGBB" or "#RRGGBBAA".</summary>
public sealed class ColorSettings {
    [Description("ESP color of containers that hold missing items.")]
    public string ContainerWithMissingItems {
        get;
        set;
    } = "#00FFFF"; // cyan
    [Description("ESP color of missing blocks.")]
    public string MissingBlock {
        get;
        set;
    } = "#FF8000"; // orange
    [Description("Color of the markers set from the History tab.")]
    public string HistoryMark {
        get;
        set;
    } = "#FF00FF"; // magenta (markers set from the history dialog)

    [Description("ESP color of entries that an enabled autofire rule will remove or replace.")]
    public string PlannedByAutofire {
        get;
        set;
    } = "#FFE000"; // yellow (ESP: an autofire rule will remove or replace it)

    [Description("Color of slots with missing items in the container view.")]
    public string BrokenSlot {
        get;
        set;
    } = "#FF8000"; // orange (container view)
}

public sealed class EspSettings {
    [Description("Turn the ESP highlighting on or off (same as the ESP hotkey).")]
    public bool Enabled {
        get;
        set;
    } = false;

    /// <summary>Maximum simultaneous highlights. Nearest entries win when over the limit.</summary>
    [Range(1, 20000)]
    [Description("Most highlights drawn at once. The nearest entries win when there are more.")]
    public int MaxHighlights {
        get;
        set;
    } = 1000;

    [Description("Highlight missing blocks.")]
    public bool ShowBlocks {
        get;
        set;
    } = true;
    [Description("Highlight containers that hold missing items.")]
    public bool ShowItems {
        get;
        set;
    } = true;

    /// <summary>Only show these mod IDs. Empty = all.</summary>
    [Description("Only show entries of these mod ids. Empty = all.")]
    public List<string> ModIdFilter {
        get;
        set;
    } = new();

    /// <summary>Only show entries whose code contains this text (case-insensitive). Empty = all.</summary>
    [Description("Only show entries whose code contains this text (not case sensitive). Empty = all.")]
    public string CodeFilter {
        get;
        set;
    } = "";

    /// <summary>Maximum distance in blocks. 0 = no limit.</summary>
    [Range(0, 100000)]
    [Description("Hide entries farther away than this many blocks. 0 = no limit.")]
    public int MaxDistanceBlocks {
        get;
        set;
    } = 0;

    /// <summary>How often the client asks the server for the entries of its loaded area (seconds).</summary>
    [Range(1, 600)]
    [Description("How often the client asks the server for the entries of its loaded area, in seconds.")]
    public int RefreshSeconds {
        get;
        set;
    } = 5;

    /// <summary>
    ///     "Lines" = own wireframe renderer with the depth test switched off (visible through walls, default).
    ///     "Highlight" = the engine's World.HighlightBlocks (may be hidden by terrain; fallback if Lines does not render).
    /// </summary>
    [AllowedValues("Lines", "Highlight")]
    [Description("Lines = own wireframe, visible through walls (default). Highlight = the engine highlight, may be hidden by terrain, cheapest for very many entries.")]
    public string Mode {
        get;
        set;
    } = "Lines";

    /// <summary>
    ///     How entries farther away than <see cref="FullBoxDistance" /> are drawn in Lines mode, from cheapest to most
    ///     expensive: "Dot" (1 short line), "Line" (1 tall line), "Cross" (2 lines facing the camera), "Box" (full block).
    /// </summary>
    [Description("How entries beyond the full-box distance are drawn. Dot is cheapest, then Line, Cross, and Box (full block) is the most expensive.")]
    [AllowedValues("Dot", "Line", "Cross", "Box")]
    public string FarStyle {
        get;
        set;
    } = "Line";

    /// <summary>Entries closer than this (blocks) get the full wireframe block. 0 = none (everything uses FarStyle).</summary>
    [Description("Entries closer than this get the full wireframe block. 0 = never, everything uses the style above.")]
    [Range(0, 512)]
    public int FullBoxDistance {
        get;
        set;
    } = 24;
}

public sealed class UiSettings {
    /// <summary>Show absolute (world) coordinates in the tables instead of in-game (spawn relative) ones.</summary>
    [Description("Show world coordinates in the tables instead of in-game (spawn relative) ones.")]
    public bool AbsoluteCoordinates {
        get;
        set;
    } = false;

    /// <summary>Size of this mod's windows (1.0 = design size, on top of the game's own GUI scale). Range 0.5 .. 1.5.</summary>
    [Description("Size of this mod's windows on top of the game's own interface size (0.5 = half, 1.0 = normal, 1.5 = one and a half times). Takes effect with Save and apply.")]
    [Range(0.5, 1.5)]
    public double Scale {
        get;
        set;
    } = 1.0;

    /// <summary>Shrink the windows when they would not fit the screen (never makes them bigger than <see cref="Scale" />).</summary>
    [Description("Make the windows smaller when they would not fit your screen (never bigger than the scale above). Takes effect with Save and apply.")]
    public bool AutoFit {
        get;
        set;
    } = true;
}
