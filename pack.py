"""Zip the runtime Workshop package after building PowerSaver.csproj."""

import json
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, ZipFile

root = Path(__file__).resolve().parent
package = root / "package"
manifest = json.loads((package / "metadata.json").read_text(encoding="utf-8"))
dist = root / "dist"
dist.mkdir(exist_ok=True)
release = dist / f'PowerSaver-{manifest["mod"]["version"]}.zip'
with TemporaryDirectory(dir=dist) as scratch:
    archive = Path(scratch) / release.name
    with ZipFile(archive, "w", ZIP_DEFLATED) as output:
        files = [package / "metadata.json", package / manifest["info"]["preview"]]
        for module in manifest["mod"]["modules"]:
            path = package / module["path"]
            files += sorted(f for f in path.rglob("*") if f.is_file()) if path.is_dir() else [path]
        for file in files:
            output.write(file, f"powersaver/{file.relative_to(package).as_posix()}")
    archive.replace(release)

print(release)
