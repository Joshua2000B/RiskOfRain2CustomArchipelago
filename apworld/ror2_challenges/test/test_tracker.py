from typing import Any

from BaseClasses import CollectionState

from .bases import RoR2ChallengesTestBase
from ..world import CATALOG


class Moment:
    """
    The client's tracker evaluation (client/ROR2Challenges/Tracker/TrackerLogic.cs), in Python: a
    location's own terms are about this moment (the survivor you play, the stage you're on), stage N /
    loop / endings / run groups / counts about what logic can reach with the items you have.
    """

    def __init__(self, data: dict[str, Any], items: set[int], body: str | None = None, env: str | None = None,
                 cleared: int = 0):
        self.data, self.items, self.body, self.env, self.cleared = data, items, body, env, cleared
        self.reachable: set[str] = set()
        while True:
            self.reach_cache: dict[str, bool] = {}
            new = {scene for scene, node in data["environments"].items() if scene not in self.reachable and self.reach(node)}
            if not new:
                break
            self.reachable |= new
        self.reach_cache, self.here_cache = {}, {}

    def achievable(self, key: str) -> bool:
        return self.here(self.data["locations"][key])

    def stage(self, n: int) -> bool:
        return any(scene not in self.data["floating"] and self.data["tiers"].get(scene) == n for scene in self.reachable)

    def block(self, key: str) -> list[Any]:
        return self.data["refs"].get(key) or self.data["locations"].get(key) or ["false"]

    @staticmethod
    def cached(key: str, cache: dict[str, bool], evaluate) -> bool:
        if key not in cache:
            cache[key] = False
            cache[key] = evaluate()
        return cache[key]

    def here(self, node: list[Any]) -> bool:
        kind = node[0]
        if kind in ("true", "false"):
            return kind == "true"
        if kind == "and":
            return all(self.here(child) for child in node[1:])
        if kind == "or":
            return any(self.here(child) for child in node[1:])
        if kind == "item":
            return node[1] in self.items
        if kind == "survivor":
            return self.body == node[1]
        if kind == "env":
            return self.env == node[1]
        if kind == "place":
            return self.env == node[1] and self.cleared >= node[2]
        if kind == "loc":
            return self.cached(node[1], self.here_cache, lambda: self.here(self.block(node[1])))
        return self.reach(node)

    def reach(self, node: list[Any]) -> bool:
        kind = node[0]
        if kind in ("true", "false"):
            return kind == "true"
        if kind == "and":
            return all(self.reach(child) for child in node[1:])
        if kind == "or":
            return any(self.reach(child) for child in node[1:])
        if kind == "count":
            return sum(self.reach(child) for child in node[2:]) >= node[1]
        if kind == "run":
            return self.reach(node[1])
        if kind == "item":
            return node[1] in self.items
        if kind == "survivor":
            return node[2] == 0 or node[2] in self.items
        if kind == "env":
            return node[1] in self.reachable
        if kind == "place":
            if node[1] not in self.reachable:
                return False
            tier = self.data["tiers"].get(node[1], 0)
            if node[2] <= 0 or (tier and node[2] <= tier - 1):
                return True
            return self.stage(node[2] + 1 if node[2] <= 4 else 5)
        if kind == "stage":
            return self.stage(node[1])
        if kind == "loop":
            return self.stage(5)
        if kind == "loc":
            return self.cached(node[1], self.reach_cache, lambda: self.reach(self.block(node[1])))
        if kind == "ending":
            return self.cached("ending:" + node[1], self.reach_cache, lambda: self.reach(self.data["endings"][node[1]]))
        raise ValueError(f"unknown tracker node {node!r}")


ALL_ITEMS = {item["id"] for item in CATALOG["items"]}
ITEM_IDS = {item["name"]: item["id"] for item in CATALOG["items"]}


class TrackerBase(RoR2ChallengesTestBase):
    def tracker(self) -> dict[str, Any]:
        return self.world.fill_slot_data()["tracker"]


class TestTrackerData(TrackerBase):
    options = {"dlc_survivors_of_the_void": True, "dlc_seekers_of_the_storm": True, "dlc_alloyed_collective": True,
               "dlc_hallowed_concepts": True, "interactable_shuffle": True, "default_skill_lock": True,
               "challenge_categories": ["general", "survivor_unlocks", "skills", "skins", "artifacts"]}

    def test_every_location_but_visits(self) -> None:
        data = self.tracker()
        keys = {l["key"] for l in self.world.included_locations if l["kind"] != "visit"}
        self.assertEqual(set(data["locations"]), keys)

    def test_every_location_shows_somewhere(self) -> None:
        """With every item, each location is achievable as some survivor on some stage (looped, so every
        stage condition holds). A location needing two environments at once would never show."""
        data = self.tracker()
        bodies = [s["body"] for s in self.world.survivors.values()]
        moments = [Moment(data, ALL_ITEMS, body, env, 6) for env in self.world.environments for body in bodies]
        never = [key for key in data["locations"] if not any(moment.achievable(key) for moment in moments)]
        self.assertEqual(never, [])


