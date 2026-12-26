"""Build a source-only archive. Leave credentials, generated files and patient data out."""
import json
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
target = root / "submission/HospitalIS_Phase2.zip"
target.parent.mkdir(exist_ok=True)
files = [root / name for name in ("README.md", "HospitalIS.csproj", "Program.cs", "schema.sql",
    ".gitignore", "appsettings.json", "StartDemo.cmd", "wwwroot/uploads/patients/.gitkeep")]
for directory in ("Controllers", "Data", "Models", "Services", "ViewModels", "Migrations", "Views",
                  "wwwroot/images", "wwwroot/css", "wwwroot/js", "docs", "scripts", "tests"):
    files.extend(p for p in (root / directory).rglob("*") if p.is_file() and not {"obj", "bin"}.intersection(p.parts)
                 and p.suffix in {".cs", ".csproj", ".cshtml", ".css", ".js", ".svg", ".png", ".py", ".txt", ".md", ".sql"})
config = json.loads((root / "appsettings.json").read_text(encoding="utf-8-sig"))
assert "password" not in config["ConnectionStrings"]["Default"].lower()
assert not config["Calendar"].get("Password")
with ZipFile(target, "w", compression=ZIP_DEFLATED) as archive:
    for path in sorted(files):
        if path.exists():
            archive.write(path, "HospitalIS/" + path.relative_to(root).as_posix())
with ZipFile(target) as archive:
    assert archive.testzip() is None
    paths = archive.namelist()
    assert "HospitalIS/schema.sql" in paths and "HospitalIS/docs/Team-and-demo.md" in paths
    assert all("/uploads/" not in p or p.endswith("/.gitkeep") for p in paths)
    assert all("/App_Data/" not in p and "/.calendar-env/" not in p for p in paths)
    print(f"{target.name}: {len(paths)} files, {target.stat().st_size:,} bytes")
