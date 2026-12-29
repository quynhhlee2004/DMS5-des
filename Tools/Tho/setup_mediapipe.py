#!/usr/bin/env python3
"""Install the verified MediaPipe 0.16.3 tarball required by Packages/manifest.json."""

import argparse
import hashlib
import shutil
import sys
import tempfile
import urllib.request
from pathlib import Path


NAME = "com.github.homuler.mediapipe-0.16.3.tgz"
URL = (
    "https://github.com/homuler/MediaPipeUnityPlugin/releases/download/"
    "v0.16.3/" + NAME
)
SHA256 = "cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79"
SIZE = 290414365
DESTINATION = Path(__file__).resolve().parents[2] / "ThirdParty" / NAME


def verified(path):
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(chunk)
    return path.stat().st_size == SIZE and digest.hexdigest() == SHA256


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, help="Use an already downloaded official tarball")
    parser.add_argument("--check", action="store_true", help="Verify the installed tarball only")
    args = parser.parse_args()

    if DESTINATION.exists():
        if not verified(DESTINATION):
            parser.exit(1, f"Existing file failed SHA-256 verification: {DESTINATION}\n"
                           "Move it aside manually before rerunning setup.\n")
        print(f"MediaPipe 0.16.3 verified: {DESTINATION}")
        return
    if args.check:
        parser.exit(1, f"MediaPipe package is missing: {DESTINATION}\n")

    DESTINATION.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=DESTINATION.parent, prefix=".mediapipe-", suffix=".tmp", delete=False) as tmp:
        temporary = Path(tmp.name)
        try:
            if args.archive:
                with args.archive.open("rb") as source:
                    shutil.copyfileobj(source, tmp, 1024 * 1024)
            else:
                print(f"Downloading official MediaPipe 0.16.3 release from {URL}")
                request = urllib.request.Request(URL, headers={"User-Agent": "DMS5-Tho-setup"})
                with urllib.request.urlopen(request, timeout=60) as source:
                    shutil.copyfileobj(source, tmp, 1024 * 1024)
        except Exception:
            temporary.unlink(missing_ok=True)
            raise

    if not verified(temporary):
        temporary.unlink(missing_ok=True)
        parser.exit(1, "Downloaded archive failed the official release SHA-256 or size check.\n")
    if DESTINATION.exists():
        temporary.unlink(missing_ok=True)
        parser.exit(1, f"Destination appeared during setup; left it untouched: {DESTINATION}\n")
    temporary.rename(DESTINATION)
    print(f"MediaPipe 0.16.3 installed and verified: {DESTINATION}")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        sys.exit(f"MediaPipe setup failed: {error}")
