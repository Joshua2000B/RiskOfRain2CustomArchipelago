"""
Builds the apworld catalog from the game dump and the hand-curated logic overrides.

    <Archipelago venv python> tools/build_catalog.py [--check]

Inputs:  data/dump/game_dump.json, data/achievements_snapshot.csv, data/logic_overrides.yaml,
         data/id_registry.json (append-only; created if missing)
Outputs: apworld/ror2_challenges/catalog.json, data/id_registry.json

--check builds everything in memory and fails if the outputs on disk are out of date.
"""
import csv
import json
import re
import sys
from pathlib import Path

import yaml  # available in the Archipelago venv

ROOT = Path(__file__).resolve().parent.parent
DUMP = ROOT / "data" / "dump" / "game_dump.json"
SNAPSHOT = ROOT / "data" / "achievements_snapshot.csv"
OVERRIDES = ROOT / "data" / "logic_overrides.yaml"
REGISTRY = ROOT / "data" / "id_registry.json"
CATALOG = ROOT / "apworld" / "ror2_challenges" / "catalog.json"

CATALOG_VERSION = "m3-1"

# Readability blocks for new IDs. Existing IDs never change.
ITEM_BLOCKS = {"survivor": 1000, "skill": 1100, "skin": 1500, "item": 2000, "equipment": 2000,
               "artifact": 2300, "environment": 2400, "filler": 2900}
LOCATION_BLOCKS = {"challenge": 10000, "boss": 11000, "win": 11200}
BLOCK_SIZE = {1000: 100, 1100: 400, 1500: 500, 2000: 300, 2300: 100, 2400: 500, 2900: 100,
              10000: 1000, 11000: 200, 11200: 800}

# M2 IDs, kept so the registry is a strict superset of what earlier seeds used.
M2_REGISTRY = {
    "items": {"unlock:Characters.Mage": 1000, "unlock:Characters.Toolbot": 1001, "unlock:Characters.Bandit2": 1002,
              "unlock:Skills.Commando.SlideJet": 1100, "unlock:Skills.Huntress.Snipe": 1101,
              "unlock:Items.Medkit": 2000, "unlock:Items.BossDamageBonus": 2001,
              "unlock:Items.SecondarySkillMagazine": 2002, "unlock:Items.Bear": 2003, "unlock:Items.Crowbar": 2004,
              "filler:LunarCoins": 2900},
    "locations": {"ach:KillEliteMonster": 10000, "ach:CompleteTeleporter": 10001,
                  "ach:CompleteTeleporterWithoutInjury": 10002, "ach:CommandoFastFirstStageClear": 10003,
                  "ach:HuntressAllGlaiveBouncesKill": 10004, "ach:CompleteThreeStages": 10005, "ach:FreeMage": 10006,
                  "ach:Die5Times": 10007, "ach:Discover10UniqueTier1": 10008, "ach:RepeatFirstTeleporter": 10009,
                  "win:Commando": 11200, "win:Huntress": 11201, "win:Mage": 11202, "win:Toolbot": 11203,
                  "win:Bandit2": 11204},
}

RULE_KEYS = ("survivor", "scenes", "events", "items", "min_realms")


class BuildError(Exception):
    pass


def load_inputs():
    dump = json.loads(DUMP.read_text(encoding="utf-8"))
    snapshot = {row["identifier"]: row for row in csv.DictReader(SNAPSHOT.open(encoding="utf-8"))}
    overrides = yaml.safe_load(OVERRIDES.read_text(encoding="utf-8"))
    registry = json.loads(REGISTRY.read_text(encoding="utf-8")) if REGISTRY.exists() else \
        {"items": dict(M2_REGISTRY["items"]), "locations": dict(M2_REGISTRY["locations"])}
    return dump, snapshot, overrides, registry


def clean(text, fixes):
    for bad, good in fixes.items():
        text = text.replace(bad, good)
    return text


def merge_rule(target, layer):
    for key, value in (layer or {}).items():
        if key == "tags":
            target["tags"] = sorted(set(target.get("tags", [])) | set(value))
        else:
            target[key] = value


def assign_id(registry_part, key, block):
    if key in registry_part:
        return registry_part[key]
    size = BLOCK_SIZE[block]
    used = set(registry_part.values())
    for candidate in range(block, block + size):
        if candidate not in used:
            registry_part[key] = candidate
            return candidate
    raise BuildError(f"ID block {block} is full; add a new block for {key}")


