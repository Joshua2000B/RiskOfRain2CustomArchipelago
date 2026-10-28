"""
Wrote the first data/logic.txt (M11), which has been the source of truth since; this tool is kept
for reference and for comparing (--out). It reads the older rules of logic_overrides.yaml, not
logic.txt, so its output lacks every edit made in the file.

Writes data/logic.txt: every location of the catalog with its current logic, in the plain notation
of the M11 logic pass (see the file's header). Spawn lists (monsters and interactables) are written
out in full with a rarity estimate from the game's spawn-pool weights, so they can be pruned by hand.

Run from the repository root with the Archipelago venv (needs PyYAML):
    ../Archipelago/.venv/Scripts/python.exe tools/export_logic.py [--force] [--out <path>]
It won't replace an existing data/logic.txt (it may hold your edits) unless given --force; --out
writes somewhere else instead, for comparing.
"""
import json
import pathlib
import sys

import yaml

ROOT = pathlib.Path(__file__).resolve().parent.parent
CATALOG = ROOT / "apworld" / "ror2_challenges" / "catalog.json"
DUMP = ROOT / "data" / "dump" / "game_dump.json"
OVERRIDES = ROOT / "data" / "logic_overrides.yaml"
OUTPUT = ROOT / "data" / "logic.txt"

# Director picks per stage visit, for the interactable chance estimate (a stage-1 director buys
# roughly this many interactables; later stages buy more).
PICKS_PER_VISIT = 15

CATEGORY_TITLES = {
    "general": "Challenges: general (item and equipment unlocks)",
    "survivor_unlocks": "Challenges: survivor unlocks",
    "skills": "Challenges: skills",
    "skins": "Challenges: skins",
    "artifacts": "Challenges: artifacts",
    "default_skills": "Challenges: default skills (M9)",
    "normal_monsters": "Kills: monsters",
    "normal_bosses": "Kills: teleporter bosses",
    "special_monsters": "Kills: special monsters",
    "special_bosses": "Kills: special bosses",
}
CARD_CATEGORY_KINDS = {"Champions": "bosses", "Minibosses": "minibosses", "Basic Monsters": "basic monsters"}


class Names:
    """Display names for everything a rule can refer to."""

    def __init__(self, catalog, dump, ov):
        self.expansions = dict(catalog["expansions"])
        self.env = {e["scenes"][0]: e["item"][len("Environment: "):] for e in catalog["environments"]}
        self.variant_base = {s: e["scenes"][0] for e in catalog["environments"] for s in e["scenes"]}
        self.survivor = {s["name"]: s["display"] for s in catalog["survivors"]}
        self.unlock_item = {i["key"][len("unlock:"):]: i["name"] for i in catalog["items"] if i["key"].startswith("unlock:")}
        self.interactable = {k: v["name"] for k, v in catalog["interactables"].items()}
        self.kill = {l["key"]: l["name"][len("Defeat "):] for l in catalog["locations"] if l["kind"] == "kill"}
        self.ending_scene = {e["id"]: e["scene"] for e in catalog["endings"]}

    def scene(self, scene):
        return self.env.get(self.variant_base.get(scene, scene), scene)

    def event(self, event):
        if event.startswith("Reached Stage "):
            return "Stage " + event[len("Reached Stage "):]
        if event == "Can Loop":
            return "Loop"
        return event  # "Ending: <id>", "Any Ending"

    def conditions(self, record, scene_expansion):
        parts = []
        if record["min_stage"]:
            parts.append(f"after {record['min_stage']} stage{'s' if record['min_stage'] != 1 else ''}")
        for dlc in record["requires"]:
            if dlc != scene_expansion:
                parts.append("with " + self.expansions.get(dlc, dlc))
        for group in record["unless"]:
            if group:
                parts.append("without " + " and ".join(self.expansions.get(d, d) for d in group))
        return f" ({', '.join(parts)})" if parts else ""


