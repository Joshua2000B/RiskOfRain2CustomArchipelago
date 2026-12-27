"""
Evaluates the compiled logic of data/logic.txt (catalog["logic"]; node shapes in tools/logic_file.py).

Two passes over the same trees:
- possible(node): whether the requirement can ever be met in this seed (its DLCs, environments and
  survivors exist). Decides which environments and locations are in the seed.
- rule(node): a CollectionState check for access rules.

The logic_difficulty option picks the trees: the normal ones with the chosen level's differences
(catalog["logic_difficulty"]) on top.

An environment being reachable is its "Reached: <environment>" event; "Stage N" is the "Reached Stage N"
event of the hub after the tier-N environments. An item term is free when the seed doesn't randomize
that item (no environment shuffle, no interactable shuffle, default survivors in vanilla mode, ...).

The first stage: with the default skill lock, normal logic expects a secondary skill before a stage is completed
(stage_needs_secondary). A location's rule then has two ways to be met, because the environments' events don't
say who got there:
- first=True: on tier-1 environments only, without completing them. Anything further is never met;
- first=False: anywhere, but a "survivor" term also asks for one of that survivor's secondaries.
"""
from collections.abc import Callable
from typing import TYPE_CHECKING, Any

from BaseClasses import CollectionState

if TYPE_CHECKING:
    from .world import RoR2ChallengesWorld

Rule = Callable[[CollectionState], bool]


def always(state: CollectionState) -> bool:
    return True


def never(state: CollectionState) -> bool:
    return False


def env_event(env: dict[str, Any]) -> str:
    return "Reached: " + env["item"][len("Environment: "):]


