"""Builds WalletMaker for Windows and the zip people download.

Run:  python build.py                 makes the app and walletmaker-windows-<version>.zip
      python build.py --tests <dir>   makes only the test program, in that folder
"""
import hashlib
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
SRC = HERE / "src"
VERSION = "1.6.0"
CSC = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
APP = ["Program.cs", "MainForm.cs", "SafeFile.cs", "Keys.cs", "Bitcoin.cs", "Ethereum.cs"]
sha = lambda p: hashlib.sha256(Path(p).read_bytes()).hexdigest()


def compile_cs(out, sources, *extra):
    subprocess.run([
        CSC, "/nologo", "/noconfig", "/platform:anycpu", "/optimize+", "/warn:4", "/warnaserror+", "/highentropyva+", f"/out:{out}",
        *[f"/reference:{r}.dll" for r in ("System", "System.Core", "System.Drawing", "System.Numerics", "System.Windows.Forms")],
        f"/resource:{SRC / 'words.txt'},words.txt", *extra, *map(str, sources),
    ], check=True)


if "--tests" in sys.argv:
    out = Path(sys.argv[sys.argv.index("--tests") + 1])
    out.mkdir(parents=True, exist_ok=True)
    compile_cs(out / "Tests.exe", [SRC / n for n in APP if n != "Program.cs"] + [HERE / "tests" / "Tests.cs"], "/target:exe", f"/win32manifest:{SRC / 'app.manifest'}")
    sys.exit()

for name in APP:
    hit = re.search(r"System\.Net|HttpClient|WebClient|WebRequest|Socket|WebBrowser|Process\.Start|Registry|winhttp|wininet|ws2_32", (SRC / name).read_text(encoding="utf-8"), re.I)
    if hit:
        sys.exit(f"{name} contains {hit.group()}. The app promises no networking. Not built.")

out = HERE / "WalletMaker"
if out.exists():
    for p in out.iterdir():
        p.unlink()
out.mkdir(exist_ok=True)
compile_cs(out / "WalletMaker.exe", [SRC / n for n in APP], "/target:winexe", f"/win32icon:{SRC / 'WalletMaker.ico'}", f"/win32manifest:{SRC / 'app.manifest'}")
shutil.copyfile(SRC / "README.txt", out / "README.txt")

zip_path = HERE / f"walletmaker-windows-{VERSION}.zip"
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
    for name in ("WalletMaker.exe", "README.txt"):
        z.write(out / name, f"WalletMaker/{name}")
(HERE / f"walletmaker-windows-{VERSION}.sha256.txt").write_text(f"{sha(zip_path)}  {zip_path.name}\n", encoding="utf-8")
print(f"Built {zip_path} ({zip_path.stat().st_size:,} bytes)\nSHA-256 {sha(zip_path)}")
