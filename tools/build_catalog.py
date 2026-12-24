"""
Builds the apworld catalog from the game dump, the hand-curated overrides and the logic file.

    <Archipelago venv python> tools/build_catalog.py [--check]

Inputs:  data/dump/game_dump.json, data/logic_overrides.yaml, data/logic.txt,
         data/id_registry.json (append-only; created if missing)
Outputs: apworld/ror2_challenges/catalog.json, data/id_registry.json

--check builds everything in memory and fails if the outputs on disk are out of date.
"""
import json
import re
import sys
from pathlib import Path

import yaml  # available in the Archipelago venv

sys.path.insert(0, str(Path(__file__).resolve().parent))
import logic_file  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
DUMP = ROOT / "data" / "dump" / "game_dump.json"
OVERRIDES = ROOT / "data" / "logic_overrides.yaml"
REGISTRY = ROOT / "data" / "id_registry.json"
CATALOG = ROOT / "apworld" / "ror2_challenges" / "catalog.json"
LOGIC = ROOT / "data" / "logic.txt"

CATALOG_VERSION = "m15-6"

# Readability blocks for new IDs. Existing IDs never change.
ITEM_BLOCKS = {"survivor": 1000, "skill": 1100, "skin": 1500, "item": 2000, "equipment": 2000,
               "artifact": 2300, "environment": 2400, "filler": 2900, "interactable": 3000, "default_skill": 3200,
               "trap": 3400}
LOCATION_BLOCKS = {"challenge": 10000, "boss": 11000, "win": 11200, "kill": 12000, "custom": 12500, "visit": 13000,
                   "use": 13500, "skill": 14000, "elite": 14300, "stage_complete": 14400,
                   "ending": 14500, "newt_altar": 14600, "artifact_code": 14700, "newt_shop": 14800}
BLOCK_SIZE = {1000: 100, 1100: 400, 1500: 500, 2000: 300, 2300: 100, 2400: 500, 2900: 100, 3000: 200, 3200: 200, 3400: 100,
              10000: 1000, 11000: 200, 11200: 800, 12000: 500, 12500: 500, 13000: 500, 13500: 500, 14000: 300, 14300: 100, 14400: 100,
              14500: 100, 14600: 100, 14700: 100, 14800: 100}

# Content classes whose Elites hold the elite kills' EliteDefs, and the DLC each belongs to.
ELITE_CONTENT = {"RoR2Content": None, "DLC1Content": "DLC1", "DLC2Content": "DLC2", "DLC3Content": "DLC3",
                 "DLC4Content": "DLC4"}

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

# Default skill challenge trackers the client implements (client Challenges/SkillTrackers.cs): type ->
# allowed fields, plus the allowed stats and events.
SKILL_TRACKER_FIELDS = {
    "kills": {"count", "scope", "window", "boss", "elite", "affix", "monsters", "attackers", "min_distance",
              "max_distance", "height_above", "flying", "self_airborne", "burning", "stunned", "backstab", "crit",
              "dot", "dot_types", "weak_point", "one_hit", "minions_only", "below_health", "sprinting",
              "distinct_types"},
    "boss": {"within", "min_distance", "below_health", "after_equipment"},
    "state": {"stat", "value", "item", "bodies"},
    "event": {"event", "count", "value", "seconds", "distance", "from", "bodies"},
    "interactions": {"count", "tokens", "distinct"},
}
SKILL_TRACKER_STATS = {"attack_speed", "shield_share", "barrier_share", "items", "item", "void_items", "scrap_tiers",
                       "lunar_equipment_pair", "drones_of", "burn_stacks", "debuffs_on_enemy", "enemies_stunned",
                       "drone_tier"}
SKILL_TRACKER_EVENTS = {"fall_survive", "no_damage_after_loop", "chance_streak", "stage_no_turret", "teleporter_still",
                        "teleporter_allies", "teleporter_no_kills", "healing_total", "poison_boss", "blight_total",
                        "heal_recover", "win_no_healing_items", "stages_no_pickups", "revives", "above_health_time",
                        "trial_complete", "stage_no_damage", "teleporter_damage", "lifted_by_transport",
                        "distinct_equipment", "teleporter_in_zone", "weak_point_finish"}


class BuildError(Exception):
    pass


def validate_skill_tracker(tracker, context):
    kind = tracker.get("type")
    if kind not in SKILL_TRACKER_FIELDS:
        raise BuildError(f"{context}: unknown tracker type {kind!r}")
    unknown = set(tracker) - SKILL_TRACKER_FIELDS[kind] - {"type"}
    if unknown:
        raise BuildError(f"{context}: tracker type {kind} has no field(s) {sorted(unknown)}")
    if kind == "state" and tracker.get("stat") not in SKILL_TRACKER_STATS:
        raise BuildError(f"{context}: unknown stat {tracker.get('stat')!r}")
    if kind == "event" and tracker.get("event") not in SKILL_TRACKER_EVENTS:
        raise BuildError(f"{context}: unknown event {tracker.get('event')!r}")
    if tracker.get("scope", "run") not in ("run", "stage", "teleporter"):
        raise BuildError(f"{context}: unknown scope {tracker['scope']!r}")


def load_inputs():
    dump = json.loads(DUMP.read_text(encoding="utf-8"))
    overrides = yaml.safe_load(OVERRIDES.read_text(encoding="utf-8"))
    registry = json.loads(REGISTRY.read_text(encoding="utf-8")) if REGISTRY.exists() else \
        {"items": dict(M2_REGISTRY["items"]), "locations": dict(M2_REGISTRY["locations"])}
    return dump, overrides, registry


