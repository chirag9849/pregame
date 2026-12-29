"""Build the RaveScreen installer from whatever lab\\app holds now. 

    python build_pack.py [--out DIR] [--label 2.1.0] [--rebuild | --as-is] (--rclone FILE --google-key FILE | --no-music)

Output in <out> (default C:\\temp\\pregame-tests\\installer\\out):
    Pregame-Setup.exe      the one file people get: a small window that installs or updates
The pack inside it (PregamePack.zip, with Uninstall-Pregame.exe) stays in <out>\\..\\work, where test_install.ps1 takes it.

Files come from an ALLOW-LIST (below), so a new file in lab\\app never ships by accident; what is left out of the app
folder is printed. The build fails if anything personal is in a packed file. When a source file is newer than
RaveScreen.exe (or speakers\\RaveSpeakers.exe), that exe is built again in a copy under <out>\\..\\work, never in place.
--rclone and --google-key put Music's Google sign-in into App\\music\\; --no-music builds without it.
Python standard library only.
"""
from __future__ import annotations

import argparse
import datetime as dt
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
APP = HERE.parent
DEFAULT_OUT = Path(r"C:\temp\pregame-tests\installer\out")
WINDIR = Path(os.environ["WINDIR"])
CSC = WINDIR / r"Microsoft.NET\Framework64\v4.0.30319\csc.exe"

# ---- the allow-list (run-time files only)
ROOT_FILES = ["RaveScreen.exe", "RaveScreen.exe.config", "beat.onnx", "onnxruntime.dll"]
# all of speakers\ that ships, into speakers\ (inside\: the equalizer add-on, which speakers\build.bat puts there)
SPEAKER_FILES = ["RaveSpeakers.exe", "RaveSpeakers.exe.config", "inside\\Inside.ps1", "inside\\RaveEq.dll"]
# Music's reader for rekordbox's library and its licence, also into speakers\\: {name there: file in speakers\\native}
NATIVE_FILES = {"e_sqlcipher.dll": "e_sqlcipher.dll", "e_sqlcipher-licences.txt": "licences.txt"}
FOLDERS = {"licences": ("*.txt",), "shaders": ("*.frag", "*.glsl")}
LOOK_FILES = ("*.frag", "*.vert")          # in every folder of shaders\themes ...
SKIP_LOOKS = {"starter"}                   # ... except the empty one to copy when making a new look
# onnxruntime.dll needs the Visual C++ 2015-2022 runtime, which a clean Windows does not have. These sit beside the exe,
# so nothing needs an administrator. Taken from this PC; each must carry Microsoft's signature.
CRT = ["msvcp140.dll", "msvcp140_1.dll", "vcruntime140.dll", "vcruntime140_1.dll"]
SCRIPTS = ["Install-RaveScreen.ps1", "Uninstall-RaveScreen.ps1"]
# rclone 1.76.1, windows-amd64: the exe in the zip that the release's SHA256SUMS names. Change it with rclone.
RCLONE_SHA256 = "a85e45ea173c71fba29698c784a2af6173a3baafc522e67b409c3de6c4ad80c7"

# ---- what the scan refuses. OWNER: in any file. GENERIC: in our own files (a third party's binary only gets a note).
OWNER = []
GENERIC = [(r"(?<![A-Za-z])[A-Za-z]:\\(?:Users|home)\\[\w.-]+", "a user profile path"), (r"(?<![A-Za-z])[D-Z]:\\[\w .-]{3,}", "a drive path"),
           (r"(?<![\w.+-])[\w.+-]+@[\w-]+(?:\.[\w-]+)*\.[A-Za-z]{2,}", "an email address"), (r"(?i)[\w .\\:-]*\.pdb\b", "a pdb path")]
PHONE = (r"(?<![\w.])(?:\+?91[ -]?)?[6-9]\d{9}(?!\w)", "a phone number")     # text files only: binaries are full of digits
TEXT = {".ps1", ".cmd", ".txt", ".json", ".frag", ".vert", ".glsl", ".config"}
# what an exe is built from; the lights share the font and the colours of the speakers
SOURCES = ("*.cs", "music/*.cs", "native/*", "shaders/*.frag", "fonts/*", "logo*.*", "build.bat", "app.manifest", "speakers/Brand.cs", "speakers/fonts/*",
           "apo/Inside.ps1", "apo/RaveEq.dll")
