"""Packs the extension folder into the zip you upload to the Chrome Web Store.

Run:  python build.py
Before each update, raise "version" in extension/manifest.json first.
"""
import json
import re
import sys
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
SRC = HERE / "extension"
FILES = [
    "manifest.json", "background.js", "app.html", "app.css", "app.js", "wallet.js", "bitcoin.js", "ethereum.js", "wordlist.js",
    "icons/icon16.png", "icons/icon32.png", "icons/icon48.png", "icons/icon128.png",
]

manifest = json.loads((SRC / "manifest.json").read_text(encoding="utf-8"))
problems = []
if "key" in manifest:
    problems.append('remove "key" from the manifest: the store rejects it')
if len(manifest["description"]) > 132:
    problems.append("the manifest description is over 132 characters")
if manifest["permissions"] != ["downloads"]:
    problems.append("the permissions changed: update the store listing and privacy policy first")
found = sorted(p.relative_to(SRC).as_posix() for p in SRC.rglob("*") if p.is_file())
if found != sorted(FILES):
    problems.append(f"unexpected or missing files: {sorted(set(found) ^ set(FILES))}")
for name in FILES:
    if name.endswith((".js", ".html")):
        hit = re.search(r"https?://|\bfetch\(|XMLHttpRequest|WebSocket|sendBeacon|\beval\(|innerHTML", (SRC / name).read_text(encoding="utf-8"))
        if hit:
            problems.append(f"{name} contains {hit.group()}")
if problems:
    sys.exit("Not built:\n- " + "\n- ".join(problems))

out = HERE / f"walletmaker-chrome-store-{manifest['version']}.zip"
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for name in FILES:
        info = zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0))  # fixed date: same files, same zip
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, (SRC / name).read_bytes())
print(f"Built {out} ({out.stat().st_size:,} bytes, {len(FILES)} files)")
