import json
import math
import pkgutil
from collections import Counter
from collections.abc import Callable, Mapping
from typing import Any

from BaseClasses import CollectionState, Item, ItemClassification, Location, LocationProgressType, Region, Tutorial
from Options import OptionError, PerGameCommonOptions
from worlds.AutoWorld import WebWorld, World

from .logic import Logic, env_event
from .options import STARTING_POOL_KEYS, RoR2ChallengesOptions, option_groups, option_presets

GAME = "Risk of Rain 2 Challenges"
CATALOG: dict[str, Any] = json.loads(pkgutil.get_data(__package__, "catalog.json").decode("utf-8"))

ITEMS_BY_NAME = {item["name"]: item for item in CATALOG["items"]}
SURVIVORS = {survivor["name"]: survivor for survivor in CATALOG["survivors"]}
SURVIVOR_ITEMS = {item["survivor"]: item["name"] for item in CATALOG["items"] if item["kind"] == "survivor"}
INTERACTABLES: dict[str, dict[str, Any]] = CATALOG["interactables"]
FILLER_ITEM = "Lunar Coins"
VICTORY_EVENT = "Survivor Victory"
FINAL_BOSS_EVENT = "Final Boss Defeated"
LOOP_HUB = "After Stage 5"
NEWT_ALTAR_USE = "use:NewtAltar"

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


# Options that shape generation (all but DeathLink and the cosmetic music), for Universal Tracker.
UT_OPTIONS = [name for name in RoR2ChallengesOptions.type_hints
              if name not in PerGameCommonOptions.type_hints and name not in ("death_link", "music_randomization")]