def clean(text, fixes):
    for bad, good in fixes.items():
        text = text.replace(bad, good)
    return text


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


def build(dump, ov, registry):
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
    survivor_skill_slots = {s["name"]: s.get("skill_slots", []) for s in dump["survivors"]}
    survivor_by_body = {s["body"]: s for s in survivors.values()}
    survivor_by_unlockable = {s["unlockable"]: s for s in survivors.values() if s["unlockable"]}

    # ---------------- environments ----------------
    scenes = {s["name"]: s for s in dump["scenes"]}
    variants = ov.get("scene_variants", {})
    ungated = set(ov.get("ungated_scenes", []))
    floating = set(ov.get("floating_stages", []))
    realms = ov.get("realms", [])
    environments = {}

    env_names = ov.get("environment_names", {})

    def env_display(scene_name):
        if scene_name in env_names:
            return env_names[scene_name]
        name = clean(scenes[scene_name]["display_name"], fixes)
        return re.sub(r"^Hidden Realm: ", "", name)

    for scene in dump["scenes"]:
        name = scene["name"]
        if name in variants or name in ungated or name.startswith("it"):
            continue
        is_ordered = scene["scene_type"] == "Stage" and 1 <= scene["stage_order"] <= 5
        if is_ordered:
            tier = scene["stage_order"]
        elif name in realms:
            tier = None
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
            "scene_expansions": {s: scenes[s]["expansion"] for s in group},
            # Takes the tier after the stage you came from (Conduit Canyon); no fixed way onward in logic.
            "floating": name in floating,
            # Normal-path stages that stage-tier shuffle may move (alternate paths stay put).
            "shufflable": is_ordered and name not in ov.get("fixed_tier_stages", []),
        }
    for name in realms:
        if name not in environments:
            raise BuildError(f"Realm {name} from the overrides is not in the dump")
    for name in floating:
        if name not in environments:
            raise BuildError(f"Floating stage {name} is not in the dump")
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

    # Survivors that start unlocked: items only in random-starter seeds (payload handled by the mod).
    for survivor in survivors.values():
        if survivor["unlockable"]:
            continue
        key = f"survivor:{survivor['name']}"
        items.append({
            "key": key,
            "name": f"Survivor: {survivor['display']}",
            "id": assign_id(registry["items"], key, ITEM_BLOCKS["survivor"]),
            "kind": "survivor",
            "payload": key,
            "survivor": survivor["name"],
            "expansions": [survivor["expansion"]] if survivor["expansion"] else [],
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
    # Filler gifts (M12): items, gold, experience or a drone, given in a run.
    for ident, data in (ov.get("gifts") or {}).items():
        key = f"gift:{ident}"
        items.append({
            "key": key, "name": data["name"],
            "id": assign_id(registry["items"], key, ITEM_BLOCKS["filler"]),
            "kind": "filler", "payload": key, "survivor": None, "expansions": [],
        })
    # Traps (M10b): one item per trap kind.
    for ident, data in (ov.get("traps") or {}).items():
        key = f"trap:{ident}"
        items.append({
            "key": key, "name": data["name"],
            "id": assign_id(registry["items"], key, ITEM_BLOCKS["trap"]),
            "kind": "trap", "payload": key, "survivor": None,
            "expansions": [data["expansion"]] if data.get("expansion") else [],
        })
    item_by_unlockable = {i["key"][len("unlock:"):]: i for i in items if i["key"].startswith("unlock:")}

    # ---------------- endings ----------------
    ending_defs = {e["name"] for e in dump["endings"]}
    endings = []
    for ending_id, data in ov["endings"].items():
        if data["ending"] not in ending_defs:
            raise BuildError(f"Ending {data['ending']} is not in the dump")
        scene = require_scene(data["scene"], f"ending {ending_id}")
        endings.append({"id": ending_id, "ending": data["ending"], "name": data["name"], "scene": scene,
                        "expansion": environments[scene]["expansion"]})

    # ---------------- kill locations (monsters and bosses) ----------------
    locations = []
    bodies = {b["name"]: b for b in dump["bodies"]}
    spawn_cfg = ov.get("spawn_data", {})
    tables = {t["name"]: t for t in dump["spawn_tables"]}
    excluded_monsters = set(ov.get("excluded_monsters", []))
    special = {**{k: dict(v, category="special_monsters") for k, v in ov.get("special_monsters", {}).items()},
               **{k: dict(v, category="special_bosses") for k, v in ov.get("special_bosses", {}).items()}}
    special_bodies = {body: sid for sid, data in special.items() for body in data["bodies"]}
    for body, sid in special_bodies.items():
        if body not in bodies:
            raise BuildError(f"Special kill {sid}: body {body} is not in the dump")

    def pool_scene(pool):
        parts = pool["key"].split("/")
        folder = parts[-2]
        if folder in spawn_cfg.get("ignored_pool_folders", []) or any(
                folder.startswith(p) for p in spawn_cfg.get("ignored_pool_folder_prefixes", [])):
            return None
        scene = spawn_cfg.get("pool_name_scenes", {}).get(pool["name"]) or \
            spawn_cfg.get("pool_scene_aliases", {}).get(folder, folder)
        base = variants.get(scene, scene)
        if base not in environments:
            report.append(f"note: monster pool {pool['key']} maps to no environment; ignored")
            return None
        # A variant (e.g. Viscous Falls for Verdant Falls) shares its base's item but needs its own DLC.
        variant_expansion = scenes[scene]["expansion"] if scene != base and scene in scenes else None
        return base, variant_expansion

    # Every monster body in a stage's spawn pool becomes (part of) a kill check. Where each one spawns
    # is in data/logic.txt.
    pool_bodies = set()
    for pool in dump["spawn_pools"]:
        if "Monsters" not in pool["name"] or pool_scene(pool) is None:
            continue
        for category in pool["categories"]:
            if category["name"] not in spawn_cfg.get("pool_categories", ["Standard", ""]):
                continue
            for entry in category["always"] + category["if_conditions_met"] + category["if_no_conditions_met"]:
                table = tables.get(entry["table"])
                if table is None:
                    raise BuildError(f"Pool {pool['name']} references unknown spawn table {entry['table']}")
                for card_category in table["categories"]:
                    if card_category["name"] in spawn_cfg.get("ignored_card_categories", []):
                        continue
                    for card in card_category["cards"]:
                        if card["body"] and card["body"] not in excluded_monsters:
                            pool_bodies.add(card["body"])

    def minimal(spawns):
        """Keep, per scene and conditions, only the spawn with the fewest stage completions needed."""
        best = {}
        for s in spawns:
            key = (s["scene"], tuple(s["requires"]), str(s["unless"]))
            if key not in best or s["min_stage"] < best[key]["min_stage"]:
                best[key] = s
        return sorted(best.values(), key=lambda s: (s["scene"], s["min_stage"], s["requires"], str(s["unless"])))

    # Group generated monsters: by logbook entry, else by display name (joining a logged body of that name).
    def log_id(log):
        return re.sub(r"\.0$", "", re.sub(r"^Logs?\.", "", log))

    groups = {}
    unlogged = []
    for body in sorted(pool_bodies):
        if body in special_bodies:
            continue
        info = bodies.get(body)
        if info is None:
            raise BuildError(f"Spawn tables reference unknown body {body}")
        if info["log"]:
            groups.setdefault(log_id(info["log"]), []).append(body)
        else:
            unlogged.append(body)
    for body in unlogged:
        display = bodies[body]["display_name"]
        target = next((gid for gid, members in groups.items() if bodies[members[0]]["display_name"] == display), None)
        groups.setdefault(target or body, []).append(body)
    for body, gid in ov.get("extra_kill_bodies", {}).items():
        if gid not in groups or body not in bodies:
            raise BuildError(f"extra_kill_bodies: unknown monster {gid} or body {body}")
        groups[gid].append(body)

    kill_bodies = {}

    def add_kill(kill_id, name, category, member_bodies, expansion_list):
        key = f"kill:{kill_id}"
        for body in member_bodies:
            kill_bodies[body] = key
        locations.append({
            "key": key,
            "name": f"Defeat {name}",
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["kill"]),
            "kind": "kill",
            "category": category,
            "expansions": sorted(e for e in expansion_list if e),
            "tags": [],
        })

    monster_names = ov.get("monster_names", {})
    for gid, members in sorted(groups.items()):
        champion = any(bodies[b]["is_champion"] for b in members)
        name = monster_names.get(gid) or clean(bodies[members[0]]["display_name"], fixes)
        if name.endswith("_NAME"):
            raise BuildError(f"Monster {gid} has no display name; add it to monster_names or excluded_monsters")
        add_kill(gid, name, "normal_bosses" if champion else "normal_monsters", members, [])

    for sid, data in special.items():
        expansion_list = data.get("expansions") or {bodies[b]["expansion"] for b in data["bodies"]}
        add_kill(sid, data["name"], data["category"], data["bodies"], expansion_list)

    champion_bodies = {b["name"] for b in dump["bodies"] if b["is_champion"]}
    uncovered = sorted(champion_bodies - set(kill_bodies) - set(ov.get("ignored_bodies", [])) - excluded_monsters)
    if uncovered:
        raise BuildError(f"Champion bodies neither counted nor ignored: {uncovered}")

    # ---------------- challenge locations ----------------
    achievements = {a["identifier"]: a for a in dump["achievements"]}
    for ach in sorted(dump["achievements"], key=lambda a: a["identifier"]):
        ident = ach["identifier"]
        reward_item = item_by_unlockable.get(ach["unlockable"])
        if reward_item is None:
            report.append(f"note: challenge {ident} rewards {ach['unlockable']}, which is not an item; skipped")
            continue
        # Survivor (for the expansions): from the reward (skills/skins) or a survivor-unlock prerequisite.
        survivor = reward_item["survivor"] if reward_item["kind"] in ("skill", "skin") else None
        prerequisite = achievements.get(ach["prerequisite"] or "")
        if survivor is None and prerequisite and prerequisite["unlockable"] in survivor_by_unlockable:
            survivor = survivor_by_unlockable[prerequisite["unlockable"]]["name"]

        category = {"survivor": "survivor_unlocks", "skill": "skills", "skin": "skins",
                    "artifact": "artifacts"}.get(reward_item["kind"], "general")
        expansion_set = set(reward_item["expansions"])
        if survivor and survivors[survivor]["expansion"]:
            expansion_set.add(survivors[survivor]["expansion"])
        key = f"ach:{ident}"
        locations.append({
            "key": key,
            "name": clean(ach["name"], fixes),
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["challenge"]),
            "kind": "challenge",
            "category": category,
            "expansions": sorted(expansion_set),
            "tags": [],
        })

    # ---------------- default skills (M9) ----------------
    custom_challenges = {}
    # Every skill you'd get for free becomes an item; each needs a challenge (a location).
    skill_cfg = ov.get("default_skills", {}) or {}
    skill_challenge_defs = dict(ov.get("skill_challenges", {}) or {})
    default_skills = {}
    used_challenges = set()
    for sname, survivor in sorted(survivors.items()):
        configured = skill_cfg.get("groups", {}).get(sname, {})
        family_group = {fam: group for group, fams in configured.items() for fam in fams}
        groups = {}
        for slot in survivor_skill_slots.get(sname, []):
            family = slot["family"]
            if family in skill_cfg.get("never_locked", []):
                continue
            group = family_group.get(family) or (slot["slot"] if slot["slot"] in ("primary", "secondary", "utility", "special") else None)
            if group is None:
                continue
            groups.setdefault(group, []).append(slot)
        entries = []
        for group, slots in groups.items():
            first = slots[0]
            names = [clean(v["name"] or v["skill"], fixes) for v in first["variants"]]
            for other in slots[1:]:
                if [clean(v["name"] or v["skill"], fixes) for v in other["variants"]] != names:
                    raise BuildError(f"Default skills: {sname} group {group} families have different variants")
            start = {"primary": "primary", "secondary": "locked", "utility": "locked", "special": "locked"}.get(
                group, skill_cfg.get("start", {}).get(group, "none"))
            skill_variants = []
            for index, (variant, vname) in enumerate(zip(first["variants"], names)):
                entry = {"name": vname, "index": index}
                if variant["unlockable"]:
                    unlock_item = item_by_unlockable.get(variant["unlockable"])
                    if unlock_item is None:
                        raise BuildError(f"Default skills: {sname} {vname} unlockable {variant['unlockable']} is not an item")
                    entry["item"] = unlock_item["name"]
                else:
                    key = f"defskill:{sname}:{vname}"
                    name = f"Skill: {survivor['display']} - {vname}"
                    items.append({
                        "key": key, "name": name,
                        "id": assign_id(registry["items"], key, ITEM_BLOCKS["default_skill"]),
                        "kind": "default_skill", "payload": key, "survivor": sname,
                        "expansions": [survivor["expansion"]] if survivor["expansion"] else [],
                    })
                    entry["item"] = name
                    entry["key"] = key
                    # Its challenge; a single-option primary is always given at the start instead.
                    ckey = f"{sname}:{vname}"
                    data = skill_challenge_defs.get(ckey)
                    if data is None:
                        if group == "primary" and len(first["variants"]) == 1:
                            skill_variants.append(entry)
                            continue
                        raise BuildError(f"Default skills: no challenge for {ckey}")
                    used_challenges.add(ckey)
                    validate_skill_tracker(data["tracker"], f"skill challenge {ckey}")
                    lkey = f"skillch:{ckey}"
                    # Named like the game's survivor challenges ("Commando: Line Them Up").
                    cname = f"{survivor['display']}: {data['name']}"
                    locations.append({
                        "key": lkey, "name": cname,
                        "id": assign_id(registry["locations"], lkey, LOCATION_BLOCKS["skill"]),
                        "kind": "challenge", "category": "default_skills",
                        "expansions": [survivor["expansion"]] if survivor["expansion"] else [],
                        "tags": ["custom"],
                    })
                    custom_challenges[lkey] = {"name": cname, "description": data["description"],
                                               "theme": sname, "survivor": sname, **data["tracker"]}
                skill_variants.append(entry)
            entries.append({"group": group, "families": [sl["family"] for sl in slots], "start": start,
                            "default_index": first["default_index"], "variants": skill_variants})
        if entries:
            default_skills[sname] = entries
    unused = sorted(set(skill_challenge_defs) - used_challenges)
    if unused:
        raise BuildError(f"Skill challenges for skills that aren't free: {unused}")

    # ---------------- custom challenges ----------------
    tracker_types = {"run_kills", "kill_burst", "fast_boss", "run_interactions", "drones_at_once", "damage_prevented"}
    for ident, data in (ov.get("custom_challenges") or {}).items():
        theme = survivors.get(data["theme"])
        if theme is None:
            raise BuildError(f"Custom challenge {ident}: unknown theme survivor {data['theme']}")
        tracker = dict(data["tracker"])
        if tracker.get("type") not in tracker_types:
            raise BuildError(f"Custom challenge {ident}: unknown tracker type {tracker.get('type')}")
        key = f"custom:{ident}"
        locations.append({
            "key": key,
            "name": data["name"],
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["custom"]),
            "kind": "challenge",
            "category": "survivor_unlocks",
            "expansions": [theme["expansion"]] if theme["expansion"] else [],
            "tags": ["custom"],
        })
        custom_challenges[key] = {"name": data["name"], "description": data["description"], "theme": theme["name"], **tracker}

    # ---------------- monster shuffle (M15) ----------------
    # Per environment with a stage tier: its pools (the environment's, its loop-only variant's or None), and
    # which kills their cards are, bosses ("Champions") and other monsters apart.
    monster_lists = {}
    for pool in dump["spawn_pools"]:
        mapped = pool_scene(pool) if "Monsters" in pool["name"] else None
        if mapped is None or environments[mapped[0]]["tier"] is None:
            continue
        entry = monster_lists.setdefault(mapped[0], {"pool": None, "loop_pool": None, "loop_expansion": None,
                                                     "bosses": set(), "monsters": set()})
        if pool["name"] not in spawn_cfg["unused_monster_pools"]:
            slot = "loop_pool" if pool["name"] in spawn_cfg["loop_monster_pools"] else "pool"
            if entry[slot]:
                raise BuildError(f"Monster shuffle: {mapped[0]} has two pools, {entry[slot]} and {pool['key']}")
            entry[slot] = pool["key"]
            if slot == "loop_pool":
                entry["loop_expansion"] = mapped[1]
        for category in pool["categories"]:
            if category["name"] not in spawn_cfg.get("pool_categories", ["Standard", ""]):
                continue
            for table in category["always"] + category["if_conditions_met"] + category["if_no_conditions_met"]:
                for card_category in tables[table["table"]]["categories"]:
                    kind = "bosses" if card_category["name"] == "Champions" else "monsters"
                    entry[kind] |= {kill_bodies[card["body"]] for card in card_category["cards"] if card["body"] in kill_bodies}
    for base, env in environments.items():
        if env["tier"] is not None and not monster_lists.get(base, {}).get("pool"):
            raise BuildError(f"Monster shuffle: {base} has no monster pool")
        both = monster_lists.get(base, {"bosses": set(), "monsters": set()})
        if both["bosses"] & both["monsters"]:
            raise BuildError(f"Monster shuffle: {both['bosses'] & both['monsters']} is a boss and a monster on {base}")
    monster_lists = {base: {**entry, "bosses": sorted(entry["bosses"]), "monsters": sorted(entry["monsters"])}
                     for base, entry in sorted(monster_lists.items())}

    # ---------------- interactables (M6) ----------------
    # Where each director spawn card can appear, from the interactable pools (like monster spawns).
    spawns_by_card = {}
    for pool in dump["spawn_pools"]:
        if "Interactables" not in pool["name"]:
            continue
        mapped = pool_scene(pool)
        if mapped is None:
            continue
        scene, variant_expansion = mapped
        for category in pool["categories"]:
            conditional_sets = [sorted(e.get("required_expansions", [])) for e in category["if_conditions_met"]]
            entries = [(e, [], []) for e in category["always"]] + \
                      [(e, sorted(e.get("required_expansions", [])), []) for e in category["if_conditions_met"]] + \
                      [(e, [], conditional_sets) for e in category["if_no_conditions_met"]]
            for entry, requires, unless in entries:
                for card_category in tables[entry["table"]]["categories"]:
                    for card in card_category["cards"]:
                        name = card["spawn_card"]
                        if not name or not name.startswith("isc"):
                            continue
                        record = {"scene": scene, "min_stage": card["min_stage_completions"],
                                  "requires": sorted(set(requires) | ({variant_expansion} if variant_expansion else set())),
                                  "unless": unless}
                        if record not in spawns_by_card.setdefault(name, []):
                            spawns_by_card[name].append(record)

    dumped_cards = {i["spawn_card"] for i in dump.get("interactables", [])}
    interactables = {}
    for kind, data in (ov.get("interactables") or {}).items():
        for card in data.get("spawn_cards", []):
            if card not in dumped_cards:
                raise BuildError(f"Interactable {kind}: spawn card {card} is not in the dump")
        spawns = minimal([s for card in data.get("spawn_cards", []) for s in spawns_by_card.get(card, [])])
        # Expansion: given, else common to every pool it spawns from. (A kind that is always available,
        # the normal Chest, has a location but no item.)
        expansion = data.get("expansion")
        if not expansion and spawns:
            common = set.intersection(*(set(s["requires"]) | ({environments[s["scene"]]["expansion"]} - {None})
                                        for s in spawns))
            expansion = sorted(common)[0] if len(common) == 1 else None
        item_key = f"interactable:{kind}"
        if not data.get("always"):
            items.append({
                "key": item_key, "name": f"Interactable: {data['name']}",
                "id": assign_id(registry["items"], item_key, ITEM_BLOCKS["interactable"]),
                "kind": "interactable", "payload": item_key, "survivor": None,
                "expansions": [expansion] if expansion else [],
            })
        location_key = f"use:{kind}"
        location_name = f"{data['verb']} a {data['name']}" if kind == "VoidSeed" else f"{data['verb']} {data['name']}"
        locations.append({
            "key": location_key, "name": location_name,
            "id": assign_id(registry["locations"], location_key, LOCATION_BLOCKS["use"]),
            "kind": "use", "category": "interactables",
            "expansions": [expansion] if expansion else [],
            "tags": [],
        })
        interactables[kind] = {
            "name": data["name"], "item": None if data.get("always") else f"Interactable: {data['name']}",
            "location": location_key, "always": bool(data.get("always")),
            "tokens": data.get("tokens", []), "prefabs": data.get("prefabs", []),
            "components": data.get("components", []),
            "spawn_cards": data.get("spawn_cards", []), "expansion": expansion,
        }

    # ---------------- elite kills ----------------
    elites = {}
    for ident, data in (ov.get("elites") or {}).items():
        dlcs = set()
        for ref in data["defs"]:
            content, _, field = ref.partition(".")
            if content not in ELITE_CONTENT or not field:
                raise BuildError(f"Elite {ident}: {ref} is not <content class>.<field> of {sorted(ELITE_CONTENT)}")
            if ELITE_CONTENT[content]:
                dlcs.add(ELITE_CONTENT[content])
        if len(dlcs) > 1:
            raise BuildError(f"Elite {ident} mixes DLCs {sorted(dlcs)}")
        elites[ident] = data["defs"]
        key = f"elite:{ident}"
        article = "an" if data["name"][0] in "AEIOU" else "a"
        locations.append({
            "key": key, "name": f"Defeat {article} {data['name']} Elite",
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["elite"]),
            "kind": "elite", "category": "elites",
            "expansions": sorted(dlcs), "tags": [],
        })

    # ---------------- final bosses (boss-hunt goal) ----------------
    final_bosses = []
    for sid in ov.get("final_bosses", []):
        if sid not in ov.get("special_bosses", {}):
            raise BuildError(f"Final boss {sid} is not a special boss")
        data = ov["special_bosses"][sid]
        final_bosses.append({"id": sid, "name": data["name"], "kill": f"kill:{sid}"})

    # ---------------- endings ----------------
    # "Ending: <name>"; its logic is the ending's own block (logic_file.py).
    for ending in endings:
        key = f"ending:{ending['ending']}"
        locations.append({
            "key": key, "name": f"Ending: {ending['name']}",
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["ending"]),
            "kind": "ending", "category": "endings", "ending": ending["id"],
            "expansions": [ending["expansion"]] if ending["expansion"] else [], "tags": [],
        })

    # ---------------- checks per environment: first visits, stages completed, Newt Altars ----------------
    # One check per environment (any of its scenes counts). With split variants, each variant scene has its
    # own; the base scene keeps the environment's. The always_split ones (the Winnowings) only have the
    # per-scene checks, in every seed. Which environments: environment_checks in the overrides (stages with a
    # teleporter all checked in game, 2026-12-22).
    env_checks = ov["environment_checks"]
    completes = {require_scene(s, "complete_without_teleporter") for s in env_checks["complete_without_teleporter"]}
    no_altar = {require_scene(s, "no_newt_altar") for s in env_checks["no_newt_altar"]}
    always_split = {require_scene(s, "always_split") for s in env_checks["always_split"]}
    if set(env_names) != always_split:
        raise BuildError("an environment named differently from its base scene must be in always_split")
    for kind, prefix, category, name_format in (("visit", "visit", "visits", "Visit {}"),
                                                ("stage_complete", "complete", "stages", "Stage Complete: {}"),
                                                ("newt_altar", "newt", "newt_altars", "Newt Altar: {}")):
        for base, env in sorted(environments.items()):
            if kind == "stage_complete" and env["tier"] is None and base not in completes:
                continue
            if kind == "newt_altar" and (env["tier"] is None or base in no_altar):
                continue
            env_name = env["item"][len("Environment: "):]
            if base not in always_split:
                key = f"{prefix}:env:{base}"
                locations.append({
                    "key": key, "name": name_format.format(env_name),
                    "id": assign_id(registry["locations"], key, LOCATION_BLOCKS[kind]),
                    "kind": kind, "category": category,
                    "expansions": [env["expansion"]] if env["expansion"] else [],
                    "tags": [], "visit_base": base, "visit_scenes": env["scenes"],
                })
            base_display = re.sub(r"^Hidden Realm: ", "", clean(scenes[base]["display_name"], fixes))
            seen = {base_display: 1}
            for scene in env["scenes"]:
                if scene == base and base not in always_split:
                    continue
                display = re.sub(r"^Hidden Realm: ", "", clean(scenes[scene]["display_name"], fixes))
                if scene != base:
                    seen[display] = seen.get(display, 0) + 1
                    if seen[display] > 1:
                        display = f"{display} ({seen[display]})"
                key = f"{prefix}:scene:{scene}"
                expansion = scenes[scene]["expansion"]
                locations.append({
                    "key": key, "name": name_format.format(display),
                    "id": assign_id(registry["locations"], key, LOCATION_BLOCKS[kind]),
                    "kind": kind, "category": category,
                    "expansions": sorted({e for e in (env["expansion"], expansion) if e}),
                    "tags": [] if base in always_split else ["split"], "visit_base": base, "visit_scenes": [scene],
                })

    # ---------------- artifact codes ----------------
    # One check per code tablet; a broken one's halves are one check, named after both environments.
    scene_base = {scene: base for base, env in environments.items() for scene in env["scenes"]}
    artifact_codes = {}
    for ident, data in ov["artifact_codes"].items():
        code_scenes = data["scenes"]
        if any(s not in scene_base for s in code_scenes):
            raise BuildError(f"artifact_codes: {ident} names an unknown scene")
        bases = list(dict.fromkeys(scene_base[s] for s in code_scenes))
        key = f"code:{ident}"
        locations.append({
            "key": key,
            "name": "Artifact Code: " + " and ".join(environments[b]["item"][len("Environment: "):] for b in bases),
            "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["artifact_code"]),
            "kind": "artifact_code", "category": "artifact_codes",
            "expansions": sorted({environments[b]["expansion"] for b in bases if environments[b]["expansion"]}),
            "tags": [],
        })
        artifact_codes[key] = {"scenes": code_scenes, "halves": bool(data.get("halves"))}
    original_codes = {name: code.replace(" ", "") for name, code in ov["artifact_original_codes"].items()}
    if any(not re.fullmatch("[CTDS]{9}", code) for code in original_codes.values()):
        raise BuildError("artifact_original_codes: nine of C, T, D, S each")

    # ---------------- Newt Shop ----------------
    newt_shop = {}
    for scene, data in ov["newt_shop"].items():
        if scene not in scene_base or data["price"] not in ("lunar_coins", "hexes", "key_item"):
            raise BuildError(f"newt_shop: {scene}: unknown scene or price")
        env = environments[scene_base[scene]]
        place = re.sub(r"^Hidden Realm: ", "", clean(scenes[scene]["display_name"], fixes))
        for stand in range(1, data["stands"] + 1):
            key = f"shop:{scene}:{stand}"
            locations.append({
                "key": key,
                "name": f"Newt Shop: {place}" + (f" {stand}" if data["stands"] > 1 else ""),
                "id": assign_id(registry["locations"], key, LOCATION_BLOCKS["newt_shop"]),
                "kind": "newt_shop", "category": "newt_shop",
                "expansions": sorted({e for e in (env["expansion"], scenes[scene]["expansion"]) if e}),
                "tags": [],
            })
            newt_shop[key] = {"scene": scene, "stand": stand, "price": data["price"], "cost": data["cost"]}
    known_items = {i["name"] for i in dump["items"]}
    if set(ov["key_items"]) - known_items:
        raise BuildError(f"key_items: unknown {set(ov['key_items']) - known_items}")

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
            "tags": [],
        })

    # ---------------- music (M10a) ----------------
    music_cfg = ov.get("music", {}) or {}
    tracks = {t["name"]: t for t in dump.get("music_tracks", [])}

    def track_kind(name):
        states = tracks[name]["states"] if name in tracks else []
        if "Music_system / Bossfight" in states:
            return "boss"
        if "Music_system / Gameplay" in states or "Music_system / SecretLevel" in states:
            return "stage"
        return None

    def track_title(name):
        comment = (tracks.get(name, {}).get("comment") or "").split("\n")[0]
        title = comment.split(" / ")[0].strip()
        return title or name

    whole = set(music_cfg.get("whole_scenes", []))
    fixed_boss = set(music_cfg.get("fixed_boss_scenes", []))
    shared = music_cfg.get("shared_variants", {})
    excluded_tracks = set(music_cfg.get("excluded_tracks", []))
    music_slots = []
    track_expansions = {}  # track -> expansions of the scenes using it (None = base game)
    for env in environments.values():
        for scene_name in env["scenes"]:
            scene = scenes[scene_name]
            expansion = env["scene_expansions"][scene_name]
            for kind, field in (("stage", "main_track"), ("boss", "boss_track")):
                track = scene.get(field)
                if track and track != "muNone":
                    track_expansions.setdefault(track, set()).add(expansion)
                if scene_name in whole or scene_name in shared or not track or track == "muNone":
                    continue
                if kind == "boss" and scene_name in fixed_boss:
                    continue
                if track_kind(track) != kind:
                    raise BuildError(f"Music: {scene_name}'s {kind} track {track} isn't {kind} music")
                group = [scene_name] + sorted(v for v, base in shared.items() if base == scene_name)
                music_slots.append({"id": f"{kind}:{scene_name}", "kind": kind, "scenes": group, "track": track,
                                    "name": clean(scene["display_name"], fixes).replace("Hidden Realm: ", ""),
                                    "expansion": expansion})
    # Scenes that share a display name (Bulwark's Ambry's variants) get their scene name added.
    for kind in ("stage", "boss"):
        names = [slot["name"] for slot in music_slots if slot["kind"] == kind]
        for slot in music_slots:
            if slot["kind"] == kind and names.count(slot["name"]) > 1:
                slot["name"] = f"{slot['name']} ({slot['scenes'][0]})"
    for ident, data in (music_cfg.get("extra_boss_slots") or {}).items():
        if track_kind(data["track"]) != "boss":
            raise BuildError(f"Music: extra boss slot {ident} track {data['track']} isn't boss music")
        track_expansions.setdefault(data["track"], set()).add(data.get("expansion"))
        music_slots.append({"id": f"boss:{ident}", "kind": "boss", "scenes": [], "track": data["track"], "name": data["name"],
                            "expansion": data.get("expansion"), "except_scenes": data.get("except_scenes", [])})
    # Tracks kept in place (whole scenes, special fights) are never picked elsewhere either.
    kept = {scenes[s][f] for s in whole for f in ("main_track", "boss_track") if scenes[s].get(f)}
    kept |= {scenes[s]["boss_track"] for s in fixed_boss if scenes[s].get("boss_track")}
    kept -= {slot["track"] for slot in music_slots}  # a kept scene may use an ordinary track too
    soundtrack = {"stage": [], "boss": []}
    for name in sorted(track_expansions):
        kind = track_kind(name)
        if kind and name not in excluded_tracks and name not in kept and name != "muNone":
            # A track used by base-game scenes needs no DLC; otherwise the first DLC that uses it.
            used_in = track_expansions[name]
            soundtrack[kind].append({"track": name, "title": track_title(name),
                                     "expansion": None if None in used_in else sorted(used_in)[0]})
    music = {"slots": music_slots, "soundtrack": soundtrack,
             "titles": {name: track_title(name) for name in tracks}}

    # ---------------- item randomization (M13) ----------------
    # Every randomized item or equipment belongs to one Archipelago item ("pool"): the unlock item
    # that already covers it, or a new one (key pool:<first member>) that only item_randomization adds.
    pool_ov = ov.get("item_randomization") or {}
    tier_category = pool_ov.get("tiers", {})
    pool_excluded = set(pool_ov.get("excluded", []))
    pool_things = {}  # game name -> {category, expansion, display, kind}
    for item in dump.get("items", []):
        category = tier_category.get(item["tier"])
        if (category is None or item["hidden"] or not item["in_drop_lists"] or "Scrap" in item["tags"]
                or item["name"] in pool_excluded):
            continue
        pool_things[item["name"]] = {"category": category, "expansion": item["expansion"],
                                     "display": clean(item["display_name"], fixes), "kind": "item",
                                     "unlockable": item["unlockable"]}
    for equipment in dump.get("equipment", []):
        if not equipment["can_drop"] or equipment["is_elite"] or equipment["name"] in pool_excluded:
            continue
        pool_things[equipment["name"]] = {"category": "lunar_equipment" if equipment["is_lunar"] else "equipment",
                                          "expansion": equipment["expansion"],
                                          "display": clean(equipment["display_name"], fixes), "kind": "equipment",
                                          "unlockable": equipment["unlockable"]}
    if not pool_things:
        raise BuildError("The game dump has no items or equipment (dump format 5 or newer is needed).")
    pool_groups = []
    grouped = set()
    for group in pool_ov.get("groups", []):
        for member in group:
            if member not in pool_things:
                raise BuildError(f"item_randomization group member {member} is not a randomized item")
            if member in grouped:
                raise BuildError(f"item_randomization: {member} is in two groups")
            grouped.add(member)
        pool_groups.append(list(group))
    for name, thing in pool_things.items():
        if name in grouped:
            continue
        if thing["category"] == "void":
            raise BuildError(f"item_randomization: void item {name} needs a group with the item it corrupts")
        pool_groups.append([name])
    # Unlockable -> the game items/equipment it unlocks.
    unlock_members = {}
    for unlock in dump["unlockables"]:
        names = [l.get("item") or l.get("equipment") for l in unlock.get("links", []) if l["kind"] in ("item", "equipment")]
        if names:
            unlock_members[unlock["name"]] = set(names)
    items_by_key = {i["key"]: i for i in items}
    for group in pool_groups:
        base = group[0]
        category = pool_things[base]["category"]
        if category == "void":
            raise BuildError(f"item_randomization group {group} must start with the non-void item")
        pool = {"category": category,
                "members": [{"name": m, "expansion": pool_things[m]["expansion"]} for m in group],
                "void_pair": any(pool_things[m]["category"] == "void" for m in group)}
        unlock = next((u for u, names in unlock_members.items() if names & set(group) and f"unlock:{u}" in items_by_key
                       and items_by_key[f"unlock:{u}"]["kind"] in ("item", "equipment")), None)
        if unlock is not None:
            if not unlock_members[unlock] <= set(group):
                raise BuildError(f"item_randomization group {group} splits the unlock {unlock}")
            items_by_key[f"unlock:{unlock}"]["pool"] = pool
            continue
        shown = [pool_things[m]["display"] for m in group if pool_things[m]["category"] != "void"]
        key = f"pool:{base}"
        # Unlocked with a survivor in the game (Beads of Fealty with Mercenary): without item
        # randomization, logic asks for that survivor instead.
        vanilla = next((survivor_by_unlockable[pool_things[m]["unlockable"]]["name"] for m in group
                        if pool_things[m]["unlockable"] in survivor_by_unlockable), None)
        extra = {"vanilla_survivor": vanilla} if vanilla else {}
        items.append({
            "key": key,
            "name": "Unlock: " + (shown[0] if len(shown) == 1 else ", ".join(shown[:-1]) + " & " + shown[-1]),
            "id": assign_id(registry["items"], key, ITEM_BLOCKS[pool_things[base]["kind"]]),
            "kind": pool_things[base]["kind"],
            "payload": key,
            "survivor": None,
            "expansions": [pool_things[base]["expansion"]] if pool_things[base]["expansion"] else [],
            "pool": pool,
            "rando_only": True,
            **extra,
        })
    unpooled = [i["name"] for i in items if i["kind"] in ("item", "equipment") and "pool" not in i]
    if unpooled:
        report.append(f"note: item unlocks outside item randomization: {', '.join(unpooled)}")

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
        "kill_bodies": dict(sorted(kill_bodies.items())),
        "elites": elites,
        "custom_challenges": custom_challenges,
        "default_skills": default_skills,
        "music": music,
        "final_bosses": final_bosses,
        "interactables": interactables,
        "monster_lists": monster_lists,
        "monster_challenges": spawn_cfg["monster_challenges"],
        "artifact_codes": {"tablets": artifact_codes, "originals": original_codes,
                           "generators": [require_scene(s, "code_generators") for s in ov["code_generators"]]},
        "newt_shop": {"stands": newt_shop, "key_items": ov["key_items"]},
        "items": sorted(items, key=lambda i: i["id"]),
        "locations": sorted(locations, key=lambda l: l["id"]),
    }
    # ---------------- logic (M11): data/logic.txt is the source of truth ----------------
    logic, by_difficulty, file_tags, problems = logic_file.compile_difficulties(catalog, LOGIC.read_text(encoding="utf-8"))
    if problems:
        raise BuildError("data/logic.txt has problems:\n  " + "\n  ".join(problems))
    catalog["logic"] = logic
    catalog["logic_difficulty"] = by_difficulty
    for blocks in (logic, *by_difficulty.values()):
        for key, block in blocks.get("locations", {}).items():
            for spawn in (block["spawns"] or []) if key.startswith("kill:") else []:
                lists = monster_lists.get(spawn[1]) if spawn[0] == "place" else None
                if lists and key not in lists["bosses"] + lists["monsters"]:
                    raise BuildError(f"data/logic.txt: {key} isn't one of {spawn[1]}'s own spawns, so the monster shuffle can't "
                                     'move it. Name the monster that brings it ("Kill: ...") or mark the line (fixed).')
    for key, needs in spawn_cfg["monster_challenges"].items():
        unknown = {key, needs["monster"]} - set(logic["locations"]) | set(needs["environments"]) - set(monster_lists)
        if unknown:
            raise BuildError(f"monster_challenges: unknown {unknown}")
    automatic = {"custom", "split"}
    for location in catalog["locations"]:
        location["tags"] = sorted(set(file_tags["locations"][location["key"]]) | (set(location["tags"]) & automatic))
    for env in catalog["environments"]:
        env["tags"] = sorted(file_tags["environments"][env["scenes"][0]])
    for ending in catalog["endings"]:
        ending["tags"] = sorted(file_tags["endings"][ending["id"]])
    return catalog, registry, report


def main():
    check = "--check" in sys.argv
    dump, overrides, registry = load_inputs()
    try:
        catalog, registry, report = build(dump, overrides, registry)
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
