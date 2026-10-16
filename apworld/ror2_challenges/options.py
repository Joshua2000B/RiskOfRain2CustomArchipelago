from dataclasses import dataclass

from Options import PerGameCommonOptions, Range


class GoalSurvivorWins(Range):
    """
    How many different survivors you must win a run with to complete your goal.

    Any ending that counts as a win in the game counts here (Mithrix, Obliteration, the Twisted
    Scavenger, Voidling, False Son, the Solus Heart, N'kuhana).
    """
    display_name = "Survivor Wins for Goal"
    range_start = 1
    range_end = 5
    default = 1


@dataclass
class RoR2ChallengesOptions(PerGameCommonOptions):
    goal_survivor_wins: GoalSurvivorWins