# Licence notices of others, word for word: they name their authors, with addresses. Any other text of the same name is checked as ours.
NOTICES = {"e9e90971a8e75a9a8ac0c6412e29c1202d079998389915aa485f46c816c3b4cc",      # onnxruntime 1.22.1
           "1db8da07b436c68833c0673ffee3d9fcb2526047f3820b81661865dfedc79a1f"}      # LLVM-MinGW 20261215
OURS_BINARY = {"RaveScreen.exe", "RaveSpeakers.exe", "Pregame-Setup.exe", "Uninstall-Pregame.exe", "RaveEq.dll"}


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def ps(command: str) -> str:
    return subprocess.run(["powershell.exe", "-NoProfile", "-Command", command], capture_output=True, text=True, check=True).stdout.strip()


def quoted(path: Path) -> str:
    return "'" + str(path).replace("'", "''") + "'"


def sources(src: Path) -> list:
    return [f for p in SOURCES for f in src.glob(p) if not f.name.endswith("Test.cs") and f.name != "Trial.cs"]


def compile_in_copy(src: Path, copy: Path, name: str) -> Path:
    """build.bat on a copy of the sources, so the source folder is not written to."""
    shutil.rmtree(copy, ignore_errors=True)
    for f in sources(src):
        dest = copy / f.relative_to(src)
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(f, dest)
    r = subprocess.run(["cmd.exe", "/c", str(copy / "build.bat")], cwd=copy, capture_output=True, text=True)
    if r.returncode or not (copy / name).is_file():
        sys.exit(f"BUILD FAILED ({name})\n" + r.stdout + r.stderr)
    return copy


def exe_folder(src: Path, copy: Path, name: str, rebuild: bool, as_is: bool) -> Path:
    exe = src / name
    newer = [f.name for f in sources(src) if not exe.is_file() or f.stat().st_mtime > exe.stat().st_mtime]
    if rebuild or (newer and not as_is):
        print(f"building {name} in a copy" + (" (newer than the exe: " + ", ".join(newer) + ")" if newer else ""))
        return compile_in_copy(src, copy, name)
    print(f"taking {exe} as it is")
    return src


def run_time_files(built: Path, speakers: Path) -> dict:
    """{place in the install folder: source file}"""
    files = {n: (built if n.startswith("RaveScreen.") else APP) / n for n in ROOT_FILES}
    files.update({f"speakers\\{n}": speakers / n for n in SPEAKER_FILES})
    files.update({f"speakers\\{n}": APP / "speakers" / "native" / f for n, f in NATIVE_FILES.items()})
    for folder, patterns in FOLDERS.items():
        for p in patterns:
            files.update({f"{folder}\\{f.name}": f for f in (APP / folder).glob(p)})
    for look in sorted((APP / "shaders" / "themes").iterdir()):
        if look.is_dir() and look.name not in SKIP_LOOKS:
            files.update({f"shaders\\themes\\{look.name}\\{f.name}": f for p in LOOK_FILES for f in look.glob(p)})
    for n in CRT:
        src = WINDIR / "System32" / n
        signer = ps(f"$s = Get-AuthenticodeSignature {quoted(src)}; \"$($s.Status) $($s.SignerCertificate.Subject)\"")
        if not (signer.startswith("Valid") and "O=Microsoft Corporation" in signer):
            sys.exit(f"{src} is not signed by Microsoft: {signer}")
        files[n] = src
    missing = [str(f) for f in files.values() if not f.is_file()]
    if missing:
        sys.exit("missing: " + ", ".join(missing))
    return files


def music_files(rclone: str | None, key: str | None) -> dict:
    """What Music's Google sign-in needs, or nothing. Stops when a key or a sign-in is in git."""
    secrets = ["*google-key.json", "*client_secret*.json", "*rclone.conf", "*rclone.conf.new"]
    looks = [(APP, secrets)] + ([(Path(key).resolve().parent, [Path(key).name])] if key else [])
    for folder, names in looks:
        r = subprocess.run(["git", "-C", str(folder), "ls-files", "--", *names], capture_output=True, text=True)
        if r.returncode and folder == APP:      # the key's own folder need not be in git at all
            sys.exit(f"git could not say whether a key file is in {folder}: {r.stderr.strip()}")
        if r.stdout.strip():
            sys.exit(f"A key file is in git, take it out first: {r.stdout.strip()} (in {folder})")
    if not rclone:
        print("Music's sign-in is left out of this pack (--no-music).")
        return {}
    exe, key_file = Path(rclone).resolve(), Path(key).resolve()
    for f in (exe, key_file):
        if not f.is_file():
            sys.exit(f"missing: {f}")
    if sha256(exe) != RCLONE_SHA256:
        sys.exit(f"{exe} is not the rclone.exe this build expects (SHA-256 differs).")
    try:
        k = json.loads(key_file.read_text(encoding="utf-8-sig"))["installed"]
        k["client_id"], k["client_secret"]
    except (ValueError, KeyError, TypeError):
        sys.exit(f"{key_file} is not a Google key of the desktop kind.")
    return {"music\\rclone.exe": exe, "music\\rclone-LICENSE.txt": HERE / "rclone-LICENSE.txt", "music\\google-key.json": key_file}


