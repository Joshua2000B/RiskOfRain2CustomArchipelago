"""
Writes docs/checks-and-items.md: every check and item of the catalog, with the DLCs each needs.

    <Archipelago venv python> tools/build_lists.py [--check] [--archipelago <checkout>]

Run it after rebuilding the catalog. --check writes nothing and fails if the page is out of date.
A check's DLCs come from the logic (a monster exists where it spawns), so this sets the world up once
for every combination of the DLC options and notes which checks each one has.
"""
import argparse
import itertools
import json
import os
import pathlib
import sys
from argparse import Namespace
from collections import defaultdict

from pool_counts import GAME, MAX

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "docs" / "checks-and-items.md"
CATALOG = json.loads((ROOT / "apworld" / "ror2_challenges" / "catalog.json").read_text(encoding="utf-8"))
DUMP = json.loads((ROOT / "data" / "dump" / "game_dump.json").read_text(encoding="utf-8"))

DLC_OPTIONS = {"DLC1": "dlc_survivors_of_the_void", "DLC2": "dlc_seekers_of_the_storm",
               "DLC3": "dlc_alloyed_collective", "DLC4": "dlc_hallowed_concepts"}
BASE = "Base game"
TAG_NOTES = {"monsoon": "Monsoon", "grind": "grind", "long_run": "long run", "luck": "luck", "dying": "dying",
             "online": "online", "split": "variant"}
SURVIVORS = {s["name"]: s["display"] for s in CATALOG["survivors"]}


def checks_with(dlcs: tuple[str, ...], newt_altars: str) -> set[str]:
    """The keys of the checks a seed with these DLCs has when every other option adds all it can."""
    from BaseClasses import CollectionState, MultiWorld
    from worlds import AutoWorld
    from worlds.AutoWorld import call_all

    options = {**MAX, "newt_altar_checks": newt_altars, **{DLC_OPTIONS[dlc]: True for dlc in dlcs}}
    mw = MultiWorld(1)
    mw.game[1] = GAME
    mw.player_name = {1: "Tester"}
    mw.set_seed(1)
    args = Namespace()
    for name, option in AutoWorld.AutoWorldRegister.world_types[GAME].options_dataclass.type_hints.items():
        setattr(args, name, {1: option.from_any(options.get(name, option.default))})
    mw.set_options(args)
    mw.state = CollectionState(mw)
    call_all(mw, "generate_early")
    return {location["key"] for location in mw.worlds[1].included_locations}


def check_sources() -> dict[str, str]:
    """Check key -> the DLCs it needs, as text: the smallest combinations that have it."""
    found: dict[str, list[tuple[str, ...]]] = defaultdict(list)
    for size in range(len(DLC_OPTIONS) + 1):
        for dlcs in itertools.combinations(DLC_OPTIONS, size):
            for key in checks_with(dlcs, "single") | checks_with(dlcs, "per_environment"):
                if not any(set(smaller) <= set(dlcs) for smaller in found[key]):
                    found[key].append(dlcs)
    missing = [l["name"] for l in CATALOG["locations"] if l["key"] not in found]
    if missing:
        raise SystemExit(f"No seed has these checks: {missing}")
    return {key: " or ".join(source_name(dlcs) for dlcs in options) for key, options in found.items()}


def source_name(dlcs) -> str:
    return " + ".join(CATALOG["expansions"][dlc] for dlc in dlcs) or BASE


def source_order(source: str) -> tuple:
    names = [BASE, *CATALOG["expansions"].values()]
    return (" or " in source, " + " in source, names.index(source) if source in names else 0, source)


def table(header: str, rows: dict[str, list[str]], order=None) -> list[str]:
    lines = [f"| {header} |", "|---|---|"]
    for name in sorted(rows, key=order):
        lines.append(f"| {name} | {' · '.join(sorted(rows[name], key=str.lower))} |")
    return lines + [""]


def by_source(entries: list[tuple[str, str]], what: str) -> list[str]:
    rows = defaultdict(list)
    for source, name in entries:
        rows[source].append(name)
    return table(f"From | {what}", rows, source_order)


def strip(name: str, prefix: str) -> str:
    return name[len(prefix):] if name.startswith(prefix) else name


def noted(location: dict) -> str:
    notes = [TAG_NOTES[tag] for tag in location["tags"] if tag in TAG_NOTES]
    return location["name"] + (f" *({', '.join(notes)})*" if notes else "")


