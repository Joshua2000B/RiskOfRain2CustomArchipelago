from collections import Counter

from .bases import RoR2ChallengesTestBase
from ..options import STARTING_POOL_KEYS
from ..world import CATALOG, ITEMS_BY_NAME

ALL_DLC = {"dlc_survivors_of_the_void": True, "dlc_seekers_of_the_storm": True,
           "dlc_alloyed_collective": True, "dlc_hallowed_concepts": True}
MAX = {"starting_survivors": "random_single", "challenge_categories": ["general", "survivor_unlocks", "skills", "skins",
                                                                       "artifacts"],
       "excluded_challenge_tags": [], "grind_challenges": "normal", "visit_checks": True, "split_variants": True,
       "interactable_shuffle": True, "default_skill_lock": True, "default_skill_shuffle": True, "skins": "fill"}
POOLED = [item for item in CATALOG["items"] if "pool" in item]


class ItemRandomizationBase(RoR2ChallengesTestBase):
    def pooled_names(self) -> set[str]:
        world = self.world
        return {item["name"] for item in POOLED if world.expansions_enabled(item["expansions"])
                and (item.get("rando_only") is not True or world.item_randomization)}

    def starting_names(self) -> list[str]:
        return [item.name for item in self.multiworld.precollected_items[self.player]]

    def pool_names(self) -> list[str]:
        return [item.name for item in self.multiworld.itempool if item.player == self.player]


class TestItemRandomizationOff(ItemRandomizationBase):
    options = dict(ALL_DLC)

    def test_only_the_unlock_items(self) -> None:
        names = set(self.pool_names()) | set(self.starting_names())
        self.assertFalse(any(item["name"] in names for item in POOLED if item.get("rando_only")))
        self.assertEqual(self.world.fill_slot_data()["item_pool"], {})


class TestItemRandomizationAllDLC(ItemRandomizationBase):
    options = {**ALL_DLC, "item_randomization": True}

    def test_every_pool_item_once(self) -> None:
        placed = Counter(name for name in self.pool_names() + self.starting_names() if name in self.pooled_names())
        self.assertEqual(set(placed), self.pooled_names())
        self.assertEqual(set(placed.values()), {1})

    def test_starting_pool_minimums(self) -> None:
        starting = [ITEMS_BY_NAME[name] for name in self.starting_names() if name in self.pooled_names()]
        counts = Counter(item["pool"]["category"] for item in starting)
        minimums = self.world.options.starting_item_pool.value
        for category in STARTING_POOL_KEYS:
            self.assertGreaterEqual(counts[category], minimums.get(category, 0), category)
        for category in ("common", "uncommon", "legendary"):
            self.assertTrue(any(item["pool"]["void_pair"] for item in starting if item["pool"]["category"] == category),
                            category)

    def test_slot_data_lists_every_member(self) -> None:
        pool = self.world.fill_slot_data()["item_pool"]
        self.assertEqual(set(pool), {str(ITEMS_BY_NAME[name]["id"]) for name in self.pooled_names()})
        members = [m for names in pool.values() for m in names]
        self.assertEqual(len(members), len(set(members)))
        self.assertIn("BearVoid", pool[str(ITEMS_BY_NAME["Unlock: Tougher Times"]["id"])])
        self.assertEqual(len(members), 206)


class TestItemRandomizationBaseGame(ItemRandomizationBase):
    options = {"item_randomization": True}

    def test_no_dlc_items_and_no_void_members(self) -> None:
        self.assertEqual(len(self.pooled_names()), 103)
        for names in self.world.fill_slot_data()["item_pool"].values():
            self.assertFalse(any(name.endswith("Void") for name in names), names)
        starting = Counter(ITEMS_BY_NAME[name]["pool"]["category"] for name in self.starting_names()
                           if name in self.pooled_names())
        self.assertEqual(starting["hex"] + starting["page"] + starting["hallowed"], 0)


class TestItemRandomizationMax(ItemRandomizationBase):
    options = {**ALL_DLC, **MAX, "item_randomization": True}

    def test_minimum_pool_and_room_for_filler(self) -> None:
        starting = [name for name in self.starting_names() if name in self.pooled_names()]
        self.assertEqual(len(starting), sum(self.world.options.starting_item_pool.value.values()))
        kinds = Counter(ITEMS_BY_NAME[name]["kind"] for name in self.pool_names())
        self.assertGreater(kinds["filler"] + kinds["trap"], 0)