def left_out(files: dict) -> list:
    packed = {f.resolve() for f in files.values()}
    out = [f.name for f in sorted(APP.iterdir()) if f.is_file() and f.resolve() not in packed and f.suffix not in (".cs", ".md")]
    out += [str(f.relative_to(APP)) for f in sorted((APP / "shaders").rglob("*")) if f.is_file() and f.resolve() not in packed]
    return out


def strings(data: bytes) -> str:
    """The readable text of a binary file, both as bytes and as the two-byte text Windows programs use."""
    a = [m.group().decode("ascii") for m in re.finditer(rb"[\x20-\x7e]{4,}", data)]
    w = [m.group().decode("utf-16-le") for m in re.finditer(rb"(?:[\x20-\x7e]\x00){4,}", data)]
    return "\n".join(a + w)


def scan(files: dict, pack: Path) -> tuple[list, list]:
    """(hits that stop the build, notes about third-party binaries)"""
    bad, notes = [], []
    # The pack inside the setup file is compressed, and that noise reads like addresses. Each of its files is scanned
    # unpacked, so in the setup file only their names stand in its place.
    packed, names = pack.read_bytes(), "\n".join(zipfile.ZipFile(pack).namelist()).encode()
    for name, path in files.items():
        text_file = path.suffix.lower() in TEXT
        ours = path.name in OURS_BINARY or text_file and sha256(path) not in NOTICES
        data = path.read_bytes().replace(packed, names)
        text = data.decode("utf-8", "replace") if text_file else strings(data)
        rules = [(r, w, True) for r, w in OWNER] + [(r, w, ours) for r, w in GENERIC] + ([(*PHONE, True)] if text_file else [])
        for rx, what, stops in rules:
            found = sorted({m.group() for m in re.finditer(rx, text)})
            if found:
                (bad if stops else notes).append(f"{name}: {what}: {', '.join(found[:4])[:160]}" + (f" (+{len(found) - 4} more)" if len(found) > 4 else ""))
    return bad, notes