class Rarity:
    """Rarity estimates from the spawn pools: per (body or spawn card, base scene)."""

    def __init__(self, dump, ov, names):
        spawn_cfg = ov.get("spawn_data", {})
        variants = ov.get("scene_variants", {})
        tables = {t["name"]: t for t in dump["spawn_tables"]}
        self.monster = {}      # (body, scene) -> (share within its category, category kind)
        self.interactable = {}  # (spawn card, scene) -> share of all director picks
        for pool in dump["spawn_pools"]:
            parts = pool["key"].split("/")
            folder = parts[-2]
            if folder in spawn_cfg.get("ignored_pool_folders", []) or any(
                    folder.startswith(p) for p in spawn_cfg.get("ignored_pool_folder_prefixes", [])):
                continue
            scene = spawn_cfg.get("pool_name_scenes", {}).get(pool["name"]) or \
                spawn_cfg.get("pool_scene_aliases", {}).get(folder, folder)
            scene = variants.get(scene, scene)
            if scene not in names.env:
                continue
            monsters = "Monsters" in pool["name"]
            if not monsters and "Interactables" not in pool["name"]:
                continue
            for category in pool["categories"]:
                if monsters and category["name"] not in spawn_cfg.get("pool_categories", ["Standard", ""]):
                    continue
                # A stage uses one table of the category per visit. Two cases: the DLC tables apply (all
                # DLCs on), or the fallback tables do (no DLC condition met); the higher estimate is kept.
                for entries in (category["always"] + category["if_conditions_met"],
                                category["always"] + category["if_no_conditions_met"]):
                    monster_case, interactable_case = {}, {}
                    total = sum(e["weight"] for e in entries) or 1
                    for entry in entries:
                        table = tables.get(entry["table"])
                        if not table:
                            continue
                        chance = entry["weight"] / total
                        cat_total = sum(c["weight"] for c in table["categories"]) or 1
                        for card_category in table["categories"]:
                            card_total = sum(c["weight"] for c in card_category["cards"]) or 1
                            for card in card_category["cards"]:
                                if monsters and card["body"]:
                                    key = (card["body"], scene)
                                    kind = CARD_CATEGORY_KINDS.get(card_category["name"], card_category["name"].lower())
                                    old = monster_case.get(key, (0, kind))
                                    monster_case[key] = (old[0] + chance * card["weight"] / card_total, kind)
                                elif not monsters and card["spawn_card"]:
                                    key = (card["spawn_card"], scene)
                                    share = chance * card_category["weight"] / cat_total * card["weight"] / card_total
                                    interactable_case[key] = interactable_case.get(key, 0) + share
                    for key, value in monster_case.items():
                        if value[0] > self.monster.get(key, (0, None))[0]:
                            self.monster[key] = value
                    for key, value in interactable_case.items():
                        self.interactable[key] = max(self.interactable.get(key, 0), value)

    def monster_note(self, bodies, scene):
        best = None
        for body in bodies:
            value = self.monster.get((body, scene))
            if value and (best is None or value[0] > best[0]):
                best = value
        if best is None:
            return "rarity unknown"
        share, kind = best
        label = "common" if share >= 0.15 else "uncommon" if share >= 0.06 else "rare" if share >= 0.02 else "very rare"
        return f"{label} (~{share:.0%} of {kind})"

    def interactable_note(self, cards, scene):
        share = sum(self.interactable.get((card, scene), 0) for card in cards)
        if share <= 0:
            return "rarity unknown"
        per_visit = 1 - (1 - share) ** PICKS_PER_VISIT
        label = "common" if per_visit >= 0.6 else "uncommon" if per_visit >= 0.25 else "rare" if per_visit >= 0.05 else "very rare"
        return f"{label} (~{per_visit:.0%} per visit)"


