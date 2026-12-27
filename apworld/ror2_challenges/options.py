from dataclasses import dataclass

from Options import Choice, DeathLink, DefaultOnToggle, OptionCounter, OptionGroup, OptionSet, PerGameCommonOptions, Range, Toggle

# Filler item names: Lunar Coins and the gifts (data/logic_overrides.yaml "gifts"; a test checks they
# match the catalog).
FILLER_NAMES = ["Lunar Coins", "Common Item", "Uncommon Item", "Legendary Item", "Boss Item", "Lunar Item",
                "Equipment", "Elite Aspect", "Gold", "Experience", "Drone Buddy"]

# Item randomization pool categories (catalog item "pool" categories, apart from void, which rides
# with its group).
STARTING_POOL_KEYS = ["common", "uncommon", "legendary", "lunar", "hallowed", "hex", "page", "equipment",
                      "lunar_equipment"]

# Trap item names (data/logic_overrides.yaml "traps"; a test checks they match the catalog).
TRAP_NAMES = ["Mountain Trap", "Combat Trap", "Pest Control", "Artifact Trap", "Order Trap", "Time Warp",
              "Heresy Trap", "Hex Trap", "Invalidation Trap", "Umbra Trap", "Evolution Trap", "Lemurian Trap"]


class DLCSurvivorsOfTheVoid(Toggle):
    """Include Survivors of the Void content (survivors, environments, challenges, the Voidling ending)."""
    display_name = "DLC: Survivors of the Void"


class DLCSeekersOfTheStorm(Toggle):
    """Include Seekers of the Storm content (survivors, environments, challenges, the False Son ending)."""
    display_name = "DLC: Seekers of the Storm"


class DLCAlloyedCollective(Toggle):
    """
    Include Alloyed Collective content (survivors, environments, challenges, the Solus Heart ending).
    """
    display_name = "DLC: Alloyed Collective"


class DLCHallowedConcepts(Toggle):
    """
    Include Hallowed Concepts content (survivors, environments, challenges, N'kuhana's ending).
    """
    display_name = "DLC: Hallowed Concepts"


class GoalSurvivorWins(Range):
    """
    Goal part: win a run with this many different survivors (capped at the survivors available).
    0 turns this part off. The goal is complete when every enabled part is.
    """
    display_name = "Goal: Survivor Wins"
    range_start = 0
    range_end = 21
    default = 3


class GoalFinalBosses(Range):
    """
    Goal part: kill this many different final bosses: Mithrix, the Twisted Scavenger, the Voidling (SotV),
    the False Son (SotS), the Solus Heart (AC) and the Echo of Providence (HC). Capped at the ones
    the enabled DLCs have. 0 turns this part off.
    """
    display_name = "Goal: Final Bosses"
    range_start = 0
    range_end = 6
    default = 0


class GoalExploration(Toggle):
    """Goal part: visit every environment in the seed, across any number of runs."""
    display_name = "Goal: Exploration"


class VisitChecks(Toggle):
    """
    The first visit to each environment is a check ("Visit <environment>"). The three Winnowings are
    one item, but a check each.
    """
    display_name = "Visit Checks"


class StageCompleteChecks(DefaultOnToggle):
    """
    Charging the teleporter and defeating its boss is a check, once for each environment with a
    teleporter ("Stage Complete: Titanic Plains"). The Void Fields (all nine Cell Vents), the Void Locus
    (all four Deep Void Signals) and each Winnowing (a finished trial) have one too. These checks add no
    items of their own, so they make room for more filler.
    """
    display_name = "Stage Complete Checks"


class NewtAltarChecks(Choice):
    """
    single: using a Newt Altar is one check ("Use Newt Altar"), with interactable shuffle.
    per_environment: one check in each environment with Newt Altars ("Newt Altar: Distant Roost") instead,
    also without interactable shuffle. Newt Altars cost no Lunar Coins then. With interactable shuffle you
    still need the Newt Altar item first.
    """
    display_name = "Newt Altar Checks"
    option_single = 0
    option_per_environment = 1
    default = 0


class ArtifactCodeChecks(Toggle):
    """
    The code tablets found on some stages show new codes, random for the seed. Entering one at the Compound
    Generator (Sky Meadow, Helminth Hatchery) is a check: 13 in the base game, 15 with every DLC. Such a code
    opens no portal. The artifacts' own codes still work, and a tablet shows its original code again once its
    check is done.
    """
    display_name = "Artifact Code Checks"


