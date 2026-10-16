from collections.abc import Mapping
from typing import Any

from BaseClasses import CollectionState, Item, ItemClassification, Location, Region, Tutorial
from worlds.AutoWorld import WebWorld, World

from . import data
from .options import RoR2ChallengesOptions

GAME = "Risk of Rain 2 Challenges"
CATALOG_VERSION = "m2-1"
VICTORY_EVENT = "Survivor Victory"


class RoR2ChallengesItem(Item):
    game = GAME


class RoR2ChallengesLocation(Location):
    game = GAME


class RoR2ChallengesWeb(WebWorld):
    theme = "ice"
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
    Risk of Rain 2, randomized around its challenges: completing challenges, killing bosses and winning
    runs sends checks, and the survivors, skills and items those challenges normally unlock are shuffled
    into the multiworld. Win runs with enough different survivors to reach your goal.
    """
    game = GAME
    web = RoR2ChallengesWeb()
    options_dataclass = RoR2ChallengesOptions
    options: RoR2ChallengesOptions

    item_name_to_id = {name: item.id for name, item in data.ITEMS.items()}
    location_name_to_id = {name: location.id for name, location in data.LOCATIONS.items()}
    item_name_groups = {
        "Survivors": {name for name in data.ITEMS if name.startswith("Survivor: ")},
        "Skills": {name for name in data.ITEMS if name.startswith("Skill: ")},
        "Unlocks": {name for name in data.ITEMS if name.startswith("Unlock: ")},
    }
    location_name_groups = {
        "Challenges": set(data.CHALLENGES),
        "Survivor Wins": set(data.SURVIVOR_WINS),
    }

    def create_regions(self) -> None:
        menu = Region("Menu", self.player, self.multiworld)
        petrichor = Region("Petrichor V", self.player, self.multiworld)
        self.multiworld.regions += [menu, petrichor]
        menu.connect(petrichor, "Start a run")

        for name, location in data.LOCATIONS.items():
            petrichor.locations.append(RoR2ChallengesLocation(self.player, name, location.id, petrichor))

        # One event per survivor; the goal counts them.
        for survivor in data.SURVIVORS:
            event = RoR2ChallengesLocation(self.player, f"Victory as {survivor.display_name}", None, petrichor)
            event.place_locked_item(RoR2ChallengesItem(VICTORY_EVENT, ItemClassification.progression, None, self.player))
            petrichor.locations.append(event)

    def create_item(self, name: str) -> RoR2ChallengesItem:
        item = data.ITEMS[name]
        return RoR2ChallengesItem(name, item.classification, item.id, self.player)

    def get_filler_item_name(self) -> str:
        return data.FILLER_ITEM

    def create_items(self) -> None:
        pool = [self.create_item(name) for name in data.ITEMS if name != data.FILLER_ITEM]
        location_count = len(data.LOCATIONS)
        pool += [self.create_filler() for _ in range(location_count - len(pool))]
        self.multiworld.itempool += pool

    def can_play(self, state: CollectionState, survivor_name: str) -> bool:
        survivor = data.SURVIVOR_BY_NAME[survivor_name]
        return survivor.item is None or state.has(survivor.item, self.player)

    def set_rules(self) -> None:
        for name, location in data.LOCATIONS.items():
            if location.survivor:
                self.get_location(name).access_rule = \
                    lambda state, survivor=location.survivor: self.can_play(state, survivor)
        for survivor in data.SURVIVORS:
            self.get_location(f"Victory as {survivor.display_name}").access_rule = \
                lambda state, survivor=survivor.name: self.can_play(state, survivor)

        goal = self.options.goal_survivor_wins.value
        self.multiworld.completion_condition[self.player] = lambda state: state.has(VICTORY_EVENT, self.player, goal)

    def fill_slot_data(self) -> Mapping[str, Any]:
        return {
            "catalog_version": CATALOG_VERSION,
            "goal_survivor_wins": self.options.goal_survivor_wins.value,
            # The client maps game events to locations and items to effects with these tables.
            "locations": {location.key: location.id for location in data.LOCATIONS.values()},
            "items": {str(item.id): item.payload for item in data.ITEMS.values()},
        }
