from .bases import RoR2ChallengesTestBase


class TestSurvivorLogic(RoR2ChallengesTestBase):
    def test_default_survivors_need_nothing(self) -> None:
        self.assertTrue(self.can_reach_location("Win as Commando"))
        self.assertTrue(self.can_reach_location("Huntress: Finishing Touch"))

    def test_locked_survivor_wins_need_the_survivor(self) -> None:
        self.assertAccessDependency(["Win as Artificer"], [["Survivor: Artificer"]], only_check_listed=True)
        self.assertAccessDependency(["Win as MUL-T"], [["Survivor: MUL-T"]], only_check_listed=True)


class TestGoalNeedsSurvivors(RoR2ChallengesTestBase):
    options = {"goal_survivor_wins": 4}

    def test_goal(self) -> None:
        self.assertBeatable(False)
        self.collect_by_name(["Survivor: Artificer"])
        self.assertBeatable(False)
        self.collect_by_name(["Survivor: MUL-T"])
        self.assertBeatable(True)