class TestTrackerMoments(TrackerBase):
    options = {"interactable_shuffle": True}

    def test_kills_only_on_their_stage(self) -> None:
        data = self.tracker()
        aqueduct = {"Environment: Abandoned Aqueduct"}
        items = {ITEM_IDS[name] for name in aqueduct}
        self.assertFalse(Moment(data, items, "CommandoBody", "goolake", 1).achievable("kill:ClayBruiserBody"))
        self.assertTrue(Moment(data, items, "CommandoBody", "goolake", 2).achievable("kill:ClayBruiserBody"))
        self.assertFalse(Moment(data, items, "CommandoBody", "golemplains", 2).achievable("kill:ClayBruiserBody"))

    def test_survivor_challenges_only_as_that_survivor(self) -> None:
        data = self.tracker()
        self.assertTrue(Moment(data, ALL_ITEMS, "EngiBody", "goolake").achievable("ach:KillElementalLemurians"))
        self.assertFalse(Moment(data, ALL_ITEMS, "CommandoBody", "goolake").achievable("ach:KillElementalLemurians"))
        self.assertFalse(Moment(data, ALL_ITEMS, "EngiBody", "golemplains").achievable("ach:KillElementalLemurians"))

    def test_interactables_need_their_item(self) -> None:
        data = self.tracker()
        self.assertFalse(Moment(data, set(), "CommandoBody", "golemplains").achievable("use:ShrineChance"))
        self.assertTrue(Moment(data, {ITEM_IDS["Interactable: Shrine of Chance"]}, "CommandoBody", "golemplains")
                        .achievable("use:ShrineChance"))

    def test_final_boss_needs_no_chests_on_its_stage(self) -> None:
        """Can Win holds over the run ("run" group): the chests needn't be on Commencement."""
        data = self.tracker()
        self.assertTrue(Moment(data, ALL_ITEMS, "CommandoBody", "moon2", 4).achievable("kill:Mithrix"))
        self.assertFalse(Moment(data, ALL_ITEMS, "CommandoBody", "golemplains", 4).achievable("kill:Mithrix"))

    def test_wins_all_run(self) -> None:
        data = self.tracker()
        self.assertTrue(Moment(data, ALL_ITEMS, "CommandoBody", "golemplains").achievable("win:Commando"))
        self.assertFalse(Moment(data, ALL_ITEMS, "HuntressBody", "golemplains").achievable("win:Commando"))


class TestTrackerSecondary(TrackerBase):
    """Default skill lock: the survivor you play needs their own secondary for what is past the first stage."""
    options = {"default_skill_lock": True}

    def test_your_own_secondary(self) -> None:
        data = self.tracker()
        plains, glaive, blast = (ITEM_IDS[name] for name in (
            "Environment: Titanic Plains", "Skill: Huntress - Laser Glaive", "Skill: Commando - Phase Blast"))
        for items, body, advancement, godspeed in (({plains}, "CommandoBody", False, False),
                                                   ({plains, glaive}, "HuntressBody", True, False),
                                                   ({plains, glaive}, "CommandoBody", False, False),
                                                   ({plains, blast}, "CommandoBody", True, True)):
            with self.subTest(body=body, items=len(items)):
                moment = Moment(data, items, body, "golemplains")
                self.assertEqual(moment.achievable("ach:CompleteTeleporter"), advancement)
                self.assertEqual(moment.achievable("ach:CommandoFastFirstStageClear"), godspeed)
                self.assertTrue(moment.achievable("kill:LemurianBody"))

    def test_same_as_the_access_rules(self) -> None:
        """What the tracker's data can reach is what the seed's logic can, with more and more of the items."""
        data = self.tracker()
        items = [item for item in self.multiworld.itempool if item.advancement]
        self.world.random.shuffle(items)
        for count in range(0, len(items) + 1, max(1, len(items) // 12)):
            state = CollectionState(self.multiworld)
            for item in items[:count]:
                state.collect(item, True)
            state.sweep_for_advancements([l for l in self.multiworld.get_locations() if l.address is None])
            owned = {item.code for item in items[:count] + self.multiworld.precollected_items[self.player]}
            moment = Moment(data, owned)
            for location in self.world.included_locations:
                if location["kind"] != "visit":
                    self.assertEqual(moment.reach(data["locations"][location["key"]]),
                                     self.world.get_location(location["name"]).can_reach(state), (count, location["name"]))


GUNNER, HEALING = "iscBrokenDrone1", "iscBrokenDrone2"


class TestTrackerDrones(TrackerBase):
    """The Drone Buddy gift: only drones you have the item for, on a stage in reach."""
    options = {"interactable_shuffle": True, "environment_shuffle": True}

    def drones(self, *names: str) -> set[str]:
        data = self.tracker()
        moment = Moment(data, {ITEM_IDS[name] for name in names})
        return {card for card, node in data["drones"].items() if moment.reach(node)}

    def test_needs_item_and_stage(self) -> None:
        plains = "Environment: Titanic Plains"
        self.assertEqual(self.drones(plains), set())
        self.assertEqual(self.drones("Interactable: Gunner Drone"), set())
        self.assertEqual(self.drones(plains, "Interactable: Gunner Drone"), {GUNNER})
        # Missile Drones don't appear on Titanic Plains.
        self.assertEqual(self.drones(plains, "Interactable: Missile Drone"), set())

    def test_other_dlcs_never(self) -> None:
        data = self.tracker()
        self.assertEqual(data["drones"]["iscBrokenJunkDrone"], ["false"])


class TestTrackerDronesNoShuffle(TrackerBase):
    options = {"interactable_shuffle": False}

    def test_only_the_stage_matters(self) -> None:
        data = self.tracker()
        self.assertFalse(Moment(data, set()).reach(data["drones"][GUNNER]))
        moment = Moment(data, {ITEM_IDS["Environment: Titanic Plains"]})
        self.assertTrue(moment.reach(data["drones"][GUNNER]) and moment.reach(data["drones"][HEALING]))