class NewtShop(Toggle):
    """
    The Newt sells checks, one per stand: three stands in the Bazaar Between Time (5 Lunar Coins each), three in the
    Computational Exchange (a key item each, such as a Rusted Key or a Sentry Key; Alloyed Collective) and one at the
    end of each Winnowing (2 hexes each; Hallowed Concepts). A stand tells you what it sells, and for whom.
    """
    display_name = "Newt Shop"


class SplitVariants(Toggle):
    """
    For the exploration goal, visit checks, Stage Complete checks and Newt Altar checks, count environment
    variants separately: Titanic Plains and its second layout, Treeborn Colony and Golden Dieback, the four
    Bulwark's Ambries, and so on. Each environment is still one item.
    """
    display_name = "Split Environment Variants"


class AcceptedEndings(OptionSet):
    """
    Which endings count as a win for "Win as <survivor>" and the goal. Each of them is also a check
    ("Ending: Escape", with any survivor). Endings from disabled DLCs are ignored.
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
    random_single: you start with one random survivor, and every other survivor is an item. Each
    survivor without an unlock challenge then gets a custom challenge that is a check.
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
    long single run. luck: mostly up to chance. dying: needs dying over and over (5, 20 or 3 burning
    deaths over many runs).
    """
    display_name = "Excluded Challenge Tags"
    valid_keys = ["online", "monsoon", "long_run", "luck", "dying"]
    default = frozenset(["online", "dying"])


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
    (Mithrix, Aurelionite, the Artifact Reliquary, ...). elites: the first kill of each elite type
    ("Defeat a Blazing Elite", ...).
    """
    display_name = "Kill Checks"
    valid_keys = ["normal_monsters", "normal_bosses", "special_monsters", "special_bosses", "elites"]
    default = frozenset(valid_keys)


class InteractableShuffle(Toggle):
    """
    Interactables other than the normal Chest (shrines, drones, printers, multishops, large and
    legendary chests, barrels, Newt Altars, ...) are items: they don't spawn until you receive them,
    and using each kind for the first time is a check. At the normal Logic Difficulty, a win needs
    some of the bigger chests first (see Logic Difficulty).
    Special ones (lockboxes, Lunar Buds, the Glass Frog, ...) are checks too, but are never locked.
    """
    display_name = "Interactable Shuffle"


class StageTierShuffle(Toggle):
    """
    Normal-path environments get a random stage tier (1-5); each tier keeps its usual number of
    environments. Which monsters spawn and how early special paths open follow the new layout.
    An environment on tier 5 gets the Primordial Teleporter. The Path of the Colossus (Reformed
    Altar, Treeborn Colony / Golden Dieback) and Conduit Canyon stay where they are.
    """
    display_name = "Stage-Tier Shuffle"


class MonsterShuffle(Choice):
    """
    Which bosses and monsters appear where.
    off: as in the game.
    bosses: each normal-path environment gets the whole list of teleporter bosses of a random other one.
    all: the bosses and, separately, all other monsters.
    Every monster can still be found, and logic follows the new places. Hidden realms and final stages keep
    their own monsters. A boss that costs too much for the teleporter still becomes a Horde of Many, so a
    strong one shows up once the difficulty is high enough.
    """
    display_name = "Monster Shuffle"
    option_off = 0
    option_bosses = 1
    option_all = 2
    default = 0


class NextStageChoice(Choice):
    """
    How the next environment is chosen.
    default: the game picks one of your unlocked environments of the next tier.
    teleporter_seers: after the teleporter event, a free Lunar Seer appears for each unlocked
    environment of the next tier; buy one to go there (or just use the teleporter for a random one).
    The Bazaar's seers are turned off.
    bazaar_seers: only the Bazaar Between Time lets you choose. Its seers are free, and there is one
    for each unlocked environment of the next tier, plus Gilded Coast and Commencement when they
    are unlocked (Commencement after a tier-5 stage).
    """
    display_name = "Next Stage Choice"
    option_default = 0
    option_teleporter_seers = 1
    option_bazaar_seers = 2
    default = 0


class DefaultSkillLock(Toggle):
    """
    Survivors start with only their default primary skill. Their default secondary, utility and
    special are items, each with its own challenge (a check). Captain also starts without any Supply
    Beacon; Acrid starts with Poison or Blight, Operator with one random drone, Acolyte with a random
    passive. At the normal Logic Difficulty, a survivor isn't expected to complete a stage before you
    have one of their secondary skills, and one for a survivor you start with is placed early (in anyone's
    world).
    """
    display_name = "Default Skill Lock"


class DefaultSkillShuffle(Toggle):
    """
    Each skill slot starts with a random skill of that slot instead of the default one; the other
    skills of the slot (the default included) are items. Skills that are free in the base game get
    their own challenge. With Default Skill Lock as well, only the primary slot starts filled.
    """
    display_name = "Default Skill Shuffle"


class DefaultDifficulty(Choice):
    """The difficulty the lobby starts on. You can still pick another one (unless Forced Difficulty is set)."""
    display_name = "Default Difficulty"
    option_drizzle = 0
    option_rainstorm = 1
    option_monsoon = 2
    default = 1


class EclipseDifficulties(Toggle):
    """
    The lobby also offers Eclipse 1 to 8 in normal runs: Eclipse's difficulty modifiers without
    Eclipse mode's rules (artifacts and Karma stay your choice, and no Eclipse progress is recorded).
    """
    display_name = "Eclipse Difficulties"


class ForcedDifficulty(Choice):
    """
    Every run is played on this difficulty; the lobby offers no other. Below Monsoon, the challenges
    that need Monsoon (the Monsoon skins, The Calm, Deicide) aren't checks. Eclipse levels count as
    Monsoon.
    """
    display_name = "Forced Difficulty"
    option_off = 0
    option_drizzle = 1
    option_rainstorm = 2
    option_monsoon = 3
    option_eclipse_1 = 4
    option_eclipse_2 = 5
    option_eclipse_3 = 6
    option_eclipse_4 = 7
    option_eclipse_5 = 8
    option_eclipse_6 = 9
    option_eclipse_7 = 10
    option_eclipse_8 = 11
    default = 0


class LogicDifficulty(Choice):
    """
    How much logic expects of your runs before it counts a win (or a final boss kill) as possible.
    normal: a secondary skill before a survivor completes a stage (with Default Skill Lock), and later
    stages for challenges that are slow at the start (Macho, Keyed Up, Slaughter, ...). A win needs a
    skill in every slot, and with interactable shuffle a Large Chest (or the common and
    uncommon Multishop Terminals), a Legendary Chest, and an Equipment Barrel (or the equipment
    Multishop Terminal).
    hard: only the survivor's starting skills, and with interactable shuffle only normal chests.
    With Item Randomization, at both levels a win also needs 20 common, 15 uncommon and 5 legendary
    items unlocked, among them 10 healing, 10 damage and 10 utility items, and challenges that can't
    be done without certain items ask for them (Order Up!, 5 equipment for Experimenting, ...).
    normal also asks for one fitting item for challenges that usually need one (a damage item for
    Macho, a cooldown item for Mercenary: Flash of Blades, ...); hard asks for none of those.
    """
    display_name = "Logic Difficulty"
    option_normal = 0
    option_hard = 1
    default = 0


class MusicRandomization(Choice):
    """
    Cosmetic. Every environment plays a random stage song, and a random boss song once the
    teleporter starts. Stage and boss songs are shuffled separately; special fights (Mithrix,
    Voidling, the Solus Wing, Shovidence) keep their music, and Prime Meridian and Neural Sanctum
    keep theirs entirely.
    off: the game's own music. per_seed: each environment keeps its random songs for the whole seed
    (listed in the spoiler log). every_stage: new random songs every time you enter a stage.
    """
    display_name = "Music Randomization"
    option_off = 0
    option_per_seed = 1
    option_every_stage = 2
    default = 0


class Skins(Choice):
    """
    fill: skins fill otherwise empty item slots; skins that don't fit are given at the start.
    start_with_all: all skins are unlocked from the start and never take item slots (their slots
    hold filler and traps instead).
    """
    display_name = "Skins"
    option_fill = 0
    option_start_with_all = 1
    default = 1


class ItemRandomization(Toggle):
    """
    Items and equipment are locked until you receive them. Each run starts with a small random pool
    (see Starting Item Pool), and every other item is an Archipelago item; a locked item never drops
    at random, but can still be given by something that names it (a Wandering CHEF recipe, ...).
    Items you receive in a run join it from the next roll on (chests already on the stage keep what
    they hold). A void item comes with the item it corrupts, and some items come together (Kjaro's
    and Runald's Band, the four Heresy items). Not locked: boss, planet and meal items, scrap,
    elite aspects, Reincarnation and the Shredded Page.
    With too few locations for all of them, the starting pool grows until they fit, so filler
    becomes rare. Most hexes count as filler for other players, but still get their places before gifts. Logic Difficulty says how many items logic expects before a win.
    """
    display_name = "Item Randomization"


class StartingItemPool(OptionCounter):
    """
    With Item Randomization: the fewest items of each kind you start with (more if the seed has too
    few locations), at least 1 of each. With Survivors of the Void, the commons, uncommons and
    legendaries each include one item that comes with its void item. Hallowed, hex and page items
    need Hallowed Concepts.
    """
    display_name = "Starting Item Pool"
    valid_keys = STARTING_POOL_KEYS
    min = 1
    max = 100
    default = {"common": 12, "uncommon": 8, "legendary": 3, "lunar": 3, "hallowed": 2, "hex": 1, "page": 1,
               "equipment": 2, "lunar_equipment": 1}


class FillerWeights(OptionCounter):
    """
    How likely each filler item is (0 switches it off), for the item slots nothing else fills. Every
    kind that is on comes at least once if there is room (skins and, with Item Randomization, some
    items start unlocked to make it); the weights pick the rest.
    Lunar Coins: 5 lunar coins, once. Every other filler is a gift: it arrives as soon as you
    receive it in a run, and again at the start of every run after that, so your runs grow
    stronger as the seed goes on. Common Item, Uncommon Item, Legendary Item, Boss Item, Lunar Item
    and Equipment drop one item at your feet, picked from the ones you have unlocked; Elite Aspect
    drops a random elite aspect (Ifrit's Distinction, ...). Gold is three small chests' worth at
    the current price; Experience is two levels; Drone Buddy is a random common drone that joins
    you, one you could buy yourself (its Interactable item received, on a stage you can reach; none:
    nothing). Gifts drop 2 seconds after you first move in a stage (5 seconds at most), clear of drop pods
    and spawn animations.
    """
    display_name = "Filler Weights"
    valid_keys = FILLER_NAMES
    min = 0
    max = 100
    # Equipment and Elite Aspect low (one equipment slot): about 3 and 1 in a default all-DLC seed.
    default = {"Lunar Coins": 20, "Common Item": 20, "Uncommon Item": 15, "Legendary Item": 4, "Boss Item": 6,
               "Lunar Item": 4, "Equipment": 6, "Elite Aspect": 2, "Gold": 15, "Experience": 12, "Drone Buddy": 8}


class TrapPercentage(Range):
    """
    How much of the filler (the items that fill otherwise empty item slots) is traps instead. Below
    100, one of every filler kind comes first, so a seed with little filler has fewer traps.
    A trap fires a few seconds after you receive it, or early in your next stage if you aren't in a
    run (and never in the Bazaar Between Time or the Computational Exchange).
    """
    display_name = "Trap Percentage"
    range_start = 0
    range_end = 100
    default = 25


class TrapWeights(OptionCounter):
    """
    How likely each trap is (0 switches it off). Traps of a DLC that isn't enabled never appear.
    Mountain Trap: the teleporter gets a Shrine of the Mountain stack. Combat Trap: monsters spawn
    near you, as from a Shrine of Combat. Pest Control: a swarm of Blind Pests. Artifact Trap: a
    random artifact for this stage. Order Trap: your items are sequenced as by a Shrine of Order.
    Time Warp: the difficulty timer jumps 3 minutes. Heresy Trap: a random Heresy item for this
    stage. Hex Trap: three random hexes. Invalidation Trap: your items are disabled for 10 seconds.
    Umbra Trap: a dark copy of you attacks, as from the Artifact of Vengeance. Evolution Trap: every
    monster gets a random item for the rest of the run. Lemurian Trap: you are a Lemurian for 22 seconds.
    """
    display_name = "Trap Weights"
    valid_keys = TRAP_NAMES
    min = 0
    max = 100
    # Combat, Time Warp and Pest Control most common, Order Trap the rarest (decided 2026-10-23). Evolution
    # low too, because it lasts for the run.
    default = {"Mountain Trap": 10, "Combat Trap": 15, "Pest Control": 15, "Artifact Trap": 10, "Order Trap": 3,
               "Time Warp": 15, "Heresy Trap": 12, "Hex Trap": 8, "Invalidation Trap": 8, "Umbra Trap": 6,
               "Evolution Trap": 4, "Lemurian Trap": 8}


class ChallengeLunarCoins(DefaultOnToggle):
    """Completing a challenge still awards the lunar coins it normally gives."""
    display_name = "Challenge Lunar Coins"


class ChallengesDeathLink(DeathLink):
    """When a run ends on a Defeat screen, everyone else with DeathLink dies; when one of them dies, so
    do you, at once. A revive (Dio's Best Friend, ...) keeps the run going, so it sends nothing, and
    neither do endings that aren't deaths (wins, and offering yourself to N'kuhana)."""


@dataclass
class RoR2ChallengesOptions(PerGameCommonOptions):
    dlc_survivors_of_the_void: DLCSurvivorsOfTheVoid
    dlc_seekers_of_the_storm: DLCSeekersOfTheStorm
    dlc_alloyed_collective: DLCAlloyedCollective
    dlc_hallowed_concepts: DLCHallowedConcepts
    goal_survivor_wins: GoalSurvivorWins
    goal_final_bosses: GoalFinalBosses
    goal_exploration: GoalExploration
    starting_survivors: StartingSurvivors
    accepted_endings: AcceptedEndings
    environment_shuffle: EnvironmentShuffle
    challenge_categories: ChallengeCategories
    excluded_challenge_tags: ExcludedChallengeTags
    grind_challenges: GrindChallenges
    kill_checks: KillChecks
    visit_checks: VisitChecks
    stage_complete_checks: StageCompleteChecks
    newt_altar_checks: NewtAltarChecks
    artifact_code_checks: ArtifactCodeChecks
    newt_shop: NewtShop
    split_variants: SplitVariants
    interactable_shuffle: InteractableShuffle
    stage_tier_shuffle: StageTierShuffle
    monster_shuffle: MonsterShuffle
    next_stage_choice: NextStageChoice
    default_skill_lock: DefaultSkillLock
    default_skill_shuffle: DefaultSkillShuffle
    skins: Skins
    item_randomization: ItemRandomization
    starting_item_pool: StartingItemPool
    default_difficulty: DefaultDifficulty
    eclipse_difficulties: EclipseDifficulties
    forced_difficulty: ForcedDifficulty
    logic_difficulty: LogicDifficulty
    music_randomization: MusicRandomization
    filler_weights: FillerWeights
    trap_percentage: TrapPercentage
    trap_weights: TrapWeights
    challenge_lunar_coins: ChallengeLunarCoins
    death_link: ChallengesDeathLink


option_groups = [
    OptionGroup("Content", [DLCSurvivorsOfTheVoid, DLCSeekersOfTheStorm, DLCAlloyedCollective, DLCHallowedConcepts]),
    OptionGroup("Goal", [GoalSurvivorWins, AcceptedEndings, GoalFinalBosses, GoalExploration]),
    OptionGroup("Checks", [ChallengeCategories, ExcludedChallengeTags, GrindChallenges, KillChecks, VisitChecks,
                           StageCompleteChecks, NewtAltarChecks, ArtifactCodeChecks, NewtShop, SplitVariants]),
    OptionGroup("Items", [StartingSurvivors, EnvironmentShuffle, InteractableShuffle, DefaultSkillLock,
                          DefaultSkillShuffle, Skins, ItemRandomization, StartingItemPool, ChallengeLunarCoins,
                          FillerWeights]),
    OptionGroup("World", [StageTierShuffle, MonsterShuffle, NextStageChoice]),
    OptionGroup("Difficulty", [DefaultDifficulty, EclipseDifficulties, ForcedDifficulty, LogicDifficulty]),
    OptionGroup("Traps", [TrapPercentage, TrapWeights]),
    OptionGroup("Multiworld", [ChallengesDeathLink]),
    OptionGroup("Cosmetic", [MusicRandomization]),
]

# Web presets only support simple option types (no OptionSet).
option_presets = {
    "Quick": {"goal_survivor_wins": 1, "grind_challenges": "remove"},
    "Standard": {},
    "Long": {"goal_survivor_wins": 8, "grind_challenges": "normal"},
}
