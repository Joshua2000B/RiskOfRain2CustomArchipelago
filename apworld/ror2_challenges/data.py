"""
Item and location tables.

Milestone M2 uses a small hand-written subset of the base game. Milestone M3 replaces this module with
tables generated from the game dump (see docs/design/data-pipeline.md); IDs here follow the same blocks
so the generated registry can keep them.
"""
from typing import NamedTuple, Optional

from BaseClasses import ItemClassification


class SurvivorData(NamedTuple):
    name: str  # SurvivorDef.cachedName in the game
    display_name: str
    item: Optional[str]  # None: unlocked from the start


SURVIVORS: list[SurvivorData] = [
    SurvivorData("Commando", "Commando", None),
    SurvivorData("Huntress", "Huntress", None),
    SurvivorData("Mage", "Artificer", "Survivor: Artificer"),
    SurvivorData("Toolbot", "MUL-T", "Survivor: MUL-T"),
    SurvivorData("Bandit2", "Bandit", "Survivor: Bandit"),
]
SURVIVOR_BY_NAME = {survivor.name: survivor for survivor in SURVIVORS}


class ItemData(NamedTuple):
    id: int
    # What the client does with it: "unlock:<UnlockableDef name>" or "coins:<amount>".
    payload: str
    classification: ItemClassification


ITEMS: dict[str, ItemData] = {
    "Survivor: Artificer": ItemData(1000, "unlock:Characters.Mage", ItemClassification.progression),
    "Survivor: MUL-T": ItemData(1001, "unlock:Characters.Toolbot", ItemClassification.progression),
    "Survivor: Bandit": ItemData(1002, "unlock:Characters.Bandit2", ItemClassification.progression),
    "Skill: Commando - Tactical Slide": ItemData(1100, "unlock:Skills.Commando.SlideJet", ItemClassification.useful),
    "Skill: Huntress - Ballista": ItemData(1101, "unlock:Skills.Huntress.Snipe", ItemClassification.useful),
    "Unlock: Medkit": ItemData(2000, "unlock:Items.Medkit", ItemClassification.useful),
    "Unlock: Armor-Piercing Rounds": ItemData(2001, "unlock:Items.BossDamageBonus", ItemClassification.useful),
    "Unlock: Backup Magazine": ItemData(2002, "unlock:Items.SecondarySkillMagazine", ItemClassification.useful),
    "Unlock: Tougher Times": ItemData(2003, "unlock:Items.Bear", ItemClassification.useful),
    "Unlock: Crowbar": ItemData(2004, "unlock:Items.Crowbar", ItemClassification.useful),
    "Lunar Coins": ItemData(2900, "coins:5", ItemClassification.filler),
}
FILLER_ITEM = "Lunar Coins"


class LocationData(NamedTuple):
    id: int
    # What the client reports: "ach:<achievement identifier>" or "win:<SurvivorDef name>".
    key: str
    survivor: Optional[str] = None  # SurvivorDef name required to complete it


CHALLENGES: dict[str, LocationData] = {
    "Elite Slayer": LocationData(10000, "ach:KillEliteMonster"),
    "Advancement": LocationData(10001, "ach:CompleteTeleporter"),
    "Flawless": LocationData(10002, "ach:CompleteTeleporterWithoutInjury"),
    "Commando: Godspeed": LocationData(10003, "ach:CommandoFastFirstStageClear", "Commando"),
    "Huntress: Finishing Touch": LocationData(10004, "ach:HuntressAllGlaiveBouncesKill", "Huntress"),
    "Warrior": LocationData(10005, "ach:CompleteThreeStages"),
    "Pause.": LocationData(10006, "ach:FreeMage"),
    "Learning Process": LocationData(10007, "ach:Die5Times"),
    "The Basics": LocationData(10008, "ach:Discover10UniqueTier1"),
    "Verified": LocationData(10009, "ach:RepeatFirstTeleporter"),
}

SURVIVOR_WINS: dict[str, LocationData] = {
    f"Win as {survivor.display_name}": LocationData(11200 + index, f"win:{survivor.name}", survivor.name)
    for index, survivor in enumerate(SURVIVORS)
}

LOCATIONS: dict[str, LocationData] = {**CHALLENGES, **SURVIVOR_WINS}
