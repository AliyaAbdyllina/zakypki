"""Configure local auth secrets; never print passwords or the signing key."""
import argparse
import getpass
import json
import os
from pathlib import Path
import secrets
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
LOGINS = ("supply.employee", "supply.manager", "purchasing.specialist.1", "purchasing.specialist.2")


def read_auth_secrets():
    secret_id = ET.parse(ROOT / "backend/backend.csproj").findtext(".//UserSecretsId")
    base = Path(os.environ["APPDATA"]) / "Microsoft/UserSecrets" if os.name == "nt" else Path.home() / ".microsoft/usersecrets"
    path = base / secret_id / "secrets.json"
    values = json.loads(path.read_text(encoding="utf-8-sig")) if path.exists() else {}
    for key in ["Jwt:SigningKey"] + [f"DemoUsers:{login}:Password" for login in LOGINS]:
        if key.replace(":", "__") in os.environ:
            values[key] = os.environ[key.replace(":", "__")]
    return values


def configure(generate=False):
    current = read_auth_secrets()
    additions = {}
    if not current.get("Jwt:SigningKey"):
        additions["Jwt:SigningKey"] = secrets.token_urlsafe(48)
    for login in LOGINS:
        key = f"DemoUsers:{login}:Password"
        if generate:
            if not current.get(key):
                additions[key] = secrets.token_urlsafe(24)
        else:
            if not sys.stdin.isatty():
                raise RuntimeError("Run interactive setup in a local terminal; password input must be hidden")
            password = getpass.getpass(f"Password for {login} (12-128 characters): ")
            confirmation = getpass.getpass("Confirm password: ")
            if password != confirmation or not 12 <= len(password) <= 128:
                raise RuntimeError("Passwords must match and contain 12-128 characters; nothing was saved")
            additions[key] = password
    if additions:
        result = subprocess.run(["dotnet", "user-secrets", "set", "--project", str(ROOT / "backend")],
                                input=json.dumps(additions).encode("utf-8"), capture_output=True, timeout=30)
        if result.returncode:
            raise RuntimeError("user-secrets update failed; secret values were not logged")
    print("Local JWT key and four demo passwords configured; values were not displayed")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--generate", action="store_true", help="Generate missing demo secrets privately for local checks")
    parser.add_argument("--prompt", action="store_true", help="Enter chosen passwords locally with hidden input (default)")
    args = parser.parse_args()
    if args.generate and args.prompt:
        parser.error("Choose either --generate or --prompt")
    configure(args.generate)