def build() -> str:
    sources = check_sources()
    groups = defaultdict(list)
    for location in CATALOG["locations"]:
        custom = location["key"].startswith("custom:")
        groups["custom" if custom else location["category"]].append(location)
    items = defaultdict(list)
    for item in CATALOG["items"]:
        items[item["kind"]].append(item)

    out = ["# Every check and item", "",
           "<!-- Written by tools/build_lists.py; edit that, not this page. -->", "",
           f"All {len(CATALOG['locations'])} checks and {len(CATALOG['items'])} items the randomizer can use, for game "
           f"version {CATALOG['game_build']}. A seed has only the ones its options and DLCs turn on; "
           "[What gets randomized](randomization.md) explains each kind.", "",
           "- [Checks](#checks)", "- [Items](#items)", "",
           "**From** says which DLC something needs. Notes after a check:", "",
           "- *(Monsoon)*, *(long run)*, *(luck)*, *(dying)*, *(online)*: tags that Excluded Challenge Tags can remove;",
           "- *(grind)*: a lifetime total, handled by Grind Challenges;",
           "- *(variant)*: only with Split Environment Variants.", "",
           "The [wiki](https://riskofrain2.wiki.gg/wiki/Challenges) says how each of the game's own challenges is done. "
           "The custom ones are described here.", "", "## Checks", ""]

    def section(title: str, option: str, body: list[str]) -> None:
        out.extend([f"### {title}", "", option, "", *body])

    def plain(category: str, what: str = "Checks", prefix: str = "") -> list[str]:
        return by_source([(sources[l["key"]], strip(noted(l), prefix)) for l in groups[category]], what)

    def per_survivor(category: str) -> list[str]:
        rows = defaultdict(list)
        for location in groups[category]:
            survivor, _, name = noted(location).partition(": ")
            source = sources[location["key"]]
            own = next((CATALOG["expansions"].get(s["expansion"], BASE) for s in CATALOG["survivors"]
                        if s["display"] == survivor), None)
            if own is None:
                raise SystemExit(f"{location['name']}: no such survivor")
            rows[survivor].append(name if source in (BASE, own) else f"{name} [{source}]")
        return table("Survivor | Challenges", rows)

    def customs(locations: list[dict]) -> list[str]:
        lines = ["| Challenge | What to do | From |", "|---|---|---|"]
        for location in sorted(locations, key=lambda l: l["name"].lower()):
            lines.append(f"| {noted(location)} | {CATALOG['custom_challenges'][location['key']]['description']} "
                         f"| {sources[location['key']]} |")
        return lines + [""]

    n = {category: len(locations) for category, locations in groups.items()}
    section(f"Wins ({n['wins']})", "Always on.", plain("wins", prefix="Win as "))
    section(f"Endings ({n['endings']})", "Always on, for the endings in Accepted Endings.", plain("endings", prefix="Ending: "))
    section(f"General challenges ({n['general']})", "Challenge Categories: `general` (on by default).", plain("general"))
    section(f"Survivor unlocks ({n['survivor_unlocks']})", "Challenge Categories: `survivor_unlocks` (on by default).",
            plain("survivor_unlocks"))
    section(f"Custom challenges for survivors that start unlocked ({n['custom']})",
            "`survivor_unlocks`, with Starting Survivors: `random_single`. Any survivor can do them.", customs(groups["custom"]))
    section(f"Skill challenges ({n['skills']})", "Challenge Categories: `skills` (on by default). A DLC in brackets is "
            "needed on top of the survivor's own.", per_survivor("skills"))
    section(f"Default skill challenges ({n['default_skills']})", "Custom challenges, with Default Skill Lock or Default "
            "Skill Shuffle. Each is done as its survivor.", customs(groups["default_skills"]))
    section(f"Skin challenges ({n['skins']})", "Challenge Categories: `skins` (off by default). A DLC in brackets is "
            "needed on top of the survivor's own.", per_survivor("skins"))
    section(f"Artifact trials ({n['artifacts']})", "Challenge Categories: `artifacts` (on by default).", plain("artifacts"))
    for title, category in (("Monsters", "normal_monsters"), ("Teleporter bosses", "normal_bosses"),
                            ("Special monsters", "special_monsters"), ("Special bosses", "special_bosses"),
                            ("Elites", "elites")):
        section(f"{title} ({n[category]})", f"Kill Checks: `{category}` (on by default). The first kill of each.",
                plain(category, prefix="Defeat "))
    section(f"Stages completed ({n['stages']})", "Stage Complete Checks (on by default).", plain("stages", prefix="Stage Complete: "))
    section(f"Visits ({n['visits']})", "Option: Visit Checks.", plain("visits", prefix="Visit "))
    section(f"Interactables ({n['interactables']})", "Interactable Shuffle. The first use of each. Some have no item and are never locked.", plain("interactables"))
    section(f"Newt Altars ({n['newt_altars']})", "Newt Altar Checks: `per_environment`.", plain("newt_altars", prefix="Newt Altar: "))
    section(f"Artifact codes ({n['artifact_codes']})", "Artifact Code Checks, by where the code tablet is.",
            plain("artifact_codes", prefix="Artifact Code: "))
    section(f"Newt Shop ({n['newt_shop']})", "Option: Newt Shop.", plain("newt_shop", prefix="Newt Shop: "))

    out.extend(["## Items", ""])

    def item_source(item: dict) -> str:
        if item["kind"] == "interactable":
            return sources["use:" + item["key"].removeprefix("interactable:")]
        return source_name(item["expansions"])

    def plain_items(entries: list[dict], prefix: str) -> list[str]:
        return by_source([(item_source(i), strip(i["name"], prefix)) for i in entries], "Items")

    def survivor_items(entries: list[dict], kind: str) -> list[str]:
        rows = defaultdict(list)
        for item in entries:
            display = SURVIVORS[item["survivor"]]
            name = strip(item["name"], f"{kind}: {display} - ")
            own = next(s["expansion"] for s in CATALOG["survivors"] if s["name"] == item["survivor"])
            extra = [dlc for dlc in item["expansions"] if dlc != own]
            rows[display].append(name + (f" [{source_name(extra)}]" if extra else ""))
        return table(f"Survivor | {kind}s", rows)

    def environments(entries: list[dict]) -> list[str]:
        tiers = {env["key"]: env["tier"] for env in CATALOG["environments"]}
        rows = defaultdict(list)
        for item in entries:
            tier = tiers[item["key"]]
            name = strip(item["name"], "Environment: ")
            rows[f"Stage {tier}" if tier else "Special"].append(
                name + (f" [{source_name(item['expansions'])}]" if item["expansions"] else ""))
        return table("Where | Environments", rows, lambda where: (where == "Special", where))

    displays = {entry["name"]: entry["display_name"] for entry in DUMP["items"] + DUMP["equipment"]}

    def pool_items(rando_only: bool) -> list[str]:
        rows = defaultdict(list)
        for item in items["item"] + items["equipment"]:
            if bool(item.get("rando_only")) != rando_only:
                continue
            name = strip(item["name"], "Unlock: ")
            along = [displays[m["name"]] for m in item["pool"]["members"] if displays[m["name"]] not in name]
            if along:
                name += f" (+ {', '.join(along)})"
            kind = item["pool"]["category"].replace("_", " ").capitalize()
            if kind in ("Hallowed", "Hex", "Page"):  # these kinds only exist with their DLC
                kind += f" [{source_name(item['expansions'])}]"
            elif item["expansions"]:
                name += f" [{source_name(item['expansions'])}]"
            rows[kind].append(name)
        order = ["Common", "Uncommon", "Legendary", "Lunar", "Hallowed", "Hex", "Page", "Equipment", "Lunar equipment"]
        return table("Kind | Items", rows, lambda kind: order.index(kind.split(" [")[0]))

    unlocks = [i for i in items["item"] + items["equipment"] if not i.get("rando_only")]
    others = [i for i in items["item"] + items["equipment"] if i.get("rando_only")]
    section(f"Survivors ({len(items['survivor'])})", "Always on. Survivors the game gives you from the start are only "
            "items with Starting Survivors: `random_single`.", plain_items(items["survivor"], "Survivor: "))
    section(f"Environments ({len(items['environment'])})", "Environment Shuffle (on by default). A DLC in brackets is needed; the "
            "stages are the game's own, before Stage-Tier Shuffle.",
            environments(items["environment"]))
    section(f"Skills ({len(items['skill'])})", "Always on.", survivor_items(items["skill"], "Skill"))
    section(f"Default skills ({len(items['default_skill'])})", "Default Skill Lock or Default Skill Shuffle.",
            survivor_items(items["default_skill"], "Skill"))
    section(f"Item and equipment unlocks ({len(unlocks)})", "Always on: the ones a challenge unlocks in the game. The items "
            "in parentheses only come along with Item Randomization, when their DLC is on.", pool_items(False))
    section(f"All other items and equipment ({len(others)})", "Item Randomization. The items in parentheses come along, when "
            "their DLC is on.", pool_items(True))
    section(f"Artifacts ({len(items['artifact'])})", "Always on.", plain_items(items["artifact"], "Artifact: "))
    section(f"Interactables ({len(items['interactable'])})", "Option: Interactable Shuffle.",
            plain_items(items["interactable"], "Interactable: "))
    section(f"Skins ({len(items['skin'])})", "Skins: `fill`. Otherwise you start with all of them.",
            survivor_items(items["skin"], "Skin"))
    section(f"Filler ({len(items['filler'])})", "Options: Filler Weights.", plain_items(items["filler"], ""))
    section(f"Traps ({len(items['trap'])})", "Options: Trap Percentage and Trap Weights.", plain_items(items["trap"], ""))
    return "\n".join(out).rstrip() + "\n"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--check", action="store_true", help="only check that the page is up to date")
    parser.add_argument("--archipelago", type=pathlib.Path, default=ROOT.parent / "Archipelago")
    args = parser.parse_args()
    archipelago = args.archipelago.resolve()
    os.chdir(archipelago)
    sys.path.insert(0, str(archipelago))

    text = build()
    if args.check:
        current = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
        print("Up to date" if current == text else f"{OUT.relative_to(ROOT)} is out of date; run tools/build_lists.py")
        return int(current != text)
    OUT.write_text(text, encoding="utf-8", newline="\n")
    print(f"Wrote {OUT.relative_to(ROOT)}: {len(text.splitlines())} lines")
    return 0


if __name__ == "__main__":
    sys.exit(main())
