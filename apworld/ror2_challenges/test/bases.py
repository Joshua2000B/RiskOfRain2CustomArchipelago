from test.bases import WorldTestBase

from ..world import RoR2ChallengesWorld


class RoR2ChallengesTestBase(WorldTestBase):
    game = "Risk of Rain 2 Challenges"
    world: RoR2ChallengesWorld

    def world_setup(self, *args, **kwargs) -> None:
        super().world_setup(*args, **kwargs)
        # Logic runs on events ("Reached: <environment>", "Reached Stage N"). The harness only collects them
        # when a test collects an item, so collect the ones the starting state already reaches.
        if getattr(self, "multiworld", None):
            self.multiworld.state.sweep_for_advancements()
