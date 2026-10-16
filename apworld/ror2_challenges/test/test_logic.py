from .bases import RoR2ChallengesTestBase


class TestDefaults(RoR2ChallengesTestBase):
    def test_default_survivors_need_no_survivor_item(self) -> None:
        self.collect_by_name(["Environment: Commencement", "Environment: Sky Meadow", "Environment: Siren's Call",
                              "Environment: Rallypoint Delta", "Environment: Wetland Aspect",
                              "Environment: Titanic Plains", "Environment: Distant Roost", "Environment: Verdant Falls"])
        self.assertTrue(self.can_reach_location("Win as Commando"))
        self.assertFalse(self.can_reach_location("Win as Artificer"))

    def test_survivor_skill_challenges_need_the_survivor(self) -> None:
        self.assertAccessDependency(["Artificer: Massacre"], [["Survivor: Artificer"]], only_check_listed=True)

    def test_environment_challenges_need_the_environment(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Distant Roost", "Environment: Verdant Falls"])
        self.assertFalse(self.can_reach_location("Death Do Us Part"))
        self.collect_by_name(["Environment: Abandoned Aqueduct"])
        self.assertTrue(self.can_reach_location("Death Do Us Part"))

    def test_mithrix_needs_the_route_to_commencement(self) -> None:
        tiers = ["Environment: Titanic Plains", "Environment: Wetland Aspect", "Environment: Rallypoint Delta",
                 "Environment: Siren's Call", "Environment: Sky Meadow"]
        self.collect_by_name(tiers)
        self.assertFalse(self.can_reach_location("Defeat Mithrix"))
        self.collect_by_name(["Environment: Commencement"])
        self.assertTrue(self.can_reach_location("Defeat Mithrix"))

    def test_a_moment_whole_needs_mercenary_for_beads(self) -> None:
        self.collect_by_name(["Environment: Titanic Plains", "Environment: Wetland Aspect", "Environment: Rallypoint Delta",
                              "Environment: Siren's Call", "Environment: Sky Meadow", "Environment: A Moment, Whole"])
        self.assertFalse(self.can_reach_location("Defeat Twisted Scavenger"))
        self.collect_by_name(["Survivor: Mercenary"])
        self.assertTrue(self.can_reach_location("Defeat Twisted Scavenger"))


class TestNoEnvironmentShuffle(RoR2ChallengesTestBase):
    options = {"environment_shuffle": False}

    def test_no_environment_items(self) -> None:
        names = {item.name for item in self.multiworld.itempool}
        self.assertFalse(any(name.startswith("Environment: ") for name in names))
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
    options = {"challenge_categories": ["general"], "boss_checks": False, "grind_challenges": "remove"}


class TestStartWithAllSkins(RoR2ChallengesTestBase):
    options = {"skins": "start_with_all"}

    def test_no_skins_in_pool(self) -> None:
        self.assertFalse(any(item.name.startswith("Skin: ") for item in self.multiworld.itempool))