def build(dump, snapshot, ov, registry):
    fixes = ov.get("display_name_fixes", {})
    expansions = {e["name"]: e["display_name"] for e in dump["expansions"]}
    report = []

    # ---------------- survivors ----------------
    survivors = {}
    for s in dump["survivors"]:
        if s["hidden"] or s["name"] in ov.get("ignored_survivors", []):
            continue
        survivors[s["name"]] = {
            "name": s["name"],
            "display": clean(s["display_name"], fixes),
            "body": s["body"],
            "unlockable": s["unlockable"],
            "expansion": s["expansion"],
        }
    survivor_by_body = {s["body"]: s for s in survivors.values()}
    survivor_by_unlockable = {s["unlockable"]: s for s in survivors.values() if s["unlockable"]}

    # ---------------- environments ----------------
    scenes = {s["name"]: s for s in dump["scenes"]}
    variants = ov.get("scene_variants", {})
    ungated = set(ov.get("ungated_scenes", []))
    alternate = ov.get("alternate_path_stages", {})
    realms = ov.get("realms", {})
    environments = {}

    def env_display(scene_name):
        name = clean(scenes[scene_name]["display_name"], fixes)
        return re.sub(r"^Hidden Realm: ", "", name)

    for scene in dump["scenes"]:
        name = scene["name"]
        if name in variants or name in ungated or name.startswith("it"):
            continue
        is_ordered = scene["scene_type"] == "Stage" and 1 <= scene["stage_order"] <= 5
        if is_ordered:
            entry = alternate.get(name, {"from_tier": scene["stage_order"] - 1} if scene["stage_order"] > 1 else {"start": True})
            tier = scene["stage_order"]
        elif name in realms:
            entry, tier = realms[name], None
        else:
            continue
        group = [name] + sorted(v for v, base in variants.items() if base == name and v in scenes)
        env_expansions = sorted({scenes[s]["expansion"] for s in group if scenes[s]["expansion"]})
        environments[name] = {
            "key": f"env:{name}",
            "item": f"Environment: {env_display(name)}",
            "scenes": group,
            "tier": tier,
            # The base scene's expansion gates the item; variants from other DLCs simply stay locked without it.
            "expansion": scene["expansion"],
            "variant_expansions": env_expansions,
            "entry": {k: v for k, v in entry.items() if k not in ("tags", "items")},
            "items": sorted(entry.get("items", [])),
            "tags": sorted(entry.get("tags", [])),
        }
    for name in realms:
        if name not in environments:
            raise BuildError(f"Realm {name} from the overrides is not in the dump")
    for name, data in alternate.items():
        if name not in environments:
            raise BuildError(f"Alternate path stage {name} is not in the dump")
    known_scenes = set(environments) | set(variants)
    for scene in dump["scenes"]:
        if scene["scene_type"] in ("Stage", "Intermission", "TimedIntermission") and scene["name"] not in known_scenes \
                and scene["name"] not in ungated and not scene["name"].startswith("it"):
            report.append(f"note: scene {scene['name']} ({scene['display_name']}) is ungated and unused")

    def require_scene(scene, context):
        base = variants.get(scene, scene)
        if base not in environments:
            raise BuildError(f"{context}: unknown or ungated scene {scene}")
        return base

    # ---------------- unlockables -> items ----------------
    unlockables = {u["name"]: u for u in dump["unlockables"]}
    items = []
    managed = {a["unlockable"] for a in dump["achievements"] if a["unlockable"]}
    for unlock_name in sorted(managed):
        unlock = unlockables[unlock_name]
        links = unlock.get("links", [])
        if not links:
            raise BuildError(f"Unlockable {unlock_name} has no link to what it unlocks")
        link = links[0]
        kind = link["kind"]
        survivor = None
        if kind == "survivor":
            survivor = survivors.get(link["survivor"])
            if survivor is None:
                continue  # hidden survivor
            name = f"Survivor: {survivor['display']}"
        elif kind in ("skill", "skin"):
            body_link = next((l for l in links if l.get("body") in survivor_by_body), None)
            if body_link is None:
                report.append(f"note: {unlock_name} belongs to no playable survivor; skipped")
                continue
            survivor = survivor_by_body[body_link["body"]]
            label = "Skill" if kind == "skill" else "Skin"
            name = f"{label}: {survivor['display']} - {clean(body_link['display_name'], fixes)}"
        elif kind in ("item", "equipment"):
            names = []
            for l in links:
                if l["kind"] in ("item", "equipment") and l["display_name"] not in names:
                    names.append(clean(l["display_name"], fixes))
            name = "Unlock: " + (names[0] if len(names) == 1 else ", ".join(names[:-1]) + " & " + names[-1])
        elif kind == "artifact":
            name = "Artifact: " + re.sub(r"^Artifact of (the )?", "", clean(link["display_name"], fixes))
        else:
            raise BuildError(f"Unknown unlock kind {kind} for {unlock_name}")
        expansion_set = {unlock["expansion"]} | ({survivor["expansion"]} if survivor else set())
        key = f"unlock:{unlock_name}"
        items.append({
            "key": key,
            "name": name,
            "id": assign_id(registry["items"], key, ITEM_BLOCKS[kind]),
            "kind": kind,
            "payload": key,
            "survivor": survivor["name"] if survivor else None,
            "expansions": sorted(e for e in expansion_set if e),
        })

    for env in environments.values():
        items.append({
            "key": env["key"],
            "name": env["item"],
            "id": assign_id(registry["items"], env["key"], ITEM_BLOCKS["environment"]),
            "kind": "environment",
            "payload": "env:" + ",".join(env["scenes"]),
            "survivor": None,
            "expansions": [env["expansion"]] if env["expansion"] else [],
        })
    items.append({
        "key": "filler:LunarCoins", "name": "Lunar Coins",
        "id": assign_id(registry["items"], "filler:LunarCoins", ITEM_BLOCKS["filler"]),
        "kind": "filler", "payload": "coins:5", "survivor": None, "expansions": [],
    })
    item_by_unlockable = {i["key"][len("unlock:"):]: i for i in items if i["key"].startswith("unlock:")}
    for env in environments.values():
        for unlock in env["items"]:
            if unlock not in item_by_unlockable:
                raise BuildError(f"Environment {env['key']}: {unlock} is not an Archipelago item")

    # ---------------- endings ----------------
    ending_defs = {e["name"] for e in dump["endings"]}
    endings = []
    for ending_id, data in ov["endings"].items():
        if data["ending"] not in ending_defs:
            raise BuildError(f"Ending {data['ending']} is not in the dump")
        scene = require_scene(data["scene"], f"ending {ending_id}")
        endings.append({"id": ending_id, "ending": data["ending"], "scene": scene,
                        "expansion": environments[scene]["expansion"], "tags": sorted(data.get("tags", []))})
    ending_ids = {e["id"] for e in endings}

    valid_events = {f"Reached Stage {n}" for n in range(2, 6)} | {"Can Loop", "Any Ending"} | \
                   {f"Ending: {e}" for e in ending_ids}

    def validate_rules(rules, context):
        for scene in rules.get("scenes", []):
            require_scene(scene, context)
        rules["scenes"] = sorted({variants.get(s, s) for s in rules.get("scenes", [])})
        for event in rules.get("events", []):
            if event not in valid_events:
                raise BuildError(f"{context}: unknown event {event}")
        for unlock in rules.get("items", []):
            if unlock not in item_by_unlockable:
                raise BuildError(f"{context}: {unlock} is not an Archipelago item")
        if rules.get("survivor") and rules["survivor"] not in survivors:
            raise BuildError(f"{context}: unknown survivor {rules['survivor']}")

    # ---------------- challenge locations ----------------
    locations = []
    achievement_overrides = ov.get("achievements", {})
    unknown_overrides = set(achievement_overrides) - {a["identifier"] for a in dump["achievements"]}
    if unknown_overrides:
        raise BuildError(f"Overrides for unknown achievements: {sorted(unknown_overrides)}")
    achievements = {a["identifier"]: a for a in dump["achievements"]}
    for ach in sorted(dump["achievements"], key=lambda a: a["identifier"]):
        ident = ach["identifier"]
        reward_item = item_by_unlockable.get(ach["unlockable"])
        if reward_item is None:
            report.append(f"note: challenge {ident} rewards {ach['unlockable']}, which is not an item; skipped")
            continue
        rules = {}
        base_class = snapshot.get(ident, {}).get("tracker_base_class", "")
        merge_rule(rules, ov.get("base_class_rules", {}).get(base_class))
        for suffix, layer in ov.get("suffix_rules", {}).items():
            if ident.endswith(suffix):
                merge_rule(rules, layer)
        merge_rule(rules, achievement_overrides.get(ident))

        # Survivor: from the reward (skills/skins) or from a survivor-unlock prerequisite.
        survivor = reward_item["survivor"] if reward_item["kind"] in ("skill", "skin") else None
        prerequisite = achievements.get(ach["prerequisite"] or "")
        if survivor is None and prerequisite and prerequisite["unlockable"] in survivor_by_unlockable:
            survivor = survivor_by_unlockable[prerequisite["unlockable"]]["name"]
        if survivor and "survivor" not in rules:
            rules["survivor"] = survivor
        validate_rules(rules, f"challenge {ident}")

        category = {"survivor": "survivor_unlocks", "skill": "skills", "skin": "skins",
                    "artifact": "artifacts"}.get(reward_item["kind"], "general")
        expansion_set = set(reward_item["expansions"])
        if rules.get("survivor"):
            exp = survivors[rules["survivor"]]["expansion"]
            if exp:
                expansion_set.add(exp)
        key = f"ach:{ident}"
        locations.append({
            "key": key,
            "name": clean(ach["name"], fixes),
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["challenge"]),
            "kind": "challenge",
            "category": category,
            "expansions": sorted(expansion_set),
            "rules": {k: rules[k] for k in RULE_KEYS if rules.get(k)},
            "tags": sorted(rules.get("tags", [])),
        })

    # ---------------- boss locations ----------------
    champion_bodies = {b["name"] for b in dump["bodies"] if b["is_champion"]}
    body_expansion = {b["name"]: b["expansion"] for b in dump["bodies"]}
    covered = set(ov.get("ignored_bodies", []))
    boss_bodies = {}
    for boss_id, data in ov["bosses"].items():
        for body in data["bodies"]:
            if body not in champion_bodies:
                raise BuildError(f"Boss {boss_id}: {body} is not a champion body in the dump")
            boss_bodies[body] = boss_id
            covered.add(body)
        rules = {k: data[k] for k in ("scenes", "events") if k in data}
        validate_rules(rules, f"boss {boss_id}")
        expansion_set = {body_expansion[b] for b in data["bodies"] if body_expansion[b]}
        key = f"boss:{boss_id}"
        locations.append({
            "key": key,
            "name": f"Defeat {data['name']}",
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["boss"]),
            "kind": "boss",
            "category": "bosses",
            "expansions": sorted(expansion_set),
            "rules": {k: rules[k] for k in RULE_KEYS if rules.get(k)},
            "tags": sorted(data.get("tags", [])),
        })
    uncovered = sorted(champion_bodies - covered)
    if uncovered:
        raise BuildError(f"Champion bodies neither counted nor ignored: {uncovered}")

    # ---------------- survivor wins ----------------
    for survivor in survivors.values():
        key = f"win:{survivor['name']}"
        locations.append({
            "key": key,
            "name": f"Win as {survivor['display']}",
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["win"]),
            "kind": "win",
            "category": "wins",
            "expansions": [survivor["expansion"]] if survivor["expansion"] else [],
            "rules": {"survivor": survivor["name"]},
            "tags": [],
        })

    # ---------------- uniqueness ----------------
    for label, entries in (("item", items), ("location", locations)):
        seen = {}
        for entry in entries:
            if entry["name"] in seen:
                raise BuildError(f"Duplicate {label} name {entry['name']!r}: {seen[entry['name']]} and {entry['key']}")
            seen[entry["name"]] = entry["key"]

    catalog = {
        "version": CATALOG_VERSION,
        "game_build": dump["meta"]["game_build"],
        "expansions": expansions,
        "survivors": sorted(survivors.values(), key=lambda s: s["name"]),
        "environments": sorted(environments.values(), key=lambda e: e["key"]),
        "endings": endings,
        "boss_bodies": dict(sorted(boss_bodies.items())),
        "items": sorted(items, key=lambda i: i["id"]),
        "locations": sorted(locations, key=lambda l: l["id"]),
    }
    return catalog, registry, report


