# Research: Archipelago

Sources: the `docs/` folder of [ArchipelagoMW/Archipelago](https://github.com/ArchipelagoMW/Archipelago)
(main branch as of 2026-10-14, core version `0.6.9`), mainly `adding games.md`, `world api.md`,
`apworld specification.md`, `apworld_dev_faq.md`, `network protocol.md`, `options api.md`.

## The two halves of an integration

Archipelago splits every game integration into two parts:

| Part | Language | Runs where | Job |
|---|---|---|---|
| **World** (apworld) | Python 3 | Generator, webhost, multiworld server | Defines items, locations, regions, logic, options, goal; produces slot data |
| **Client** | Anything with WebSockets | Player's machine (for us, inside the game as a mod) | Talks to the server: sends location checks, receives items, reports goal completion |

The server doesn't run game logic. It knows item/location IDs and which locations hold which
items, and it relays items between players.

## World (apworld) essentials

A world is a Python package in `worlds/<name>/` with a `World` subclass in `__init__.py`. When
it's shipped outside the main repo it's a zip named `<name>.apworld`, containing a folder
`<name>/` (the name must be all lowercase).

### Required pieces

- `game`: the unique game name. This exact string is also what the client sends in its Connect
  packet.
- `item_name_to_id` / `location_name_to_id`: static maps covering *every* item and location
  that could ever exist, whatever the options. IDs must be in `1..2^53-1`; the docs recommend
  staying under `2^31-1`. IDs only need to be unique within the game.
- `create_item(name)`
- An origin region (`"Menu"` by default) plus regions holding locations.
- An item pool exactly as big as the number of locations, filled up with filler as needed.
- `multiworld.completion_condition[player]`
- A `WebWorld` with tutorials, a game-info doc `docs/en_<Game Name>.md`, and a setup doc.

### Generation order (methods we'll implement)

`generate_early` → `create_regions` → `create_items` → `set_rules` → `connect_entrances` →
`generate_basic` → `pre_fill`/`fill_hook`/`post_fill` → `generate_output` → `fill_slot_data`.

- `generate_early`: read and validate options, and raise `OptionError` for impossible combinations.
- `create_items`: no items, locations or regions can be added after this step. Pool count must
  equal location count.
- `fill_slot_data`: returns a JSON-serializable dict sent to the client on connect. Use
  `self.options.as_dict(...)` and never put Option objects in it.

### Item classifications

`progression` (anything referenced by logic **must** be progression), `useful`, `filler`, `trap`,
plus modifiers `skip_balancing` and `deprioritized`. For us, survivors and environments are
clearly progression, skins are clearly filler, and skills and item unlocks are mostly useful,
with a few progression exceptions (see [apworld design](../design/apworld.md)).

### Logic model

- Regions are containers. Entrances connect them and have access rules
  `lambda state: state.has(...)`.
- Locations have access rules too. A rule implicitly includes access to the location's parent region.
- **Events** are locations and items with `id=None`. They exist only during generation and are
  handy for things like "can win a run" or "won a run as X".
- Calling `state.can_reach(...)` inside an *entrance* rule requires
  `register_indirect_condition`.
- **Logic must be monotonic.** Receiving items may never make something unreachable. Missable
  content must be made repeatable or left out of logic.
- **Soft logic is encouraged.** Logic should describe what's *fun*, not only what's technically
  possible. "Beat the game on Monsoon" could logically require a few survivors or skills even if
  a pro could do it with none.

### Options

Options are a dataclass of `Toggle`, `DefaultOnToggle`, `Choice`, `Range`, `NamedRange`,
`OptionSet`, `OptionDict`, `OptionCounter`, and so on. Common options like `StartInventory`,
`ExcludeLocations`, `PriorityLocations`, `LocalItems` and `DeathLink` come built in or are easy
to add. Option groups and presets improve the webhost page.

### Packaging and metadata

`archipelago.json` in the world folder holds `game`, `minimum_ap_version`, `world_version`
(`"major.minor.build"`), and `authors`. The Launcher's "Build APWorlds" component zips the world
and adds the container `version` fields. `.apignore` excludes files from the package.

Inside an apworld, use relative imports for our own modules and absolute imports for AP core
(`from BaseClasses import ...`, `from worlds.AutoWorld import World`). Every subfolder with `.py`
files needs an `__init__.py`.

### Tests

`test/__init__.py` defines a `WorldTestBase` subclass with `game = "..."`. Helpers such as
`assertAccessDependency(locations, [[items]])` check logic. The core test suite also runs
generic checks against every world, like "all items creatable" and "fill succeeds with default
options".

### Recommended development order (from the dev FAQ)

1. Client proof of concept: prove you can detect one location of each kind and grant one item
   of each kind in-game, and connect to a server.
2. A "trivial" apworld with fixed items and locations. Copying `worlds/apquest` is suggested as
   a template.
3. First end-to-end test: generate, host locally, connect, check a location, receive an item.
4. Iterate on both halves.

## Client requirements

Hard requirements from `adding games.md`:

- Support both `ws://` and `wss://`. Reconnect when the connection drops. Let the player change
  the port, since rooms can move ports.
- Send `StatusUpdate` with `ClientGoal` (30) when the goal is reached.
- **Locations:** send `LocationChecks` when detected. If checks happened while offline, they
  must be sent on the next connect. This means persisting them somewhere, such as a save file.
- **Items:** grant items whenever they arrive. Accept *any* item *any* number of times,
  including items with no sender (admin `!getitem`, start inventory). Track the received-items
  index so a resync can tell new items from old ones. Handle items that arrived while offline.

### Protocol (WebSocket + JSON)

Handshake: `RoomInfo` ← connect → (optional `GetDataPackage`) → `Connect` → `Connected`
(includes `slot_data`, `checked_locations` and `missing_locations`) or `ConnectionRefused`.

Packets we'll use:

| Packet | Direction | Use |
|---|---|---|
| `Connect` | C→S | `game`, `name`, `password`, `items_handling` = `0b111` (all items, remote), `tags` (`DeathLink` optional) |
| `ReceivedItems` | S→C | Ordered item list with `index`. `index == 0` means the full inventory. |
| `LocationChecks` | C→S | Send checked location IDs. Duplicates are harmless, so resending everything on connect is fine. |
| `LocationScouts` | C→S | Ask what item sits at a location. We'll use this to show rewards in the challenge UI. With `create_as_hint` it can also create hints. |
| `StatusUpdate` | C→S | Goal completion |
| `Get`/`Set`/`SetNotify` | both | Server-side **data storage** (key/value with atomic ops). Useful for persisting per-slot state like per-survivor wins without trusting local files. |
| `Bounce` / DeathLink | both | Optional DeathLink |

### .NET client library

[`Archipelago.MultiClient.Net`](https://www.nuget.org/packages/Archipelago.MultiClient.Net) is
the standard C# library, and the existing RoR2 mod uses version 6.7.1. It wraps the session, item
receipt (`session.Items.ItemReceived`, `AllItemsReceived`), location checks
(`session.Locations.CompleteLocationChecks`, `AllMissingLocations`), scouting, data storage
(`session.DataStorage[...]`), DeathLink, and the message log.

## Implications for this project

- **Monotonic logic vs roguelite runs:** every run starts from zero, so "reachability" has to mean
  "can be reached in *some* future run given the unlocks so far". Environment items and survivor
  items fit this well because they're permanent unlocks.
- **Offline checks:** challenge completion is written into a RoR2 profile, which gives us
  persistence for free. On connect we resend every completed challenge. See
  [client design](../design/client-mod.md#persistence-and-resync).
- **Static ID tables:** the tables must cover all DLCs, and IDs must stay stable when the game
  updates. See [data pipeline](../design/data-pipeline.md#id-stability).
