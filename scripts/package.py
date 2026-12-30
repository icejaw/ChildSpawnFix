"""Build and verify a local r2modman archive from the Release DLL."""
import hashlib
import json
from pathlib import Path
import re
import struct
import xml.etree.ElementTree as ET
import zipfile

root = Path(__file__).resolve().parents[1]

def package(name, source, meta):
    manifest = json.loads((meta / "manifest.json").read_text())
    version = manifest["version_number"]
    project = source / f"{name}.csproj"
    binary = source / f"bin/Release/netstandard2.1/{name}.dll"
    if (manifest["name"] != name or not re.fullmatch(r"\d+\.\d+\.\d+", version)
            or ET.parse(project).findtext("./PropertyGroup/Version") != version
            or f'PluginVersion = "{version}"' not in (source / "Plugin.cs").read_text()):
        raise SystemExit("Check project, plugin and package versions.")
    if not binary.exists() or any(p.stat().st_mtime_ns > binary.stat().st_mtime_ns
                                  for p in [project, *source.glob("*.cs"), source / "packages.lock.json"]):
        raise SystemExit("Build a fresh Release DLL first.")
    files = {p: (meta / p).read_bytes() for p in ("icon.png", "manifest.json", "README.md", "CHANGELOG.md")}
    files["LICENSE"] = (root / "LICENSE").read_bytes()
    if struct.unpack(">II", files["icon.png"][16:24]) != (256, 256):
        raise SystemExit("Expected a 256x256 PNG.")
    files[f"BepInEx/plugins/{name}/{name}.dll"] = binary.read_bytes()
    archive = root / "dist" / f"{name}-{version}.zip"
    archive.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(archive, "w") as package:
        for path, data in sorted(files.items()):
            entry = zipfile.ZipInfo(path, date_time=(2026, 1, 1, 0, 0, 0))
            entry.external_attr = 0o100644 << 16
            package.writestr(entry, data, compress_type=zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(archive) as package:
        if package.testzip() or {p: package.read(p) for p in package.namelist()} != files:
            raise SystemExit("ZIP verification failed.")
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    archive.with_suffix(".zip.sha256").write_text(f"{digest}  {archive.name}\n")
    print(f"Verified {archive} ({digest})")


package("ChildSpawnFix", root / "src/ChildSpawnFix", root / "thunderstore")
helper = root / "TestOnly/ChildSpawnTest"
package("ChildSpawnTest", helper, helper / "thunderstore")
