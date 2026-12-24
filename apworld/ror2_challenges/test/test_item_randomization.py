from collections import Counter
from io import StringIO

from BaseClasses import ItemClassification

from .bases import RoR2ChallengesTestBase
from ..options import FILLER_NAMES, STARTING_POOL_KEYS
from ..world import CATALOG, ITEMS_BY_NAME

ALL_DLC = {"dlc_survivors_of_the_void": True, "dlc_seekers_of_the_storm": True,
           "dlc_alloyed_collective": True, "dlc_hallowed_concepts": True}
MAX = {"starting_survivors": "random_single", "challenge_categories": ["general", "survivor_unlocks", "skills", "skins",
                                                                       "artifacts"],
       "excluded_challenge_tags": [], "grind_challenges": "normal", "visit_checks": True, "split_variants": True, "stage_complete_checks": True,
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

    def test_one_of_every_filler_kind(self) -> None:
        self.assertLessEqual(set(FILLER_NAMES), set(self.pool_names()))

    def test_hexes_are_filler(self) -> None:
        # Two are progression: they summon Mimics and Poltergeists, which are kill checks.
        hexes = [item["name"] for item in POOLED if item["pool"]["category"] == "hex"]
        self.assertEqual(len(hexes), 14)
        summoners = {"Unlock: Hex of Mimicry", "Unlock: Hex of Haunting"}
        self.assertLessEqual(summoners, set(hexes))
        for name in hexes:
            expected = ItemClassification.progression if name in summoners else ItemClassification.filler
            self.assertEqual(self.world.create_item(name).classification, expected, name)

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
        self.assertLessEqual(set(FILLER_NAMES), set(self.pool_names()))


class TestItemRandomizationLogic(ItemRandomizationBase):
    options = {**ALL_DLC, "item_randomization": True}

    def test_beads_of_fealty_not_mercenary(self) -> None:
        rule = self.world.logic.rule(self.world.logic.logic["environments"]["limbo"])
        state = self.multiworld.get_all_state(False)
        self.assertTrue(rule(state))
        state.remove(self.world.create_item("Unlock: Beads of Fealty"))
        self.assertFalse(rule(state))
        self.assertIn("Unlock: Beads of Fealty", self.world.progression_items)

    def test_win_needs_enough_items(self) -> None:
        logic = self.world.logic
        chest = logic.rule(["loc", "use:LegendaryChest"])  # the chest part of Can Win, which items don't touch
        win = logic.rule(logic.logic["endings"][self.world.accepted_endings[0]])
        state = self.multiworld.get_all_state(False)
        self.assertTrue(win(state))
        commons = [i["name"] for i in CATALOG["items"] if i.get("pool", {}).get("category") == "common"]
        for name in commons[:16]:  # 35 commons: 19 left, the rule needs 20
            state.remove(self.world.create_item(name))
        self.assertTrue(chest(state))
        self.assertFalse(win(state))

    def test_counts_and_kinds(self) -> None:
        logic = self.world.logic
        state = self.multiworld.get_all_state(False)
        rapidfire = next(l["key"] for l in CATALOG["locations"] if l["name"] == "Rapidfire")
        self.assertTrue(logic.location_rule(rapidfire)(state))
        for name in ("Unlock: Soldier's Syringe", "Unlock: Mocha", "Unlock: Bolstering Lantern", "Unlock: Warbanner",
                     "Unlock: Predatory Instincts", "Unlock: War Horn", "Unlock: Berzerker's Pauldron", "Unlock: Gorag's Opus"):
            state.remove(self.world.create_item(name))
        self.assertFalse(logic.location_rule(rapidfire)(state))


    def test_equipment_drone_needs_an_equipment(self) -> None:
        logic = self.world.logic
        state = self.multiworld.get_all_state(False)
        drone = next(l["key"] for l in CATALOG["locations"] if l["name"] == "Repair Equipment Drone")
        self.assertTrue(logic.location_rule(drone)(state))
        for item in CATALOG["items"]:
            if item.get("pool", {}).get("category") in ("equipment", "lunar_equipment"):
                state.remove(self.world.create_item(item["name"]))
        self.assertFalse(logic.location_rule(drone)(state))


class TestEquipmentDroneSources(ItemRandomizationBase):
    options = {**ALL_DLC, "item_randomization": True, "interactable_shuffle": True}

    def test_somewhere_to_get_an_equipment(self) -> None:
        logic = self.world.logic
        drone = logic.location_rule(next(l["key"] for l in CATALOG["locations"] if l["name"] == "Repair Equipment Drone"))
        state = self.multiworld.get_all_state(False)
        self.assertTrue(drone(state))
        for name in ("Interactable: Equipment Barrel", "Interactable: Multishop Terminal (Equipment)"):
            state.remove(self.world.create_item(name))
        self.assertTrue(drone(state))  # a lunar pod with a lunar equipment unlocked
        for item in CATALOG["items"]:
            if item.get("pool", {}).get("category") == "lunar_equipment":
                state.remove(self.world.create_item(item["name"]))
        self.assertFalse(drone(state))
        state.collect(self.world.create_item("Interactable: Equipment Barrel"), True)
        self.assertTrue(drone(state))


class TestLunarItemsNeedASource(RoR2ChallengesTestBase):
    def test_every_lunar_item_with_a_pod_or_the_bazaar(self) -> None:
        lunar = {item["name"] for item in POOLED if item["pool"]["category"] in ("lunar", "lunar_equipment")}
        source = ["run", ["or", ["loc", "use:LunarPod"], ["env", "bazaar"]]]
        unguarded = []

        def walk(node, guarded, where):
            if not isinstance(node, list) or not node:
                return
            if node[0] == "item" and node[1] in lunar and not guarded:
                unguarded.append((where, node[1]))
            if node[0] == "and" and source in node[1:]:
                guarded = True
            for child in node[1:]:
                walk(child, guarded, where)

        for logic in (CATALOG["logic"], *CATALOG["logic_difficulty"].values()):
            for section in ("locations", "environments", "endings"):
                for key, entry in logic[section].items():
                    walk(entry.get("requires") if isinstance(entry, dict) else entry, False, key)
        self.assertEqual(unguarded, [])


class TestGupSplits(RoR2ChallengesTestBase):
    options = dict(ALL_DLC)

    def test_gip_and_geep_where_gup_spawns(self) -> None:
        locations = self.world.logic.logic["locations"]

        def places(key: str) -> set:
            return {(s[1], tuple(s[3])) for s in locations[key]["spawns"] if s[0] == "place" and s[2] == 0}

        self.assertTrue(places("kill:GupBody"))
        for key, parent in (("kill:GeepBody", "kill:GupBody"), ("kill:GipBody", "kill:GeepBody")):
            self.assertTrue(places(key), key)  # Verdant Falls has them on their own
            self.assertIn(["loc", parent], locations[key]["spawns"])


class TestItemRandomizationOffLogic(ItemRandomizationBase):
    options = dict(ALL_DLC)

    def test_beads_means_mercenary(self) -> None:
        rule = self.world.logic.rule(self.world.logic.logic["environments"]["limbo"])
        state = self.multiworld.get_all_state(False)
        self.assertTrue(rule(state))
        state.remove(self.world.create_item("Survivor: Mercenary"))
        self.assertFalse(rule(state))
        self.assertNotIn("Unlock: Soldier's Syringe", self.world.progression_items)


class TestStartingPoolMinimum(ItemRandomizationBase):
    options = {**ALL_DLC, "item_randomization": True,
               "starting_item_pool": {"common": 1, "uncommon": 1, "legendary": 1}}

    def test_every_kind_at_least_one(self) -> None:
        starting = Counter(ITEMS_BY_NAME[name]["pool"]["category"] for name in self.starting_names()
                           if name in self.pooled_names())
        for category in STARTING_POOL_KEYS:
            self.assertGreaterEqual(starting[category], 1, category)


class TestSpoilerItemTotals(ItemRandomizationBase):
    options = ItemRandomizationBase.options | {"item_randomization": True, "trap_percentage": 30}

    def test_totals_match_the_pool(self) -> None:
        # Before the fill, the items are still in the pool: place them anywhere.
        for location, item in zip(self.multiworld.get_unfilled_locations(self.player), self.multiworld.itempool, strict=True):
            location.item = item
        out = StringIO()
        self.world.write_item_totals(out)
        kinds = Counter(ITEMS_BY_NAME[item.name]["kind"] for item in self.multiworld.itempool)
        totals = {parts[0]: int(parts[1]) for line in out.getvalue().splitlines()
                  if len(parts := line.split()) >= 2 and line.startswith("  ") and line[2] != " "}
        self.assertEqual(totals["Filler:"], kinds["filler"])
        self.assertEqual(totals["Traps:"], kinds["trap"])
        self.assertEqual(totals["Total:"], len(self.world.included_locations))
        self.assertGreater(kinds["trap"], 0)
