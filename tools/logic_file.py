"""
Reads data/logic.txt (the M11 logic file) and compiles it into expression trees for the catalog.

The file's notation is described in its own header. The result is catalog["logic"]:
    {"locations":    {location key: {"requires": node, "spawns": [node, ...] | null}},
     "environments": {base scene: node},
     "endings":      {ending id: node}}
plus the tags of every block. A block's "requires (<level>):" line replaces its "requires:" line at that
logic difficulty (compile_difficulties). Nodes are JSON lists:
    ["true"]                         nothing needed
    ["and", n, ...] / ["or", n, ...]
    ["count", k, n, ...]             at least k of the nodes
    ["item", name]                   an Archipelago item (free when a seed doesn't randomize it)
    ["survivor", name]               play as that survivor (SurvivorDef name)
    ["env", scene]                   that environment (base scene) is reachable
    ["loc", key]                     that location's block is possible (its requires and spawns)
    ["stage", n] / ["loop"]          some tier-n environment reachable / the loop
    ["complete"]                     a stage can be completed (a survivor with a secondary skill)
    ["prev_tier"]                    (environment entries) the tier before this environment's tier in the seed
    ["ending", id] / ["any_ending"] / ["accepted_ending"]
    ["tier", a, b, n]                n, counting only spawn places / environments of seed tier a..b
    ["place", scene, min_stage, requires, unless]   a spawn place (DLC codes)
    ["void_camp"]                    a Void Seed camp
    ["option", name, value]          the seed's option name is value (Without Item Randomization)
    ["run", n]                       n, over the whole run (a group tagged "run"; only the in-game tracker
                                     tells it apart: it isn't looked for on the stage you're on)
"""
import re

# Logic difficulties (the apworld's logic_difficulty option); the first is the plain "requires:" line.
DIFFICULTIES = ["normal", "hard"]

SPECIAL_REQUIREMENTS = {"-": ["true"], "Loop": ["loop"], "Complete a Stage": ["complete"], "Any Ending": ["any_ending"],
                        "Any Accepted Ending": ["accepted_ending"], "Void Seed camp": ["void_camp"],
                        "Without Item Randomization": ["option", "item_randomization", False]}


class LogicError(Exception):
    pass


class Vocabulary:
    """Every name the file may use, mapped to its node."""

    def __init__(self, catalog):
        self.expansions = {display: code for code, display in dict(catalog["expansions"]).items()}
        self.env_scene = {e["item"][len("Environment: "):]: e["scenes"][0] for e in catalog["environments"]}
        self.env_tier = {e["scenes"][0]: e["tier"] for e in catalog["environments"]}
        self.env_shufflable = {e["scenes"][0]: e["shufflable"] for e in catalog["environments"]}
        self.items = {i["name"] for i in catalog["items"]}
        self.interactable_item = {v["name"]: v["item"] for v in catalog["interactables"].values() if v.get("item")}
        self.location_key = {l["name"]: l["key"] for l in catalog["locations"]}
        self.kill_key = {l["name"][len("Defeat "):]: l["key"] for l in catalog["locations"] if l["kind"] == "kill"}
        self.survivor = {s["display"]: s["name"] for s in catalog["survivors"]}
        self.endings = {e["id"] for e in catalog["endings"]}
        self.groups = {}  # group name -> list of member nodes
        self.run_groups = set()  # groups tagged "run"
        # Plain phrases, longest first so "Shrine of the Mountain" isn't read as a shorter name.
        phrases = set(self.env_scene) | self.items | set(self.interactable_item) | set(self.location_key) \
            | set(SPECIAL_REQUIREMENTS) | {"start"} | {f"Kill: {k}" for k in self.kill_key} \
            | {f"Survivor: {s}" for s in self.survivor} | {f"Ending: {e}" for e in self.endings}
        self.phrases = sorted(phrases, key=len, reverse=True)

    def add_group(self, name):
        self.groups[name] = None
        self.phrases = sorted(set(self.phrases) | {name}, key=len, reverse=True)

    def node(self, phrase, context):
        if phrase in SPECIAL_REQUIREMENTS:
            return SPECIAL_REQUIREMENTS[phrase]
        if phrase == "start":
            return ["stage", 0]
        if phrase in self.groups:
            members = self.groups[phrase]
            if members is None:
                raise LogicError(f"{context}: group {phrase} is used before it's defined")
            return ["run", ["or", *members]] if phrase in self.run_groups else ["or", *members]
        if phrase.startswith("Kill: ") and phrase[6:] in self.kill_key:
            return ["loc", self.kill_key[phrase[6:]]]
        if phrase.startswith("Survivor: ") and phrase[10:] in self.survivor:
            return ["survivor", self.survivor[phrase[10:]]]
        if phrase.startswith("Ending: ") and phrase[8:] in self.endings:
            return ["ending", phrase[8:]]
        if phrase in self.env_scene:
            return ["env", self.env_scene[phrase]]
        if phrase in self.location_key:
            return ["loc", self.location_key[phrase]]
        if phrase in self.interactable_item:
            return ["item", self.interactable_item[phrase]]
        if phrase in self.items:
            return ["item", phrase]
        raise LogicError(f"{context}: unknown name {phrase!r}")


