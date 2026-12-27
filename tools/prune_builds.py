"""Keep the newest 5 LivingWorld-windows-<name>.zip builds, delete older ones (owner, 26 Dec 2026).

A build is deleted only if its prototype-source-<name>.zip exists. Source zips and every other file stay.
Dry run by default; pass --apply to delete. Run daily by the "H drive morning clean" scheduled task.
"""
import sys
from pathlib import Path

BUILD = Path(__file__).resolve().parent.parent / "prototype" / "build"
PREFIX, KEEP = "LivingWorld-windows-", 5

apply = "--apply" in sys.argv
builds = sorted(BUILD.glob(PREFIX + "*.zip"), key=lambda f: f.stat().st_mtime, reverse=True)
n = size = 0
for f in builds[KEEP:]:
    source = BUILD / f.name.replace(PREFIX, "prototype-source-", 1)
    if not source.exists() or source.stat().st_size == 0:
        print(f"prune_builds: kept {f.name}, no source zip")
        continue
    b = f.stat().st_size
    if apply:
        try:
            f.unlink()
        except OSError as e:  # in use: leave it for tomorrow
            print(f"prune_builds: skipped {f.name}: {e}")
            continue
    n += 1
    size += b
print(f"prune_builds: {'deleted' if apply else 'would delete'} {n} builds, {size / 1e9:.1f} GB; "
      f"newest kept: {', '.join(f.name for f in builds[:KEEP])}")
