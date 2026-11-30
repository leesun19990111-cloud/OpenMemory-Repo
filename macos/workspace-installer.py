"""Keep the newest versioned macOS installer at the workspace root."""

import re
import shutil
import sys
from pathlib import Path


def version(path):
    match = re.fullmatch(r"OpenMemory-(\d+)\.(\d+)\.(\d+)(?:-preview\.(\d+))?-universal\.pkg", path.name)
    if not match:
        return None
    major, minor, patch, preview = match.groups()
    return int(major), int(minor), int(patch), preview is None, int(preview or 0)


def update_workspace(installer, workspace):
    incoming = version(installer)
    if incoming is None or not installer.is_file():
        raise ValueError(f"Invalid macOS installer: {installer}")

    copies = [
        (key, path)
        for path in workspace.iterdir()
        if path.is_file() and (key := version(path)) is not None
    ]
    newest_version, newest_path = max(copies, default=(incoming, None))
    if newest_version > incoming:
        keep = newest_path
    else:
        keep = workspace / installer.name
        if installer.resolve() != keep.resolve():
            shutil.copy2(installer, keep)

    for _, path in copies:
        if path != keep:
            path.unlink()
    return keep


if __name__ == "__main__":
    source, root = map(Path, sys.argv[1:])
    print(f"Installer: {update_workspace(source.resolve(), root.resolve())}")