class Parser:
    """Recursive descent over one expression: OR of ANDs of (terms, (expr), N OF (...), term @ tier a-b)."""

    def __init__(self, text, vocabulary, context):
        self.text = text
        self.pos = 0
        self.vocabulary = vocabulary
        self.context = context

    def error(self, message):
        raise LogicError(f"{self.context}: {message} at {self.text[self.pos:self.pos + 40]!r}")

    def skip(self):
        while self.pos < len(self.text) and self.text[self.pos] == " ":
            self.pos += 1

    def peek_word(self, word):
        self.skip()
        if self.text.startswith(word, self.pos):
            end = self.pos + len(word)
            if end == len(self.text) or not self.text[end].isalnum():
                return True
        return False

    def take(self, word):
        if self.peek_word(word):
            self.pos += len(word)
            return True
        return False

    def parse(self):
        node = self.expression()
        self.skip()
        if self.pos != len(self.text):
            self.error("unexpected text")
        return node

    def expression(self):
        parts = [self.conjunction()]
        while self.take("OR"):
            parts.append(self.conjunction())
        return parts[0] if len(parts) == 1 else ["or", *parts]

    def conjunction(self):
        parts = [self.unary()]
        while self.take("AND"):
            parts.append(self.unary())
        return parts[0] if len(parts) == 1 else ["and", *parts]

    def unary(self):
        node = self.primary()
        self.skip()
        m = re.match(r"@ tier (\d)-(\d)", self.text[self.pos:])
        if m:
            self.pos += m.end()
            low, high = int(m.group(1)), int(m.group(2))
            if node[0] not in ("loc", "env"):
                self.error("@ tier only works on a location or an environment")
            node = ["tier", low, high, node]
        return node

    def primary(self):
        self.skip()
        if self.text.startswith("(", self.pos):
            self.pos += 1
            node = self.expression()
            self.skip()
            if not self.text.startswith(")", self.pos):
                self.error("missing )")
            self.pos += 1
            return node
        m = re.match(r"(\d+) OF ", self.text[self.pos:])
        if m:
            self.pos += m.end()
            count = int(m.group(1))
            self.skip()
            if self.text.startswith("(", self.pos):
                self.pos += 1
                members = [self.expression()]
                while True:
                    self.skip()
                    if self.text.startswith(",", self.pos):
                        self.pos += 1
                        members.append(self.expression())
                    elif self.text.startswith(")", self.pos):
                        self.pos += 1
                        break
                    else:
                        self.error("expected , or ) in N OF (...)")
            else:
                group = self.term()
                if group[0] != "or":
                    self.error("N OF needs a list in parentheses or a group")
                members = group[1:]
            if count > len(members):
                self.error(f"{count} OF a list of {len(members)}")
            return ["count", count, *members]
        return self.term()

    def term(self):
        self.skip()
        rest = self.text[self.pos:]
        m = re.match(r"Stage (\d)(?![\w])", rest)
        if m:
            self.pos += m.end()
            return ["stage", int(m.group(1))]
        for phrase in self.vocabulary.phrases:
            if rest.startswith(phrase):
                end = len(phrase)
                if end == len(rest) or rest[end] in " ,)":
                    self.pos += end
                    return self.vocabulary.node(phrase, self.context)
        word = re.match(r"[^,()]*", rest).group(0).split(" AND ")[0].split(" OR ")[0].strip()
        raise LogicError(f"{self.context}: unknown name {word!r}")


# "(after looping)": a full loop's worth of stages cleared; only a looped run gets there.
LOOP_STAGES = 5

