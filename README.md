# Modding Cleanup
[![ModDB](https://img.shields.io/badge/ModDB-Modding%20Cleanup-blue)](https://mods.vintagestory.at/moddingcleanup)

**Download and updates:** https://mods.vintagestory.at/moddingcleanup

When you remove a mod from a Vintage Story world, the save keeps the blocks and items it added. Blocks turn
into white "?" blocks, items become black or invisible. **Modding Cleanup finds those leftovers and cleans them up**,
by hand or automatically.

- Mod ID: `moddingcleanup` &nbsp;|&nbsp; Game: 1.22.7 &nbsp;|&nbsp; Server command: `/mcl` &nbsp;|&nbsp; Client command: `.mcl`
- Required on the **server**. The **client** part is optional but gives admins the UI (ESP, cache viewer, config,
  container view). Everything the scanner and autofire do runs from the server config alone, no admin has to be online.
- Permission: server admins, or players who have the `cleanup` privilege (see `/help player` and `/help role` in game).

## What it does

**Scanner (server).** Reads the whole map from the save in the background and builds a cache of what is missing:
missing blocks, containers that hold missing items (with slot and item), and leftovers of missing mods. Chunks are not
kept loaded. The scan is protected against lag: a time budget per tick, batches, a cooldown and automatic back-off when
the server tick time rises. The cache is a SQLite file that survives restarts and is updated while players play (block
changes, container use, chunk loads). Scan status is logged every 5 minutes (configurable).

**Search & Destroy (client).**
- **ESP**: highlights, through walls, what is missing in the chunks around you. Cyan = container with missing items,
  orange = missing block, yellow = planned by an autofire rule (colors are yours to change). Filters by type, mod id,
  code and distance, a highlight limit (nearest first), and a choice of how distant entries are drawn (dot, line,
  cross, full block) to keep the frame rate up.
- **Cache viewer**: the complete cache for the whole map, paged and sortable, with filter suggestions that follow the
  running scan.
- **Admin container view**: open any container (chests, shelves, ground storage and more) from any distance, read and
  edit its contents. Slots with missing items are marked. Edits are made on the server data directly and are logged.
- **Remote hotkey**: aim at an ESP highlight (it wins, also through walls), otherwise at the container you look at.
  The server re-checks permission, that a container exists there, and that the position is near the player.
- **Config UI**: edit server settings, rules and your personal settings in game. Changes are saved to the file and go
  live with "Save and apply" (or `/mcl config reload`). Unsaved and unapplied changes are highlighted.
- **Progress and dry run**: scan and autofire progress, and a readable dry-run window.

**Autofire (server).** Works through the cache in batches once the scan is done, following your rules, and keeps
watching for new findings.
- Blocks: remove, replace or skip. Items in containers: remove, replace or skip.
- A rule matches a **mod id** (generic) or an **exact code** (specific). An exact-code rule overrides a mod-id rule.
- Rules are validated on load and on apply (for example, a replacement must exist in the game).
- **Dry run** (`/mcl autofire dryrun`) shows counts per rule, per mod and per action plus an estimated duration, and
  changes nothing.
- Every change is written to a separate **history** table (time, actor, action, position, old and new value, the rule
  that caused it), stored in a form that can be undone later. Retention is configurable.
- Autofire is **off by default**. Turn it on in the config once your rules look right.

**Handbook.** An in-game handbook category "Modding Cleanup" explains setup and safe use.

## Quick start

1. Put `moddingcleanup_<version>.zip` in the `Mods` folder of the **server** (and of the clients who want the UI).
   Remove older `moddingcleanup_*.zip` files; after updating, restart the game once.
2. Start the server. The scan starts by itself (`/mcl scan status`, `/mcl cache stats`).
3. In game as admin press **F6** to open the hub (or `.mcl open`). Turn on ESP with **F7**.
4. Look at what was found. Make sure you have a backup of the world.
5. Create rules (Config > Rules, or "create rule from this cache entry" in the cache viewer), run
   `/mcl autofire dryrun`, then enable autofire in Config > Autofire.

## Hotkeys (client, rebindable)

| Key | Action |
| --- | --- |
| F6 | Open or close the hub |
| F7 | Toggle ESP |
| F8 | Open the container you aim at, from any distance |

## Commands

Server (`/mcl`, admin or `cleanup` privilege unless noted):

| Command | Purpose |
| --- | --- |
| `perm`, `status`, `ping` | Your permission state, mod status, health check |
| `scan status / start / stop / restart / area / verify` | Control the whole-map scan, refresh an area around you |
| `cache stats` | What the scanner has found |
| `autofire status / dryrun / start / pause / resume / stop` | Control automatic cleanup |
| `rules list / reload / validate` | Inspect and reload the rules |
| `history show / purge` | Show the change history, apply retention (purge: admin only) |
| `config show / reload`, `config defaults list / apply / keep`, `reload` | Server config (admin only) |
| `probe` | Diagnostic: how the block you look at and the item in your hand are classified |

Client (`.mcl`): `open`, `ui cache|progress|history|config`, `esp show|toggle|render|filter`, `config show|reload`,
`serverconfig get|save-last|apply`, `status`, `ping`.

## Configuration

All defaults and limits live on the **server** (`ModConfig/moddingcleanup-server.json`, rules in
`moddingcleanup-rules.json`). Your personal client settings (colors, ESP filters, highlight limit, UI) are in
`ModConfig/moddingcleanup-client.json`. Edit the files or use the in-game UI. The server file is validated on load and
on apply. If a new version brings new defaults, they are offered, not forced (`/mcl config defaults list`).

Config Lib / ConfigKit can edit the personal client settings; the server settings stay in the hub because they need the
explicit apply step.

Notable server settings: scanner time budget and back-off, autofire batch size and cooldown, history retention (90
days by default), ESP limits per client, `SearchAndDestroy.RemoteOpenAnyContainer` (remote view of any container, on
by default), and `Network.KeepAliveWhileUiOpen` (stops the server's AFK kick while an authorized admin works in the
mod's windows, on by default).

Data is stored in `VintagestoryData/ModData/moddingcleanup/<world>/`: `cache.sqlite` (can be deleted, it is rebuilt)
and `history.sqlite` (the permanent change log; keep it).

## Safety

- **Back up your world** before enabling autofire or editing containers.
- Always run a dry run first. Autofire only touches entries that match a rule.
- Exact-code rules beat mod-id rules, so you can set a generic rule and still handle special cases.
- Every change by autofire or by an admin in the container view is in the history.
- The mod only handles leftovers of mods that are not loaded; it does not touch normal blocks, items or entities.
- Admin container edits work on the data level and do not go through the normal interaction flow. Some engine events
  may still fire, and other mods that listen to them can still see them (see `docs/API_RISKS.md`).

## Limits

- There is no admin world-map layer and leftover entities are not handled. Undo/restore from the history is not implemented yet (the history already stores
  old and new values for it).
- Very large worlds take hours to scan (the scan is deliberately slow to protect the tick rate). Progress is kept
  across restarts.
- Languages: English and German.

## Building

Rider or `dotnet build` with the Vintage Story mod template (.NET 10). The `.csproj` points to the game's
`VintagestoryAPI.dll`, `VSSurvivalMod.dll`, `VSEssentials.dll` and `VSCreativeMod.dll` with `HintPath` entries: change
those paths to your own game folder first. The mod zip is produced by the CakeBuild project. Source layout and design
notes are in `docs/`.

## Credits and AI disclosure

By Livism. The code was written with the help of an AI assistant (Claude by Anthropic) and tested by the author.
Issues and feedback are welcome on the mod page: https://mods.vintagestory.at/moddingcleanup
