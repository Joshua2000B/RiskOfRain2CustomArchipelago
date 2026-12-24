import json
import random
import unittest
from typing import Any

from BaseClasses import CollectionState, MultiWorld
from test.general import gen_steps, setup_multiworld
from worlds.AutoWorld import call_all

from ..world import RoR2ChallengesWorld

ALL_DLC = {"dlc_survivors_of_the_void": True, "dlc_seekers_of_the_storm": True,
           "dlc_alloyed_collective": True, "dlc_hallowed_concepts": True}

OPTION_SETS: list[dict[str, Any]] = [
    {},
    {**ALL_DLC, "stage_tier_shuffle": True, "starting_survivors": "random_single", "default_skill_lock": True,
     "default_skill_shuffle": True, "interactable_shuffle": True, "visit_checks": True, "goal_final_bosses": 2,
     "goal_exploration": True, "newt_altar_checks": "per_environment", "kill_checks": ["normal_monsters", "special_monsters", "elites"]},
    {**ALL_DLC, "default_skill_shuffle": True, "logic_difficulty": "hard", "interactable_shuffle": True,
     "split_variants": True, "visit_checks": True, "artifact_code_checks": True, "newt_shop": True, "monster_shuffle": "all", "accepted_endings": ["mithrix", "voidling"]},
    {**ALL_DLC, "item_randomization": True},
]


def regenerate(slot_data: dict[str, Any], seed: int) -> MultiWorld:
    """What Universal Tracker does without a YAML: default options, the slot data passed through."""
    multiworld = setup_multiworld(RoR2ChallengesWorld, steps=(), seed=seed)
    multiworld.re_gen_passthrough = {RoR2ChallengesWorld.game: RoR2ChallengesWorld.interpret_slot_data(slot_data)}
    for step in gen_steps:
        call_all(multiworld, step)
    return multiworld


def reachable(multiworld: MultiWorld, items: list[str]) -> set[str]:
    world = multiworld.worlds[1]
    state = CollectionState(multiworld)
    for name in items:
        state.collect(world.create_item(name), True)
    state.sweep_for_advancements()
    return {location.name for location in multiworld.get_locations(1)
            if location.address is not None and location.can_reach(state)}


class TestUniversalTracker(unittest.TestCase):
    def test_regeneration_matches_the_original(self) -> None:
        for index, options in enumerate(OPTION_SETS):
            with self.subTest(options=index):
                original = setup_multiworld(RoR2ChallengesWorld, steps=gen_steps, seed=1000 + index, options=options)
                world = original.worlds[1]
                # Slot data travels as JSON.
                slot_data = json.loads(json.dumps(world.fill_slot_data()))
                copy = regenerate(slot_data, seed=9000 + index)
                twin = copy.worlds[1]

                self.assertEqual(twin.tiers, world.tiers)
                self.assertEqual(sorted(i.name for i in copy.precollected_items[1]),
                                 sorted(i.name for i in original.precollected_items[1]))
                self.assertEqual({l.name for l in copy.get_locations(1) if l.address is not None},
                                 {l.name for l in original.get_locations(1) if l.address is not None})

                pool = sorted(i.name for i in original.itempool)
                rng = random.Random(index)
                for fraction in (0.0, 0.25, 0.5, 0.75, 1.0):
                    items = rng.sample(pool, round(len(pool) * fraction))
                    self.assertEqual(reachable(copy, items), reachable(original, items), f"{fraction:.0%} of the pool")
