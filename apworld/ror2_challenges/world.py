import json
import pkgutil
from collections.abc import Callable, Mapping
from typing import Any

from BaseClasses import CollectionState, Item, ItemClassification, Location, LocationProgressType, Region, Tutorial
from Options import OptionError
from worlds.AutoWorld import WebWorld, World

from .options import RoR2ChallengesOptions, option_groups, option_presets

GAME = "Risk of Rain 2 Challenges"
CATALOG: dict[str, Any] = json.loads(pkgutil.get_data(__package__, "catalog.json").decode("utf-8"))

ITEMS_BY_NAME = {item["name"]: item for item in CATALOG["items"]}
ITEMS_BY_UNLOCKABLE = {item["key"][len("unlock:"):]: item for item in CATALOG["items"] if item["key"].startswith("unlock:")}
LOCATIONS_BY_NAME = {location["name"]: location for location in CATALOG["locations"]}
LOCATIONS_BY_KEY = {location["key"]: location for location in CATALOG["locations"]}
SURVIVORS = {survivor["name"]: survivor for survivor in CATALOG["survivors"]}
SURVIVOR_ITEMS = {item["survivor"]: item["name"] for item in CATALOG["items"] if item["kind"] == "survivor"}
INTERACTABLES: dict[str, dict[str, Any]] = CATALOG["interactables"]
FILLER_ITEM = "Lunar Coins"
VICTORY_EVENT = "Survivor Victory"
FINAL_BOSS_EVENT = "Final Boss Defeated"
LOOP_HUB = "After Stage 5"

EXPANSION_OPTIONS = {
    "DLC1": "dlc_survivors_of_the_void",
    "DLC2": "dlc_seekers_of_the_storm",
    "DLC3": "dlc_alloyed_collective",
    "DLC4": "dlc_hallowed_concepts",
}


def hub_name(stage: int) -> str:
    return LOOP_HUB if stage >= 6 else f"Stage {stage}"


def env_region_name(env: dict[str, Any]) -> str:
    return env["item"][len("Environment: "):]


class RoR2ChallengesItem(Item):
    game = GAME


class RoR2ChallengesLocation(Location):
    game = GAME


class RoR2ChallengesWeb(WebWorld):
    theme = "ice"
    rich_text_options_doc = True
    option_groups = option_groups
    options_presets = option_presets
    tutorials = [Tutorial(
        "Multiworld Setup Guide",
        "A guide to setting up Risk of Rain 2 Challenges for Archipelago.",
        "English",
        "setup_en.md",
        "setup/en",
        ["Joshua2000B"],
    )]