PLACE = re.compile(r"^(?P<name>.+?)(?: \((?P<conditions>(?:after|with|without|fixed)[^)]*)\))?$")


def parse_place(entry, vocabulary, context):
    """A spawn line: an environment with conditions (or "fixed"), or any expression."""
    m = PLACE.match(entry)
    if m and m.group("name") in vocabulary.env_scene:
        scene = vocabulary.env_scene[m.group("name")]
        if m.group("conditions") == "fixed":
            return ["env", scene]  # not one of the stage's spawns, so monster shuffle leaves it alone
        min_stage, requires, unless = 0, [], []
        for part in (m.group("conditions") or "").split(","):
            part = part.strip()
            if not part:
                continue
            after = re.fullmatch(r"after (\d+) stages?", part)
            if after:
                min_stage = int(after.group(1))
            elif part == "after looping":
                min_stage = LOOP_STAGES
            elif part.startswith("with "):
                requires.append(dlc_code(part[5:], vocabulary, context))
            elif part.startswith("without "):
                unless.append([dlc_code(d.strip(), vocabulary, context) for d in part[8:].split(" and ")])
            else:
                raise LogicError(f"{context}: unknown spawn condition {part!r}")
        return ["place", scene, min_stage, sorted(requires), unless]
    return Parser(entry, vocabulary, context).parse()


def dlc_code(display, vocabulary, context):
    if display not in vocabulary.expansions:
        raise LogicError(f"{context}: unknown DLC {display!r}")
    return vocabulary.expansions[display]


def blocks(text):
    """(name, line number, requires text, [spawn entries], tags) per block."""
    current = None
    last = None  # the requires line being read: ("requires", None) or ("requires_at", level)
    for number, raw in enumerate(text.splitlines(), 1):
        line = raw.rstrip()
        m = re.match(r"^=== (.*) ===$", line)
        if m:
            if current:
                yield current
            current = {"name": m.group(1), "line": number, "requires": None, "requires_at": {}, "spawns": None,
                       "tags": None}
            last = None
            continue
        stripped = line.strip()
        if current is None or not stripped or stripped.startswith("#"):
            continue
        level = re.match(r"^requires \((\w+)\):", stripped)
        if re.match(r"^(OR|AND) ", stripped) and raw[:1].isspace():
            # An indented line starting with OR / AND continues the requires line above it.
            if last is None:
                raise LogicError(f"line {number}: a continued line needs a requires line above it")
            if last[0] == "requires":
                current["requires"] += " " + stripped
            else:
                current["requires_at"][last[1]] += " " + stripped
            continue
        last = None
        if stripped.startswith("requires:"):
            current["requires"] = stripped[len("requires:"):].strip()
            last = ("requires", None)
        elif level:
            if level.group(1) not in DIFFICULTIES[1:]:
                raise LogicError(f"line {number}: unknown logic difficulty {level.group(1)!r} (one of {DIFFICULTIES[1:]})")
            current["requires_at"][level.group(1)] = stripped[level.end():].strip()
            last = ("requires_at", level.group(1))
        elif stripped.startswith("spawns:"):
            current["spawns"] = []
        elif stripped.startswith("- "):
            if current["spawns"] is None:
                raise LogicError(f"line {number}: spawn entry outside a spawns: list")
            current["spawns"].append((number, stripped[2:].split("#")[0].strip()))
        elif stripped.startswith("tags:"):
            current["tags"] = [t.strip() for t in stripped[5:].strip(" []").split(",") if t.strip()]
        else:
            raise LogicError(f"line {number}: can't read {stripped[:60]!r}")
    if current:
        yield current


def prev_tier_rewrite(node, scene, vocabulary):
    """In a shufflable environment's own entry, its vanilla previous tier means its seed's previous tier."""
    tier = vocabulary.env_tier.get(scene)
    if not tier or not vocabulary.env_shufflable.get(scene):
        return node
    if node == ["stage", tier - 1]:
        return ["prev_tier"]
    if node[0] in ("and", "or"):
        return [node[0], *(prev_tier_rewrite(n, scene, vocabulary) for n in node[1:])]
    return node