class RoR2ChallengesWorld(World):
    """
    Risk of Rain 2, randomized around its challenges: completing challenges, first kills of each monster and
    elite type, and winning runs send checks, and the survivors, skills, items and environments those unlock
    are shuffled into the multiworld. The goal: wins with different survivors, final bosses, exploration.
    """
    game = GAME
    web = RoR2ChallengesWeb()
    options_dataclass = RoR2ChallengesOptions
    options: RoR2ChallengesOptions
    # Universal Tracker: regenerate from the slot data alone ("ut" below), no YAML needed.
    ut_can_gen_without_yaml = True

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
        "Kills": {l["name"] for l in CATALOG["locations"] if l["kind"] in ("kill", "elite")},
        "Elite Kills": {l["name"] for l in CATALOG["locations"] if l["kind"] == "elite"},
        "Monster Kills": {l["name"] for l in CATALOG["locations"] if l["category"] in ("normal_monsters", "special_monsters")},
        "Boss Kills": {l["name"] for l in CATALOG["locations"] if l["category"] in ("normal_bosses", "special_bosses")},
        "Survivor Wins": {l["name"] for l in CATALOG["locations"] if l["kind"] == "win"},
        "Visits": {l["name"] for l in CATALOG["locations"] if l["kind"] == "visit"},
        "Stages Completed": {l["name"] for l in CATALOG["locations"] if l["kind"] == "stage_complete"},
        "Endings": {l["name"] for l in CATALOG["locations"] if l["kind"] == "ending"},
        "Newt Altars": {l["name"] for l in CATALOG["locations"] if l["kind"] == "newt_altar"},
        "Artifact Codes": {l["name"] for l in CATALOG["locations"] if l["kind"] == "artifact_code"},
        "Newt Shop": {l["name"] for l in CATALOG["locations"] if l["kind"] == "newt_shop"},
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
    newt_altars_per_environment: bool
    default_skills: bool  # default skill lock or shuffle
    skill_starts: dict[str, int]  # skill family -> starting variant (filled in create_items)
    monster_sources: dict[str, dict[str, str]]  # "bosses" / "monsters" -> environment -> whose it has (empty when off)
    artifact_codes: dict[str, str]  # artifact code check -> its code, nine of C, T, D, S row by row (empty when off)
    logic: Logic  # the compiled data/logic.txt
    starting_survivor: str | None  # random_single's starter (filled in create_items)
    ut: dict[str, Any] | None  # Universal Tracker: the original generation's choices, when regenerating

    @staticmethod
    def interpret_slot_data(slot_data: dict[str, Any]) -> dict[str, Any]:
        """Universal Tracker: regenerate this world from the slot data (see generate_early)."""
        return slot_data

    # ------------------------------------------------------------------ setup

    def generate_early(self) -> None:
        # Universal Tracker regenerates without a YAML: the options and the random choices that
        # affect logic come from the original generation's slot data (fill_slot_data, "ut").
        passthrough = getattr(self.multiworld, "re_gen_passthrough", {}).get(self.game)
        self.ut = passthrough.get("ut") if passthrough else None
        if self.ut:
            for name, value in self.ut["options"].items():
                option = getattr(self.options, name, None)
                if option is not None:
                    setattr(self.options, name, option.from_any(value))

        self.enabled_expansions = {dlc for dlc, option in EXPANSION_OPTIONS.items() if getattr(self.options, option).value}
        self.random_starter = self.options.starting_survivors == self.options.starting_survivors.option_random_single
        self.interactable_shuffle = bool(self.options.interactable_shuffle)
        self.newt_altars_per_environment = \
            self.options.newt_altar_checks == self.options.newt_altar_checks.option_per_environment
        self.item_randomization = bool(self.options.item_randomization)
        self.default_skills = bool(self.options.default_skill_lock or self.options.default_skill_shuffle)
        self.survivors = {name: s for name, s in SURVIVORS.items() if self.expansions_enabled([s["expansion"]])}
        self.logic = Logic(self, CATALOG)

        # Environments of enabled expansions whose way in still exists (drop ones only reachable from disabled ones).
        candidates = {env["scenes"][0]: env for env in CATALOG["environments"] if self.expansions_enabled([env["expansion"]])}
        self.environments = {scene: candidates[scene] for scene in sorted(self.logic.environments_possible(candidates))}

        # Stage-tier shuffle: deal the movable environments' tiers out again, so each tier keeps its count.
        self.tiers = {scene: env["tier"] for scene, env in self.environments.items()}
        if self.ut:
            self.tiers = {scene: self.ut["tiers"].get(scene, tier) for scene, tier in self.tiers.items()}
        elif self.options.stage_tier_shuffle:
            movable = sorted(scene for scene, env in self.environments.items() if env["shufflable"])
            slots = sorted(self.tiers[scene] for scene in movable)
            self.random.shuffle(movable)
            for scene, tier in zip(movable, slots):
                self.tiers[scene] = tier

        # Monster shuffle: environment -> the one whose bosses / other monsters it has.
        self.monster_sources = self.ut.get("monster_sources", {}) if self.ut else self.make_monster_sources()
        if self.monster_sources:
            self.logic.move_monsters(self.monster_sources)

        self.endings = {e["id"]: e for e in CATALOG["endings"]
                        if e["scene"] in self.environments and self.logic.possible(self.logic.logic["endings"][e["id"]])}
        self.accepted_endings = [e for e in self.options.accepted_endings.value if e in self.endings]
        if not self.accepted_endings:
            raise OptionError(f"{self.player_name}: none of the accepted endings is available with the enabled DLCs.")

        self.goal = min(self.options.goal_survivor_wins.value, len(self.survivors))
        self.final_bosses = [b for b in CATALOG["final_bosses"] if self.logic.location_possible(b["kill"])]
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

        self.artifact_codes = self.ut.get("artifact_codes", {}) if self.ut else self.make_artifact_codes()

        # Progression: what logic can need (locations, ways into environments, endings).
        self.progression_items = {i["name"] for i in CATALOG["items"] if i["kind"] in ("survivor", "environment", "interactable")}
        logic = self.logic.logic
        for location in self.included_locations:
            self.progression_items |= self.logic.referenced_items(["loc", location["key"]])
        self.progression_items |= self.logic.referenced_items(["complete"])
        for scene in self.environments:
            self.progression_items |= self.logic.referenced_items(logic["environments"][scene])
        for ending in self.endings:
            self.progression_items |= self.logic.referenced_items(logic["endings"][ending])

        self.starting_environment = None
        if self.options.environment_shuffle:
            starts = sorted(env["item"] for scene, env in self.environments.items() if self.tiers[scene] == 1)
            self.starting_environment = self.ut["starting_environment"] if self.ut else self.random.choice(starts)

    def make_monster_sources(self) -> dict[str, dict[str, str]]:
        """Deals the lists of the seed's normal-path environments out again, bosses and other monsters apart."""
        kinds = {self.options.monster_shuffle.option_off: [], self.options.monster_shuffle.option_bosses: ["bosses"],
                 self.options.monster_shuffle.option_all: ["bosses", "monsters"]}[self.options.monster_shuffle.value]
        scenes = sorted(scene for scene in self.environments if scene in CATALOG["monster_lists"])
        return {kind: dict(zip(scenes, self.random.sample(scenes, len(scenes)))) for kind in kinds}

    def make_artifact_codes(self) -> dict[str, str]:
        """A code per artifact code check, all different, and none that opens a portal in the game."""
        codes: dict[str, str] = {}
        for location in self.included_locations:
            while location["kind"] == "artifact_code" and location["key"] not in codes:
                code = "".join(self.random.choices("CTDS", k=9))
                if code not in CATALOG["artifact_codes"]["originals"].values() and code not in codes.values():
                    codes[location["key"]] = code
        return codes

    def expansions_enabled(self, expansions: list[str | None]) -> bool:
        return all(e is None or e in self.enabled_expansions for e in expansions)

    def location_included(self, location: dict[str, Any]) -> bool:
        # Its DLCs, survivors, environments and monsters exist in this seed (data/logic.txt).
        if not self.logic.location_possible(location["key"]):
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
        elif location["kind"] in ("kill", "elite"):
            if location["category"] not in self.options.kill_checks.value:
                return False
        elif location["kind"] == "use":
            if not self.interactable_shuffle:
                return False
            if location["key"] == NEWT_ALTAR_USE and self.newt_altars_per_environment:
                return False
        elif location["kind"] == "artifact_code":
            if not self.options.artifact_code_checks:
                return False
        elif location["kind"] == "newt_shop":
            if not self.options.newt_shop:
                return False
        elif location["kind"] == "ending":
            if location["ending"] not in self.accepted_endings:
                return False
        if location["key"].startswith("custom:") and not self.random_starter:
            # Custom challenges stand in for the unlock challenges that default survivors lack, so they
            # only exist when those survivors are items.
            return False
        elif location["kind"] in ("visit", "stage_complete", "newt_altar"):
            enabled = {"visit": self.options.visit_checks, "stage_complete": self.options.stage_complete_checks,
                       "newt_altar": self.newt_altars_per_environment}[location["kind"]]
            # "split": a variant's own check, only with split variants (the environment's stands for its base scene).
            return bool(enabled) and ("split" not in tags or bool(self.options.split_variants))
        return True

    # ------------------------------------------------------------------ regions and locations

    def create_regions(self) -> None:
        menu = Region("Menu", self.player, self.multiworld)
        hubs = {n: Region(hub_name(n), self.player, self.multiworld) for n in range(1, 7)}
        env_regions = {scene: Region(env_region_name(env), self.player, self.multiworld) for scene, env in self.environments.items()}
        self.multiworld.regions += [menu, *hubs.values(), *env_regions.values()]
        menu.connect(hubs[1], "Start a run")

        # Every environment is entered by its logic (data/logic.txt); being there is its "Reached:" event.
        # A normal-path environment leads on to the next tier's hub.
        for scene, env in self.environments.items():
            region = env_regions[scene]
            menu.connect(region, f"Menu -> {region.name}", self.environment_entry_rule(scene))
            self.add_event(region, env_event(env))
            if self.tiers[scene] and not env["floating"]:
                region.connect(hubs[self.tiers[scene] + 1], f"{region.name} -> {hub_name(self.tiers[scene] + 1)}")

        # "Reached Stage N": you can stand on a stage-N environment, i.e. reach the hub after stage N.
        for n in range(1, 6):
            self.add_event(hubs[n + 1], f"Reached Stage {n}")
        self.add_event(hubs[6], "Can Loop")
        for ending_id in self.endings:
            self.add_event(menu, f"Ending: {ending_id}")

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

    def environment_entry_rule(self, scene: str) -> Callable[[CollectionState], bool]:
        """Its way in (Logic.way_in), plus its Environment item with environment shuffle."""
        env = self.environments[scene]
        way_in = self.logic.rule(self.logic.way_in(scene), scene)
        if not self.options.environment_shuffle:
            return way_in
        item = env["item"]
        return lambda state: state.has(item, self.player) and way_in(state)

    # ------------------------------------------------------------------ rules

    def can_play(self, state: CollectionState, survivor_name: str) -> bool:
        if self.survivors[survivor_name]["unlockable"] is None and not self.random_starter:
            return True
        return state.has(SURVIVOR_ITEMS[survivor_name], self.player)

    def set_rules(self) -> None:
        for location in self.included_locations:
            self.get_location(location["name"]).access_rule = self.logic.location_rule(location["key"])
        # A goal win is the survivor's "Win as X" block, whether or not that check is in the seed.
        for survivor in self.survivors.values():
            self.get_location(f"Victory as {survivor['display']}").access_rule = \
                self.logic.location_rule(f"win:{survivor['name']}")
        for boss in self.final_bosses:
            self.get_location(f"Final boss: {boss['name']}").access_rule = self.logic.location_rule(boss["kill"])
        # Endings and final boss kills include "Can Win" (data/logic.txt).
        for ending_id in self.endings:
            self.get_location(f"Ending: {ending_id}").access_rule = self.logic.rule(self.logic.logic["endings"][ending_id])
        self.multiworld.completion_condition[self.player] = self.goal_rule()

    def goal_rule(self) -> Callable[[CollectionState], bool]:
        """Every enabled goal part: survivor wins, final bosses, exploration."""
        player, wins, bosses = self.player, self.goal, self.boss_goal
        events = sorted({env_event(self.environments[self.base_scene(target[0])]) for target in self.exploration_targets})

        def rule(state: CollectionState) -> bool:
            if wins and not state.has(VICTORY_EVENT, player, wins):
                return False
            if bosses and not state.has(FINAL_BOSS_EVENT, player, bosses):
                return False
            return state.has_all(events, player)

        return rule

    def base_scene(self, scene: str) -> str:
        return next(base for base, env in self.environments.items() if scene in env["scenes"])

    # ------------------------------------------------------------------ items

    def create_item(self, name: str) -> RoR2ChallengesItem:
        item = ITEMS_BY_NAME[name]
        progression = getattr(self, "progression_items", None)
        if item["kind"] in ("survivor", "environment", "interactable") or (progression is not None and name in progression):
            classification = ItemClassification.progression
        elif item.get("pool", {}).get("category") == "hex":
            classification = ItemClassification.filler  # negative items; still in the pool ahead of the gifts
        elif item["kind"] in ("skill", "item", "equipment", "artifact", "default_skill"):
            classification = ItemClassification.useful
        elif item["kind"] == "trap":
            classification = ItemClassification.trap
        else:
            classification = ItemClassification.filler
        return RoR2ChallengesItem(name, classification, item["id"], self.player)

    def get_filler_item_name(self) -> str:
        weights = self.active_filler_weights()
        return self.random.choices(list(weights), weights=list(weights.values()))[0]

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
            if item.get("rando_only") and not self.item_randomization:
                continue  # an item that is always available without item randomization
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
        self.starting_survivor = None
        if self.random_starter:
            starter = self.ut["starting_survivor"] if self.ut else self.random.choice(sorted(survivors))
            survivors.remove(starter)
            precollect.append(starter)
            self.starting_survivor = starter

        # Default skills: the skills each survivor starts with, and the free ones that become items.
        starting_skills, default_skills = self.starting_skills()
        precollect += starting_skills

        # Interactables: one per "Use" location in this seed, and the Newt Altar for its per-environment checks.
        interactables = [INTERACTABLES[l["key"][len("use:"):]]["item"] for l in self.included_locations
                         if l["kind"] == "use" and INTERACTABLES[l["key"][len("use:"):]]["item"]]
        if self.interactable_shuffle and self.newt_altars_per_environment:
            interactables.append(self.interactable_item("NewtAltar"))

        core = survivors + environments + interactables
        optional = {kind: self.available_items(kind) for kind in ("item", "equipment", "skill", "artifact")}
        optional["skill"] = [name for name in optional["skill"] if name not in starting_skills]
        optional["default_skill"] = default_skills
        for kind in optional:
            self.random.shuffle(optional[kind])
        # Item randomization: the starting pool goes to the starting inventory.
        self.starting_items = []
        if self.item_randomization:
            self.starting_items = self.starting_item_pool(optional["item"] + optional["equipment"])
            for kind in ("item", "equipment"):
                optional[kind] = [name for name in optional[kind] if name not in self.starting_items]
        core_optional = [name for kind in ("item", "equipment", "skill", "artifact", "default_skill")
                         for name in optional[kind]]
        pool = core + core_optional

        # Excluded locations (grind challenges without progression) may only hold filler, so non-filler
        # items must fit in the remaining locations. Move the least important to the starting inventory.
        no_progression = self.options.grind_challenges == self.options.grind_challenges.option_no_progression
        excluded = sum(1 for l in self.included_locations if "grind" in l["tags"]) if no_progression else 0
        capacity = location_count - excluded
        # Too few locations: the starting item pool grows first (random items of any kind; holding
        # more never breaks logic, so items logic counts may move too).
        # This also leaves room for one of every filler kind.
        reserve = self.filler_reserve()
        item_room = min(capacity, location_count - reserve)
        if self.item_randomization and len(pool) > item_room and not self.ut:
            extra = [name for kind in ("item", "equipment") for name in optional[kind]]
            self.random.shuffle(extra)
            extra = extra[:len(pool) - item_room]
            for name in extra:
                pool.remove(name)
            self.starting_items += extra
            for kind in ("item", "equipment"):
                optional[kind] = [name for name in optional[kind] if name not in extra]
        precollect += self.starting_items
        for kind in ("artifact", "skill", "item", "equipment", "default_skill"):
            for name in optional[kind]:
                if len(pool) <= capacity:
                    break
                if name not in self.progression_items:
                    pool.remove(name)
                    precollect.append(name)
        # Still too many (wins need a skill of every family, so the default skill lock makes most skills
        # progression): start with some of those skills instead. Holding more never breaks logic.
        for kind in ("default_skill", "skill"):
            for name in optional[kind]:
                if len(pool) <= capacity:
                    break
                if name in pool:
                    pool.remove(name)
                    precollect.append(name)
        if len(pool) > capacity:
            raise OptionError(f"{self.player_name}: only {location_count} locations for {len(pool)} required items. "
                              "Enable more challenge categories or kill checks.")

        skins = self.available_items("skin")
        self.random.shuffle(skins)
        if self.options.skins == self.options.skins.option_fill:
            room = max(0, location_count - len(pool) - reserve)
            pool += skins[:room]
            precollect += skins[room:]
        else:
            precollect += skins

        filler = location_count - len(pool)
        traps = self.trap_names(self.trap_count(filler))
        pool += traps + self.filler_names(filler - len(traps))
        self.multiworld.itempool += [self.create_item(name) for name in pool]
        for name in precollect:
            self.multiworld.push_precollected(self.create_item(name))
        self.place_secondary_early(pool, precollect)

    def place_secondary_early(self, pool: list[str], precollect: list[str]) -> None:
        """
        When logic expects a secondary skill before a stage is completed (default skill lock), one for a survivor
        you start with goes to a check of your own on the first stage, so nobody waits for it in a multiworld.
        """
        if not self.logic.stage_needs_secondary or self.ut:
            return
        starters = [name for name, survivor in sorted(self.survivors.items())
                    if (SURVIVOR_ITEMS[name] == self.starting_survivor if self.random_starter else survivor["unlockable"] is None)]
        owned = {*precollect, *self.options.start_inventory.value}
        secondaries = [skill for name in starters for skill in self.logic.secondaries[name]]
        candidates = [skill for skill in secondaries if skill in pool]
        if candidates and not owned & set(secondaries):
            self.multiworld.local_early_items[self.player][self.random.choice(candidates)] = 1

    def starting_item_pool(self, candidates: list[str]) -> list[str]:
        """
        Item randomization: the starting pool, the starting_item_pool count of each category drawn at
        random. With Survivors of the Void, a category with void pairs (common, uncommon, legendary)
        includes one. Universal Tracker takes the original's (it also holds the items added for room).
        """
        if self.ut:
            return [name for name in self.ut.get("starting_items", []) if name in candidates]
        chosen = []
        void_pairs = "DLC1" in self.enabled_expansions
        minimums = self.options.starting_item_pool
        for category in STARTING_POOL_KEYS:
            # A kind left out of the option keeps its default; every kind starts with at least one.
            count = max(1, minimums.value.get(category, minimums.default[category]))
            names = sorted(name for name in candidates if ITEMS_BY_NAME[name]["pool"]["category"] == category)
            if count <= 0 or not names:
                continue
            self.random.shuffle(names)
            pair = next((name for name in names if ITEMS_BY_NAME[name]["pool"]["void_pair"]), None) if void_pairs else None
            if pair is not None:
                names.remove(pair)
                names.insert(0, pair)
            chosen += names[:count]
        return chosen

    def item_pool_data(self) -> dict[str, list[str]]:
        """Item randomization: each Archipelago item -> the game items and equipment it unlocks."""
        if not self.item_randomization:
            return {}
        return {str(item["id"]): [m["name"] for m in item["pool"]["members"] if self.expansions_enabled([m["expansion"]])]
                for item in CATALOG["items"] if "pool" in item and self.expansions_enabled(item["expansions"])}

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
                if self.ut:
                    # The original picks, from the slot data's starting variant of each family.
                    starts = self.ut["skill_starts"]
                    picks = []
                    for family in families:
                        pick = next((v for v in variants if family in starts and v["index"] == starts[family]), None)
                        if pick is not None and pick not in picks:
                            picks.append(pick)
                elif mode == "primary" and not shuffle:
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

    def active_filler_weights(self) -> dict[str, int]:
        """The filler kinds this seed can have, with their weights (Lunar Coins if every weight is 0)."""
        weights = {item["name"]: self.options.filler_weights.value.get(item["name"], 0) for item in CATALOG["items"]
                   if item["kind"] == "filler"}
        return {name: weights[name] for name in sorted(weights) if weights[name] > 0} or {FILLER_ITEM: 1}

    def trap_count(self, slots: int) -> int:
        """Traps among this many filler slots. Below 100%, one of every filler kind comes first."""
        percentage = self.options.trap_percentage.value
        traps = round(slots * percentage / 100)
        return traps if percentage == 100 else min(traps, max(0, slots - len(self.active_filler_weights())))

    def filler_reserve(self) -> int:
        """
        Slots kept free of items that can start unlocked instead (skins, the growing starting item pool):
        one per filler kind plus the traps' share, at most as many traps as filler. 0 if all of it is traps.
        """
        percentage = self.options.trap_percentage.value
        kinds = len(self.active_filler_weights())
        if percentage == 100:
            return 0
        return min(2 * kinds, math.ceil(kinds * 100 / (100 - percentage)))

    def filler_names(self, count: int) -> list[str]:
        """
        count filler items: one of every kind first (the likeliest win if there is no room for all), the
        rest picked by the filler weights.
        """
        weights = self.active_filler_weights()
        if count <= 0:
            return []
        names = sorted(weights, key=lambda name: -weights[name])[:count]
        return names + self.random.choices(list(weights), weights=list(weights.values()), k=count - len(names))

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

    def scene_locations(self, kind: str) -> dict[str, str]:
        """Scene -> location key, for the checks of that kind (visit, stage_complete, newt_altar) in this seed."""
        result = {}
        for location in self.included_locations:
            if location["kind"] != kind:
                continue
            base = location["visit_base"]
            env = self.environments[base]
            scenes = [s for s in location["visit_scenes"] if self.expansions_enabled([env["scene_expansions"][s]])]
            if self.options.split_variants and ":env:" in location["key"]:
                scenes = [base]
            for scene in scenes:
                result[scene] = location["key"]
        return result

    def pool_summary(self) -> list[tuple[str, Counter[str]]]:
        """What this player's items are, wherever they ended up: (kind, item name -> count) for the spoiler log."""
        placed = Counter(location.item.name for location in self.multiworld.get_locations()
                         if location.item and location.item.code is not None and location.item.player == self.player)
        kinds: dict[str, Counter[str]] = {"unlocks": Counter(), "filler": Counter(), "traps": Counter()}
        for name, count in placed.items():
            kinds[{"filler": "filler", "trap": "traps"}.get(ITEMS_BY_NAME[name]["kind"], "unlocks")][name] = count
        return list(kinds.items())

    def write_item_totals(self, spoiler_handle) -> None:
        summary = self.pool_summary()
        total = sum(names.total() for _, names in summary)
        spoiler_handle.write(f"\n\nItem totals ({self.player_name}):\n")
        for label, names in summary:
            share = f" ({names.total() / total:.1%})" if total else ""
            spoiler_handle.write(f"  {label.capitalize() + ':':9}{names.total()}{share}\n")
            if label != "unlocks":
                for name, count in sorted(names.items(), key=lambda pair: (-pair[1], pair[0])):
                    spoiler_handle.write(f"    {name}: {count}\n")
        spoiler_handle.write(f"  {'Total:':9}{total}\n")

    def write_spoiler(self, spoiler_handle) -> None:
        self.write_item_totals(spoiler_handle)
        if self.options.music_randomization == self.options.music_randomization.option_per_seed:
            titles = CATALOG["music"]["titles"]
            spoiler_handle.write(f"\n\nMusic ({self.player_name}):\n")
            for slot in self.music_data()["slots"]:
                spoiler_handle.write(f"  {slot['kind'].capitalize()} - {self.music_slot_name(slot['id'])}: "
                                     f"{titles[slot['track']]} -> {titles[slot['assigned']]}\n")
        if self.artifact_codes:
            symbols = {"C": "Circle", "T": "Triangle", "D": "Diamond", "S": "Square"}
            spoiler_handle.write(f"\n\nArtifact codes ({self.player_name}), row by row:\n")
            names = {location["key"]: location["name"] for location in self.included_locations}
            for key, code in self.artifact_codes.items():
                rows = [" ".join(symbols[symbol] for symbol in code[row:row + 3]) for row in (0, 3, 6)]
                spoiler_handle.write(f"  {names[key]}: {' / '.join(rows)}\n")
        if self.monster_sources:
            spoiler_handle.write(f"\n\nMonster shuffle ({self.player_name}):\n")
            for scene in self.monster_sources["bosses"]:
                parts = [f"{kind} of {env_region_name(self.environments[sources[scene]])}"
                         for kind, sources in self.monster_sources.items()]
                spoiler_handle.write(f"  {env_region_name(self.environments[scene])}: {', '.join(parts)}\n")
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
            # Universal Tracker: what regenerating this world needs (see generate_early).
            "ut": {
                "options": self.options.as_dict(*UT_OPTIONS),
                "tiers": self.tiers,
                "starting_environment": self.starting_environment,
                "starting_survivor": self.starting_survivor,
                "skill_starts": self.skill_starts,
                "starting_items": self.starting_items,
                "artifact_codes": self.artifact_codes,
                "monster_sources": self.monster_sources,
            },
            "goal_survivor_wins": self.goal,
            "goal_final_bosses": self.boss_goal,
            "final_boss_bodies": {body: key for body, key in CATALOG["kill_bodies"].items()
                                  if key in {b["kill"] for b in self.final_bosses}},
            "goal_exploration": self.exploration_targets,
            "visit_locations": self.scene_locations("visit"),
            "complete_locations": self.scene_locations("stage_complete"),
            # Per-environment Newt Altar checks (the altars are free then); empty when off.
            "newt_altar_locations": self.scene_locations("newt_altar"),
            # Artifact code checks: the seed's code of each, and the scenes with its tablet; empty when off.
            "artifact_codes": {key: {"code": code, **CATALOG["artifact_codes"]["tablets"][key]}
                               for key, code in self.artifact_codes.items()},
            "code_generators": CATALOG["artifact_codes"]["generators"],
            # Newt Shop checks: each stand's scene, number there and price; empty when off.
            "newt_shop": {l["key"]: CATALOG["newt_shop"]["stands"][l["key"]] for l in self.included_locations
                          if l["kind"] == "newt_shop"},
            "key_items": CATALOG["newt_shop"]["key_items"],
            # Monster shuffle: "bosses" (and "monsters") -> environment -> the one whose list it has; "pools" the
            # game's monster lists of each, normal and after looping (or null). Empty when off.
            "monster_shuffle": {**self.monster_sources, "pools": {
                scene: [entry["pool"], entry["loop_pool"] if self.expansions_enabled([entry["loop_expansion"]]) else None]
                for scene, entry in CATALOG["monster_lists"].items() if scene in self.environments}}
            if self.monster_sources else {},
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
            "death_link": bool(self.options.death_link),
            "gated_scenes": gated_scenes,
            "locations": {l["key"]: l["id"] for l in self.included_locations},
            "items": {str(i["id"]): i["payload"] for i in CATALOG["items"]},
            # Item randomization (M13): Archipelago item id -> the game items/equipment it unlocks; every
            # game item named here is locked until one of its items is received. Empty when off.
            "item_pool": self.item_pool_data(),
            "kill_bodies": {body: key for body, key in CATALOG["kill_bodies"].items() if key in included_kills},
            # Elite kills: elite type -> the game's EliteDefs that count ("RoR2Content.Fire", ...).
            "elites": {ident: defs for ident, defs in CATALOG["elites"].items()
                       if f"elite:{ident}" in {l["key"] for l in self.included_locations}},
            # The in-game tracker: this seed's logic, simplified (Logic.tracker_data). Visits are left
            # out: arriving is the check.
            "tracker": self.logic.tracker_data([l["key"] for l in self.included_locations if l["kind"] != "visit"],
                                               {card: f"use:{kind}" for kind, data in INTERACTABLES.items()
                                                for card in data["spawn_cards"] if card.startswith("iscBroken")}),
        }
