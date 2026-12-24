"""
Generates seeds with random options to catch generation failures (fill errors, crashes).

    <Archipelago venv python> tools/fuzz_generate.py [count] [--jobs N] [--work <folder>] [--archipelago <checkout>]

Seed i always uses the same options and generator seed, so a failure can be rerun. An OptionError
(an impossible option combination, such as no goal part) counts as expected; anything else is a
failure. The YAMLs and outputs go to <folder> (default: a temporary folder), one p<i>/o<i> pair per
seed. Exits with 1 if any seed failed unexpectedly.
"""
import argparse
import pathlib
import random
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor

ROOT = pathlib.Path(__file__).resolve().parent.parent
CATEGORIES = ["general", "survivor_unlocks", "skills", "skins", "artifacts"]
KILLS = ["normal_monsters", "normal_bosses", "special_monsters", "special_bosses", "elites"]
ENDINGS = ["mithrix", "obliteration", "twisted_scavenger", "voidling", "false_son", "solus_heart", "nkuhana"]
TAGS = ["online", "monsoon", "long_run", "luck", "dying"]


def random_options(r: random.Random) -> dict:
    return {
        "dlc_survivors_of_the_void": r.random() < .6, "dlc_seekers_of_the_storm": r.random() < .6,
        "dlc_alloyed_collective": r.random() < .5, "dlc_hallowed_concepts": r.random() < .5,
        "goal_survivor_wins": r.choice([0, r.randint(1, 21)]), "goal_final_bosses": r.choice([0, r.randint(1, 6)]),
        "goal_exploration": r.random() < .4, "visit_checks": r.random() < .5, "stage_complete_checks": r.random() < .7,
        "newt_altar_checks": r.choice(["single", "per_environment"]),
        "artifact_code_checks": r.random() < .5, "newt_shop": r.random() < .5, "split_variants": r.random() < .5,
        "interactable_shuffle": r.random() < .6,
        "default_skill_lock": r.random() < .5, "default_skill_shuffle": r.random() < .5,
        "music_randomization": r.choice(["off", "per_seed", "every_stage"]),
        "trap_percentage": r.choice([0, 25, 100]), "logic_difficulty": r.choice(["normal", "hard"]),
        "next_stage_choice": r.choice(["default", "teleporter_seers", "bazaar_seers"]),
        "default_difficulty": r.choice(["drizzle", "rainstorm", "monsoon"]), "eclipse_difficulties": r.random() < .5,
        "forced_difficulty": r.choice(["off", "off", "drizzle", "monsoon", "eclipse_8"]),
        "stage_tier_shuffle": r.random() < .6, "monster_shuffle": r.choice(["off", "bosses", "all"]), "starting_survivors": r.choice(["vanilla", "random_single"]),
        "environment_shuffle": r.random() < .8, "skins": r.choice(["fill", "start_with_all"]),
        "grind_challenges": r.choice(["normal", "no_progression", "remove"]),
        "challenge_categories": r.sample(CATEGORIES, r.randint(1, 5)), "kill_checks": r.sample(KILLS, r.randint(0, 5)),
        "accepted_endings": r.sample(ENDINGS, r.randint(1, 7)),
        "excluded_challenge_tags": r.sample(TAGS, r.randint(0, 4)),
        "item_randomization": r.random() < .5,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("count", type=int, nargs="?", default=30)
    parser.add_argument("--jobs", type=int, default=4, help="seeds generated at the same time")
    parser.add_argument("--work", type=pathlib.Path, default=None)
    parser.add_argument("--archipelago", type=pathlib.Path, default=ROOT.parent / "Archipelago")
    args = parser.parse_args()
    python = args.archipelago / ".venv" / "Scripts" / "python.exe"
    work = args.work or pathlib.Path(tempfile.mkdtemp(prefix="ror2c_fuzz_"))
    print(f"Working in {work}")

    def run(i: int) -> tuple[str, bool]:
        """Generates seed i; returns its report and whether it failed unexpectedly."""
        options = random_options(random.Random(i))
        players, out = work / f"p{i}", work / f"o{i}"
        shutil.rmtree(players, ignore_errors=True)
        shutil.rmtree(out, ignore_errors=True)
        players.mkdir(parents=True)
        out.mkdir(parents=True)
        lines = ["name: Fuzz", "game: Risk of Rain 2 Challenges", "Risk of Rain 2 Challenges:"]
        lines += [f"  {k}: {str(v).lower() if isinstance(v, bool) else v}" for k, v in options.items()]
        (players / "fuzz.yaml").write_text("\n".join(lines) + "\n", encoding="utf-8")
        result = subprocess.run([str(python), "Generate.py", "--player_files_path", str(players), "--outputpath", str(out),
                                 "--seed", str(1000 + i)], cwd=args.archipelago, capture_output=True, text=True,
                                timeout=900, stdin=subprocess.DEVNULL)
        if result.returncode == 0 and any(out.iterdir()):
            return f"seed {i}: ok", False
        text = result.stdout + result.stderr
        expected = "OptionError" in text and "FillError" not in text
        errors = [line for line in text.strip().splitlines() if "Error" in line][-3:]
        return (f"seed {i}: {'expected option error' if expected else 'FAIL'}: {options}\n   " + "\n   ".join(errors),
                not expected)

    failures = 0
    with ThreadPoolExecutor(max_workers=max(1, args.jobs)) as pool:
        for report, failed in pool.map(run, range(args.count)):
            print(report, flush=True)
            failures += failed
    print("unexpected failures:", failures)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
