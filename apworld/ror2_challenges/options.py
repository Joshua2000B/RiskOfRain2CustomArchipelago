from dataclasses import dataclass

from Options import Choice, DefaultOnToggle, OptionGroup, OptionSet, PerGameCommonOptions, Range, Toggle


class DLCSurvivorsOfTheVoid(Toggle):
    """Include Survivors of the Void content (survivors, environments, challenges, the Voidling ending)."""
    display_name = "DLC: Survivors of the Void"


class DLCSeekersOfTheStorm(Toggle):
    """Include Seekers of the Storm content (survivors, environments, challenges, the False Son ending)."""
    display_name = "DLC: Seekers of the Storm"


class DLCAlloyedCollective(Toggle):
    """
    Include Alloyed Collective content. Its hidden path (Access Nodes, Solutional Haunt, the
    Computational Exchange, the Solus Heart) follows the game code but is not playtested yet.
    """
    display_name = "DLC: Alloyed Collective"


class DLCHallowedConcepts(Toggle):
    """
    Include Hallowed Concepts content. Soulbound Threshold and N'kuhana's ending follow the game code
    but are not playtested yet.
    """
    display_name = "DLC: Hallowed Concepts"


class GoalSurvivorWins(Range):
    """How many different survivors you must win a run with. Capped at the number of survivors available."""
    display_name = "Survivor Wins for Goal"
    range_start = 1
    range_end = 21
    default = 3


class AcceptedEndings(OptionSet):
    """
    Which endings count as a win for "Win as <survivor>" and the goal. Endings from disabled DLCs are
    ignored.
    mithrix: escape the moon. obliteration: obliterate yourself at the Obelisk. twisted_scavenger: kill
    the Twisted Scavenger. voidling: kill the Voidling and take the Deep Void portal (SotV). false_son:
    defeat the False Son and rebirth (SotS). solus_heart: accept the Solus Heart's offer (AC).
    nkuhana: sacrifice yourself to N'kuhana after killing the Anima Harvester (HC).
    """
    display_name = "Accepted Endings"
    valid_keys = ["mithrix", "obliteration", "twisted_scavenger", "voidling", "false_son", "solus_heart", "nkuhana"]
    default = frozenset(valid_keys)


class StartingSurvivors(Choice):
    """
    vanilla: survivors without an unlock challenge (Commando, Huntress, and one per DLC) start unlocked.
    random_single: you start with one random survivor, and every other survivor is an item.
    Either way, each of those survivors has a custom challenge that is a check.
    """
    display_name = "Starting Survivors"
    option_vanilla = 0
    option_random_single = 1
    default = 0


class EnvironmentShuffle(DefaultOnToggle):
    """
    Environments are items: you can only travel to environments you have received. You start with one
    random stage-1 environment.
    """
    display_name = "Environment Shuffle"


class ChallengeCategories(OptionSet):
    """
    Which kinds of challenges are checks, by what they normally unlock.
    general: item and equipment unlocks. survivor_unlocks: challenges that unlock survivors, plus the
    custom challenges for survivors that start unlocked.
    skills: survivor skill challenges. skins: survivor skin challenges (mostly long Monsoon or
    late-game wins). artifacts: artifact trials.
    """
    display_name = "Challenge Categories"
    valid_keys = ["general", "survivor_unlocks", "skills", "skins", "artifacts"]
    default = frozenset(["general", "survivor_unlocks", "skills", "artifacts"])


class ExcludedChallengeTags(OptionSet):
    """
    Remove challenges with these tags.
    online: needs the online Prismatic Trials. monsoon: needs Monsoon difficulty. long_run: needs a very
    long single run. luck: mostly up to chance.
    """
    display_name = "Excluded Challenge Tags"
    valid_keys = ["online", "monsoon", "long_run", "luck"]
    default = frozenset(["online"])


class GrindChallenges(Choice):
    """
    Lifetime-total challenges (3000 kills, 30 stages, 20 deaths, ...). Your Archipelago profile starts at
    zero, so these take many runs.
    normal: regular checks. no_progression: checks that never hold progression items.
    remove: not checks at all.
    """
    display_name = "Grind Challenges"
    option_normal = 0
    option_no_progression = 1
    option_remove = 2
    default = 1


class KillChecks(OptionSet):
    """
    Which first kills are checks ("Defeat <monster>"). Every kill counts, not only teleporter bosses.
    normal_monsters: regular enemies. normal_bosses: teleporter bosses. special_monsters: enemies that
    only appear through special events (Healing Core, Mimic, ...). special_bosses: unique bosses
    (Mithrix, Aurelionite, the Artifact Reliquary, ...).
    """
    display_name = "Kill Checks"
    valid_keys = ["normal_monsters", "normal_bosses", "special_monsters", "special_bosses"]
    default = frozenset(valid_keys)


class Skins(Choice):
    """
    fill: skins fill otherwise empty item slots; skins that don't fit are given at the start.
    start_with_all: all skins are unlocked from the start and never take item slots.
    """
    display_name = "Skins"
    option_fill = 0
    option_start_with_all = 1
    default = 0


class ChallengeLunarCoins(DefaultOnToggle):
    """Completing a challenge still awards the lunar coins it normally gives."""
    display_name = "Challenge Lunar Coins"


@dataclass
class RoR2ChallengesOptions(PerGameCommonOptions):
    dlc_survivors_of_the_void: DLCSurvivorsOfTheVoid
    dlc_seekers_of_the_storm: DLCSeekersOfTheStorm
    dlc_alloyed_collective: DLCAlloyedCollective
    dlc_hallowed_concepts: DLCHallowedConcepts
    goal_survivor_wins: GoalSurvivorWins
    starting_survivors: StartingSurvivors
    accepted_endings: AcceptedEndings
    environment_shuffle: EnvironmentShuffle
    challenge_categories: ChallengeCategories
    excluded_challenge_tags: ExcludedChallengeTags
    grind_challenges: GrindChallenges
    kill_checks: KillChecks
    skins: Skins
    challenge_lunar_coins: ChallengeLunarCoins


option_groups = [
    OptionGroup("Content", [DLCSurvivorsOfTheVoid, DLCSeekersOfTheStorm, DLCAlloyedCollective, DLCHallowedConcepts]),
    OptionGroup("Goal", [GoalSurvivorWins, AcceptedEndings]),
    OptionGroup("Checks", [ChallengeCategories, ExcludedChallengeTags, GrindChallenges, KillChecks]),
    OptionGroup("Items", [StartingSurvivors, EnvironmentShuffle, Skins, ChallengeLunarCoins]),
]

# Web presets only support simple option types (no OptionSet).
option_presets = {
    "Quick": {"goal_survivor_wins": 1, "grind_challenges": "remove"},
    "Standard": {},
    "Long": {"goal_survivor_wins": 8, "grind_challenges": "normal"},
}