def main():
    check = "--check" in sys.argv
    dump, snapshot, overrides, registry = load_inputs()
    try:
        catalog, registry, report = build(dump, snapshot, overrides, registry)
    except BuildError as error:
        print(f"ERROR: {error}")
        return 1
    catalog_text = json.dumps(catalog, indent=1, ensure_ascii=False) + "\n"
    registry_text = json.dumps(registry, indent=1, sort_keys=True) + "\n"
    for line in report:
        print(line)
    if check:
        stale = [p for p, text in ((CATALOG, catalog_text), (REGISTRY, registry_text))
                 if not p.exists() or p.read_text(encoding="utf-8") != text]
        if stale:
            print("Out of date: " + ", ".join(str(p.relative_to(ROOT)) for p in stale))
            return 1
        print("Catalog is up to date.")
        return 0
    CATALOG.write_text(catalog_text, encoding="utf-8")
    REGISTRY.write_text(registry_text, encoding="utf-8")
    kinds = {}
    for item in catalog["items"]:
        kinds[item["kind"]] = kinds.get(item["kind"], 0) + 1
    location_kinds = {}
    for location in catalog["locations"]:
        location_kinds[location["kind"]] = location_kinds.get(location["kind"], 0) + 1
    print(f"Wrote {CATALOG.relative_to(ROOT)}: items {kinds}, locations {location_kinds}, "
          f"{len(catalog['environments'])} environments, {len(catalog['endings'])} endings")
    return 0


if __name__ == "__main__":
    sys.exit(main())
