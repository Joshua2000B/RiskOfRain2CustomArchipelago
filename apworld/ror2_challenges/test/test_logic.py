import unittest

from test.general import setup_multiworld

from .bases import RoR2ChallengesTestBase
from ..world import CATALOG, RoR2ChallengesWorld


class TestDefaults(RoR2ChallengesTestBase):
    def test_default_survivors_need_no_survivor_item(self) -> None:
        self.collect_by_name(["Environment: Commencement", "Environment: Sky Meadow", "Environment: Abyssal Depths",
                              "Environment: Rallypoint Delta", "Environment: Wetland Aspect",
                              "Environment: Titanic Plains", "Environment: Distant Roost", "Environment: Verdant Falls"])
        self.assertTrue(self.can_reach_location("Win as Commando"))
        self.assertFalse(self.can_reach_location("Win as Artificer"))

    def test_survivor_skill_challenges_need_the_survivor(self) -> None:
        self.assertAccessDependency(["Artificer: Massacre"], [["Survivor: Artificer"]], only_check_listed=True)

    def test_environment_challenges_need_the_environment(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Distant Roost", "Environment: Verdant Falls",
                              "Survivor: Engineer"])
        self.assertFalse(self.can_reach_location("Death Do Us Part"))
        self.collect_by_name(["Environment: Abandoned Aqueduct"])
        self.assertTrue(self.can_reach_location("Death Do Us Part"))

    def test_no_dying_challenges(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertNotIn("I Love Dying!", names)
        self.assertNotIn("Learning Process", names)

    def test_mithrix_needs_the_route_to_commencement(self) -> None:
        tiers = ["Environment: Titanic Plains", "Environment: Wetland Aspect", "Environment: Rallypoint Delta",
                 "Environment: Abyssal Depths", "Environment: Sky Meadow"]
        self.collect_by_name(tiers)
        self.assertFalse(self.can_reach_location("Defeat Mithrix"))
        self.collect_by_name(["Environment: Commencement"])
        self.assertTrue(self.can_reach_location("Defeat Mithrix"))

    def test_death_link_is_off(self) -> None:
        self.assertFalse(self.world.fill_slot_data()["death_link"])

    def test_a_moment_whole_needs_mercenary_for_beads(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Wetland Aspect", "Environment: Rallypoint Delta",
                              "Environment: Abyssal Depths", "Environment: Sky Meadow", "Environment: A Moment, Fractured",
                              "Environment: A Moment, Whole"])
        self.assertFalse(self.can_reach_location("Defeat Twisted Scavenger"))
        self.collect_by_name(["Survivor: Mercenary"])
        self.assertTrue(self.can_reach_location("Defeat Twisted Scavenger"))


