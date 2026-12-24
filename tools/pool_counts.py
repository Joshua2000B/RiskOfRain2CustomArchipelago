"""
Counts locations and items for a few option sets, without filling a seed (docs/design/pool-counts.md).

    <Archipelago venv python> tools/pool_counts.py [--json] [--seed N] [--archipelago <checkout>]

Runs generate_early, create_regions and create_items for each option set and prints, per set, the
locations by category and the item pool and starting inventory by item kind. Totals don't depend on
the seed; only the split between Skill and Default Skill items moves with the random starting skills.
"""
import argparse
import json
import os
import pathlib
import random
import sys
from argparse import Namespace
from collections import Counter

ROOT = pathlib.Path(__file__).resolve().parent.parent
GAME = "Risk of Rain 2 Challenges"

DLC = {"dlc_survivors_of_the_void": True, "dlc_seekers_of_the_storm": True,
       "dlc_alloyed_collective": True, "dlc_hallowed_concepts": True}
# Every option that adds locations or items, at its largest.
MAX = {"starting_survivors": "random_single", "environment_shuffle": True,
       "challenge_categories": ["general", "survivor_unlocks", "skills", "skins", "artifacts"],
       "excluded_challenge_tags": [], "grind_challenges": "normal",
       "kill_checks": ["normal_monsters", "normal_bosses", "special_monsters", "special_bosses", "elites"],
       "visit_checks": True, "stage_complete_checks": True, "newt_altar_checks": "per_environment", "artifact_code_checks": True, "newt_shop": True,
       "split_variants": True, "interactable_shuffle": True,
       "default_skill_lock": True, "default_skill_shuffle": True, "skins": "fill"}

ITEMS = {"item_randomization": True}

CONFIGS = {
    "default, base game": {},
    "default, all DLCs": DLC,
    "max, base game": MAX,
    "max, all DLCs": {**DLC, **MAX},
    "max, all DLCs, skins start_with_all": {**DLC, **MAX, "skins": "start_with_all"},
    "max, all DLCs, skill shuffle without lock": {**DLC, **MAX, "default_skill_lock": False},
    # Item randomization (M13), on top of the sets above.
    "items: default, base game": ITEMS,
    "items: default, all DLCs": {**DLC, **ITEMS},
    "items: max, base game": {**MAX, **ITEMS},
    "items: max, all DLCs": {**DLC, **MAX, **ITEMS},
    "items: max, all DLCs, skins start_with_all": {**DLC, **MAX, **ITEMS, "skins": "start_with_all"},
}
FILL_KINDS = ("filler", "trap", "skin")


def run(options: dict, seed: int) -> dict:
    from BaseClasses import CollectionState, MultiWorld
    from worlds import AutoWorld
    from worlds.AutoWorld import call_all
    from worlds.ror2_challenges.world import ITEMS_BY_NAME

    mw = MultiWorld(1)
    mw.game[1] = GAME
    mw.player_name = {1: "Tester"}
    mw.set_seed(seed)
    random.seed(mw.seed)
    args = Namespace()
    for name, option in AutoWorld.AutoWorldRegister.world_types[GAME].options_dataclass.type_hints.items():
        setattr(args, name, {1: option.from_any(options.get(name, option.default))})
    mw.set_options(args)
    mw.state = CollectionState(mw)
    for step in ("generate_early", "create_regions", "create_items"):
        call_all(mw, step)
    world = mw.worlds[1]

    locations = Counter()
    for location in world.included_locations:
        category = location["category"]
        if location["key"].startswith("custom:"):
            category += " (custom)"
        if "split" in location["tags"]:
            category += " (split)"
        locations[category] += 1
    pool = Counter(ITEMS_BY_NAME[item.name]["kind"] for item in mw.itempool)
    return {
        "locations": len(world.included_locations),
        "required_items": sum(n for kind, n in pool.items() if kind not in FILL_KINDS),
        "skins": pool["skin"],
        "filler_and_traps": pool["filler"] + pool["trap"],
        "traps": pool["trap"],
        "by_category": dict(sorted(locations.items())),
        "pool": dict(sorted(pool.items())),
        "starting": dict(sorted(Counter(ITEMS_BY_NAME[i.name]["kind"] for i in mw.precollected_items[1]).items())),
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--json", action="store_true", help="print the full breakdown as JSON")
    parser.add_argument("--seed", type=int, default=1)
    parser.add_argument("--archipelago", type=pathlib.Path, default=ROOT.parent / "Archipelago")
    args = parser.parse_args()
    os.chdir(args.archipelago)
    sys.path.insert(0, str(args.archipelago))

    results = {name: run(options, args.seed) for name, options in CONFIGS.items()}
    if args.json:
        print(json.dumps(results, indent=1))
        return 0
    print(f"{'option set':45} {'locations':>9} {'required':>9} {'skins':>6} {'filler+traps':>13} {'start pool':>11}")
    for name, r in results.items():
        start = r["starting"].get("item", 0) + r["starting"].get("equipment", 0) if name.startswith("items:") else 0
        print(f"{name:45} {r['locations']:9} {r['required_items']:9} {r['skins']:6} {r['filler_and_traps']:13} {start:11}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