def compile_window(out: Path, info: Path, pack: Path | None = None) -> None:
    """Setup.cs: with a pack inside it is the setup, without one the uninstaller. It looks like the app: Brand.cs and its fonts."""
    res = [APP / "logo.png", *sorted((APP / "speakers" / "fonts").glob("*.ttf"))]
    # the manifest says asInvoker: without it Windows takes any "...Setup.exe" for an installer that needs an administrator
    r = subprocess.run([str(CSC), "/nologo", "/optimize", "/target:winexe", f"/out:{out}", f"/win32icon:{APP / 'logo.ico'}",
                        f"/win32manifest:{APP / 'app.manifest'}", *[f"/resource:{f},{f.name}" for f in res],
                        *([f"/resource:{pack},pack.zip"] if pack else []), "/r:System.IO.Compression.dll",
                        "/r:System.IO.Compression.FileSystem.dll", str(HERE / "Setup.cs"), str(APP / "speakers" / "Brand.cs"), str(info)],
                       capture_output=True, text=True)
    if r.returncode:
        sys.exit(f"{out.name} did not build\n" + r.stdout + r.stderr)


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out", default=str(DEFAULT_OUT))
    ap.add_argument("--label", default=None, help="the version people see (default: the exe's own, at least 2.0.0)")
    g = ap.add_mutually_exclusive_group()
    g.add_argument("--rebuild", action="store_true", help="build the exe in a copy even when it is up to date")
    g.add_argument("--as-is", action="store_true", help="take lab\\app\\RaveScreen.exe even when a source is newer")
    ap.add_argument("--rclone", help="rclone.exe, for Music's sign-in (goes with --google-key)")
    ap.add_argument("--google-key", help="our Google key file, desktop kind; never in git")
    ap.add_argument("--no-music", action="store_true", help="build without Music's sign-in")
    a = ap.parse_args()
    if bool(a.rclone) != bool(a.google_key) or bool(a.rclone) == a.no_music:
        ap.error("give both --rclone and --google-key, or --no-music")
    out = Path(a.out).resolve()
    work = out.parent / "work"
    out.mkdir(parents=True, exist_ok=True)
    music = music_files(a.rclone, a.google_key)

    built = exe_folder(APP, work / "build", "RaveScreen.exe", a.rebuild, a.as_is)
    speakers = exe_folder(APP / "speakers", work / "build-speakers", "RaveSpeakers.exe", a.rebuild, a.as_is)
    files = {**run_time_files(built, speakers), **music}
    # This is version 2 of the app (version 1 is a separate, frozen copy), so an exe that still says 1.0.0.0 is 2.0.0.
    own = [int(n) for n in re.findall(r"\d+", ps(f"(Get-Item {quoted(files['RaveScreen.exe'])}).VersionInfo.FileVersion"))]
    label = a.label or (".".join(map(str, own[:3])) if own and own[0] >= 2 else "2.0.0")
    stamp = dt.datetime.now().strftime("%Y%m%d.%H%M%S")

    # ---- stage the pack
    pack = work / "pack" / "PregamePack"
    shutil.rmtree(pack.parent, ignore_errors=True)
    app = pack / "App"
    for name, src in files.items():
        dest = app / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dest)
    if music:      # of the key file only what the app reads goes out
        dest = app / "music" / "google-key.json"
        k = json.loads(dest.read_text(encoding="utf-8-sig"))["installed"]
        dest.write_text(json.dumps({"installed": {n: k[n] for n in ("client_id", "client_secret")}}), encoding="utf-8")
    (app / "pack_version.json").write_text(json.dumps({"version": stamp, "label": label}) + "\n", encoding="ascii")

    def script(dest: Path, text: str) -> None:
        dest.write_bytes("\r\n".join(text.splitlines()).encode("ascii") + b"\r\n")

    script(pack / "Install-RaveScreen.ps1", (HERE / "Install-RaveScreen.ps1").read_text(encoding="ascii"))
    script(app / "Uninstall-RaveScreen.ps1", (HERE / "Uninstall-RaveScreen.ps1").read_text(encoding="ascii"))
    # both scripts dot-source it to close the speakers window
    script(app / "Close-App.ps1", (APP / "speakers" / "installer" / "Close-App.ps1").read_text(encoding="ascii"))
    info = work / "SetupInfo.cs"
    info.write_text('using System.Reflection;\n[assembly: AssemblyTitle("Pregame Setup")]\n[assembly: AssemblyProduct("Pregame")]\n'
                    f'[assembly: AssemblyVersion("{label}")]\n[assembly: AssemblyInformationalVersion("{label}")]\n', encoding="ascii")
    compile_window(app / "Uninstall-Pregame.exe", info)

    staged = {str(f.relative_to(pack)): f for f in sorted(pack.rglob("*")) if f.is_file()}
    zip_path = work / "PregamePack.zip"
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for name, f in staged.items():
            z.write(f, "PregamePack/" + name.replace("\\", "/"))

    # ---- the one-file form
    setup = work / "Pregame-Setup.exe"
    compile_window(setup, info, zip_path)

    print(f"\nfiles in the pack ({len(staged)}):")
    for name, f in staged.items():
        print(f"  {f.stat().st_size:>10}  {name}")
    print("\nleft out of lab\\app: " + ", ".join(left_out(files)))
    if setup.read_bytes().count(zip_path.read_bytes()) != 1:      # the scan skips that block: it must be the pack, once
        sys.exit(f"the pack is not inside {setup.name} exactly once, so nothing was checked or written")
    bad, notes = scan({**staged, setup.name: setup}, zip_path)
    print("\nscan, notes on third-party binaries:" + "".join("\n  " + n for n in notes) if notes else "\nscan: no notes")
    if bad:
        sys.exit("SCAN FAILED, nothing written to " + str(out) + "".join("\n  " + b for b in bad))
    print("scan: nothing personal in our own files")

    print(f"\nversion {label} (build stamp {stamp})")
    dest = out / setup.name
    shutil.copyfile(setup, dest)
    print(f"{dest}  {dest.stat().st_size} bytes  SHA-256 {sha256(dest)}")


if __name__ == "__main__":
    main()