def expression(rules, names, location):
    """The non-spawn requirements of a rule set, in the AND/OR notation."""
    terms = []
    if rules.get("survivor"):
        terms.append("Survivor: " + names.survivor.get(rules["survivor"], rules["survivor"]))
    for unlock in rules.get("items", []):
        terms.append(names.unlock_item.get(unlock, unlock))
    for kind in rules.get("interactables", []):
        terms.append(names.interactable.get(kind, kind))
    if rules.get("interactables_any"):
        terms.append(any_of([names.interactable.get(k, k) for k in rules["interactables_any"]]))
    terms += rules.get("skill_items", [])
    if rules.get("skill_items_any"):
        terms.append(any_of(rules["skill_items_any"]))
    for event in rules.get("events", []):
        terms.append(names.event(event))
    # With a Void Seed camp, the scenes are alternatives to it, so they go in the spawn list instead.
    if rules.get("scenes") and location["kind"] != "visit" and not rules.get("void_camp"):
        terms.append(any_of(sorted({names.scene(s) for s in rules["scenes"]})))
    for key in rules.get("kills", []):
        terms.append("Kill: " + names.kill.get(key, key))
    return " AND ".join(terms) if terms else "-"


def any_of(parts):
    return parts[0] if len(parts) == 1 else "(" + " OR ".join(parts) + ")"


def spawn_lines(rules, names, rarity, location, cards, bodies, scene_expansion):
    lines = []
    seen = set()
    for record in rules.get("spawns", []):
        place = names.scene(record["scene"]) + names.conditions(record, scene_expansion.get(record["scene"]))
        # The same place twice (a DLC copy of a spawn whose stage needs that DLC anyway) is one entry.
        if place in seen:
            continue
        seen.add(place)
        if cards:
            note = rarity.interactable_note(cards, record["scene"])
        elif bodies:
            note = rarity.monster_note(bodies, record["scene"])
        else:
            note = ""
        lines.append(f"  - {place:<52}# {note}" if note else f"  - {place}")
    if rules.get("void_camp"):
        lines += [f"  - {names.scene(s)}" for s in sorted(rules.get("scenes", [])) if not rules.get("spawns")]
        lines.append(f"  - {'Void Seed camp':<52}# with the Void Seed (interactable shuffle)")
    return lines


def main():
    output = pathlib.Path(sys.argv[sys.argv.index("--out") + 1]) if "--out" in sys.argv else OUTPUT
    if output.exists() and "--force" not in sys.argv:
        print(f"{output} exists and may hold edits; use --force to replace it, or --out <path>.")
        return 1
    catalog = json.loads(CATALOG.read_text(encoding="utf-8"))
    dump = json.loads(DUMP.read_text(encoding="utf-8"))
    ov = yaml.safe_load(OVERRIDES.read_text(encoding="utf-8"))
    names = Names(catalog, dump, ov)
    rarity = Rarity(dump, ov, names)
    scene_expansion = {e["scenes"][0]: e["expansion"] for e in catalog["environments"]}

    # Which bodies / spawn cards stand behind each kill / use location (for rarity).
    kill_bodies = {}
    for body, key in catalog["kill_bodies"].items():
        kill_bodies.setdefault(key, []).append(body)
    # Special monsters that spawn like another monster are found where that one is.
    for sid, data in {**(ov.get("special_monsters") or {}), **(ov.get("special_bosses") or {})}.items():
        kill_bodies.setdefault(f"kill:{sid}", []).extend(data.get("spawns_like", []))
    use_cards = {f"use:{k}": v["spawn_cards"] for k, v in catalog["interactables"].items()}
    hand_achievements = set((ov.get("achievements") or {}).keys())
    hand_interactables = {k for k, v in (ov.get("interactables") or {}).items() if v.get("scenes") or v.get("anywhere")}

    out = [HEADER.rstrip("\n"), ""]
    out += environment_section(catalog, names)
    out += ending_section(catalog, names)

    order = ["general", "survivor_unlocks", "skills", "skins", "artifacts", "default_skills"]
    by_category = {}
    for location in catalog["locations"]:
        if location["kind"] == "challenge":
            by_category.setdefault(location["category"], []).append(location)
    for category in order + sorted(set(by_category) - set(order)):
        if category not in by_category:
            continue
        out += section(CATEGORY_TITLES.get(category, f"Challenges: {category}"))
        for location in sorted(by_category[category], key=lambda l: l["name"]):
            note = None
            if location["key"].startswith("ach:") and location["key"][4:] in hand_achievements:
                note = "hand-written logic"
            out += block(location, names, rarity, scene_expansion, note=note)

    out += section("Survivor wins")
    out.append("# Each also needs one of the seed's accepted endings (see the endings above).")
    out.append("")
    for location in sorted((l for l in catalog["locations"] if l["kind"] == "win"), key=lambda l: l["name"]):
        out += block(location, names, rarity, scene_expansion, extra="Any Accepted Ending")

    for category in ("normal_monsters", "normal_bosses", "special_monsters", "special_bosses"):
        out += section(CATEGORY_TITLES[category])
        if category.startswith("normal"):
            out.append("# Spawn lists come from the game's monster sets (family events and void invasions left out).")
            out.append("# Rarity: the monster's share of its kind (bosses, minibosses, basic monsters) on that stage,")
            out.append("# counting how often its monster set is picked. Remove places you don't want logic to rely on.")
            out.append("")
        for location in sorted((l for l in catalog["locations"] if l["kind"] == "kill" and l["category"] == category),
                               key=lambda l: l["name"]):
            out += block(location, names, rarity, scene_expansion, bodies=kill_bodies.get(location["key"], []))

    out += section("Visits")
    out.append("# Reaching the environment is the whole requirement (its entry logic is in the Environments section).")
    out.append("")
    for location in sorted((l for l in catalog["locations"] if l["kind"] == "visit"), key=lambda l: l["name"]):
        out += block(location, names, rarity, scene_expansion,
                     extra=any_of(sorted({names.scene(s) for s in location["rules"].get("scenes", [])})))

    out += section("Interactable uses")
    out.append("# Rarity: rough chance that at least one spawns in a visit (about "
               f"{PICKS_PER_VISIT} director picks per stage; later stages buy more).")
    out.append("")
    for location in sorted((l for l in catalog["locations"] if l["kind"] == "use"), key=lambda l: l["name"]):
        kind = location["key"][len("use:"):]
        note = "placed by hand, not from spawn tables" if kind in hand_interactables else None
        out += block(location, names, rarity, scene_expansion, cards=use_cards.get(location["key"], []), note=note)

    output.write_text("\n".join(out).rstrip("\n") + "\n", encoding="utf-8")
    print(f"Wrote {output}: {len(catalog['locations'])} locations, {len(out)} lines")
    return 0