class TestKillsAndStages(RoR2ChallengesTestBase):
    """Regressions from the M3 playtest."""
    early = ["Environment: Titanic Plains", "Environment: Distant Roost", "Environment: Verdant Falls",
             "Environment: Wetland Aspect", "Environment: Abandoned Aqueduct"]

    def test_imp_overlord_needs_a_stage_three_environment(self) -> None:
        self.collect_by_name(self.early)
        self.assertFalse(self.can_reach_location("Defeat Imp Overlord"))
        self.collect_by_name(["Environment: Rallypoint Delta"])
        self.assertTrue(self.can_reach_location("Defeat Imp Overlord"))

    def test_gotcha_needs_mul_t_preon_and_an_imp_overlord(self) -> None:
        self.collect_by_name(self.early + ["Survivor: MUL-T", "Unlock: Preon Accumulator"])
        self.assertFalse(self.can_reach_location("MUL-T: Gotcha!"))
        self.collect_by_name(["Environment: Scorched Acres"])
        self.assertTrue(self.can_reach_location("MUL-T: Gotcha!"))

    def test_reached_stage_three_means_standing_on_stage_three(self) -> None:
        self.collect_by_name(self.early)
        self.assertFalse(self.can_reach_location("Warrior"))
        self.collect_by_name(["Environment: Rallypoint Delta"])
        self.assertTrue(self.can_reach_location("Warrior"))

    def test_early_monsters_and_looping_scavengers(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains"])
        self.assertTrue(self.can_reach_location("Defeat Beetle"))
        self.collect_by_name(["Environment: Wetland Aspect", "Environment: Rallypoint Delta", "Environment: Siren's Call"])
        self.assertFalse(self.can_reach_location("Defeat Scavenger"))
        self.collect_by_name(["Environment: Sky Meadow"])
        self.assertTrue(self.can_reach_location("Defeat Scavenger"))


class TestNoKillChecks(RoR2ChallengesTestBase):
    options = {"kill_checks": []}

    def test_no_kill_locations(self) -> None:
        self.assertFalse(any(location.name.startswith("Defeat ") for location in self.multiworld.get_locations(self.player)))


class TestDyingChallenges(RoR2ChallengesTestBase):
    options = {"excluded_challenge_tags": ["online"]}

    def test_dying_challenges_only_when_asked(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertIn("I Love Dying!", names)
        self.assertIn("Learning Process", names)

    def test_dying_tags(self) -> None:
        dying = {location["name"] for location in CATALOG["locations"] if "dying" in location["tags"]}
        self.assertEqual(dying, {"I Love Dying!", "Learning Process", "Warm For Life"})


class TestNoEnvironmentShuffle(RoR2ChallengesTestBase):
    options = {"environment_shuffle": False}

    def test_no_environment_items(self) -> None:
        names = {item.name for item in self.multiworld.itempool}
        self.assertFalse(any(name.startswith("Environment: ") for name in names))
        self.collect_by_name(["Survivor: Engineer"])
        self.assertTrue(self.can_reach_location("Death Do Us Part"))


class TestAllDLC(RoR2ChallengesTestBase):
    options = {
        "dlc_survivors_of_the_void": True,
        "dlc_seekers_of_the_storm": True,
        "dlc_alloyed_collective": True,
        "dlc_hallowed_concepts": True,
        "challenge_categories": ["general", "survivor_unlocks", "skills", "skins", "artifacts"],
        "goal_survivor_wins": 21,
    }

    def test_goal_is_capped_to_available_survivors(self) -> None:
        self.assertEqual(self.world.goal, len(self.world.survivors))


class TestMinimalChecks(RoR2ChallengesTestBase):
    options = {"challenge_categories": ["general"], "kill_checks": [], "grind_challenges": "remove"}


class TestMinimalChecksWithSkillLock(RoR2ChallengesTestBase):
    """Too few checks for every skill the wins need: some of them go to the starting inventory."""
    options = {"challenge_categories": ["general"], "kill_checks": [], "grind_challenges": "remove",
               "default_skill_lock": True}

    def test_progression_skills_start(self) -> None:
        start = {item.name for item in self.multiworld.precollected_items[self.player]}
        self.assertTrue(any(name.startswith("Skill: ") and name in self.world.progression_items for name in start))


class TestStartWithAllSkins(RoR2ChallengesTestBase):
    options = {"skins": "start_with_all"}

    def test_no_skins_in_pool(self) -> None:
        self.assertFalse(any(item.name.startswith("Skin: ") for item in self.multiworld.itempool))


ALL_DLC = {
    "dlc_survivors_of_the_void": True,
    "dlc_seekers_of_the_storm": True,
    "dlc_alloyed_collective": True,
    "dlc_hallowed_concepts": True,
}
DEFAULT_SURVIVORS = ["Commando", "Huntress", "Railgunner", "Seeker", "DroneTech", "Enforcer2"]


class TestVanillaStarters(RoR2ChallengesTestBase):
    options = dict(ALL_DLC)

    def test_default_survivors_are_not_items(self) -> None:
        names = {item.name for item in self.multiworld.itempool} | {item.name for item in self.multiworld.precollected_items[self.player]}
        self.assertNotIn("Survivor: Commando", names)
        self.assertNotIn("Survivor: Operator", names)
        self.assertEqual(self.world.fill_slot_data()["gated_survivors"], [])

    def test_no_custom_challenges(self) -> None:
        slot_data = self.world.fill_slot_data()
        self.assertEqual(slot_data["custom_challenges"], {})
        self.assertNotIn("Standard Issue", {location.name for location in self.multiworld.get_locations(self.player)})


class TestRandomStarter(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "starting_survivors": "random_single"}

    def starter(self) -> str:
        survivors = [item.name for item in self.multiworld.precollected_items[self.player] if item.name.startswith("Survivor: ")]
        self.assertEqual(len(survivors), 1)
        return survivors[0]

    def test_one_random_starter_and_the_rest_are_items(self) -> None:
        starter = self.starter()
        pool = [item.name for item in self.multiworld.itempool if item.name.startswith("Survivor: ")]
        self.assertNotIn(starter, pool)
        self.assertEqual(len(pool) + 1, len(self.world.survivors))

    def test_default_survivors_need_their_item(self) -> None:
        starter = self.starter()
        survivor = "Survivor: Huntress" if starter != "Survivor: Huntress" else "Survivor: Commando"
        self.assertAccessDependency(["Win as " + survivor[len("Survivor: "):]], [[survivor]], only_check_listed=True)

    def test_slot_data_gates_default_survivors(self) -> None:
        self.assertEqual(sorted(self.world.fill_slot_data()["gated_survivors"]), sorted(DEFAULT_SURVIVORS))

    def test_custom_challenges_are_checks(self) -> None:
        slot_data = self.world.fill_slot_data()
        self.assertEqual(len(slot_data["custom_challenges"]), len(DEFAULT_SURVIVORS))
        for key in slot_data["custom_challenges"]:
            self.assertIn(key, slot_data["locations"])


class TestDLCAccessPaths(RoR2ChallengesTestBase):
    options = dict(ALL_DLC)

    def reach(self, region: str) -> bool:
        return self.multiworld.state.can_reach_region(region, self.player)

    def test_prime_meridian_from_any_stage_three(self) -> None:
        # Without interactable shuffle the Halcyon Shrine (green portal) is always there.
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Prime Meridian"])
        self.assertFalse(self.reach("Prime Meridian"))
        self.collect_by_name(["Environment: Rallypoint Delta"])
        self.assertTrue(self.reach("Prime Meridian"))

    def test_celestial_portal_on_stage_three_after_looping(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Rallypoint Delta",
                              "Environment: A Moment, Fractured"])
        self.assertFalse(self.reach("A Moment, Fractured"))
        self.collect_by_name(["Environment: Siren's Call", "Environment: Sky Meadow"])
        self.assertTrue(self.reach("A Moment, Fractured"))

    def test_neural_sanctum_needs_computational_exchange(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Rallypoint Delta",
                              "Environment: Siren's Call", "Environment: Solutional Haunt", "Environment: Neural Sanctum"])
        self.assertFalse(self.reach("Neural Sanctum"))
        self.collect_by_name(["Environment: Computational Exchange"])
        self.assertTrue(self.reach("Neural Sanctum"))

    def test_winnowings_are_one_environment(self) -> None:
        gated = self.world.fill_slot_data()["gated_scenes"]
        for scene in ("sad1", "soul1", "surv2"):
            self.assertIn(scene, gated)
        self.assertIn("Environment: Winnowings", {item.name for item in self.multiworld.itempool})

    def test_winnowings_need_a_ritual_gong_environment(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Winnowings"])
        self.assertFalse(self.reach("Winnowings"))
        self.collect_by_name(["Environment: Wetland Aspect"])
        self.assertTrue(self.reach("Winnowings"))


MITHRIX_ROUTE = ["Environment: Titanic Plains", "Environment: Wetland Aspect", "Environment: Rallypoint Delta",
                 "Environment: Abyssal Depths", "Environment: Sky Meadow", "Environment: Commencement"]


class TestBossHuntGoal(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "goal_survivor_wins": 0, "goal_final_bosses": 2}

    def test_needs_two_final_bosses(self) -> None:
        self.assertEqual(self.world.boss_goal, 2)
        self.collect_by_name(MITHRIX_ROUTE)
        self.assertBeatable(False)
        self.collect_by_name(["Environment: A Moment, Fractured", "Environment: A Moment, Whole", "Survivor: Mercenary"])
        self.assertBeatable(True)


class TestBossHuntCappedByDLC(RoR2ChallengesTestBase):
    options = {"goal_survivor_wins": 0, "goal_final_bosses": 6}

    def test_base_game_has_two_final_bosses(self) -> None:
        self.assertEqual(self.world.boss_goal, 2)


class TestExplorationGoal(RoR2ChallengesTestBase):
    options = {"goal_survivor_wins": 0, "goal_exploration": True}

    def test_needs_every_environment(self) -> None:
        environments = [item.name for item in self.multiworld.itempool if item.name.startswith("Environment: ")]
        self.collect_by_name([name for name in environments if name != "Environment: Commencement"] + ["Survivor: Mercenary"])
        self.assertBeatable(False)
        self.collect_by_name(["Environment: Commencement"])
        self.assertBeatable(True)


class TestCombinedGoal(RoR2ChallengesTestBase):
    options = {"goal_survivor_wins": 1, "goal_final_bosses": 1}

    def test_needs_both_parts(self) -> None:
        self.collect_by_name(MITHRIX_ROUTE)
        # Mithrix route gives the boss and a Commando win.
        self.assertBeatable(True)


class TestVisitChecks(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "visit_checks": True}

    def test_one_visit_per_environment(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertIn("Visit Titanic Plains", names)
        self.assertNotIn("Visit Titanic Plains (2)", names)
        visits = self.world.fill_slot_data()["visit_locations"]
        self.assertEqual(visits["golemplains2"], "visit:env:golemplains")

    def test_three_winnowings_from_one_item(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        winnowings = {f"Winnowing of {name}" for name in ("Mortality", "Predation", "Survival")}
        self.assertEqual({name for name in names if "Winnowing" in name and not name.startswith("Reached: ")},
                         {f"Visit {name}" for name in winnowings} | {f"Stage Complete: {name}" for name in winnowings})
        visits = self.world.fill_slot_data()["visit_locations"]
        self.assertEqual({visits[scene] for scene in ("soul1", "sad1", "surv2")},
                         {"visit:scene:soul1", "visit:scene:sad1", "visit:scene:surv2"})


class TestSplitVisitChecks(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "visit_checks": True, "split_variants": True, "goal_exploration": True}

    def test_variants_are_separate(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        for name in ("Visit Titanic Plains", "Visit Titanic Plains (2)", "Visit Golden Dieback",
                     "Visit Winnowing of Mortality", "Visit Winnowing of Predation", "Visit Bulwark's Ambry (4)"):
            self.assertIn(name, names)
        self.assertNotIn("Visit Winnowings", names)
        slot_data = self.world.fill_slot_data()
        self.assertEqual(slot_data["visit_locations"]["golemplains"], "visit:env:golemplains")
        self.assertEqual(slot_data["visit_locations"]["golemplains2"], "visit:scene:golemplains2")
        self.assertIn(["habitatfall"], slot_data["goal_exploration"])


WIN_INTERACTABLES = ["Interactable: Large Chest", "Interactable: Legendary Chest", "Interactable: Multishop Terminal (Common)",
                     "Interactable: Multishop Terminal (Uncommon)", "Interactable: Multishop Terminal (Equipment)",
                     "Interactable: Equipment Barrel"]


class TestInteractableShuffle(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "interactable_shuffle": True, "goal_final_bosses": 1}

    def test_items_and_locations_exist(self) -> None:
        names = {item.name for item in self.multiworld.itempool}
        self.assertIn("Interactable: Shrine of Chance", names)
        self.assertIn("Interactable: Void Seed", names)
        self.assertNotIn("Interactable: Chest", names)
        self.assertTrue(self.world.fill_slot_data()["interactables"]["Chest"]["always"])
        locations = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertIn("Use Shrine of Chance", locations)
        self.assertIn("Defeat a Void Seed", locations)
        self.assertIn("ShrineChance", self.world.fill_slot_data()["interactables"])

    def test_normal_chest_is_a_check_without_an_item(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains"])
        self.assertTrue(self.can_reach_location("Open Chest"))

    def test_use_needs_the_interactable(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains"])
        self.assertFalse(self.can_reach_location("Use Shrine of Chance"))
        self.assertFalse(self.can_reach_location('"Is This Bugged?"'))
        self.collect_by_name(["Interactable: Shrine of Chance"])
        self.assertTrue(self.can_reach_location("Use Shrine of Chance"))

    def test_winning_and_final_bosses_need_the_big_chests(self) -> None:
        self.collect_by_name(MITHRIX_ROUTE)
        self.assertFalse(self.can_reach_location("Win as Commando"))
        self.assertFalse(self.can_reach_location("Defeat Mithrix"))
        self.collect_by_name(WIN_INTERACTABLES)
        self.assertTrue(self.can_reach_location("Win as Commando"))
        self.assertTrue(self.can_reach_location("Defeat Mithrix"))

    def test_gilded_coast_needs_an_altar_or_halcyon_shrine(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Gilded Coast"])
        self.assertFalse(self.multiworld.state.can_reach_region("Gilded Coast", self.player))
        self.collect_by_name(["Interactable: Altar of Gold"])
        self.assertTrue(self.multiworld.state.can_reach_region("Gilded Coast", self.player))

    def test_void_seed_opens_void_monsters(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains"])
        self.assertFalse(self.can_reach_location("Defeat Void Infestor"))
        self.collect_by_name(["Interactable: Void Seed"])
        self.assertTrue(self.can_reach_location("Defeat Void Infestor"))
        self.assertFalse(self.can_reach_location("Open Stalk"))
        self.collect_by_name(["Interactable: Stalk"])
        self.assertTrue(self.can_reach_location("Open Stalk"))


class TestNoInteractableShuffle(RoR2ChallengesTestBase):
    options = dict(ALL_DLC)

    def test_nothing_changes(self) -> None:
        self.assertFalse(any(item.name.startswith("Interactable: ") for item in self.multiworld.itempool))
        self.assertFalse(any(location.name.startswith("Use ") for location in self.multiworld.get_locations(self.player)))
        self.collect_by_name(["Environment: Titanic Plains"])
        self.assertTrue(self.can_reach_location('"Is This Bugged?"'))


class TestStageTierShuffle(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "stage_tier_shuffle": True}

    def env_item(self, scene: str) -> str:
        return self.world.environments[scene]["item"]

    def test_tiers_keep_their_counts_and_fixed_stages_stay(self) -> None:
        world = self.world
        movable = [s for s, e in world.environments.items() if e["shufflable"]]
        self.assertEqual(sorted(world.tiers[s] for s in movable), sorted(world.environments[s]["tier"] for s in movable))
        self.assertNotEqual([world.tiers[s] for s in sorted(movable)], [world.environments[s]["tier"] for s in sorted(movable)])
        for fixed in ("lemuriantemple", "habitat", "conduitcanyon"):
            self.assertEqual(world.tiers[fixed], world.environments[fixed]["tier"])

    def test_starting_environment_is_on_tier_one(self) -> None:
        start = next(s for s, e in self.world.environments.items() if e["item"] == self.world.starting_environment)
        self.assertEqual(self.world.tiers[start], 1)

    def test_an_environment_needs_the_tiers_before_it(self) -> None:
        tiers = self.world.tiers
        by_tier = {t: sorted(s for s, e in self.world.environments.items() if e["shufflable"] and tiers[s] == t) for t in range(1, 6)}
        target = by_tier[3][0]
        self.collect_by_name([self.env_item(target), self.env_item(by_tier[1][0])])
        self.assertFalse(self.multiworld.state.can_reach_region(self.world.environments[target]["item"][len("Environment: "):], self.player))
        self.collect_by_name([self.env_item(by_tier[2][0])])
        self.assertTrue(self.multiworld.state.can_reach_region(self.world.environments[target]["item"][len("Environment: "):], self.player))

    def test_slot_data_covers_variants(self) -> None:
        tiers = self.world.fill_slot_data()["stage_tiers"]
        self.assertEqual(tiers["golemplains2"], tiers["golemplains"])
        self.assertNotIn("lemuriantemple", tiers)
        self.assertIn("helminthroost", tiers)


class TestNoStageTierShuffle(RoR2ChallengesTestBase):
    options = dict(ALL_DLC)

    def test_vanilla_tiers(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["stage_tiers"], {})
        for scene, env in self.world.environments.items():
            self.assertEqual(self.world.tiers[scene], env["tier"])


class TestNextStageChoice(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "next_stage_choice": "bazaar_seers"}

    def test_slot_data(self) -> None:
        slot_data = self.world.fill_slot_data()
        self.assertEqual(slot_data["next_stage_choice"], "bazaar_seers")
        self.assertEqual(slot_data["environment_scenes"]["golemplains2"], "golemplains")
        self.assertEqual(slot_data["environment_scenes"]["habitatfall"], "habitat")


CAPTAIN_BEACONS = ["Skill: Captain - Beacon: Healing", "Skill: Captain - Beacon: Shocking",
                   "Skill: Captain - Beacon: Resupply", "Skill: Captain - Beacon: Hacking"]
OPERATOR_DRONES = ["Skill: Operator - Gunner Drone Mk 2", "Skill: Operator - Healing Drone Mk 2",
                   "Skill: Operator - Transport Drone Mk 2"]
MULT_PRIMARIES = ["Skill: MUL-T - Auto-Nailgun", "Skill: MUL-T - Rebar Puncher", "Skill: MUL-T - Scrap Launcher",
                  "Skill: MUL-T - Power-Saw"]


def starting_items(test: RoR2ChallengesTestBase) -> list[str]:
    return [item.name for item in test.multiworld.precollected_items[test.player]]


def pool_items(test: RoR2ChallengesTestBase) -> list[str]:
    return [item.name for item in test.multiworld.itempool if item.player == test.player]


class TestDefaultSkillLock(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "default_skill_lock": True}

    def test_start_with_the_default_primary_only(self) -> None:
        start, pool = starting_items(self), pool_items(self)
        self.assertIn("Skill: Commando - Double Tap", start)
        for name in ("Skill: Commando - Phase Round", "Skill: Commando - Tactical Dive",
                     "Skill: Commando - Suppressive Fire", "Skill: MUL-T - Rebar Puncher", "Skill: MUL-T - Retool"):
            self.assertIn(name, pool)
        self.assertIn("Skill: MUL-T - Auto-Nailgun", start)

    def test_special_cases(self) -> None:
        start = starting_items(self)
        beacons = ["Skill: Captain - Beacon: Healing", "Skill: Captain - Beacon: Shocking",
                   "Skill: Captain - Beacon: Resupply", "Skill: Captain - Beacon: Hacking"]
        self.assertFalse(set(beacons) & set(start))
        # Acrid starts with Poison (Blight isn't free); Operator with no drone.
        self.assertIn("Skill: Acrid - Poison", start)
        self.assertNotIn("Skill: Acrid - Blight", start)
        self.assertFalse(set(OPERATOR_DRONES) & set(start))
        self.assertEqual(len({"Skill: Acolyte - N'kuhana's Grace", "Skill: Acolyte - N'kuhana's Favor"} & set(start)), 1)

    def test_every_skill_challenge_exists(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertIn("Commando: Line Them Up", names)
        self.assertIn("Acrid: Plague Bearer", names)

    def test_challenge_needing_one_of_two_skills(self) -> None:
        self.assertAccessDependency(["Railgunner: Highly Trained"], [["Skill: Railgunner - M99 Sniper"],
                                                         ["Skill: Railgunner - HH44 Marksman"]], only_check_listed=True)

    def test_win_needs_a_skill_of_every_family(self) -> None:
        self.assertAccessDependency(["Win as Commando"], [["Skill: Commando - Phase Round"],
                                                         ["Skill: Commando - Phase Blast"]], only_check_listed=True)
        self.assertAccessDependency(["Win as Commando"], [["Skill: Commando - Suppressive Fire"],
                                                         ["Skill: Commando - Frag Grenade"],
                                                         ["Skill: Commando - Sabotage"]], only_check_listed=True)
        self.assertAccessDependency(["Win as Captain"], [[beacon] for beacon in (
            "Skill: Captain - Beacon: Healing", "Skill: Captain - Beacon: Shocking",
            "Skill: Captain - Beacon: Resupply", "Skill: Captain - Beacon: Hacking")], only_check_listed=True)

    def test_slot_data_maps_items_to_families(self) -> None:
        slots = self.world.fill_slot_data()["default_skills"]
        self.assertEqual(slots["defskill:Commando:Phase Round"], [["CommandoBodySecondaryFamily", 0]])
        self.assertEqual(slots["defskill:Toolbot:Rebar Puncher"], [["ToolbotBodyPrimary1", 1], ["ToolbotBodyPrimary2", 1]])
        self.assertEqual(len(slots["defskill:Captain:Beacon: Shocking"]), 2)


class TestDefaultSkillShuffle(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "default_skill_shuffle": True}

    def test_every_slot_starts_with_one_skill(self) -> None:
        start = set(starting_items(self))
        for slot in ("Double Tap", ):
            self.assertIn(f"Skill: Commando - {slot}", start)
        for options in (["Phase Round", "Phase Blast"], ["Tactical Dive", "Tactical Slide"],
                        ["Suppressive Fire", "Frag Grenade", "Sabotage"]):
            self.assertEqual(len({f"Skill: Commando - {o}" for o in options} & start), 1)

    def test_two_slot_groups_start_with_two_different_skills(self) -> None:
        start = set(starting_items(self))
        self.assertEqual(len(set(CAPTAIN_BEACONS) & start), 2)
        self.assertEqual(len(set(OPERATOR_DRONES) & start), 2)
        self.assertEqual(len(set(MULT_PRIMARIES) & start), 2)
        starts = self.world.fill_slot_data()["default_skill_starts"]
        self.assertNotEqual(starts["CaptainSupplyDrop1SkillFamily"], starts["CaptainSupplyDrop2SkillFamily"])
        self.assertNotEqual(starts["ToolbotBodyPrimary1"], starts["ToolbotBodyPrimary2"])

    def test_an_unlockable_start_leaves_the_pool(self) -> None:
        start, pool = set(starting_items(self)), pool_items(self)
        self.assertFalse(start & set(pool))


class TestDefaultSkillLockAndShuffle(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "default_skill_lock": True, "default_skill_shuffle": True}

    def test_only_a_random_primary(self) -> None:
        start = set(starting_items(self))
        self.assertEqual(len(set(MULT_PRIMARIES) & start), 1)
        self.assertFalse({"Skill: Commando - Phase Round", "Skill: Commando - Phase Blast"} & start)
        self.assertFalse(set(CAPTAIN_BEACONS + OPERATOR_DRONES) & start)


class TestNoDefaultSkills(RoR2ChallengesTestBase):
    options = dict(ALL_DLC)

    def test_nothing_changes(self) -> None:
        self.assertFalse([name for name in starting_items(self) + pool_items(self) if name in
                          self.world.item_name_groups["Default Skills"]])
        self.assertNotIn("Commando: Line Them Up", {location.name for location in self.multiworld.get_locations(self.player)})
        self.assertEqual(self.world.fill_slot_data()["default_skills"], {})


class TestMusicPerSeed(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "music_randomization": "per_seed"}

    def test_every_slot_gets_a_song_of_its_kind(self) -> None:
        music = self.world.fill_slot_data()["music"]
        soundtrack = {kind: {t["track"] for t in tracks} for kind, tracks in CATALOG["music"]["soundtrack"].items()}
        self.assertEqual(music["mode"], "per_seed")
        for slot in music["slots"]:
            self.assertIn(slot["assigned"], soundtrack[slot["kind"]], slot["id"])
        self.assertEqual(sorted(s["assigned"] for s in music["slots"] if s["kind"] == "stage"), sorted(music["pools"]["stage"]))

    def test_special_music_stays(self) -> None:
        ids = {slot["id"] for slot in self.world.fill_slot_data()["music"]["slots"]}
        for kept in ("boss:moon2", "boss:voidraid", "boss:solutionalhaunt", "boss:ultima", "stage:meridian",
                     "boss:meridian", "stage:solusweb", "stage:golemplains2"):
            self.assertNotIn(kept, ids)
        for shuffled in ("stage:moon2", "stage:bazaar", "stage:lakesnight", "stage:artifactworld02", "boss:soulbinding_trial"):
            self.assertIn(shuffled, ids)

    def test_shared_songs_dont_dominate(self) -> None:
        pool = self.world.fill_slot_data()["music"]["pools"]["stage"]
        # Every stage song of the soundtrack is used before any repeats.
        self.assertEqual(len(set(pool)), len(CATALOG["music"]["soundtrack"]["stage"]))


class TestMusicBaseGame(RoR2ChallengesTestBase):
    options = {"music_randomization": "every_stage"}

    def test_only_base_game_songs(self) -> None:
        music = self.world.fill_slot_data()["music"]
        base = {t["track"] for kind in ("stage", "boss") for t in CATALOG["music"]["soundtrack"][kind] if t["expansion"] is None}
        self.assertTrue(set(music["pools"]["stage"]) | set(music["pools"]["boss"]) <= base)
        self.assertNotIn("boss:soulbinding_trial", {s["id"] for s in music["slots"]})


class TestMusicOff(RoR2ChallengesTestBase):
    def test_no_music_data(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["music"], {})


class TestTraps(RoR2ChallengesTestBase):
    options = {"trap_percentage": 100}

    def test_filler_becomes_traps(self) -> None:
        pool = pool_items(self)
        traps = [name for name in pool if name in self.world.item_name_groups["Traps"]]
        self.assertTrue(traps)
        self.assertNotIn("Lunar Coins", pool)

    def test_dlc_traps_need_their_dlc(self) -> None:
        pool = set(pool_items(self))
        for name in ("Pest Control", "Hex Trap", "Invalidation Trap"):
            self.assertNotIn(name, pool)

    def test_skins_start_unlocked_by_default(self) -> None:
        skins = self.world.item_name_groups["Skins"]
        self.assertFalse([name for name in pool_items(self) if name in skins])

    def test_trap_names_match_the_catalog(self) -> None:
        from ..options import TRAP_NAMES
        self.assertEqual(sorted(TRAP_NAMES), sorted(i["name"] for i in CATALOG["items"] if i["kind"] == "trap"))


class TestTrapWeights(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "trap_percentage": 100,
               "trap_weights": {name: 0 for name in ("Mountain Trap", "Combat Trap", "Pest Control", "Artifact Trap",
                                                      "Order Trap", "Time Warp", "Heresy Trap", "Invalidation Trap")}
               | {"Hex Trap": 5}}

    def test_only_weighted_traps(self) -> None:
        traps = {name for name in pool_items(self) if name in self.world.item_name_groups["Traps"]}
        self.assertEqual(traps, {"Hex Trap"})


class TestNoTraps(RoR2ChallengesTestBase):
    options = {"trap_percentage": 0}

    def test_no_traps(self) -> None:
        self.assertFalse([name for name in pool_items(self) if name in self.world.item_name_groups["Traps"]])


class TestFiller(RoR2ChallengesTestBase):
    options = {"trap_percentage": 0}

    def test_filler_names_match_the_catalog(self) -> None:
        from ..options import FILLER_NAMES
        self.assertEqual(sorted(FILLER_NAMES), sorted(i["name"] for i in CATALOG["items"] if i["kind"] == "filler"))

    def test_filler_is_mixed(self) -> None:
        from ..options import FILLER_NAMES
        filler = {name for name in pool_items(self) if name in FILLER_NAMES}
        self.assertEqual(filler, set(FILLER_NAMES))

    def test_too_little_room_takes_the_likeliest(self) -> None:
        weights = self.world.active_filler_weights()
        names = self.world.filler_names(3)
        self.assertEqual(len(set(names)), 3)
        self.assertGreaterEqual(min(weights[n] for n in names), max(w for n, w in weights.items() if n not in names))


class TestFillerKindsWithSkins(RoR2ChallengesTestBase):
    """Skins fill the empty slots, but leave room for one of every filler kind, traps included."""
    options = {"skins": "fill", "challenge_categories": ["general", "survivor_unlocks", "skills", "skins", "artifacts"]}

    def test_every_filler_kind(self) -> None:
        from ..options import FILLER_NAMES
        pool = pool_items(self)
        self.assertLessEqual(set(FILLER_NAMES), set(pool))
        self.assertTrue([name for name in pool if name in self.world.item_name_groups["Traps"]])


class TestFillerWeights(RoR2ChallengesTestBase):
    options = {"trap_percentage": 0,
               "filler_weights": {"Lunar Coins": 0, "Common Item": 0, "Uncommon Item": 0, "Legendary Item": 0,
                                  "Boss Item": 0, "Lunar Item": 0, "Equipment": 0, "Elite Aspect": 0, "Gold": 3,
                                  "Experience": 0, "Drone Buddy": 0}}

    def test_only_weighted_filler(self) -> None:
        from ..options import FILLER_NAMES
        self.assertEqual({name for name in pool_items(self) if name in FILLER_NAMES}, {"Gold"})
        self.assertEqual(self.world.get_filler_item_name(), "Gold")


MONSOON_CHALLENGES = ["The Calm", "Deicide"]


class TestForcedRainstorm(RoR2ChallengesTestBase):
    options = {"forced_difficulty": "rainstorm", "challenge_categories": ["general", "skins"]}

    def test_no_monsoon_challenges(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        for name in MONSOON_CHALLENGES:
            self.assertNotIn(name, names)
        monsoon = {l["name"] for l in CATALOG["locations"] if "monsoon" in l["tags"]}
        self.assertFalse(names & monsoon)

    def test_slot_data(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["difficulty"], {"default": "Normal", "eclipse": False, "forced": "Normal"})


class TestForcedEclipse(RoR2ChallengesTestBase):
    options = {"forced_difficulty": "eclipse_3", "default_difficulty": "monsoon", "eclipse_difficulties": True,
               "challenge_categories": ["general"]}

    def test_eclipse_counts_as_monsoon(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        for name in MONSOON_CHALLENGES:
            self.assertIn(name, names)
        self.assertEqual(self.world.fill_slot_data()["difficulty"], {"default": "Hard", "eclipse": True, "forced": "Eclipse3"})


class TestDifficultyDefaults(RoR2ChallengesTestBase):
    options = {"challenge_categories": ["general"]}

    def test_monsoon_challenges_stay(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        for name in MONSOON_CHALLENGES:
            self.assertIn(name, names)
        self.assertEqual(self.world.fill_slot_data()["difficulty"], {"default": "Normal", "eclipse": False, "forced": None})



BASE_ELITES = ["Defeat a Blazing Elite", "Defeat an Overloading Elite", "Defeat a Glacial Elite",
               "Defeat a Malachite Elite", "Defeat a Celestine Elite", "Defeat a Perfected Elite"]


class TestEliteKills(RoR2ChallengesTestBase):
    def test_base_game_elites_only(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        for name in BASE_ELITES:
            self.assertIn(name, names)
        self.assertNotIn("Defeat a Mending Elite", names)
        self.assertEqual(self.world.fill_slot_data()["elites"]["Fire"], ["RoR2Content.Fire", "RoR2Content.FireHonor"])

    def test_first_stage_elites_need_nothing(self) -> None:
        self.assertTrue(self.can_reach_location("Defeat a Blazing Elite"))
        self.assertFalse(self.can_reach_location("Defeat a Malachite Elite"))

    def test_perfected_needs_commencement(self) -> None:
        self.collect_by_name(MITHRIX_ROUTE[:-1])
        self.assertTrue(self.can_reach_location("Defeat a Malachite Elite"))  # looping
        self.assertFalse(self.can_reach_location("Defeat a Perfected Elite"))
        self.collect_by_name(MITHRIX_ROUTE[-1:])
        self.assertTrue(self.can_reach_location("Defeat a Perfected Elite"))


class TestEliteKillsAllDLC(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "interactable_shuffle": True, "visit_checks": True}

    def test_every_elite(self) -> None:
        self.assertEqual(len(self.world.fill_slot_data()["elites"]), 12)

    def test_voidtouched_needs_void_seeds_or_cradles(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains"])
        self.assertFalse(self.can_reach_location("Defeat a Voidtouched Elite"))
        self.assertFalse(self.can_reach_location("Defeat Void Infestor"))
        self.collect_by_name(["Interactable: Void Cradle"])  # its infestors
        self.assertTrue(self.can_reach_location("Defeat a Voidtouched Elite"))
        self.assertTrue(self.can_reach_location("Defeat Void Infestor"))

    def test_voidtouched_from_the_void_seed(self) -> None:
        self.collect_by_name(["Interactable: Void Seed"])
        self.assertTrue(self.can_reach_location("Defeat a Voidtouched Elite"))

    def test_stygian_from_a_winnowing(self) -> None:
        # (assertAccessDependency collects the "Reached:" events too, so it can't test environments.)
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Scorched Acres",
                              "Environment: Winnowings"])
        self.assertFalse(self.can_reach_location("Defeat a Stygian Elite"))
        self.collect_by_name(["Interactable: Ritual Gong"])
        self.assertTrue(self.can_reach_location("Defeat a Stygian Elite"))

    def test_stygian_from_a_page_on_a_stage(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct"])
        self.assertFalse(self.can_reach_location("Defeat a Stygian Elite"))
        self.collect_by_name(["Environment: Wetland Aspect"])
        self.assertTrue(self.can_reach_location("Defeat a Stygian Elite"))

    def test_stygian_from_page_interactables(self) -> None:
        for name in ("Interactable: Ancient Sepulcher", "Interactable: Shrine of Compulsion"):
            with self.subTest(name):
                self.setUp()
                self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct"])
                self.assertFalse(self.can_reach_location("Defeat a Stygian Elite"))
                self.collect_by_name([name])
                self.assertTrue(self.can_reach_location("Defeat a Stygian Elite"))

    def test_shrine_of_descent_needs_a_page(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Interactable: Shrine of Descent",
                              "Environment: Soulbound Threshold"])
        self.assertFalse(self.can_reach_location("Use Shrine of Descent"))
        self.assertFalse(self.can_reach_location("Visit Soulbound Threshold"))
        self.collect_by_name(["Environment: Wetland Aspect"])  # Discarded Pages
        self.assertTrue(self.can_reach_location("Use Shrine of Descent"))
        self.assertTrue(self.can_reach_location("Visit Soulbound Threshold"))


class TestPlaytestThree(RoR2ChallengesTestBase):
    """Notes from the 2026-12-23 playtest: summoned monsters, and skills and items challenges need."""
    options = {**ALL_DLC, "interactable_shuffle": True, "default_skill_lock": True, "item_randomization": True}

    def test_summoned_monsters(self) -> None:
        # Beetle Queen, but no Beetle Guards of its own. The boss takes a secondary skill.
        self.collect_by_name(["Environment: Distant Roost", "Skill: Commando - Phase Round"])
        for name in ("Defeat Beetle Queen", "Defeat Beetle Guard", "Defeat Flying Beetle"):
            self.assertTrue(self.can_reach_location(name), name)

    def test_wisp_disciple_where_the_grovetender_is(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Skill: Commando - Phase Round"])
        self.assertFalse(self.can_reach_location("Defeat Wisp Disciple"))
        self.collect_by_name(["Environment: Scorched Acres"])
        self.assertTrue(self.can_reach_location("Defeat Grovetender"))
        self.assertTrue(self.can_reach_location("Defeat Wisp Disciple"))

    def without_starting_items(self) -> None:
        for item in self.multiworld.precollected_items[self.player]:
            if item.name.startswith("Unlock: "):
                self.multiworld.state.remove(item)
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Skill: Commando - Phase Round"])

    def test_hex_monsters_need_their_hex(self) -> None:
        for location, hex_item in (("Defeat Mimic", "Unlock: Hex of Mimicry"), ("Defeat Poltergeist", "Unlock: Hex of Haunting")):
            with self.subTest(location):
                self.setUp()
                self.without_starting_items()
                self.collect_by_name(["Interactable: Concept Reliquary"])
                self.assertFalse(self.can_reach_location(location))
                self.collect(self.world.create_item(hex_item))  # may be a starting item, so not in the pool
                self.assertTrue(self.can_reach_location(location))

    def test_hexes_from_the_hallowed_shrine(self) -> None:
        self.without_starting_items()
        self.collect_by_name(["Environment: Wetland Aspect", "Interactable: Ritual Gong", "Environment: Winnowings"])
        self.collect(self.world.create_item("Unlock: Hex of Haunting"))
        self.assertTrue(self.can_reach_location("Defeat Mimic"))  # in the trial, without its hex
        self.assertFalse(self.can_reach_location("Defeat Poltergeist"))  # not there
        self.collect_by_name(["Interactable: Hallowed Shrine"])
        self.assertTrue(self.can_reach_location("Defeat Poltergeist"))

    def test_hallowed_shrine_from_any_page(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Interactable: Hallowed Shrine",
                              "Skill: Commando - Phase Round"])
        self.assertFalse(self.can_reach_location("Use Hallowed Shrine"))
        self.collect_by_name(["Environment: Wetland Aspect"])  # Discarded Pages
        self.assertTrue(self.can_reach_location("Use Hallowed Shrine"))

    def test_against_all_odds_uses_the_hex_sources(self) -> None:
        rules = CATALOG["logic"]["locations"]
        keys = {location["name"]: location["key"] for location in CATALOG["locations"]}
        names = [name for name in keys if name.endswith(": Against All Odds")]
        self.assertEqual(len(names), 6)
        for name in names:
            node = rules[keys[name]]["requires"]
            self.assertIn(["loc", "use:ConceptReliquary"], node[-1][1][1:], name)
            self.assertIn(["loc", "use:HallowedShrine"], node[-1][1][1:], name)
            self.assertNotIn("soul1", str(node), name)

    def test_summons_are_in_the_spawn_lists(self) -> None:
        blocks = CATALOG["logic"]["locations"]
        keys = {location["name"]: location["key"] for location in CATALOG["locations"]}
        for name, source in (("Defeat Lynx Berserker", "Defeat Lynx Totem"), ("Defeat Lynx Deadeye", "Defeat Lynx Totem"),
                             ("Defeat Lynx Assassin", "Defeat Lynx Totem"), ("Defeat Alpha Construct", "Defeat Xi Construct"),
                             ("Defeat Beetle Guard", "Defeat Beetle Queen"), ("Defeat Void Infestor", "Open Void Cradle")):
            self.assertIn(["loc", keys[source]], blocks[keys[name]]["spawns"], name)

    def needs(self, location: str, before: list[str], *ways: list[str]) -> None:
        for way in ways:
            with self.subTest(location, way=way):
                self.setUp()
                for item in self.multiworld.precollected_items[self.player]:  # the random starting items and skills
                    if item.name.startswith(("Unlock: ", "Skill: ")):
                        self.multiworld.state.remove(item)
                self.collect([self.world.create_item(name) for name in before])
                self.assertFalse(self.can_reach_location(location))
                self.collect([self.world.create_item(name) for name in way])
                self.assertTrue(self.can_reach_location(location))

    def test_hemorrhage_needs_damage_over_time(self) -> None:
        self.needs("Bandit: Hemorrhage", ["Survivor: Bandit", "Skill: Bandit - Burst"],
                   ["Skill: Bandit - Serrated Dagger"], ["Skill: Bandit - Serrated Shiv"], ["Unlock: Tri-Tip Dagger"],
                   ["Unlock: Gasoline"])

    def test_patient_zero_needs_damage_over_time(self) -> None:
        self.needs("Acrid: Patient Zero", ["Survivor: Acrid", "Skill: Acrid - Vicious Wounds"],
                   ["Skill: Acrid - Poison", "Skill: Acrid - Neurotoxin"],
                   ["Unlock: Tri-Tip Dagger", "Skill: Acrid - Neurotoxin"])

    def test_firestorm_needs_fire(self) -> None:
        self.needs("Artificer: Firestorm", ["Survivor: Artificer", "Skill: Artificer - Snapfreeze"],
                   ["Skill: Artificer - Flame Bolt"], ["Skill: Artificer - Flamethrower"], ["Unlock: Gasoline"])

    def test_annihilator_needs_a_rifle(self) -> None:
        self.needs("Railgunner: Annihilator", ["Survivor: Railgunner", "Unlock: Crowbar", "Skill: Commando - Phase Round",
                                               *LOOP_ROUTE],
                   ["Skill: Railgunner - M99 Sniper"], ["Skill: Railgunner - HH44 Marksman"])

    def test_acolyte_needs_sacrifice(self) -> None:
        stages = ["Environment: Titanic Plains", "Environment: Wetland Aspect", "Environment: Rallypoint Delta"]
        for name in ("Acolyte: Bloodbath", "Acolyte: Hit List"):
            self.needs(name, ["Survivor: Acolyte", "Skill: Acolyte - Bola Throw", *stages], ["Skill: Acolyte - Sacrifice"])


LOOP_ROUTE = ["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Rallypoint Delta",
              "Environment: Abyssal Depths", "Environment: Sky Meadow"]


class TestSecondaryBeforeAStage(RoR2ChallengesTestBase):
    """Default skill lock: logic expects a secondary skill before a stage is completed (user, 2026-12-27)."""
    options = {**ALL_DLC, "default_skill_lock": True, "interactable_shuffle": True}

    def reaches(self, *names: str) -> list[str]:
        return [name for name in names if self.can_reach_location(name)]

    def test_nothing_past_the_first_stage_without_one(self) -> None:
        self.collect_by_name(LOOP_ROUTE)
        self.assertEqual(self.reaches("Advancement", "Stage Complete: Titanic Plains", "Defeat Beetle Queen",
                                      "Stage Complete: Abandoned Aqueduct", "Defeat Clay Templar", "The Long Road"), [])
        self.assertFalse(self.can_reach_region("Abandoned Aqueduct"))
        self.assertEqual(len(self.reaches("Defeat Lemurian", "Elite Slayer", "Open Chest", "Commando: Line Them Up")), 4)
        self.collect_by_name(["Skill: Huntress - Laser Glaive"])
        self.assertEqual(len(self.reaches("Advancement", "Stage Complete: Titanic Plains", "Defeat Beetle Queen",
                                          "Stage Complete: Abandoned Aqueduct", "Defeat Clay Templar", "The Long Road")), 6)

    def test_a_survivor_needs_their_own(self) -> None:
        """Huntress can get on, Commando can't yet: his teleporter and loop challenges wait for his secondary."""
        self.collect_by_name(LOOP_ROUTE + ["Skill: Huntress - Laser Glaive"])
        his = ("Commando: Godspeed", "Commando: Incorruptible")
        self.assertEqual(self.reaches(*his, "Huntress: Can't Touch This"), ["Huntress: Can't Touch This"])
        self.collect_by_name(["Skill: Commando - Phase Blast"])
        self.assertEqual(self.reaches(*his), list(his))

    def test_a_survivor_you_dont_have_doesnt_count(self) -> None:
        self.collect_by_name(LOOP_ROUTE + ["Skill: Mercenary - Whirlwind"])
        self.assertFalse(self.can_reach_location("Advancement"))
        self.collect_by_name(["Survivor: Mercenary"])
        self.assertTrue(self.can_reach_location("Advancement"))

    def test_every_way_past_the_first_stage(self) -> None:
        """No environment but the tier-1 ones without a secondary, whatever else you have."""
        state = self.multiworld.get_all_state(False)
        for skills in self.world.logic.secondaries.values():
            for name in skills:
                while state.has(name, self.player):
                    state.remove(self.world.create_item(name))
        reached = {scene for scene, env in self.world.environments.items()
                   if state.can_reach_region(env["item"][len("Environment: "):], self.player)}
        self.assertEqual(reached, {scene for scene, tier in self.world.tiers.items() if tier == 1})

    def test_hold_the_line_needs_a_shield(self) -> None:
        self.collect_by_name(LOOP_ROUTE + ["Skill: Huntress - Laser Glaive", "Survivor: Enforcer"])
        self.assertFalse(self.can_reach_location("Enforcer: Hold the Line"))
        self.collect_by_name(["Skill: Enforcer - Surge Protection"])
        self.assertTrue(self.can_reach_location("Enforcer: Hold the Line"))


class TestSecondaryPlacedEarly(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "default_skill_lock": True, "starting_survivors": "random_single", "item_randomization": True}

    def test_one_of_the_starters(self) -> None:
        early = self.multiworld.early_items[self.player]
        self.assertEqual(len(early), 1)
        self.assertFalse(self.multiworld.local_early_items[self.player])  # it can be in anyone's world
        starter = next(name for name, survivor in self.world.survivors.items()
                       if f"Survivor: {survivor['display']}" == self.world.starting_survivor)
        self.assertIn(next(iter(early)), self.world.logic.secondaries[starter])


class TestNoSecondaryRuleOnHard(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "default_skill_lock": True, "logic_difficulty": "hard"}

    def test_only_the_primary(self) -> None:
        self.collect_by_name(LOOP_ROUTE)
        for name in ("Advancement", "Defeat Beetle Queen", "Commando: Godspeed", "The Long Road", "Slaughter"):
            self.assertTrue(self.can_reach_location(name), name)
        self.assertFalse(self.multiworld.early_items[self.player])


class TestNoSecondaryRuleWithoutTheLock(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "default_skill_shuffle": True}

    def test_nothing_to_wait_for(self) -> None:
        self.collect_by_name(LOOP_ROUTE)
        self.assertTrue(self.can_reach_location("Advancement"))
        self.assertTrue(self.can_reach_location("Commando: Godspeed"))
        self.assertFalse(self.multiworld.early_items[self.player])


class TestSlowChallengesComeLater(RoR2ChallengesTestBase):
    """Challenges that are a slog at the start wait for stage 4, lifetime totals for a loop (user, 2026-12-27)."""
    options = {**ALL_DLC, "interactable_shuffle": True}

    def test_strong_build_and_long_game(self) -> None:
        strong = ("Macho", "Keyed Up", "Multikill!")
        totals = ("Slaughter", "Cut Down", "Engineering Perfection", "Bookworm")
        self.assertFalse(self.can_reach_location("Funded!"))
        self.collect_by_name(LOOP_ROUTE[:3])
        self.assertTrue(self.can_reach_location("Funded!"))  # stage 2 is enough (user, 2026-12-27)
        for name in strong + totals:
            self.assertFalse(self.can_reach_location(name), name)
        self.collect_by_name(LOOP_ROUTE[3:4])
        for name in strong + totals:
            self.assertEqual(self.can_reach_location(name), name in strong, name)
        self.collect_by_name(LOOP_ROUTE[4:])
        for name in totals:
            self.assertTrue(self.can_reach_location(name), name)

    def test_mechanic_needs_drones_to_repair(self) -> None:
        self.collect_by_name(LOOP_ROUTE + ["Interactable: Triple Drone Shop", "Interactable: Gunner Drone",
                                           "Interactable: Healing Drone"])
        self.assertFalse(self.can_reach_location("Mechanic"))
        self.collect_by_name(["Interactable: Missile Drone"])
        self.assertTrue(self.can_reach_location("Mechanic"))


class TestSpecialInteractables(RoR2ChallengesTestBase):
    """The special interactables (lockboxes, sacks, the frog, ...): checks without an item of their own."""
    options = {**ALL_DLC, "interactable_shuffle": True, "item_randomization": True}

    def gains(self, location: str, *names: str) -> None:
        """Out of logic until the last of these items (the random starting items taken away)."""
        for item in self.multiworld.precollected_items[self.player]:
            if item.name in names:
                self.multiworld.state.remove(item)
        for name in names[:-1]:
            self.collect(self.world.create_item(name))
        self.assertFalse(self.can_reach_location(location), location)
        self.collect(self.world.create_item(names[-1]))
        self.assertTrue(self.can_reach_location(location), location)

    def test_never_locked(self) -> None:
        kinds = self.world.fill_slot_data()["interactables"]
        special = [kind for kind, data in kinds.items() if data["always"] and kind != "Chest"]
        self.assertEqual(len(special), 13)
        locations = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertIn("Pet the Glass Frog", locations)
        for item in ("Interactable: Rusty Lockbox", "Interactable: Glass Frog", "Interactable: Lunar Bud"):
            self.assertNotIn(item, self.world.item_name_to_id)

    def test_lockboxes(self) -> None:
        self.gains("Open Rusty Lockbox", "Environment: Titanic Plains", "Unlock: Rusted Key", "Environment: Abandoned Aqueduct")
        self.gains("Open Encrusted Lockbox", "Interactable: Void Cradle")

    def test_crashed_multishop(self) -> None:
        self.gains("Use Crashed Multishop Terminal", "Environment: Titanic Plains", "Environment: Abandoned Aqueduct",
                   "Unlock: Shipping Request Form")

    def test_vending_machine_from_the_caffeinator(self) -> None:
        self.gains("Use Vending Machine", "Environment: Titanic Plains", "Unlock: Remote Caffeinator",
                   "Interactable: Equipment Barrel")

    def test_vending_machine_in_computational_exchange(self) -> None:
        self.gains("Use Vending Machine", "Environment: Titanic Plains", "Environment: Abandoned Aqueduct",
                   "Environment: Rallypoint Delta", "Environment: Siren's Call", "Environment: Solutional Haunt",
                   "Environment: Computational Exchange")

    def test_bazaar(self) -> None:
        self.gains("Open Lunar Bud", "Environment: Titanic Plains", "Environment: Bazaar Between Time", "Interactable: Newt Altar")
        self.assertTrue(self.can_reach_location("Use Lunar Shop Refresher"))

    def test_places_match_their_visits(self) -> None:
        rules = self.world.logic.logic["locations"]
        for kind, places in {"HalcyonBeacon": {"goldshores"}, "AltarOfNkuhana": {"champrush"}, "AurelioniteGeode": {"meridian"},
                             "CompoundGenerator": {"skymeadow", "helminthroost"}, "GlassFrog": {"Mithrix"},
                             "TwistedScavengerSack": {"TwistedScavenger"}}.items():
            node = rules[f"use:{kind}"]["requires"]
            leaves = node[1:] if node[0] == "or" else [node]
            self.assertEqual({leaf[1].removeprefix("kill:") for leaf in leaves}, places)

    def test_sack_from_every_scavenger_but_the_sconce_one(self) -> None:
        rules = self.world.logic.logic["locations"]
        spawns = [spawn for spawn in rules["kill:Scav"]["spawns"] if spawn[0] == "place"]
        self.assertEqual(rules["use:ScavengerSack"]["spawns"], spawns)


class TestSpecialInteractablesBaseGame(RoR2ChallengesTestBase):
    options = {"interactable_shuffle": True}

    def test_only_what_the_base_game_has(self) -> None:
        keys = {l["key"] for l in self.world.included_locations}
        for kind in ("RustyLockbox", "ScavengerSack", "TwistedScavengerSack", "GlassFrog", "LunarBud", "LunarShopRefresher",
                     "HalcyonBeacon", "CompoundGenerator"):
            self.assertIn(f"use:{kind}", keys)
        for kind in ("EncrustedLockbox", "CrashedMultishop", "VendingMachine", "AltarOfNkuhana", "AurelioniteGeode"):
            self.assertNotIn(f"use:{kind}", keys)


class TestCrabsWithoutLooping(RoR2ChallengesTestBase):
    def test_titanic_plains_after_one_stage(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains"])
        self.assertFalse(self.can_reach_location("The Demons And The Crabs"))
        self.collect_by_name(["Environment: Abandoned Aqueduct"])
        self.assertTrue(self.can_reach_location("The Demons And The Crabs"))


class TestNoEliteKills(RoR2ChallengesTestBase):
    options = {"kill_checks": ["normal_monsters", "normal_bosses"]}

    def test_no_elite_locations(self) -> None:
        names = {location.name for location in self.multiworld.get_locations(self.player)}
        self.assertFalse(names & set(BASE_ELITES))
        self.assertEqual(self.world.fill_slot_data()["elites"], {})


class TestHardLogic(RoR2ChallengesTestBase):
    options = {"logic_difficulty": "hard", "interactable_shuffle": True, "default_skill_lock": True,
               "goal_survivor_wins": 1, "goal_final_bosses": 1}

    def test_win_with_starting_skills_and_normal_chests(self) -> None:
        self.collect_by_name(MITHRIX_ROUTE)
        self.assertTrue(self.can_reach_location("Win as Commando"))
        self.assertTrue(self.can_reach_location("Defeat Mithrix"))
        self.assertBeatable(True)


class TestNormalLogicWithSkillLock(RoR2ChallengesTestBase):
    options = {"interactable_shuffle": True, "default_skill_lock": True}

    def test_win_needs_skills_and_big_chests(self) -> None:
        self.collect_by_name(MITHRIX_ROUTE + WIN_INTERACTABLES)
        self.assertFalse(self.can_reach_location("Win as Commando"))
        self.collect_by_name(["Skill: Commando - Phase Round", "Skill: Commando - Tactical Dive",
                              "Skill: Commando - Suppressive Fire"])
        self.assertTrue(self.can_reach_location("Win as Commando"))


class TestDeathLink(RoR2ChallengesTestBase):
    options = {"death_link": True}

    def test_slot_data_turns_it_on(self) -> None:
        self.assertTrue(self.world.fill_slot_data()["death_link"])


class TestGreenPortalStages(RoR2ChallengesTestBase):
    """Reformed Altar and Treeborn Colony are only reached through the green portal (Halcyon Shrine)."""
    options = {**ALL_DLC, "interactable_shuffle": True, "visit_checks": True}

    def test_treeborn_colony_needs_the_halcyon_shrine(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct",
                              "Environment: Treeborn Colony"])
        self.assertFalse(self.can_reach_location("Visit Treeborn Colony"))
        self.collect_by_name(["Interactable: Halcyon Shrine"])
        self.assertTrue(self.can_reach_location("Visit Treeborn Colony"))

    def test_reformed_altar_needs_the_halcyon_shrine(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Reformed Altar"])
        self.assertFalse(self.can_reach_location("Visit Reformed Altar"))
        self.collect_by_name(["Interactable: Halcyon Shrine"])
        self.assertTrue(self.can_reach_location("Visit Reformed Altar"))

    def test_prime_meridian_from_any_stage_3_with_the_halcyon_shrine(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct",
                              "Environment: Rallypoint Delta", "Environment: Prime Meridian"])
        self.assertFalse(self.can_reach_location("Visit Prime Meridian"))
        self.collect_by_name(["Interactable: Halcyon Shrine"])
        self.assertTrue(self.can_reach_location("Visit Prime Meridian"))


class TestTripleDroneShop(RoR2ChallengesTestBase):
    """The Triple Drone Shop sells common and uncommon drones, so drone challenges can use it."""
    # random_single adds the custom survivor challenges, Fleet Commander among them.
    options = {**ALL_DLC, "interactable_shuffle": True, "starting_survivors": "random_single"}

    def test_fleet_commander_from_the_shop(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct",
                              "Environment: Rallypoint Delta", "Environment: Abyssal Depths"])
        self.assertFalse(self.can_reach_location("Fleet Commander"))
        self.collect_by_name(["Interactable: Triple Drone Shop"])
        self.assertTrue(self.can_reach_location("Fleet Commander"))


class TestDesignCorrections(RoR2ChallengesTestBase):
    """The user's logic notes of 2026-12-24 (docs/design/proposal-design.md, step 1)."""
    options = {**ALL_DLC, "interactable_shuffle": True}

    def test_scavenger_behind_the_ritual_sconces(self) -> None:
        route = ["Environment: Titanic Plains", "Environment: Abandoned Aqueduct", "Environment: Rallypoint Delta"]
        self.collect_by_name(route + ["Environment: Lurid Basilica"])
        self.assertFalse(self.multiworld.state.has("Can Loop", self.player))
        self.assertTrue(self.can_reach_location("Defeat Scavenger"))
        self.assertFalse(self.can_reach_location("Open Scavenger's Sack"))  # he drops none
        bodies = self.world.fill_slot_data()["kill_bodies"]
        self.assertEqual({bodies[f"ScavSanctum{n}Body"] for n in (1, 2, 3)}, {"kill:Scav"})

    def test_stone_golem_from_the_halcyon_shrine(self) -> None:
        # Scorched Acres has no Stone Golems of its own, but Halcyon Shrines.
        spawns = CATALOG["logic"]["locations"]["kill:GolemBody"]["spawns"]
        self.assertIn(["loc", "use:HalcyonShrine"], spawns)
        self.assertNotIn("wispgraveyard", [spawn[1] for spawn in spawns])

    def test_no_radio_scanner(self) -> None:
        self.assertNotIn("Interactable: Radio Scanner", self.world.item_name_to_id)
        self.assertNotIn("Use Radio Scanner", self.world.location_name_to_id)


class TestStageCounter(RoR2ChallengesTestBase):
    """The client holds the stage counter on an early loop-back, so N stages cleared means a tier-(N+1) environment."""

    def test_clay_templar_on_a_revisited_aqueduct(self) -> None:
        # Abandoned Aqueduct (tier 2) has the Clay Templar after 2 stages: on a later visit, once a tier-3
        # environment is reached (an early loop-back keeps the count).
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Abandoned Aqueduct"])
        self.assertFalse(self.can_reach_location("Defeat Clay Templar"))
        self.collect_by_name(["Environment: Rallypoint Delta"])
        self.assertTrue(self.can_reach_location("Defeat Clay Templar"))

    def test_loop_variants_need_a_loop(self) -> None:
        # Spawn lines that only come from a loop-only variant (Iron Auroras, Disturbed Impact, Viscous Falls,
        # Golden Dieback) are listed under the base environment with a loop condition.
        by_name = {location["name"]: location["key"] for location in CATALOG["locations"]}
        for name, scene in (("Defeat Alloy Vulture", "ironalluvium"), ("Defeat Jellyfish", "village"),
                            ("Defeat Gup", "lakes"), ("Defeat Imp", "habitat")):
            with self.subTest(name):
                places = [s for s in CATALOG["logic"]["locations"][by_name[name]]["spawns"]
                          if s[0] == "place" and s[1] == scene]
                self.assertTrue(places)
                self.assertTrue(all(place[2] >= 5 for place in places), places)


class TestInteractableItemsInPool(RoR2ChallengesTestBase):
    """With interactable shuffle, every Interactable item logic can count on is in the item pool (an item
    is only in the pool when its "Use" check is in the seed)."""
    options = {"interactable_shuffle": True, "dlc_survivors_of_the_void": True, "dlc_seekers_of_the_storm": True,
               "dlc_alloyed_collective": True, "dlc_hallowed_concepts": True}

    def test_needed_interactables_exist(self) -> None:
        world, logic = self.world, self.world.logic
        placed = {item.name for item in self.multiworld.itempool if item.player == self.player}
        placed |= {item.name for item in self.multiworld.precollected_items[self.player]}
        needed = set()
        for location in world.included_locations:
            needed |= logic.referenced_items(["loc", location["key"]])
        for scene in world.environments:
            needed |= logic.referenced_items(logic.logic["environments"][scene])
        interactables = {name for name in needed if logic.items[name]["kind"] == "interactable"
                         and logic.possible(["item", name])}
        self.assertTrue(interactables)
        self.assertEqual(interactables - placed, set())


class TestStageComplete(RoR2ChallengesTestBase):
    """On by default: one check per environment with a teleporter."""
    options = {**ALL_DLC, "environment_shuffle": True}

    def names(self) -> set[str]:
        return {l["name"] for l in self.world.included_locations if l["kind"] == "stage_complete"}

    def test_one_per_environment_with_a_teleporter(self) -> None:
        tiered = {env["item"][len("Environment: "):] for env in self.world.environments.values() if env["tier"]}
        others = {"Void Fields", "Void Locus", "Winnowing of Mortality", "Winnowing of Predation", "Winnowing of Survival"}
        self.assertEqual(self.names(), {f"Stage Complete: {name}" for name in tiered | others})
        self.assertNotIn("Stage Complete: Commencement", self.names())
        self.assertNotIn("Stage Complete: Solutional Haunt", self.names())
        completes = self.world.fill_slot_data()["complete_locations"]
        self.assertEqual(completes["golemplains2"], "complete:env:golemplains")
        self.assertEqual(completes["lakesnight"], "complete:env:lakes")

    def test_needs_the_environment(self) -> None:
        location = "Stage Complete: Sky Meadow"
        self.assertFalse(self.can_reach_location(location))
        self.collect_by_name([env["item"] for env in self.world.environments.values() if env["tier"] and env["tier"] < 5])
        self.assertFalse(self.can_reach_location(location))
        self.collect_by_name("Environment: Sky Meadow")
        self.assertTrue(self.can_reach_location(location))


class TestSplitStageComplete(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "split_variants": True, "visit_checks": False}

    def test_one_per_variant(self) -> None:
        names = {l["name"] for l in self.world.included_locations}
        for name in ("Titanic Plains", "Titanic Plains (2)", "Verdant Falls", "Viscous Falls", "Golden Dieback"):
            self.assertIn(f"Stage Complete: {name}", names)
        self.assertNotIn("Visit Titanic Plains", names)
        completes = self.world.fill_slot_data()["complete_locations"]
        self.assertEqual(completes["golemplains"], "complete:env:golemplains")
        self.assertEqual(completes["golemplains2"], "complete:scene:golemplains2")

    def test_loop_variants_need_a_loop(self) -> None:
        for scene in ("lakesnight", "villagenight", "habitatfall", "ironalluvium2"):
            self.assertIn("loop", str(CATALOG["logic"]["locations"][f"complete:scene:{scene}"]["requires"]))


class TestNoStageComplete(RoR2ChallengesTestBase):
    options = {"stage_complete_checks": False}

    def test_off(self) -> None:
        self.assertFalse([l for l in self.world.included_locations if l["kind"] == "stage_complete"])
        self.assertEqual(self.world.fill_slot_data()["complete_locations"], {})


class TestEndingChecks(RoR2ChallengesTestBase):
    """One check per accepted ending of the enabled DLCs."""
    options = {**ALL_DLC, "accepted_endings": ["mithrix", "obliteration", "nkuhana"], "interactable_shuffle": True}

    def test_accepted_endings_only(self) -> None:
        names = {l["name"] for l in self.world.included_locations if l["kind"] == "ending"}
        self.assertEqual(names, {"Ending: Escape", "Ending: Obliteration", "Ending: Sacrifice"})

    def test_needs_a_run_that_can_win(self) -> None:
        self.collect_by_name(MITHRIX_ROUTE)
        self.assertFalse(self.can_reach_location("Ending: Escape"))
        self.collect_by_name(WIN_INTERACTABLES)
        self.assertTrue(self.can_reach_location("Ending: Escape"))
        self.assertFalse(self.can_reach_location("Ending: Sacrifice"))


class TestEndingChecksBaseGame(RoR2ChallengesTestBase):
    def test_base_game_endings(self) -> None:
        names = {l["name"] for l in self.world.included_locations if l["kind"] == "ending"}
        self.assertEqual(names, {"Ending: Escape", "Ending: Obliteration", "Ending: Fealty"})


class TestNewtAltars(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "newt_altar_checks": "per_environment", "interactable_shuffle": True}

    def test_one_per_environment_instead_of_one(self) -> None:
        names = {l["name"] for l in self.world.included_locations if l["kind"] == "newt_altar"}
        tiered = {env["item"][len("Environment: "):] for env in self.world.environments.values() if env["tier"]}
        self.assertEqual(names, {f"Newt Altar: {name}" for name in tiered - {"Conduit Canyon"}})
        self.assertNotIn("Use Newt Altar", {l["name"] for l in self.world.included_locations})
        altars = self.world.fill_slot_data()["newt_altar_locations"]
        self.assertEqual(altars["golemplains2"], "newt:env:golemplains")
        self.assertNotIn("conduitcanyon", altars)

    def test_needs_the_environment_and_the_item(self) -> None:
        self.assertEqual(sum(item.name == "Interactable: Newt Altar" for item in self.multiworld.itempool), 1)
        self.collect_by_name(["Environment: Distant Roost"])
        self.assertFalse(self.can_reach_location("Newt Altar: Distant Roost"))
        self.collect_by_name(["Interactable: Newt Altar"])
        self.assertTrue(self.can_reach_location("Newt Altar: Distant Roost"))
        self.assertFalse(self.can_reach_location("Newt Altar: Sky Meadow"))


class TestNewtAltarsWithoutInteractableShuffle(RoR2ChallengesTestBase):
    options = {"newt_altar_checks": "per_environment", "split_variants": True}

    def test_only_the_environment(self) -> None:
        self.assertEqual(sum(l["kind"] == "newt_altar" for l in self.world.included_locations), 13)
        self.assertNotIn("Interactable: Newt Altar", {item.name for item in self.multiworld.itempool})
        self.collect_by_name(["Environment: Distant Roost"])
        self.assertTrue(self.can_reach_location("Newt Altar: Distant Roost (2)"))


class TestNewtAltarSingle(RoR2ChallengesTestBase):
    options = {"interactable_shuffle": True}

    def test_the_old_check(self) -> None:
        names = {l["name"] for l in self.world.included_locations}
        self.assertIn("Use Newt Altar", names)
        self.assertFalse(any(name.startswith("Newt Altar: ") for name in names))
        self.assertEqual(self.world.fill_slot_data()["newt_altar_locations"], {})


GENERATOR_ROUTE = ["Environment: Titanic Plains", "Environment: Wetland Aspect", "Environment: Rallypoint Delta",
                   "Environment: Abyssal Depths", "Environment: Sky Meadow"]


class TestArtifactCodes(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "artifact_code_checks": True, "starting_survivors": "vanilla"}

    def test_a_new_code_for_every_tablet(self) -> None:
        keys = {l["key"] for l in self.world.included_locations if l["kind"] == "artifact_code"}
        data = self.world.fill_slot_data()["artifact_codes"]
        self.assertEqual(len(keys), 15)
        self.assertEqual(set(data), keys)
        codes = [entry["code"] for entry in data.values()]
        self.assertEqual(len(set(codes)), 15)
        for code in codes:
            self.assertRegex(code, "^[CTDS]{9}$")
        self.assertFalse(set(codes) & set(CATALOG["artifact_codes"]["originals"].values()))
        self.assertEqual(data["code:golemplains"]["scenes"], ["golemplains2"])
        self.assertTrue(data["code:shipgraveyard_arena"]["halves"])

    def test_needs_the_tablet_and_a_generator(self) -> None:
        self.collect_by_name(GENERATOR_ROUTE[:3])
        self.assertFalse(self.can_reach_location("Artifact Code: Titanic Plains"))
        self.collect_by_name(GENERATOR_ROUTE[3:])
        for name in ("Titanic Plains", "Wetland Aspect", "Sky Meadow", "Bazaar Between Time"):
            if name == "Bazaar Between Time":
                self.collect_by_name(["Environment: Bazaar Between Time"])
            with self.subTest(name):
                self.assertTrue(self.can_reach_location(f"Artifact Code: {name}"))
        self.assertFalse(self.can_reach_location("Artifact Code: Iron Alluvium"))  # never the starting environment

    def test_the_broken_tablet_needs_both_halves(self) -> None:
        name = "Artifact Code: Siren's Call and Void Fields"
        self.collect_by_name([*GENERATOR_ROUTE, "Environment: Siren's Call"])
        self.assertFalse(self.can_reach_location(name))
        self.collect_by_name(["Environment: Bazaar Between Time", "Environment: Void Fields"])
        self.assertTrue(self.can_reach_location(name))

    def test_the_aqueduct_needs_the_gate(self) -> None:
        self.collect_by_name([*GENERATOR_ROUTE, "Environment: Abandoned Aqueduct"])
        self.assertEqual(self.can_reach_location("Artifact Code: Abandoned Aqueduct"), self.can_reach_location("Death Do Us Part"))
        self.collect_by_name(["Survivor: Engineer", "Survivor: Captain", "Survivor: REX"])
        self.assertTrue(self.can_reach_location("Artifact Code: Abandoned Aqueduct"))


class TestArtifactCodesWithItems(RoR2ChallengesTestBase):
    """Without item randomization the feather and the flight equipment can always be found."""
    options = {**TestArtifactCodes.options, "item_randomization": True}

    def test_some_tablets_need_height_or_flight(self) -> None:
        # User, 2026-12-27: one Hopoo Feather is enough on Abyssal Depths, not on Rallypoint Delta's island.
        for item in self.multiworld.precollected_items[self.player]:
            self.multiworld.state.remove(item)  # they are random, and may have one of these
        self.collect_by_name(GENERATOR_ROUTE)
        for name in ("Rallypoint Delta", "Abyssal Depths", "Bulwark's Ambry"):
            self.assertFalse(self.can_reach_location(f"Artifact Code: {name}"), name)
        self.collect_by_name(["Survivor: Mercenary"])  # two jumps
        self.assertTrue(self.can_reach_location("Artifact Code: Abyssal Depths"))
        self.assertFalse(self.can_reach_location("Artifact Code: Rallypoint Delta"))
        self.collect_by_name(["Survivor: Artificer", "Skill: Artificer - Ion Surge", "Environment: Bulwark's Ambry"])
        for name in ("Rallypoint Delta", "Abyssal Depths", "Bulwark's Ambry"):
            self.assertTrue(self.can_reach_location(f"Artifact Code: {name}"), name)


class TestArtifactCodesBaseGame(RoR2ChallengesTestBase):
    options = {"artifact_code_checks": True}

    def test_thirteen(self) -> None:
        self.assertEqual(sum(l["kind"] == "artifact_code" for l in self.world.included_locations), 13)


class TestArtifactCodesOff(RoR2ChallengesTestBase):
    def test_none(self) -> None:
        self.assertFalse(any(l["kind"] == "artifact_code" for l in self.world.included_locations))
        self.assertEqual(self.world.fill_slot_data()["artifact_codes"], {})


class TestArtifactCodeLogic(RoR2ChallengesTestBase):
    """The code's own part is the same as Death Do Us Part's, whichever way that changes."""

    def test_same_logic_as_the_gate(self) -> None:
        logic = CATALOG["logic"]["locations"]
        name = next(l["key"] for l in CATALOG["locations"] if l["name"] == "Death Do Us Part")
        gate = logic[name]["requires"]
        code = logic["code:goolake"]["requires"]
        self.assertEqual(code[1:-1], gate[1:])


class TestNewtShop(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "newt_shop": True, "item_randomization": True, "interactable_shuffle": True}

    def test_nine_stands_and_their_prices(self) -> None:
        stands = self.world.fill_slot_data()["newt_shop"]
        self.assertEqual(len(stands), 9)
        prices = {(s["scene"], s["price"], s["cost"]) for s in stands.values()}
        self.assertEqual(prices, {("bazaar", "lunar_coins", 5), ("computationalexchange", "key_item", 1),
                                  ("soul1", "hexes", 2), ("sad1", "hexes", 2), ("surv2", "hexes", 2)})

    def test_the_winnowing_stands_need_hexes(self) -> None:
        state = self.multiworld.get_all_state(False)
        name = "Newt Shop: Winnowing of Mortality"
        self.assertTrue(state.can_reach_location(name, self.player))
        for item in ("Interactable: Concept Reliquary", "Interactable: Hallowed Shrine"):
            state.remove(self.world.create_item(item))
        self.assertFalse(state.can_reach_location(name, self.player))
        self.assertTrue(state.can_reach_location("Newt Shop: Bazaar Between Time 3", self.player))


class TestNewtShopBaseGame(RoR2ChallengesTestBase):
    options = {"newt_shop": True}

    def test_only_the_bazaar(self) -> None:
        names = {l["name"] for l in self.world.included_locations if l["kind"] == "newt_shop"}
        self.assertEqual(names, {f"Newt Shop: Bazaar Between Time {n}" for n in (1, 2, 3)})


class TestNewtShopOff(RoR2ChallengesTestBase):
    def test_none(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["newt_shop"], {})


class TestMonsterShuffle(RoR2ChallengesTestBase):
    options = {**ALL_DLC, "monster_shuffle": "all"}

    def spawns(self, key: str, logic=None) -> list:
        return (logic or self.world.logic.logic)["locations"][key]["spawns"] or []

    def test_lists_move_one_to_one(self) -> None:
        self.assertEqual(set(self.world.monster_sources), {"bosses", "monsters"})
        for kind, sources in self.world.monster_sources.items():
            with self.subTest(kind):
                self.assertEqual(sorted(sources), sorted(CATALOG["monster_lists"]))
                self.assertEqual(sorted(sources.values()), sorted(sources))

    def test_a_monster_goes_where_its_list_goes(self) -> None:
        lists, sources = CATALOG["monster_lists"], self.world.monster_sources
        for kind in ("bosses", "monsters"):
            for scene, source in sources[kind].items():
                for key in lists[source][kind]:
                    with self.subTest(key, scene=scene):
                        before = [s[2:] for s in self.spawns(key, CATALOG["logic"]) if s[0] == "place" and s[1] == source]
                        self.assertTrue(before)
                        after = [s[2:] for s in self.spawns(key) if s[0] == "place" and s[1] == scene]
                        for conditions in before:
                            self.assertIn(conditions, after)

    def test_nothing_else_moves(self) -> None:
        lists = CATALOG["monster_lists"]
        for key, block in CATALOG["logic"]["locations"].items():
            if not key.startswith("kill:"):
                continue
            fixed = [s for s in block["spawns"] or [] if s[0] != "place" or s[1] not in lists]
            for spawn in fixed:
                self.assertIn(spawn, self.spawns(key))
            self.assertEqual(len(block["spawns"] or []), len(self.spawns(key)))

    def test_minions_follow_their_parent(self) -> None:
        parents = {"kill:GeepBody": "kill:GupBody", "kill:GipBody": "kill:GeepBody", "kill:LynxiteSpire": "kill:TotemBody",
                   "kill:Mushling": "kill:BigMush", "kill:SolusMine": "kill:MinePodBody",
                   "kill:SeveredProbe": "kill:SolusAmalgamatorBody"}
        for minion, parent in parents.items():
            with self.subTest(minion):
                block = CATALOG["logic"]["locations"][minion]
                self.assertIn(["loc", parent], [block["requires"], *(block["spawns"] or [])])

    def test_challenges_that_need_a_monster_on_a_map(self) -> None:
        for key, needs in CATALOG["monster_challenges"].items():
            with self.subTest(key):
                places = [s for s in self.spawns(needs["monster"]) if s[0] == "place" and s[1] in needs["environments"]]
                self.assertEqual(self.spawns(key), places)
                included = any(l["key"] == key for l in self.world.included_locations)
                self.assertEqual(included, bool(places) and self.world.logic.location_possible(key))

    def test_slot_data(self) -> None:
        data = self.world.fill_slot_data()["monster_shuffle"]
        self.assertEqual(set(data), {"bosses", "monsters", "pools"})
        self.assertEqual(len(data["pools"]), 25)
        self.assertTrue(data["pools"]["lakes"][1].endswith("dpLakesnightMonsters.asset"))
        self.assertIsNone(data["pools"]["skymeadow"][1])
        place = next(s for s in self.spawns("kill:BeetleQueenBody") if s[0] == "place")
        self.assertIn(place[1], str(self.world.fill_slot_data()["tracker"]["locations"]["kill:BeetleQueenBody"]))


class TestMonsterShuffleBosses(RoR2ChallengesTestBase):
    options = {"monster_shuffle": "bosses"}

    def test_only_bosses_of_this_seeds_environments(self) -> None:
        self.assertEqual(set(self.world.monster_sources), {"bosses"})
        sources = self.world.monster_sources["bosses"]
        self.assertEqual(set(sources), set(self.world.environments) & set(CATALOG["monster_lists"]))
        self.assertEqual(sorted(sources.values()), sorted(sources))
        logic = self.world.logic.logic["locations"]
        self.assertEqual(logic["kill:LemurianBody"], CATALOG["logic"]["locations"]["kill:LemurianBody"])
        self.assertEqual(logic["ach:SuicideHermitCrabs"], CATALOG["logic"]["locations"]["ach:SuicideHermitCrabs"])


class TestMonsterShuffleOff(RoR2ChallengesTestBase):
    def test_none(self) -> None:
        self.assertEqual(self.world.monster_sources, {})
        self.assertEqual(self.world.fill_slot_data()["monster_shuffle"], {})


class TestMonsterShuffleKeepsEveryMonster(unittest.TestCase):
    def test_every_monster_can_still_be_found(self) -> None:
        for dlcs in ({}, ALL_DLC, {"dlc_hallowed_concepts": True}):
            for shuffle in ("bosses", "all"):
                kills = []
                for option in ("off", shuffle):
                    multiworld = setup_multiworld(RoR2ChallengesWorld, steps=("generate_early",), seed=7,
                                                  options={**dlcs, "monster_shuffle": option})
                    kills.append({l["key"] for l in multiworld.worlds[1].included_locations if l["kind"] == "kill"})
                with self.subTest(dlcs=dlcs, shuffle=shuffle):
                    self.assertEqual(*kills)


class TestLoopVariantVisits(RoR2ChallengesTestBase):
    """The loop-only variants are only offered once a run has looped, so their visit checks need a loop."""

    def test_loop_variants_need_loop(self) -> None:
        def needs_loop(node) -> bool:
            return node[0] == "loop" or (node[0] == "and" and any(needs_loop(child) for child in node[1:]))

        for scene in ("lakesnight", "villagenight", "habitatfall", "ironalluvium2"):
            with self.subTest(scene):
                self.assertTrue(needs_loop(CATALOG["logic"]["locations"][f"visit:scene:{scene}"]["requires"]))
