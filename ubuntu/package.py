"""Build a self-contained Ubuntu 24.04 amd64 package from a clean linux-x64 publish."""
import argparse
import gzip
import hashlib
import io
import json
import os
from pathlib import Path, PurePosixPath
import struct
import tarfile
import time
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
META = HERE / "packaging"
EPOCH = int(os.environ.get("SOURCE_DATE_EPOCH", time.time()))
PREFIX = "opt/kick75desk/"
DOC = "usr/share/doc/kick75desk/"


def archive(files):
    buf = io.BytesIO()
    with gzip.GzipFile(fileobj=buf, mode="wb", mtime=EPOCH, compresslevel=6) as gz:
        with tarfile.open(fileobj=gz, mode="w", format=tarfile.GNU_FORMAT) as tar:
            directories = {parent for name in files for parent in PurePosixPath(name).parents}
            for directory in sorted(directories):
                entry = tarfile.TarInfo("./" if str(directory) == "." else f"./{directory}/")
                entry.type = tarfile.DIRTYPE
                entry.uname = entry.gname = "root"
                entry.mtime = EPOCH
                entry.mode = 0o755
                tar.addfile(entry)
            for name, (content, mode) in sorted(files.items()):
                entry = tarfile.TarInfo("./" + name)
                entry.uname = entry.gname = "root"
                entry.mtime = EPOCH
                entry.mode = mode
                entry.size = len(content)
                tar.addfile(entry, io.BytesIO(content))
    return buf.getvalue()


def member(name, payload):
    # Debian packages have exactly three required ar members in this order.
    header = f'{name + "/":<16}{EPOCH:<12}{0:<6}{0:<6}{"100644":<8}{len(payload):<10}\x60\n'
    return header.encode("ascii") + payload + (b"\n" if len(payload) % 2 else b"")


def icon():
    data = (ROOT / "assets/Kick75Desk.ico").read_bytes()
    for i in range(struct.unpack_from("<H", data, 4)[0]):
        w, h, _, _, _, _, n, offset = struct.unpack_from("<BBBBHHII", data, 6 + i * 16)
        if w == h == 0 and data[offset:offset + 8] == b"\x89PNG\r\n\x1a\n":
            return data[offset:offset + n]
    raise ValueError("Missing 256px PNG in application icon")


def notices(deps):
    packages = Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget/packages"))
    mit = (ROOT / "LICENSE").read_bytes().decode().replace("\r\n", "\n")
    parts = ["Kick75 Desk\n" + mit, """Avalonia and Avalonia.Themes.Fluent
Copyright 2013-2026 © The AvaloniaUI Project
MicroCom.Runtime
Copyright 2021 © Nikita Tsukanov
Tmds.DBus.Protocol
Copyright © Tom Deseyn

MIT License
""" + mit[mit.index("Permission is hereby"):]]
    for key in deps["libraries"]:
        package = key.lower().removeprefix("runtimepack.")
        if package.split("/")[0] not in ("microsoft.netcore.app.runtime.linux-x64",
                "harfbuzzsharp.nativeassets.linux", "skiasharp.nativeassets.linux"):
            continue
        directory = packages / package
        names = {p.name.lower(): p for p in directory.iterdir()}
        for filename in ("license.txt", "third-party-notices.txt"):
            parts.append(key + "\n" + names[filename].read_text(encoding="utf-8-sig"))
    if len(parts) != 8:
        raise ValueError("Missing runtime or graphics licenses")
    return "\n\n".join(parts).encode()


