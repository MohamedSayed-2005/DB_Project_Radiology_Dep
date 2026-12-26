"""Launch the .NET radiology demo locally with optional Google Calendar credentials."""
import getpass
import os
from pathlib import Path
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
os.chdir(root)
env = os.environ.copy()
if not (root / "obj/project.assets.json").exists():
    subprocess.run(["dotnet", "restore"], check=True)
if not (env.get("ConnectionStrings__Default") or env.get("PGPASSWORD") or
        (root / "App_Data/local.json").is_file()):
    env["PGPASSWORD"] = getpass.getpass("Local PostgreSQL password for postgres: ")
url = "http://127.0.0.1:" + str(int(env.get("DEMO_PORT", "5000")))
print(f"Open {url} after startup. Press Ctrl+C to stop.", flush=True)
try:
    sys.exit(subprocess.run(["dotnet", "run", "--no-restore", "--urls", url], env=env).returncode)
except KeyboardInterrupt:
    pass