class Logic:
    def __init__(self, world: "RoR2ChallengesWorld", catalog: dict[str, Any]):
        self.world = world
        self.catalog = catalog
        level = world.options.logic_difficulty.current_key
        changes = catalog["logic_difficulty"].get(level, {})
        self.logic = {section: {**entries, **changes.get(section, {})} for section, entries in catalog["logic"].items()}
        self.items = {item["name"]: item for item in catalog["items"]}
        self.locations = {location["key"]: location for location in catalog["locations"]}
        # Interactable item -> its "Use" location (the item is in the pool only when that location is).
        self.use_locations = {data["item"]: f"use:{kind}" for kind, data in catalog["interactables"].items()
                              if data.get("item") and f"use:{kind}" in self.locations}
        self.env_scenes: set[str] = set()  # environments of this seed (set by the world)
        self._possible: dict[str, bool] = {}
        self._rules: dict[tuple[str, int | None, int | None, bool], Rule] = {}
        # Survivor -> the skills that fill their secondary slot.
        self.secondaries = {survivor: [variant["item"] for group in groups if group["group"] == "secondary"
                                       for variant in group["variants"] if self.item_exists(variant["item"])]
                            for survivor, groups in catalog["default_skills"].items()}
        self._complete: Rule | None = None
        self.stage_needs_secondary = bool(world.options.default_skill_lock) and level == "normal"

    # ------------------------------------------------------------------ items

    def item_randomized(self, name: str) -> bool:
        """Whether an item is something this seed hands out (so logic must wait for it)."""
        world, item = self.world, self.items[name]
        kind = item["kind"]
        if kind == "environment":
            return bool(world.options.environment_shuffle)
        if kind == "interactable":
            return world.interactable_shuffle
        if kind == "survivor":
            return item["survivor"] in world.survivors and \
                (world.random_starter or world.survivors[item["survivor"]]["unlockable"] is not None)
        if kind == "default_skill":
            return world.default_skills
        if item.get("rando_only"):
            return world.item_randomization
        return True

    def vanilla(self, node: list[Any]) -> list[Any]:
        """
        An item term for an item the game unlocks with a survivor (Beads of Fealty with Mercenary):
        without item randomization it stands for having that survivor (not for playing them, so without the
        secondary skill that takes). Other nodes are returned as they are.
        """
        if node[0] == "item":
            survivor = self.items[node[1]].get("vanilla_survivor")
            if survivor and not self.item_randomized(node[1]):
                return ["survivor", survivor, "unlocked"]
        return node

    def needs_secondary(self, node: list[Any]) -> bool:
        """Whether a "survivor" node also asks for a secondary skill past the first stage."""
        return self.stage_needs_secondary and len(node) == 2

    def survivors_past_first_stage(self) -> list[Any]:
        """What Complete a Stage stands for: any survivor of the seed, with a secondary skill."""
        return ["or", *(["survivor", name] for name in sorted(self.world.survivors))]

    def way_in(self, scene: str) -> list[Any]:
        """How an environment is entered, without its item: past the first stage, a stage has to be completed first."""
        node = self.logic["environments"][scene]
        return node if self.world.tiers[scene] == 1 or not self.stage_needs_secondary else ["and", ["complete"], node]

    def plays_survivor(self, key: str) -> bool:
        """Whether a location (or one it refers to) has a term about the survivor you play."""
        def search(node: list[Any], seen: set[str]) -> bool:
            node = self.vanilla(node)
            if node[0] == "survivor":
                return len(node) == 2
            if node[0] == "place":
                return False
            if node[0] == "loc":
                if node[1] in seen:
                    return False
                seen.add(node[1])
                block = self.logic["locations"][node[1]]
                return any(search(child, seen) for child in (block["requires"], *(block["spawns"] or [])))
            return any(search(child, seen) for child in node[1:] if isinstance(child, list))
        return search(["loc", key], set())

    def item_exists(self, name: str) -> bool:
        item = self.items[name]
        return self.world.expansions_enabled(item["expansions"]) and \
            (not item["survivor"] or item["survivor"] in self.world.survivors)

    # ------------------------------------------------------------------ possible at all

    def place_viable(self, node: list[Any]) -> bool:
        _, scene, _, requires, unless = node
        enabled = self.world.enabled_expansions
        return scene in self.env_scenes and all(dlc in enabled for dlc in requires) \
            and not any(all(dlc in enabled for dlc in group) for group in unless)

    def possible(self, node: list[Any], envs: set[str] | None = None) -> bool:
        """Whether node can be met at all. envs: the environments assumed to exist (default: the seed's)."""
        envs = self.env_scenes if envs is None else envs
        node = self.vanilla(node)
        kind = node[0]
        if kind in ("true", "stage", "loop", "prev_tier", "complete"):
            return True
        if kind == "and":
            return all(self.possible(child, envs) for child in node[1:])
        if kind == "or":
            return any(self.possible(child, envs) for child in node[1:])
        if kind == "count":
            return sum(self.possible(child, envs) for child in node[2:]) >= node[1]
        if kind == "item":
            if not self.item_exists(node[1]):
                return False
            # With interactable shuffle, an Interactable item exists only if its "Use" check is in the seed.
            use = self.use_locations.get(node[1]) if self.world.interactable_shuffle else None
            return use is None or self.location_possible(use)
        if kind == "survivor":
            return node[1] in self.world.survivors
        if kind == "env":
            return node[1] in envs
        if kind == "place":
            return self.place_viable(node) if envs is self.env_scenes else node[1] in envs
        if kind == "loc":
            return self.location_possible(node[1])
        if kind == "tier":
            return self.possible(node[3], envs)
        if kind == "run":
            return self.possible(node[1], envs)
        if kind == "ending":
            return node[1] in self.world.endings and self.possible(self.logic["endings"][node[1]], envs)
        if kind in ("any_ending", "accepted_ending"):
            return bool(self.world.endings)
        if kind == "void_camp":
            return self.world.interactable_shuffle and "DLC1" in self.world.enabled_expansions
        if kind == "option":
            return self.option_holds(node)
        raise ValueError(f"unknown logic node {node!r}")

    def location_possible(self, key: str) -> bool:
        if key not in self._possible:
            location = self.locations[key]
            block = self.logic["locations"][key]
            # A "Use" block needs its own Interactable item: assume possible while it is worked out.
            self._possible[key] = True
            self._possible[key] = self.world.expansions_enabled(location["expansions"]) \
                and self.possible(block["requires"]) \
                and (block["spawns"] is None or any(self.possible(s) for s in block["spawns"]))
        return self._possible[key]

    def environments_possible(self, candidates: dict[str, Any]) -> set[str]:
        """
        The candidate environments whose way in exists, dropping ones that need a dropped one. Locations
        an entry refers to (Use Access Node, ...) depend on the environments too, so their cached answers
        are recomputed each round.
        """
        envs = set(candidates)
        changed = True
        while changed:
            changed = False
            self.env_scenes = set(envs)
            self._possible.clear()
            for scene in sorted(envs):
                if not self.possible(self.logic["environments"][scene]):
                    envs.discard(scene)
                    changed = True
        self.env_scenes = set(envs)
        self._possible.clear()
        return envs

    # ------------------------------------------------------------------ monster shuffle

    def move_monsters(self, sources: dict[str, dict[str, str]]) -> None:
        """
        Rewrites the spawns of the kill locations for the monster shuffle. sources: "bosses" and/or "monsters" ->
        environment -> the environment whose list it has in this seed. A spawn keeps its conditions (DLCs, stages
        cleared), and what isn't one of an environment's own spawns stays where it is.
        """
        lists = self.catalog["monster_lists"]
        homes = {kind: {source: scene for scene, source in entries.items()} for kind, entries in sources.items()}
        locations = self.logic["locations"]
        moved: dict[str, list[Any]] = {}
        for key, block in locations.items():
            if not key.startswith("kill:") or not block["spawns"]:
                continue
            spawns = []
            for spawn in block["spawns"]:
                entry = lists.get(spawn[1]) if spawn[0] == "place" else None
                home = homes.get("bosses" if key in entry["bosses"] else "monsters") if entry else None
                if home is None:
                    spawns.append(spawn)
                elif spawn[1] in home:
                    spawns.append(["place", home[spawn[1]], *spawn[2:]])
            if spawns != block["spawns"]:
                moved[key] = spawns
        # The challenges that need a monster on an environment of their own.
        needs = {key: {"requires": locations[key]["requires"], "spawns": [
                     s for s in moved[need["monster"]] if s[0] in ("place", "env") and s[1] in need["environments"]]}
                 for key, need in self.catalog["monster_challenges"].items() if need["monster"] in moved}
        self.logic["locations"] = {**locations, **{key: {**locations[key], "spawns": spawns} for key, spawns in moved.items()}, **needs}
        self._possible.clear()
        self._rules.clear()

    # ------------------------------------------------------------------ access rules

    def rule(self, node: list[Any], scene: str | None = None, first: bool = False) -> Rule:
        """
        An access rule for node. scene: the environment whose entry this is (for prev_tier). first: only what
        can be done on a tier-1 environment without completing it (see the top of this file).
        """
        world, player = self.world, self.world.player
        node = self.vanilla(node)
        kind = node[0]
        if kind == "true":
            return always
        if kind == "and":
            parts = [self.rule(child, scene, first) for child in node[1:] if self.possible(child)]
            if len(parts) < len(node) - 1:
                return never
            return parts[0] if len(parts) == 1 else (lambda state: all(part(state) for part in parts))
        if kind == "or":
            parts = [self.rule(child, scene, first) for child in node[1:] if self.possible(child)]
            if not parts:
                return never
            return parts[0] if len(parts) == 1 else (lambda state: any(part(state) for part in parts))
        if kind == "count":
            needed = node[1]
            parts = [self.rule(child, scene, first) for child in node[2:] if self.possible(child)]
            if len(parts) < needed:
                return never
            return lambda state: sum(1 for part in parts if part(state)) >= needed
        if kind == "item":
            name = node[1]
            if not self.item_exists(name):
                return never
            if not self.item_randomized(name):
                return always
            return lambda state: state.has(name, player)
        if kind == "survivor":
            name = node[1]
            if name not in world.survivors:
                return never
            if first or not self.needs_secondary(node):
                return lambda state: world.can_play(state, name)
            secondary = self.rule(["or", *(["item", skill] for skill in self.secondaries[name])])
            return lambda state: world.can_play(state, name) and secondary(state)
        if kind == "complete":
            if not self.stage_needs_secondary:
                return always
            if first:
                return never
            if self._complete is None:
                self._complete = self.rule(self.survivors_past_first_stage())
            return self._complete
        if kind == "env":
            if node[1] not in self.env_scenes or (first and world.tiers[node[1]] != 1):
                return never
            event = env_event(world.environments[node[1]])
            return lambda state: state.has(event, player)
        if kind == "stage":
            if node[1] <= 0:
                return always
            if first and node[1] > 1:
                return never
            event = f"Reached Stage {node[1]}"
            return lambda state: state.has(event, player)
        if kind == "prev_tier":
            tier = world.tiers.get(scene) if scene else None
            if not tier or tier <= 1:
                return always
            event = f"Reached Stage {tier - 1}"
            return lambda state: state.has(event, player)
        if first and kind in ("loop", "ending", "any_ending", "accepted_ending", "void_camp"):
            return never
        if kind == "loop":
            return lambda state: state.has("Can Loop", player)
        if kind == "place":
            return never if first and not self.first_stage_place(node) else self.place_rule(node)
        if kind == "loc":
            return self.block_rule(node[1], first=first)
        if kind == "run":
            return self.rule(node[1], scene, first)
        if kind == "tier":
            low, high, inner = node[1], node[2], node[3]
            if inner[0] == "env":
                tier = world.tiers.get(inner[1])
                return self.rule(inner, first=first) if tier is not None and low <= tier <= high else never
            return self.block_rule(inner[1], low, high, first)
        if kind == "ending":
            if node[1] not in world.endings:
                return never
            event = f"Ending: {node[1]}"
            return lambda state: state.has(event, player)
        if kind == "any_ending":
            events = [f"Ending: {e}" for e in world.endings]
            return lambda state: state.has_any(events, player)
        if kind == "accepted_ending":
            events = [f"Ending: {e}" for e in world.accepted_endings]
            return lambda state: state.has_any(events, player)
        if kind == "void_camp":
            if not self.possible(node):
                return never
            seed = world.interactable_item("VoidSeed")
            return lambda state: state.has(seed, player)
        if kind == "option":
            return always if self.option_holds(node) else never
        raise ValueError(f"unknown logic node {node!r}")

    def first_stage_place(self, node: list[Any]) -> bool:
        """Whether a spawn place counts without completing a stage: on tier 1, with no stages cleared."""
        return self.world.tiers.get(node[1]) == 1 and node[2] <= 0

    def place_rule(self, node: list[Any]) -> Rule:
        if not self.place_viable(node):
            return never
        world, player = self.world, self.world.player
        scene, min_stage = node[1], node[2]
        event = env_event(world.environments[scene])
        tier = world.tiers[scene]
        # The first visit to a tier-N environment has N-1 stages cleared. The client's stage counter only
        # goes up along the normal path and never down, so it reaches N-1 once a tier-N environment can be
        # stood on, and every environment you come back to (after an early loop-back) keeps that count.
        # 5 or more only after looping. Hidden realms (no tier) get the count of the stage before them.
        if tier and min_stage <= tier - 1:
            return lambda state: state.has(event, player)
        stage_event = f"Reached Stage {min_stage + 1}" if min_stage <= 4 else "Can Loop"
        if min_stage <= 0:
            return lambda state: state.has(event, player)
        return lambda state: state.has(event, player) and state.has(stage_event, player)

    def location_rule(self, key: str) -> Rule:
        """A location's access rule: its block, on the first stage or further on (see the top of this file)."""
        rule = self.block_rule(key)
        if not self.stage_needs_secondary or not self.plays_survivor(key):
            return rule
        first = self.block_rule(key, first=True)
        return lambda state: first(state) or rule(state)

    def block_rule(self, key: str, low: int | None = None, high: int | None = None, first: bool = False) -> Rule:
        """A location's whole block: requires AND one of its spawns (only places of seed tier low..high)."""
        cache_key = (key, low, high, first)
        if cache_key in self._rules:
            return self._rules[cache_key]
        block = self.logic["locations"][key]
        requires = self.rule(block["requires"], first=first)
        if block["spawns"] is None:
            spawn_rule = always if low is None else never
        else:
            spawns = block["spawns"]
            if low is not None:
                spawns = [s for s in spawns if s[0] == "place" and self.world.tiers.get(s[1]) is not None
                          and low <= self.world.tiers[s[1]] <= high]
            parts = [self.rule(s, first=first) for s in spawns if self.possible(s)]
            spawn_rule = never if not parts else parts[0] if len(parts) == 1 else \
                (lambda state, parts=parts: any(part(state) for part in parts))
        rule = lambda state: requires(state) and spawn_rule(state)  # noqa: E731
        self._rules[cache_key] = rule
        return rule

    # ------------------------------------------------------------------ items logic needs

    def free(self, node: list[Any]) -> bool:
        """Whether node holds from the start of this seed without any items (not counting events)."""
        node = self.vanilla(node)
        kind = node[0]
        if kind == "survivor":
            survivor = self.world.survivors.get(node[1])
            return survivor is not None and survivor["unlockable"] is None and not self.world.random_starter \
                and not self.needs_secondary(node)
        if kind == "complete":
            return not self.stage_needs_secondary
        if kind == "true":
            return True
        if kind == "item":
            return self.item_exists(node[1]) and not self.item_randomized(node[1])
        if kind == "and":
            return all(self.free(child) for child in node[1:])
        if kind == "or":
            return any(self.free(child) for child in node[1:])
        if kind == "count":
            return sum(self.free(child) for child in node[2:]) >= node[1]
        if kind == "run":
            return self.free(node[1])
        if kind == "option":
            return self.option_holds(node)
        return False

    def option_holds(self, node: list[Any]) -> bool:
        """["option", name, value]: whether the seed's option has that value (as a bool)."""
        return bool(getattr(self.world.options, node[1]).value) == node[2]

    def referenced_items(self, node: list[Any], seen: set[str] | None = None) -> set[str]:
        """Every item a node can need, following location references. A choice that is already met
        for free (a default skill without the default skill lock) needs none of its other options."""
        seen = set() if seen is None else seen
        node = self.vanilla(node)
        kind = node[0]
        if kind == "item":
            return {node[1]}
        if kind in ("or", "count") and self.free(node):
            return set()
        if kind == "survivor":
            return set(self.secondaries[node[1]]) if self.needs_secondary(node) and node[1] in self.world.survivors else set()
        if kind == "complete":
            return self.referenced_items(self.survivors_past_first_stage(), seen) if self.stage_needs_secondary else set()
        if kind in ("and", "or"):
            children = node[1:]
        elif kind == "count":
            children = node[2:]
        elif kind == "tier":
            children = [node[3]]
        elif kind == "run":
            children = [node[1]]
        elif kind == "loc":
            if node[1] in seen:
                return set()
            seen.add(node[1])
            block = self.logic["locations"][node[1]]
            children = [block["requires"], *(block["spawns"] or [])]
        elif kind == "ending":
            children = [self.logic["endings"][node[1]]]
        else:
            return set()
        result: set[str] = set()
        for child in children:
            result |= self.referenced_items(child, seen)
        return result

    # ------------------------------------------------------------------ in-game tracker

    def tracker_data(self, keys: list[str], drone_cards: dict[str, str]) -> dict[str, Any]:
        """
        This seed's logic for the client's tracker (slot data "tracker"), simplified: items the seed
        doesn't randomize are true, what can't happen is false, DLC conditions are resolved. Node shapes:
        ["true"], ["false"], ["and", ...], ["or", ...], ["count", n, ...], ["item", id],
        ["survivor", body, item id or 0], ["env", scene], ["place", scene, min stages cleared],
        ["stage", n], ["loop"], ["run", node], ["loc", key] (in "refs"), ["ending", id] (in "endings").
        "locations" holds each location's whole block (requires and one of its spawns), "refs" the same for
        the locations they refer to; "environments" each environment's way in, its Environment item
        included. A location with a survivor term has two forms joined by "or" when completing a stage takes a
        secondary skill (see the top of this file); "refs" then has "first:<key>" for the first-stage form and
        "complete" for Complete a Stage. "tiers" is each environment's tier in this seed (none for hidden
        realms); "floating" the ones that don't lead on to the next tier (Conduit Canyon, ...); "drones" buying
        each broken drone, by its spawn card.
        """
        refs: dict[str, Any] = {}
        endings: dict[str, Any] = {}
        pending: list[tuple[str, bool]] = []

        def block(key: str, first: bool = False) -> list[Any]:
            entry = self.logic["locations"][key]
            spawns = entry["spawns"]
            spawn_node = ["true"] if spawns is None else ["or", *spawns]
            return simplify(["and", export(entry["requires"], first=first), export(spawn_node, first=first)])

        def location(key: str) -> list[Any]:
            if not self.stage_needs_secondary or not self.plays_survivor(key):
                return block(key)
            return simplify(["or", block(key, first=True), block(key)])

        def export(node: list[Any], scene: str | None = None, first: bool = False) -> list[Any]:
            node = self.vanilla(node)
            kind = node[0]
            if kind == "true":
                return ["true"]
            if kind in ("and", "or"):
                return simplify([kind, *(export(child, scene, first) for child in node[1:])])
            if kind == "count":
                return simplify(["count", node[1], *(export(child, scene, first) for child in node[2:])])
            if kind == "item":
                if not self.item_exists(node[1]):
                    return ["false"]
                return ["item", self.items[node[1]]["id"]] if self.item_randomized(node[1]) else ["true"]
            if kind == "survivor":
                survivor = self.world.survivors.get(node[1])
                if survivor is None:
                    return ["false"]
                free = survivor["unlockable"] is None and not self.world.random_starter
                item = next(i for i in self.items.values() if i["kind"] == "survivor" and i["survivor"] == node[1])
                playing = ["survivor", survivor["body"], 0 if free else item["id"]]
                if first or not self.needs_secondary(node):
                    return playing
                return simplify(["and", playing, export(["or", *(["item", skill] for skill in self.secondaries[node[1]])])])
            if kind == "complete":
                if not self.stage_needs_secondary:
                    return ["true"]
                if first:
                    return ["false"]
                if "complete" not in refs:
                    refs["complete"] = None
                    refs["complete"] = export(self.survivors_past_first_stage())
                return ["loc", "complete"]
            if first and (kind in ("loop", "ending", "any_ending", "accepted_ending", "void_camp")
                          or (kind == "env" and self.world.tiers.get(node[1]) != 1)
                          or (kind == "place" and not self.first_stage_place(node))
                          or (kind == "stage" and node[1] > 1)):
                return ["false"]
            if kind == "env":
                return ["env", node[1]] if node[1] in self.env_scenes else ["false"]
            if kind == "place":
                return ["place", node[1], node[2]] if self.place_viable(node) else ["false"]
            if kind == "stage":
                return ["stage", node[1]] if node[1] > 0 else ["true"]
            if kind == "prev_tier":
                tier = self.world.tiers.get(scene) if scene else None
                return ["stage", tier - 1] if tier and tier > 1 else ["true"]
            if kind == "loop":
                return ["loop"]
            if kind == "run":
                inner = export(node[1], scene, first)
                return inner if inner in (["true"], ["false"]) else ["run", inner]
            if kind == "loc":
                if not self.location_possible(node[1]):
                    return ["false"]
                ref = f"first:{node[1]}" if first else node[1]
                if ref not in refs:
                    refs[ref] = None
                    pending.append((node[1], first))
                return ["loc", ref]
            if kind == "tier":
                low, high, inner = node[1], node[2], node[3]
                if inner[0] == "env":
                    tier = self.world.tiers.get(inner[1])
                    return export(inner, first=first) if tier is not None and low <= tier <= high else ["false"]
                entry = self.logic["locations"][inner[1]]
                spawns = [s for s in entry["spawns"] or [] if s[0] == "place"
                          and self.world.tiers.get(s[1]) is not None and low <= self.world.tiers[s[1]] <= high]
                return simplify(["and", export(entry["requires"], first=first), export(["or", *spawns], first=first)])
            if kind == "ending":
                return export_ending(node[1])
            if kind == "any_ending":
                return simplify(["or", *(export_ending(e) for e in self.world.endings)])
            if kind == "accepted_ending":
                return simplify(["or", *(export_ending(e) for e in self.world.accepted_endings)])
            if kind == "void_camp":
                return export(["item", self.world.interactable_item("VoidSeed")]) if self.possible(node) else ["false"]
            if kind == "option":
                return ["true"] if self.option_holds(node) else ["false"]
            raise ValueError(f"unknown logic node {node!r}")

        def export_ending(ending_id: str) -> list[Any]:
            if ending_id not in self.world.endings:
                return ["false"]
            if ending_id not in endings:
                endings[ending_id] = None
                endings[ending_id] = export(self.logic["endings"][ending_id])
            return ["ending", ending_id]

        locations = {key: location(key) for key in keys}
        # The Drone Buddy gift only gives drones you could buy (also without interactable shuffle).
        drones = {card: export(["loc", key]) for card, key in drone_cards.items()}
        while pending:
            key, first = pending.pop()
            refs[f"first:{key}" if first else key] = block(key, first)
        environments = {}
        for scene, env in self.world.environments.items():
            way_in = export(self.way_in(scene), scene)
            if self.world.options.environment_shuffle:
                way_in = simplify(["and", export(["item", env["item"]]), way_in])
            environments[scene] = way_in
        return {"locations": locations, "refs": refs, "endings": endings, "environments": environments, "drones": drones,
                "tiers": {scene: tier for scene, tier in sorted(self.world.tiers.items())
                          if tier and scene in self.world.environments},
                "floating": sorted(scene for scene, env in self.world.environments.items() if env["floating"])}


def simplify(node: list[Any]) -> list[Any]:
    """Folds true and false out of and / or / count."""
    kind = node[0]
    if kind in ("and", "or"):
        unit, zero = (["true"], ["false"]) if kind == "and" else (["false"], ["true"])
        children = [child for child in node[1:] if child != unit]
        if zero in children:
            return zero
        if not children:
            return unit
        return children[0] if len(children) == 1 else [kind, *children]
    if kind == "count":
        needed = node[1]
        children = [child for child in node[2:] if child != ["false"]]
        needed -= sum(1 for child in children if child == ["true"])
        children = [child for child in children if child != ["true"]]
        if needed <= 0:
            return ["true"]
        if len(children) < needed:
            return ["false"]
        return ["count", needed, *children]
    return node