class RoR2ChallengesWorld(World):
    """
    Risk of Rain 2, randomized around its challenges: completing challenges, first kills of each monster and winning
    runs sends checks, and the survivors, skills, items and environments those unlock are shuffled into
    the multiworld. Win runs with enough different survivors to reach your goal.
    """
    game = GAME
    web = RoR2ChallengesWeb()
    options_dataclass = RoR2ChallengesOptions
    options: RoR2ChallengesOptions

    item_name_to_id = {item["name"]: item["id"] for item in CATALOG["items"]}
    location_name_to_id = {location["name"]: location["id"] for location in CATALOG["locations"]}
    item_name_groups = {
        "Survivors": {i["name"] for i in CATALOG["items"] if i["kind"] == "survivor"},
        "Skills": {i["name"] for i in CATALOG["items"] if i["kind"] == "skill"},
        "Skins": {i["name"] for i in CATALOG["items"] if i["kind"] == "skin"},
        "Unlocks": {i["name"] for i in CATALOG["items"] if i["kind"] in ("item", "equipment")},
        "Artifacts": {i["name"] for i in CATALOG["items"] if i["kind"] == "artifact"},
        "Environments": {i["name"] for i in CATALOG["items"] if i["kind"] == "environment"},
        "Interactables": {i["name"] for i in CATALOG["items"] if i["kind"] == "interactable"},
        "Default Skills": {i["name"] for i in CATALOG["items"] if i["kind"] == "default_skill"},
        "Traps": {i["name"] for i in CATALOG["items"] if i["kind"] == "trap"},
    }
    location_name_groups = {
        "Challenges": {l["name"] for l in CATALOG["locations"] if l["kind"] == "challenge"},
        "Kills": {l["name"] for l in CATALOG["locations"] if l["kind"] == "kill"},
        "Monster Kills": {l["name"] for l in CATALOG["locations"] if l["category"] in ("normal_monsters", "special_monsters")},
        "Boss Kills": {l["name"] for l in CATALOG["locations"] if l["category"] in ("normal_bosses", "special_bosses")},
        "Survivor Wins": {l["name"] for l in CATALOG["locations"] if l["kind"] == "win"},
        "Visits": {l["name"] for l in CATALOG["locations"] if l["kind"] == "visit"},
        "Interactable Uses": {l["name"] for l in CATALOG["locations"] if l["kind"] == "use"},
        "Default Skill Challenges": {l["name"] for l in CATALOG["locations"] if l["category"] == "default_skills"},
    }

    # Filled in generate_early.
    enabled_expansions: set[str]
    survivors: dict[str, dict[str, Any]]
    environments: dict[str, dict[str, Any]]  # base scene name -> environment
    endings: dict[str, dict[str, Any]]
    accepted_endings: list[str]
    goal: int  # survivor wins needed (0: that goal part is off)
    final_bosses: list[dict[str, Any]]  # final bosses that exist in this seed
    boss_goal: int
    exploration_targets: list[list[str]]  # each target: scenes, any of which counts as visiting it
    included_locations: list[dict[str, Any]]
    progression_items: set[str]
    starting_environment: str | None
    tiers: dict[str, int | None]  # base scene -> stage tier in this seed (None for hidden realms)
    random_starter: bool
    interactable_shuffle: bool
    default_skills: bool  # default skill lock or shuffle
    skill_starts: dict[str, int]  # skill family -> starting variant (filled in create_items)

    # ------------------------------------------------------------------ setup

    def generate_early(self) -> None:
        self.enabled_expansions = {dlc for dlc, option in EXPANSION_OPTIONS.items() if getattr(self.options, option).value}
        self.random_starter = self.options.starting_survivors == self.options.starting_survivors.option_random_single
        self.interactable_shuffle = bool(self.options.interactable_shuffle)
        self.default_skills = bool(self.options.default_skill_lock or self.options.default_skill_shuffle)
        self.survivors = {name: s for name, s in SURVIVORS.items() if self.expansions_enabled([s["expansion"]])}

        # Environments of enabled expansions whose way in still exists (drop ones only reachable from disabled ones).
        environments = {env["scenes"][0]: env for env in CATALOG["environments"] if self.expansions_enabled([env["expansion"]])}
        changed = True
        while changed:
            changed = False
            for scene, env in list(environments.items()):
                sources = env["entry"].get("from_scenes")
                if sources and not any(source in environments for source in sources):
                    del environments[scene]
                    changed = True
        self.environments = environments

        # Stage-tier shuffle: deal the movable environments' tiers out again, so each tier keeps its count.
        self.tiers = {scene: env["tier"] for scene, env in self.environments.items()}
        if self.options.stage_tier_shuffle:
            movable = sorted(scene for scene, env in self.environments.items() if env["shufflable"])
            slots = sorted(self.tiers[scene] for scene in movable)
            self.random.shuffle(movable)
            for scene, tier in zip(movable, slots):
                self.tiers[scene] = tier

        self.endings = {e["id"]: e for e in CATALOG["endings"] if e["scene"] in self.environments}
        self.accepted_endings = [e for e in self.options.accepted_endings.value if e in self.endings]
        if not self.accepted_endings:
            raise OptionError(f"{self.player_name}: none of the accepted endings is available with the enabled DLCs.")

        self.goal = min(self.options.goal_survivor_wins.value, len(self.survivors))
        self.final_bosses = [b for b in CATALOG["final_bosses"] if self.can_ever_meet(LOCATIONS_BY_KEY[b["kill"]])]
        self.boss_goal = min(self.options.goal_final_bosses.value, len(self.final_bosses))
        self.exploration_targets = []
        if self.options.goal_exploration:
            for base, env in sorted(self.environments.items()):
                scenes = [scene for scene in env["scenes"] if self.expansions_enabled([env["scene_expansions"][scene]])]
                if self.options.split_variants:
                    self.exploration_targets += [[scene] for scene in scenes]
                else:
                    self.exploration_targets.append(scenes)
        if not (self.goal or self.boss_goal or self.exploration_targets):
            raise OptionError(f"{self.player_name}: no goal part is enabled (survivor wins, final bosses or exploration).")

        self.included_locations = [l for l in CATALOG["locations"] if self.location_included(l)]

        self.progression_items = {i["name"] for i in CATALOG["items"] if i["kind"] in ("survivor", "environment", "interactable")}
        for location in self.included_locations:
            for unlock in location["rules"].get("items", []):
                self.progression_items.add(ITEMS_BY_UNLOCKABLE[unlock]["name"])
            self.progression_items.update(location["rules"].get("skill_items", []))
            self.progression_items.update(location["rules"].get("skill_items_any", []))
        for env in self.environments.values():
            for unlock in env["items"]:
                self.progression_items.add(ITEMS_BY_UNLOCKABLE[unlock]["name"])

        self.starting_environment = None
        if self.options.environment_shuffle:
            starts = sorted(env["item"] for scene, env in self.environments.items() if self.entry(scene).get("start"))
            self.starting_environment = self.random.choice(starts)

    def entry(self, scene: str) -> dict[str, Any]:
        """How an environment is entered in this seed (a shuffled stage follows its new tier)."""
        env = self.environments[scene]
        if not env["shufflable"] or self.tiers[scene] == env["tier"]:
            return env["entry"]
        tier = self.tiers[scene]
        return {"start": True} if tier == 1 else {"from_tier": tier - 1}

    def expansions_enabled(self, expansions: list[str | None]) -> bool:
        return all(e is None or e in self.enabled_expansions for e in expansions)

    def viable_spawns(self, spawns: list[dict[str, Any]]) -> list[dict[str, Any]]:
        """Spawn records possible with this seed's environments and DLCs."""
        return [s for s in spawns
                if s["scene"] in self.environments
                and all(e in self.enabled_expansions for e in s["requires"])
                and not any(all(e in self.enabled_expansions for e in condition) for condition in s["unless"])]

    def can_ever_meet(self, kill_location: dict[str, Any]) -> bool:
        """Whether a monster referenced by a "kills" rule exists in this seed at all."""
        rules = kill_location["rules"]
        if not self.expansions_enabled(kill_location["expansions"]):
            return False
        if rules.get("spawns"):
            return bool(self.viable_spawns(rules["spawns"]))
        if rules.get("scenes"):
            return any(scene in self.environments for scene in rules["scenes"])
        return True

    def location_included(self, location: dict[str, Any]) -> bool:
        if not self.expansions_enabled(location["expansions"]):
            return False
        rules = location["rules"]
        if rules.get("survivor") and rules["survivor"] not in self.survivors:
            return False
        if rules.get("scenes") and not any(scene in self.environments for scene in rules["scenes"]):
            return False
        if rules.get("spawns") and not self.viable_spawns(rules["spawns"]):
            return False
        for event in rules.get("events", []):
            if event.startswith("Ending: ") and event[len("Ending: "):] not in self.endings:
                return False
        tags = set(location["tags"])
        if "monsoon" in tags and not self.monsoon_possible():
            return False
        if location["kind"] == "challenge":
            if location["category"] == "default_skills":
                if not self.default_skills:
                    return False
            elif location["category"] not in self.options.challenge_categories.value:
                return False
            if tags & self.options.excluded_challenge_tags.value:
                return False
            if "grind" in tags and self.options.grind_challenges == self.options.grind_challenges.option_remove:
                return False
        elif location["kind"] == "kill":
            if location["category"] not in self.options.kill_checks.value:
                return False
        elif location["kind"] == "use":
            if not self.interactable_shuffle:
                return False
        if location["key"].startswith("custom:") and not self.random_starter:
            # Custom challenges stand in for the unlock challenges that default survivors lack, so they
            # only exist when those survivors are items.
            return False
        elif location["kind"] == "visit":
            if not self.options.visit_checks:
                return False
            split_location = location["key"].startswith("visit:scene:")
            if not self.options.split_variants:
                return not split_location
            # Split: every scene has its own location; an environment's base scene may use the
            # environment's location instead.
            if not split_location:
                return f"visit:scene:{location['rules']['scenes'][0]}" not in LOCATIONS_BY_KEY
        for kill_key in rules.get("kills", []):
            if not self.can_ever_meet(LOCATIONS_BY_KEY[kill_key]):
                return False
        return True

    # ------------------------------------------------------------------ regions and locations

    def create_regions(self) -> None:
        menu = Region("Menu", self.player, self.multiworld)
        hubs = {n: Region(hub_name(n), self.player, self.multiworld) for n in range(1, 7)}
        env_regions = {scene: Region(env_region_name(env), self.player, self.multiworld) for scene, env in self.environments.items()}
        self.multiworld.regions += [menu, *hubs.values(), *env_regions.values()]
        menu.connect(hubs[1], "Start a run")

        for scene, env in self.environments.items():
            region = env_regions[scene]
            rule = self.environment_entry_rule(scene)
            entry = self.entry(scene)
            if entry.get("start"):
                hubs[1].connect(region, f"Stage 1 -> {region.name}", rule)
            if "from_tier" in entry:
                hub = hubs[entry["from_tier"] + 1]
                hub.connect(region, f"{hub.name} -> {region.name}", rule)
            for source in entry.get("from_scenes", []):
                if source in env_regions:
                    env_regions[source].connect(region, f"{env_regions[source].name} -> {region.name}", rule)
            if self.tiers[scene] and not env["floating"]:
                region.connect(hubs[self.tiers[scene] + 1], f"{region.name} -> {hub_name(self.tiers[scene] + 1)}")

        # "Reached Stage N": you can stand on a stage-N environment, i.e. reach the hub after stage N.
        for n in range(2, 6):
            self.add_event(hubs[n + 1], f"Reached Stage {n}")
        self.add_event(hubs[6], "Can Loop")
        for ending_id, ending in self.endings.items():
            event = self.add_event(env_regions[ending["scene"]], f"Ending: {ending_id}")
            event.access_rule = self.win_interactables_rule()

        for location in self.included_locations:
            loc = RoR2ChallengesLocation(self.player, location["name"], location["id"], menu)
            if "grind" in location["tags"] and self.options.grind_challenges == self.options.grind_challenges.option_no_progression:
                loc.progress_type = LocationProgressType.EXCLUDED
            menu.locations.append(loc)

        for survivor in self.survivors.values():
            event = RoR2ChallengesLocation(self.player, f"Victory as {survivor['display']}", None, menu)
            event.place_locked_item(RoR2ChallengesItem(VICTORY_EVENT, ItemClassification.progression, None, self.player))
            menu.locations.append(event)
        for boss in self.final_bosses:
            event = RoR2ChallengesLocation(self.player, f"Final boss: {boss['name']}", None, menu)
            event.place_locked_item(RoR2ChallengesItem(FINAL_BOSS_EVENT, ItemClassification.progression, None, self.player))
            menu.locations.append(event)

    def add_event(self, region: Region, name: str) -> RoR2ChallengesLocation:
        location = RoR2ChallengesLocation(self.player, name, None, region)
        location.place_locked_item(RoR2ChallengesItem(name, ItemClassification.progression, None, self.player))
        region.locations.append(location)
        return location

    def interactable_item(self, kind: str) -> str:
        return INTERACTABLES[kind]["item"]

    def win_interactables_rule(self) -> Callable[[CollectionState], bool]:
        """With interactable shuffle, a run can only be won with the big chests, multishops and equipment barrels."""
        if not self.interactable_shuffle:
            return lambda state: True
        needed = [self.interactable_item(kind) for kind in CATALOG["interactables_to_win"]]
        return lambda state: state.has_all(needed, self.player)

    def environment_entry_rule(self, scene: str) -> Callable[[CollectionState], bool]:
        env = self.environments[scene]
        needed = [env["item"]] if self.options.environment_shuffle else []
        needed += self.entry(scene).get("events", [])
        needed += [ITEMS_BY_UNLOCKABLE[unlock]["name"] for unlock in env["items"]]
        # With interactable shuffle, some ways in need an interactable (Altar of Gold, Access Node, ...).
        any_of = [self.interactable_item(kind) for kind in self.entry(scene).get("interactables_any", [])] \
            if self.interactable_shuffle else []
        if not needed and not any_of:
            return lambda state: True
        return lambda state: state.has_all(needed, self.player) and (not any_of or state.has_any(any_of, self.player))

    # ------------------------------------------------------------------ rules

    def can_play(self, state: CollectionState, survivor_name: str) -> bool:
        if self.survivors[survivor_name]["unlockable"] is None and not self.random_starter:
            return True
        return state.has(SURVIVOR_ITEMS[survivor_name], self.player)

    def location_rule(self, rules: dict[str, Any]) -> Callable[[CollectionState], bool]:
        player = self.player
        survivor = rules.get("survivor")
        items = [ITEMS_BY_UNLOCKABLE[unlock]["name"] for unlock in rules.get("items", [])]
        all_endings = [f"Ending: {e}" for e in self.endings]
        events, any_ending = [], False
        for event in rules.get("events", []):
            if event == "Any Ending":
                any_ending = True
            else:
                events.append(event)
        scene_regions = [env_region_name(self.environments[s]) for s in rules.get("scenes", []) if s in self.environments]
        min_realms = rules.get("min_realms", 0)
        realm_regions = [env_region_name(env) for scene, env in self.environments.items() if not env["tier"] and scene != "moon2"]
        spawns = self.spawn_options(rules.get("spawns", []))
        interactables = [self.interactable_item(kind) for kind in rules.get("interactables", [])] \
            if self.interactable_shuffle else []
        interactables_any = [self.interactable_item(kind) for kind in rules.get("interactables_any", [])] \
            if self.interactable_shuffle else []
        # Default skill challenges that need another skill (or one of several).
        skill_items = rules.get("skill_items", [])
        skill_items_any = rules.get("skill_items_any", [])
        # A Void Seed camp is another place to meet void monsters and find Stalks, Void Potentials and
        # Void Cradles (with interactable shuffle, once the Void Seed is received).
        void_camp = bool(rules.get("void_camp")) and self.interactable_shuffle and "DLC1" in self.enabled_expansions
        void_seed = self.interactable_item("VoidSeed")
        # "kills": every referenced monster must be meetable, using that monster's own spawn logic.
        kill_requirements = [self.location_rule(LOCATIONS_BY_KEY[key]["rules"]) for key in rules.get("kills", [])]

        def rule(state: CollectionState) -> bool:
            if survivor and not self.can_play(state, survivor):
                return False
            if items and not state.has_all(items, player):
                return False
            if interactables and not state.has_all(interactables, player):
                return False
            if interactables_any and not state.has_any(interactables_any, player):
                return False
            if skill_items and not state.has_all(skill_items, player):
                return False
            if skill_items_any and not state.has_any(skill_items_any, player):
                return False
            if events and not state.has_all(events, player):
                return False
            if any_ending and not state.has_any(all_endings, player):
                return False
            placed = (not scene_regions or any(state.can_reach_region(r, player) for r in scene_regions)) and \
                (not spawns or any(state.can_reach_region(region, player) and (not loop or state.has("Can Loop", player))
                                   for region, loop in spawns))
            if not placed and not (void_camp and state.has(void_seed, player)):
                return False
            if min_realms and sum(state.can_reach_region(r, player) for r in realm_regions) < min_realms:
                return False
            if kill_requirements and not all(requirement(state) for requirement in kill_requirements):
                return False
            return True

        return rule

    def spawn_options(self, spawns: list[dict[str, Any]]) -> list[tuple[str, bool]]:
        """(environment region, needs the loop) pairs for the spawns possible in this seed."""
        options = {(env_region_name(self.environments[s["scene"]]), self.needs_loop(s)) for s in self.viable_spawns(spawns)}
        # Where a region works without the loop, the looped variant is redundant.
        return sorted((region, loop) for region, loop in options if not (loop and (region, False) in options))

    def needs_loop(self, spawn: dict[str, Any]) -> bool:
        """A spawn needs the loop if it needs more cleared stages than the first visit to its environment gives."""
        tier = self.tiers[spawn["scene"]]
        return spawn["min_stage"] > tier - 1 if tier else spawn["min_stage"] >= 5

    def set_rules(self) -> None:
        for location in self.included_locations:
            rules = dict(location["rules"])
            if location["kind"] == "win":
                rules["events"] = rules.get("events", [])
            self.get_location(location["name"]).access_rule = self.win_rule(rules) if location["kind"] == "win" else self.location_rule(rules)
        for survivor in self.survivors.values():
            self.get_location(f"Victory as {survivor['display']}").access_rule = self.win_rule({"survivor": survivor["name"]})
        win_interactables = self.win_interactables_rule()
        for boss in self.final_bosses:
            boss_rule = self.location_rule(LOCATIONS_BY_KEY[boss["kill"]]["rules"])
            self.get_location(f"Final boss: {boss['name']}").access_rule = \
                lambda state, rule=boss_rule: rule(state) and win_interactables(state)
            if boss["kill"] in {l["key"] for l in self.included_locations}:
                kill = self.get_location(LOCATIONS_BY_KEY[boss["kill"]]["name"])
                kill.access_rule = lambda state, rule=kill.access_rule: rule(state) and win_interactables(state)
        self.multiworld.completion_condition[self.player] = self.goal_rule()

    def goal_rule(self) -> Callable[[CollectionState], bool]:
        """Every enabled goal part: survivor wins, final bosses, exploration."""
        player, wins, bosses = self.player, self.goal, self.boss_goal
        regions = sorted({env_region_name(self.environments[self.base_scene(target[0])]) for target in self.exploration_targets})

        def rule(state: CollectionState) -> bool:
            if wins and not state.has(VICTORY_EVENT, player, wins):
                return False
            if bosses and not state.has(FINAL_BOSS_EVENT, player, bosses):
                return False
            return all(state.can_reach_region(region, player) for region in regions)

        return rule

    def base_scene(self, scene: str) -> str:
        return next(base for base, env in self.environments.items() if scene in env["scenes"])

    def win_rule(self, rules: dict[str, Any]) -> Callable[[CollectionState], bool]:
        base = self.location_rule(rules)
        accepted = [f"Ending: {e}" for e in self.accepted_endings]
        return lambda state: base(state) and state.has_any(accepted, self.player)

    # ------------------------------------------------------------------ items

    def create_item(self, name: str) -> RoR2ChallengesItem:
        item = ITEMS_BY_NAME[name]
        progression = getattr(self, "progression_items", None)
        if item["kind"] in ("survivor", "environment", "interactable") or (progression is not None and name in progression):
            classification = ItemClassification.progression
        elif item["kind"] in ("skill", "item", "equipment", "artifact", "default_skill"):
            classification = ItemClassification.useful
        elif item["kind"] == "trap":
            classification = ItemClassification.trap
        else:
            classification = ItemClassification.filler
        return RoR2ChallengesItem(name, classification, item["id"], self.player)

    def get_filler_item_name(self) -> str:
        return FILLER_ITEM

    def available_items(self, kind: str) -> list[str]:
        result = []
        for item in CATALOG["items"]:
            if item["kind"] != kind or not self.expansions_enabled(item["expansions"]):
                continue
            if item["survivor"] and item["survivor"] not in self.survivors:
                continue
            if kind == "environment" and (not self.options.environment_shuffle or item["key"][len("env:"):] not in self.environments):
                continue
            if item["key"].startswith("survivor:") and not self.random_starter:
                continue  # starts unlocked
            result.append(item["name"])
        return result

    def create_items(self) -> None:
        location_count = len(self.included_locations)
        precollect: list[str] = []

        environments = self.available_items("environment")
        if self.starting_environment:
            environments.remove(self.starting_environment)
            precollect.append(self.starting_environment)

        survivors = self.available_items("survivor")
        if self.random_starter:
            starter = self.random.choice(sorted(survivors))
            survivors.remove(starter)
            precollect.append(starter)

        # Default skills: the skills each survivor starts with, and the free ones that become items.
        starting_skills, default_skills = self.starting_skills()
        precollect += starting_skills

        # Interactables: one per "Use" location in this seed.
        interactables = [INTERACTABLES[l["key"][len("use:"):]]["item"] for l in self.included_locations
                         if l["kind"] == "use" and INTERACTABLES[l["key"][len("use:"):]]["item"]]

        core = survivors + environments + interactables
        optional = {kind: self.available_items(kind) for kind in ("item", "equipment", "skill", "artifact")}
        optional["skill"] = [name for name in optional["skill"] if name not in starting_skills]
        optional["default_skill"] = default_skills
        for kind in optional:
            self.random.shuffle(optional[kind])
        core_optional = [name for kind in ("item", "equipment", "skill", "artifact", "default_skill")
                         for name in optional[kind]]
        pool = core + core_optional

        # Excluded locations (grind challenges without progression) may only hold filler, so non-filler
        # items must fit in the remaining locations. Move the least important to the starting inventory.
        excluded = sum(1 for l in self.included_locations if "grind" in l["tags"])             if self.options.grind_challenges == self.options.grind_challenges.option_no_progression else 0
        capacity = location_count - excluded
        for kind in ("artifact", "skill", "item", "equipment", "default_skill"):
            for name in optional[kind]:
                if len(pool) <= capacity:
                    break
                if name not in self.progression_items:
                    pool.remove(name)
                    precollect.append(name)
        if len(pool) > capacity:
            raise OptionError(f"{self.player_name}: only {location_count} locations for {len(pool)} required items. "
                              "Enable more challenge categories or kill checks.")

        skins = self.available_items("skin")
        self.random.shuffle(skins)
        if self.options.skins == self.options.skins.option_fill:
            room = location_count - len(pool)
            pool += skins[:room]
            precollect += skins[room:]
        else:
            precollect += skins

        filler = location_count - len(pool)
        traps = self.trap_names(round(filler * self.options.trap_percentage.value / 100))
        pool += traps + [FILLER_ITEM] * (filler - len(traps))
        self.multiworld.itempool += [self.create_item(name) for name in pool]
        for name in precollect:
            self.multiworld.push_precollected(self.create_item(name))

    def starting_skills(self) -> tuple[list[str], list[str]]:
        """
        (skill items to start with, default-skill items for the pool), from the default skill options.
        Also fills self.skill_starts: skill family -> the variant it starts on.
        """
        self.skill_starts = {}
        if not self.default_skills:
            return [], []
        lock, shuffle = bool(self.options.default_skill_lock), bool(self.options.default_skill_shuffle)
        start: list[str] = []
        pool: list[str] = []
        for survivor, groups in sorted(CATALOG["default_skills"].items()):
            if survivor not in self.survivors:
                continue
            for group in groups:
                variants, families = group["variants"], group["families"]
                # One pick per family of the group, or one for all of them.
                mode = group["start"]
                if mode == "primary" and not shuffle:
                    picks = [variants[group["default_index"]]]
                elif mode == "primary" and lock:
                    picks = [self.random.choice(variants)]
                elif mode in ("primary", "locked") and not lock:
                    # Shuffle only: a random skill per slot, different ones where a group has two slots
                    # (MUL-T's primaries, Captain's beacons, Operator's drones).
                    picks = self.random.sample(variants, min(len(families), len(variants)))
                elif mode == "random_free":
                    picks = [self.random.choice(variants if shuffle else [v for v in variants if "key" in v])]
                else:
                    picks = []
                for index, family in enumerate(families):
                    if picks:
                        self.skill_starts[family] = picks[min(index, len(picks) - 1)]["index"]
                start += [pick["item"] for pick in picks]
                # Variants with a key are free in the base game: they only exist as items here.
                pool += [v["item"] for v in variants if "key" in v and v not in picks]
        return start, pool

    def default_skill_slots(self) -> dict[str, list[list[Any]]]:
        """Default-skill item key -> the [skill family, variant index] pairs it unlocks."""
        if not self.default_skills:
            return {}
        return {variant["key"]: [[family, variant["index"]] for family in group["families"]]
                for survivor, groups in CATALOG["default_skills"].items() if survivor in self.survivors
                for group in groups for variant in group["variants"] if "key" in variant}

    def trap_names(self, count: int) -> list[str]:
        """count traps picked by the trap weights, from the traps this seed's DLCs allow."""
        weights = {item["name"]: self.options.trap_weights.value.get(item["name"], 0) for item in CATALOG["items"]
                   if item["kind"] == "trap" and self.expansions_enabled(item["expansions"])}
        weights = {name: weight for name, weight in weights.items() if weight > 0}
        if count <= 0 or not weights:
            return []
        return self.random.choices(sorted(weights), weights=[weights[name] for name in sorted(weights)], k=count)

    def monsoon_possible(self) -> bool:
        """Runs can be played on Monsoon or harder (not with a lower forced difficulty)."""
        forced = self.options.forced_difficulty
        return forced.value == forced.option_off or forced.value >= forced.option_monsoon

    def difficulty_data(self) -> dict[str, Any]:
        """Slot data "difficulty", with the game's difficulty names (Easy, Normal, Hard, Eclipse1-8)."""
        names = ["Easy", "Normal", "Hard"] + [f"Eclipse{n}" for n in range(1, 9)]
        forced = self.options.forced_difficulty.value
        return {
            "default": names[self.options.default_difficulty.value],
            "eclipse": bool(self.options.eclipse_difficulties),
            "forced": names[forced - 1] if forced else None,
        }

    def music_slots(self) -> list[dict[str, Any]]:
        """The music slots of this seed's environments and DLCs."""
        scenes = {scene for env in self.environments.values() for scene in env["scenes"]
                  if self.expansions_enabled([env["scene_expansions"][scene]])}
        return [slot for slot in CATALOG["music"]["slots"]
                if self.expansions_enabled([slot["expansion"]]) and (not slot["scenes"] or slot["scenes"][0] in scenes)]

    def music_pools(self, slots: list[dict[str, Any]]) -> dict[str, list[str]]:
        """
        Per kind (stage, boss): each slot adds its own song; a song already in the pool is replaced by a
        random song of that kind not in the pool yet (any song once all are in), so shared songs
        don't dominate.
        """
        pools: dict[str, list[str]] = {}
        for kind in ("stage", "boss"):
            soundtrack = [t["track"] for t in CATALOG["music"]["soundtrack"][kind] if self.expansions_enabled([t["expansion"]])]
            pool: list[str] = []
            for slot in (s for s in slots if s["kind"] == kind):
                if slot["track"] not in pool:
                    pool.append(slot["track"])
                else:
                    fresh = [track for track in soundtrack if track not in pool]
                    pool.append(self.random.choice(fresh or soundtrack))
            pools[kind] = pool
        return pools

    def music_data(self) -> dict[str, Any]:
        """Slot data "music": the mode, every slot with its assigned song, and the pools (for every_stage)."""
        if not self.options.music_randomization:
            return {}
        if not hasattr(self, "music_assignment"):
            slots = self.music_slots()
            pools = self.music_pools(slots)
            assignment = {}
            for kind, pool in pools.items():
                shuffled = list(pool)
                self.random.shuffle(shuffled)
                for slot, track in zip((s for s in slots if s["kind"] == kind), shuffled):
                    assignment[slot["id"]] = track
            self.music_assignment = {"slots": slots, "pools": pools, "assignment": assignment}
        data = self.music_assignment
        return {
            "mode": self.options.music_randomization.current_key,
            "slots": [{"id": s["id"], "kind": s["kind"], "scenes": s["scenes"], "track": s["track"],
                       "except_scenes": s.get("except_scenes", []), "assigned": data["assignment"][s["id"]]}
                      for s in data["slots"]],
            "pools": data["pools"],
        }

    def visit_locations(self) -> dict[str, str]:
        """Scene -> visit location key, for the visit checks in this seed."""
        result = {}
        for location in self.included_locations:
            if location["kind"] != "visit":
                continue
            base = location["rules"]["scenes"][0]
            env = self.environments[base]
            scenes = [s for s in location["visit_scenes"] if self.expansions_enabled([env["scene_expansions"][s]])]
            if self.options.split_variants and location["key"].startswith("visit:env:"):
                scenes = [base]
            for scene in scenes:
                result[scene] = location["key"]
        return result

    def write_spoiler(self, spoiler_handle) -> None:
        if self.options.music_randomization == self.options.music_randomization.option_per_seed:
            titles = CATALOG["music"]["titles"]
            spoiler_handle.write(f"\n\nMusic ({self.player_name}):\n")
            for slot in self.music_data()["slots"]:
                spoiler_handle.write(f"  {slot['kind'].capitalize()} - {self.music_slot_name(slot['id'])}: "
                                     f"{titles[slot['track']]} -> {titles[slot['assigned']]}\n")
        if not self.options.stage_tier_shuffle:
            return
        spoiler_handle.write(f"\n\nStage tiers ({self.player_name}):\n")
        for tier in range(1, 6):
            names = sorted(env_region_name(env) + ("" if env["shufflable"] else " (fixed)")
                           for scene, env in self.environments.items() if self.tiers[scene] == tier)
            spoiler_handle.write(f"  {tier}: {', '.join(names)}\n")

    @staticmethod
    def music_slot_name(slot_id: str) -> str:
        return next(s["name"] for s in CATALOG["music"]["slots"] if s["id"] == slot_id)

    def pre_fill(self) -> None:
        # Solo seeds: fill needs checks that are doable with the starting items. Options that leave none
        # (for example only skins, or only artifact trials and special bosses) can't generate.
        if self.multiworld.players > 1:
            return
        state = CollectionState(self.multiworld)
        state.sweep_for_advancements()
        open_locations = [l for l in self.multiworld.get_reachable_locations(state, self.player)
                          if l.address is not None and l.item is None and l.progress_type != LocationProgressType.EXCLUDED]
        if len(open_locations) < 3:
            raise OptionError(f"{self.player_name}: only {len(open_locations)} check(s) can be done at the start, so the seed "
                              "can't be filled. Enable more challenge categories (general, survivor_unlocks) or kill checks.")

    # ------------------------------------------------------------------ output

    def fill_slot_data(self) -> Mapping[str, Any]:
        ending_defs = {e["id"]: e["ending"] for e in CATALOG["endings"]}
        included_kills = {l["key"] for l in self.included_locations if l["kind"] == "kill"}
        gated_scenes = sorted(scene for env in CATALOG["environments"] for scene in env["scenes"]) \
            if self.options.environment_shuffle else []
        return {
            "catalog_version": CATALOG["version"],
            "goal_survivor_wins": self.goal,
            "goal_final_bosses": self.boss_goal,
            "final_boss_bodies": {body: key for body, key in CATALOG["kill_bodies"].items()
                                  if key in {b["kill"] for b in self.final_bosses}},
            "goal_exploration": self.exploration_targets,
            "visit_locations": self.visit_locations(),
            "interactable_shuffle": self.interactable_shuffle,
            # Stage-tier shuffle: every scene of a moved environment -> its tier (empty when off).
            "stage_tiers": {scene: self.tiers[base] for base, env in self.environments.items()
                            if env["shufflable"] for scene in env["scenes"]} if self.options.stage_tier_shuffle else {},
            "next_stage_choice": self.options.next_stage_choice.current_key,
            # Scene -> its environment's base scene: seers offer one variant per environment.
            "environment_scenes": {scene: base for base, env in self.environments.items() for scene in env["scenes"]},
            "floating_stages": sorted(scene for env in self.environments.values() if env["floating"] for scene in env["scenes"]),
            "interactables": {kind: {"tokens": data["tokens"], "prefabs": data["prefabs"], "components": data["components"],
                                     "spawn_cards": data["spawn_cards"], "always": data["always"]}
                              for kind, data in INTERACTABLES.items()} if self.interactable_shuffle else {},
            "starting_survivors": self.options.starting_survivors.current_key,
            # Every survivor that starts unlocked, also from DLCs outside the seed (they give no checks).
            "gated_survivors": sorted(s["name"] for s in CATALOG["survivors"] if s["unlockable"] is None)
            if self.random_starter else [],
            "music": self.music_data(),
            "difficulty": self.difficulty_data(),
            "default_skills": self.default_skill_slots(),
            # Skill family -> the variant it starts on (so a two-slot group starts on two skills).
            "default_skill_starts": getattr(self, "skill_starts", {}),
            "custom_challenges": {key: spec for key, spec in CATALOG["custom_challenges"].items()
                                  if key in {l["key"] for l in self.included_locations}},
            "enabled_expansions": sorted(self.enabled_expansions),
            "accepted_endings": [ending_defs[e] for e in self.accepted_endings],
            "environment_shuffle": bool(self.options.environment_shuffle),
            "challenge_lunar_coins": bool(self.options.challenge_lunar_coins),
            "gated_scenes": gated_scenes,
            "locations": {l["key"]: l["id"] for l in self.included_locations},
            "items": {str(i["id"]): i["payload"] for i in CATALOG["items"]},
            "kill_bodies": {body: key for body, key in CATALOG["kill_bodies"].items() if key in included_kills},
        }
