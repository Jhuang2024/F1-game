"""Prepare the optional editor kit without overwriting local art."""
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[2]
EDITOR = ROOT / "Assets/Art"
SOURCE = ROOT / "Tools/ArtPipeline/Source"
RUNTIME = ROOT / "Assets/StreamingAssets/Art"


def kit_files():
    # The six runtime maps are also authoring sources. Keep one tracked copy.
    for folder in (SOURCE, RUNTIME):
        for path in sorted(folder.rglob("*")):
            if path.suffix in (".glb", ".png") or path.name == "texture_index.json":
                yield path, EDITOR / path.relative_to(folder)


def stage():
    copied = 0
    for path, destination in kit_files():
        if destination.exists():
            continue
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(path, destination)
        copied += 1
    print(f"Staged {copied} missing art files in {EDITOR}")


if __name__ == "__main__":
    stage()
