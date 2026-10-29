"""
Packs apworld/ror2_challenges into build/ror2_challenges.apworld, for installing into Archipelago
(double-click it, or copy it into the install's custom_worlds folder).

    python tools/build_apworld.py

An .apworld is a zip with the package folder at its root. Tests and caches are left out. Rebuild the
catalog first if data/logic.txt or the overrides changed.
"""
import json
import pathlib
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
PACKAGE = ROOT / "apworld" / "ror2_challenges"
OUT = ROOT / "build" / "ror2_challenges.apworld"
SKIP_DIRS = {"__pycache__", "test"}


def main() -> None:
    OUT.parent.mkdir(exist_ok=True)
    files = sorted(path for path in PACKAGE.rglob("*")
                   if path.is_file() and not SKIP_DIRS & set(path.relative_to(PACKAGE).parts) and path.suffix != ".pyc")
    with zipfile.ZipFile(OUT, "w", zipfile.ZIP_DEFLATED) as apworld:
        for path in files:
            apworld.write(path, pathlib.PurePosixPath(PACKAGE.name, *path.relative_to(PACKAGE).parts))
    manifest = json.loads((PACKAGE / "archipelago.json").read_text(encoding="utf-8"))
    print(f"Wrote {OUT.relative_to(ROOT)}: {len(files)} files, world version {manifest['world_version']}, "
          f"catalog {json.loads((PACKAGE / 'catalog.json').read_text(encoding='utf-8'))['version']}")


if __name__ == "__main__":
    main()
