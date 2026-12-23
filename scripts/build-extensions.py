"""Builds the browser extensions into dist/. Each is the shared code plus its own manifest."""

import json
import re
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

version = re.search(r"<Version>(.+?)</Version>", (ROOT / "Directory.Build.props").read_text())[1]

for name in ("chromium", "firefox"):
    manifest = json.loads((ROOT / "extensions" / name / "manifest.json").read_text())
    if manifest["version"] != version:
        raise SystemExit(f"The {name} extension is version {manifest['version']}, but the app is {version}.")

    target = ROOT / "dist" / "extensions" / name
    shutil.rmtree(target, ignore_errors=True)
    shutil.copytree(ROOT / "extensions" / "shared", target)
    shutil.copy(ROOT / "extensions" / name / "manifest.json", target)
    shutil.make_archive(str(target), "zip", target)
    print(f"Built {target.relative_to(ROOT)}")
