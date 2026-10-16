from test.bases import WorldTestBase

from ..world import RoR2ChallengesWorld


class RoR2ChallengesTestBase(WorldTestBase):
    game = "Risk of Rain 2 Challenges"
    world: RoR2ChallengesWorld