def compile_difficulties(catalog, text):
    """
    Returns (logic at the normal difficulty, {other difficulty: the entries that differ there}, tags,
    problems). The differences have the same sections as the logic ("locations", "environments",
    "endings"), and hold only entries whose compiled tree changed (a group's change reaches every user).
    """
    logic, tags, problems = compile_logic(catalog, text)
    differences = {}
    for level in DIFFICULTIES[1:]:
        other, _, level_problems = compile_logic(catalog, text, level)
        problems += [p for p in level_problems if p not in problems]
        differences[level] = {section: {key: value for key, value in entries.items() if logic[section].get(key) != value}
                              for section, entries in other.items()}
    return logic, differences, tags, problems


def compile_logic(catalog, text, difficulty=DIFFICULTIES[0]):
    """Returns (logic, tags by location key / environment scene / ending id, problems)."""
    vocabulary = Vocabulary(catalog)
    problems = []
    logic = {"locations": {}, "environments": {}, "endings": {}}
    tags = {"locations": {}, "environments": {}, "endings": {}}
    all_blocks = list(blocks(text))
    # Groups first (they may be used anywhere), in file order.
    for block in all_blocks:
        if block["name"].startswith("Define: "):
            vocabulary.add_group(block["name"][len("Define: "):])
    for block in all_blocks:
        name = block["name"]
        context = f"line {block['line']} ({name})"
        try:
            # A block without a requires: line needs nothing (same as "requires: -").
            text = block["requires_at"].get(difficulty, block["requires"])
            requires = Parser(text or "-", vocabulary, context).parse()
            spawns = None
            if block["spawns"] is not None:
                spawns = [parse_place(entry, vocabulary, f"line {number} ({name})") for number, entry in block["spawns"]]
            if name.startswith("Define: "):
                group = name[len("Define: "):]
                vocabulary.groups[group] = requires[1:] if requires[0] == "or" else [requires]
                if "run" in (block["tags"] or []):
                    vocabulary.run_groups.add(group)
            elif name.startswith("Environment: "):
                scene = vocabulary.env_scene.get(name[len("Environment: "):])
                if scene is None:
                    raise LogicError(f"{context}: unknown environment")
                logic["environments"][scene] = prev_tier_rewrite(requires, scene, vocabulary)
                tags["environments"][scene] = block["tags"] or []
            elif name.startswith("Ending: "):
                ending = name[len("Ending: "):]
                if ending not in vocabulary.endings:
                    raise LogicError(f"{context}: unknown ending")
                logic["endings"][ending] = requires
                tags["endings"][ending] = block["tags"] or []
            elif name in vocabulary.location_key:
                key = vocabulary.location_key[name]
                logic["locations"][key] = {"requires": requires, "spawns": spawns}
                tags["locations"][key] = block["tags"] or []
            else:
                raise LogicError(f"{context}: no location, environment or ending of that name")
        except LogicError as error:
            problems.append(str(error))
    # An ending's check ("Ending: Escape") needs what the ending needs, so it has no block of its own.
    for location in catalog["locations"]:
        if location["kind"] == "ending":
            logic["locations"][location["key"]] = {"requires": ["ending", location["ending"]], "spawns": None}
            tags["locations"][location["key"]] = []
    for kind, names in (("location", {l["key"]: l["name"] for l in catalog["locations"]}),
                        ("environment", {e["scenes"][0]: e["item"] for e in catalog["environments"]}),
                        ("ending", {e["id"]: e["id"] for e in catalog["endings"]})):
        section = logic[kind + "s"]
        for key, display in names.items():
            if key not in section:
                problems.append(f"no block for {kind} {display}")
    problems += reference_cycles(logic)
    return logic, tags, problems


def references(node):
    if node[0] == "loc":
        yield node[1]
    elif node[0] in ("and", "or"):
        for child in node[1:]:
            yield from references(child)
    elif node[0] == "count":
        for child in node[2:]:
            yield from references(child)
    elif node[0] == "tier":
        yield from references(node[3])


def reference_cycles(logic):
    """Locations that (through other locations) need themselves can't be evaluated."""
    graph = {}
    for key, block in logic["locations"].items():
        refs = set(references(block["requires"]))
        for spawn in block["spawns"] or []:
            refs |= set(references(spawn))
        graph[key] = refs
    problems, state = [], {}

    def visit(key, path):
        if state.get(key) == "done":
            return
        if state.get(key) == "active":
            problems.append("locations need each other: " + " -> ".join(path[path.index(key):] + [key]))
            return
        state[key] = "active"
        for ref in graph.get(key, ()):
            visit(ref, path + [key])
        state[key] = "done"

    for key in graph:
        visit(key, [])
    return problems
