"""Builds the browser extensions into dist/. Each is the shared code plus its own manifest."""

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

for name in ("chromium", "firefox"):
    target = ROOT / "dist" / "extensions" / name
    shutil.rmtree(target, ignore_errors=True)
    shutil.copytree(ROOT / "extensions" / "shared", target)
    shutil.copy(ROOT / "extensions" / name / "manifest.json", target)
    shutil.make_archive(str(target), "zip", target)
    print(f"Built {target.relative_to(ROOT)}")
