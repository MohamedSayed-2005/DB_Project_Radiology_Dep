"""Generate the final EF model SQL and the migration history expected by MigrateAsync."""
from pathlib import Path
from subprocess import run
from tempfile import TemporaryDirectory
import re

root = Path(__file__).resolve().parents[1]
def generate(*args):
    run(["dotnet", "ef", *args, "--no-build"], cwd=root, check=True)

run(["dotnet", "build", "--no-restore"], cwd=root, check=True)
with TemporaryDirectory() as temp:
    snapshot = Path(temp) / "model.sql"
    history = Path(temp) / "history.sql"
    generate("dbcontext", "script", "-o", str(snapshot))
    generate("migrations", "script", "-o", str(history))
    generate("migrations", "script", "InitialCreate", "-o", "docs/upgrade-phase1.sql")
    generate("migrations", "script", "RadiologyPhase2", "-o", "docs/upgrade-preview.sql")
    generate("migrations", "script", "FinalRadiologyWorkflow", "-o", "docs/upgrade-study-reports.sql")
    generate("migrations", "script", "StudyReports", "-o", "docs/upgrade-accounts.sql")
    generate("migrations", "script", "AccountAccess", "-o", "docs/upgrade-archive.sql")
    generate("migrations", "script", "ArchiveAndExamCatalog", "-o", "docs/upgrade-demo-emails.sql")
    migrations = history.read_text(encoding="utf-8-sig")
    create = re.search(r'CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory".+?;', migrations, re.S).group()
    stamps = re.findall(r'INSERT INTO "__EFMigrationsHistory".+?;', migrations, re.S)
    assert len(stamps) == len(list((root / "Migrations").glob("*.Designer.cs")))
    sql = ["-- Generated with EF Core by scripts/schema.py. Empty PostgreSQL database only.",
           "BEGIN;", create, snapshot.read_text(encoding="utf-8-sig"), *stamps, "COMMIT;\n"]
    (root / "schema.sql").write_text("\n\n".join(sql), encoding="utf-8")