def section(title):
    return ["", "#" * 100, f"# {title}", "#" * 100, ""]


def block(location, names, rarity, scene_expansion, extra=None, cards=None, bodies=None, note=None):
    rules = location["rules"]
    requires = expression(rules, names, location)
    if extra:
        requires = extra if requires == "-" else f"{requires} AND {extra}"
    lines = [f"=== {location['name']} ==="]
    if note:
        lines.append(f"# {note}")
    if location.get("expansions"):
        lines.append("# needs " + ", ".join(names.expansions.get(e, e) for e in location["expansions"]))
    lines.append(f"requires: {requires}")
    spawns = spawn_lines(rules, names, rarity, location, cards, bodies, scene_expansion)
    if spawns:
        lines.append("spawns: (any one of)")
        lines += spawns
    if location.get("tags"):
        lines.append(f"tags: [{', '.join(location['tags'])}]")
    lines.append("")
    return lines


def environment_section(catalog, names):
    lines = section("Environments (how you get in)")
    lines += ["# With environment shuffle, each also needs its own Environment item (implied, not written).",
              "# Stage N = some tier-N environment is reachable; start = a stage-1 environment.", ""]
    for env in sorted(catalog["environments"], key=lambda e: (e["tier"] or 9, e["item"])):
        entry = env["entry"]
        terms = []
        if entry.get("start"):
            terms.append("start")
        if "from_tier" in entry:
            terms.append(f"Stage {entry['from_tier']}")
        if entry.get("from_scenes"):
            terms.append(any_of(sorted({names.scene(s) for s in entry["from_scenes"]})))
        ways = any_of(terms) if len(terms) > 1 else (terms[0] if terms else "-")
        extra = [names.event(e) for e in entry.get("events", [])]
        extra += [names.unlock_item.get(u, u) for u in env["items"]]
        if entry.get("interactables_any"):
            extra.append(any_of([names.interactable.get(k, k) for k in entry["interactables_any"]]))
        requires = " AND ".join([ways] + extra) if extra else ways
        lines.append(f"=== {env['item']} ===")
        tier = f"tier {env['tier']}" if env["tier"] else "hidden realm / special"
        lines.append(f"# {tier}{', floating tier' if env.get('floating') else ''}"
                     f"{', fixed tier' if env['tier'] and not env.get('shufflable') else ''}"
                     f"{', needs ' + names.expansions.get(env['expansion'], env['expansion']) if env['expansion'] else ''}")
        lines.append(f"requires: {requires}")
        if env.get("tags"):
            lines.append(f"tags: [{', '.join(env['tags'])}]")
        lines.append("")
    return lines