def package(pub, dest):
    project = ET.parse(HERE / "Kick75Desk.Ubuntu.csproj")
    version = project.findtext("PropertyGroup/Version").replace("-ubuntu.", "~ubuntu")
    deps = json.loads((pub / "Kick75Desk.deps.json").read_bytes())
    if not deps["runtimeTarget"]["name"].endswith("/linux-x64"):
        raise ValueError("Expected a linux-x64 publish")
    files = {}
    for item in sorted(pub.rglob("*")):
        if item.is_symlink():
            raise ValueError(f"Unexpected symlink {item}")
        if not item.is_file():
            continue
        name = item.relative_to(pub).as_posix()
        executable = name in ("Kick75Desk", "createdump")
        palette = item.parent == pub / "palettes" and item.suffix == ".k75rgb"
        if not (executable or palette or name in ("Kick75Desk.deps.json", "Kick75Desk.runtimeconfig.json")
                or item.parent == pub and item.suffix in (".so", ".dll")):
            raise ValueError(f"Unexpected file in publish directory: {name}")
        content = item.read_bytes()
        if executable or item.suffix == ".so":
            if content[:6] != b"\x7fELF\x02\x01" or content[18:20] != b"\x3e\x00":
                raise ValueError(f"Not a Linux x86-64 ELF binary: {name}")
        if palette and len(content) != 240:
            raise ValueError("Invalid palette")
        files[PREFIX + name] = (content, 0o755 if executable else 0o644)
    for required in ("Kick75Desk", "Kick75Desk.dll", "libcoreclr.so", "libhostfxr.so", "libSkiaSharp.so",
                     "libHarfBuzzSharp.so", "Avalonia.X11.dll", "Kick75Desk.runtimeconfig.json"):
        if PREFIX + required not in files:
            raise ValueError("Missing " + required)
    files["usr/bin/kick75desk"] = (b'#!/bin/sh\nexec /opt/kick75desk/Kick75Desk "$@"\n', 0o755)
    files["usr/share/icons/hicolor/256x256/apps/kick75desk.png"] = (icon(), 0o644)
    files[DOC + "copyright"] = (notices(deps), 0o644)
    files[DOC + "README.md"] = ((HERE / "README.md").read_bytes(), 0o644)
    for folder, filename in (("usr/lib/udev/rules.d/", "70-kick75desk.rules"),
                             ("usr/share/applications/", "kick75desk.desktop")):
        files[folder + filename] = ((META / filename).read_bytes().replace(b"\r\n", b"\n"), 0o644)
    installed = sum((len(data) + 1023) // 1024 for data, _ in files.values())
    control = f"""Package: kick75desk
Version: {version}
Architecture: amd64
Section: utils
Priority: optional
Maintainer: ycr-sjtu <ycr-sjtu@users.noreply.github.com>
Installed-Size: {installed}
Depends: libc6 (>= 2.39), libstdc++6, libgcc-s1, libicu74, libssl3t64, zlib1g, libgssapi-krb5-2,
 libfontconfig1, libfreetype6, libglib2.0-0t64, libx11-6, libx11-xcb1, libxext6, libxrender1,
 libxrandr2, libxi6, libxcursor1, libice6, libsm6, fonts-noto-cjk, udev
Recommends: xwayland, xdg-desktop-portal-gtk
Description: Unofficial desktop configurator for NuPhy Kick75 IO
 Edit wired keyboard layouts, lighting and macros. Includes an offline
 editor, a foreground key tester and device-specific USB access rules.
"""
    reload_rules = b"""#!/bin/sh
set -e
if [ -d /run/udev ] && command -v udevadm >/dev/null 2>&1; then
    udevadm control --reload-rules || true
fi
exit 0
"""
    metadata = {"control": (control.encode(), 0o644), "postinst": (reload_rules, 0o755),
                "postrm": (reload_rules, 0o755)}
    dest.mkdir(parents=True, exist_ok=True)
    deb = dest / f"kick75desk_{version}_amd64.deb"
    with deb.open("wb") as out:
        out.write(b"!<arch>\n")
        out.write(member("debian-binary", b"2.0\n"))
        out.write(member("control.tar.gz", archive(metadata)))
        out.write(member("data.tar.gz", archive(files)))
    digest = hashlib.sha256(deb.read_bytes()).hexdigest()
    (dest / "SHA256SUMS.txt").write_bytes(f"{digest}  {deb.name}\n".encode())
    print(f"{deb} ({len(files)} files, {deb.stat().st_size:,} bytes)\nSHA256 {digest}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--publish", type=Path, default=ROOT / "build/ubuntu-publish")
    parser.add_argument("--out", type=Path, default=ROOT / "dist/ubuntu")
    args = parser.parse_args()
    package(args.publish, args.out)
