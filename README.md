# Modding Cleanup

When you remove a mod from a Vintage Story world, the save keeps entries for the blocks and items it added. Blocks turn
into white "?" blocks, items become black or invisible. **Modding Cleanup finds those leftovers and cleans them up**,
by hand or automatically.

- Mod ID: `moddingcleanup` &nbsp;|&nbsp; Game: 1.22.7 &nbsp;|&nbsp; Server command: `/mcl` &nbsp;|&nbsp; Client command: `.mcl`
- Required on the **server**. The **client** part is optional but gives admins the UI (ESP, cache viewer, config,
  container view). Everything the scanner and autofire do runs from the server config alone, no admin has to be online.
- Permission: server admins, or players who have the `cleanup` privilege (see `/help player` and `/help role` in game).

## Contents

[What it does](#what-it-does) | [Quick start](#quick-start) | [Your first cleanup](#your-first-cleanup-walkthrough) | [Hotkeys](#hotkeys-client-rebindable) | [Commands](#commands) | [Configuration](#configuration) | [Settings reference](#settings-reference) | [Safety](#safety) | [Troubleshooting](#troubleshooting-and-faq) | [Limits](#limits) | [Building](#building)

## How it works

1. The **scanner** reads the saved map and lists everything that belongs to a mod that is no longer loaded. The game
   itself marks these as "missing" when the world loads; the scanner collects them into a cache.
2. You write **rules**: for a whole mod (mod id) or one exact code, choose Remove, Replace or Skip.
3. A **dry run** shows what would happen. Autofire then applies the rules in small batches, after a world backup, and
   every change is written to the **history**.

## What it does

**Scanner (server).** Reads the whole map from the save in the background and builds a cache of what is missing:
missing blocks and containers that hold missing items (with slot and item). Chunks are not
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

**Handbook.** An in-game handbook category "Modding Cleanup" has 11 short pages in simple language (quick start, finding leftovers, ESP, container view, rules, autofire, safety, settings and commands, a glossary, problems). Special words are links to the glossary, and default values are written next to the settings they belong to.

## Quick start

1. Put `moddingcleanup_<version>.zip` in the `Mods` folder of the **server** (and of the clients who want the UI).
   Remove older `moddingcleanup_*.zip` files; after updating, restart the game once.
2. Start the server. The scan starts by itself (`/mcl scan status`, `/mcl cache stats`).
3. In game as admin press **F6** to open the hub (or `.mcl open`). Turn on ESP with **F7**.
4. Look at what was found. Autofire makes a world backup before every run (setting `Autofire.BackupBeforeRun`); make your own backup too if you can.
5. Create rules (Config > Rules, or "create rule from this cache entry" in the cache viewer), run
   `/mcl autofire dryrun`, then enable autofire in Config > Autofire.

## Your first cleanup (walkthrough)

1. Remove the old mod from the Mods folder. Start the server with the old world and let the scan finish
   (`/mcl scan status`, or the Overview tab).
2. Check what was found: `/mcl cache stats`, F7 for ESP, or the Cache tab.
3. Config > Rules > **Suggest replacements**: the mod lists every missing code without a rule and the most similar
   loaded block or item. Untick wrong suggestions and add the rest. For things that should just disappear, add a rule
   with Match = Mod id and Action = Remove. Exceptions get an exact-code rule, which always wins.
4. **Save and apply** (rules count only after that).
5. **Dry run** and read the numbers.
6. Start autofire (Overview, or enable it in Config > Autofire). It makes a backup first, then works in batches.
7. Check the History tab and walk around with ESP on. Start with one mod, then do the next.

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

## Settings reference

| Area | Main settings (defaults) |
| --- | --- |
| Scanner | time per tick (2 ms), chunks per batch (8), cooldown, back-off, status log interval, area radius and server cap |
| Autofire | `Enabled` (off), batch size (50), cooldown (1000 ms), time per tick, `BackupBeforeRun` (on), `BackupTimeoutSeconds` (900), `ContinueWithoutBackup` (off) |
| History | retention 90 days, 1,000,000 rows, purge interval |
| Search and destroy | ESP limits per client, container max slots, `RemoteOpenAnyContainer` (on) |
| Network | rate limits, `KeepAliveWhileUiOpen` (on) |

The in-game handbook has the same overview.

## Safety

- **Back up your world** before enabling autofire or editing containers.
- Always run a dry run first. Autofire only touches entries that match a rule.
- Exact-code rules beat mod-id rules, so you can set a generic rule and still handle special cases.
- Every change by autofire or by an admin in the container view is in the history.
- The mod only handles leftovers of mods that are not loaded; it does not touch normal blocks, items or entities.
- Admin container edits work on the data level and do not go through the normal interaction flow. Some engine events
  may still fire, and other mods that listen to them can still see them.

## Troubleshooting and FAQ

- **The hub does not open.** Server and client need the same version. Delete older `moddingcleanup_*.zip` files and
  restart the game. Check `/mcl perm`.
- **Nothing is found.** Wait for the scan, check that the mod was really removed, use `/mcl probe` on a "?" block, and
  try `/mcl scan area`.
- **Autofire waits or reports a failed backup.** Check the Backups folder and free disk space. Hosted servers cannot
  run `/genbackup`; only turn the backup off if you have another one.
- **A change does not apply.** Settings and rules count only after Save and apply (orange text with * marks pending).
- **Yellow in ESP.** A rule exists and autofire is on or a run is active.
- **A removed mod is installed again.** Remove its rules first, or autofire will delete its blocks. Automatic
  detection is planned.
- **The server lags during a scan.** Lower the time per tick or chunks per batch.

## Limits

- No admin no player inventories. Undo/restore from the history is not
  implemented yet (the history already stores old and new values for it); use the automatic backup.
- Very large worlds take hours to scan (the scan is deliberately slow to protect the tick rate). Progress is kept
  across restarts.

## Credits and AI disclosure

By Livism. The code was written with the help of an AI assistant (Claude by Anthropic) and tested by the author.
Issues and feedback are welcome on the mod page: https://mods.vintagestory.at/moddingcleanup