def ending_section(catalog, names):
    lines = section("Endings (events: Ending: <id>)")
    lines += ["# With interactable shuffle, every ending also needs: " + ", ".join(
        names.interactable[k] for k in catalog.get("interactables_to_win", [])) + ".", ""]
    for ending in catalog["endings"]:
        lines.append(f"=== Ending: {ending['id']} ===")
        lines.append(f"requires: {names.scene(ending['scene'])}")
        if ending.get("tags"):
            lines.append(f"tags: [{', '.join(ending['tags'])}]")
        lines.append("")
    return lines


HEADER = """\
# Risk of Rain 2 Challenges: logic (M11 logic pass)
#
# Generated by tools/export_logic.py from the catalog; edit freely. Once it is read back in, this file
# becomes the source of truth for logic.
#
# ---------------------------------------------------------------------------------------------------
# Notation
# ---------------------------------------------------------------------------------------------------
# Each location is a block:
#     === <location name> ===
#     requires: <expression>          what you need; "-" means nothing
#     spawns: (any one of)            for monsters and interactables: places it can be found
#       - <environment> (<conditions>)   # rarity estimate (comment)
#     tags: [tag, tag]
#
# Write every requirement at its strictest (everything randomized). Generation drops requirements
# whose item isn't randomized in a seed (no environment shuffle: environments are free; no
# interactable shuffle: interactables are free; vanilla starters: default survivors are free).
#
# Expressions combine terms with AND, OR and parentheses. Terms:
#   <environment>              e.g. Rallypoint Delta       (reach it)
#   <interactable>             e.g. Timed Security Chest   (its Interactable item)
#   <item name>                e.g. Beads of Fealty, Skill: Huntress - Laser Glaive, Survivor: Huntress
#   Survivor: <name>           play as that survivor (needs it unlocked)
#   Stage N                    some tier-N environment is reachable (follows stage-tier shuffle)
#   Loop                       you can loop (reach stage 6)
#   Ending: <id>               that ending is reachable (see Endings); Any Ending; Any Accepted Ending
#   Kill: <monster>            that monster can be met (uses its kill block's spawn list)
#   start                      (environments only) a stage-1 environment
#
# Spawn conditions: (after N stages) = at least N stages cleared; (with <DLC>) / (without <DLC>).
# A spawn list replaces the derived one once you edit it; untouched lists keep following the game.
# Lines starting with # are comments.
#
# ---------------------------------------------------------------------------------------------------
# Tags
# ---------------------------------------------------------------------------------------------------
#   monsoon       needs Monsoon or harder; excluded_challenge_tags, or a forced difficulty below Monsoon
#   luck          mostly up to chance; excluded_challenge_tags
#   long_run      needs a very long single run; excluded_challenge_tags
#   online        needs the online Prismatic Trials; excluded_challenge_tags (excluded by default)
#   grind         lifetime totals over many runs; grind_challenges (normal / no_progression / remove)
#   verify        a fact not confirmed in play (to clear during this pass)
#   experimental  Alloyed Collective / Hallowed Concepts logic guessed from game code (to clear)
#   custom        a challenge made for this mod (automatic)
#   split         a per-variant visit check (automatic, only with split_variants)
# New tags are fine: informational ones need nothing; ones that should drive an option need a code change.
"""


if __name__ == "__main__":
    sys.exit(main())
