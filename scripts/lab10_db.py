"""Local PostgreSQL checks. Credentials are read privately from user-secrets/env."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]


class Database:
    def __init__(self):
        connection = os.environ.get("ConnectionStrings__Default")
        if not connection:
            secret_id = ET.parse(ROOT / "backend/backend.csproj").findtext(".//UserSecretsId")
            base = Path(os.environ["APPDATA"]) / "Microsoft/UserSecrets" if os.name == "nt" else Path.home() / ".microsoft/usersecrets"
            data = json.loads((base / secret_id / "secrets.json").read_text(encoding="utf-8-sig"))
            connection = data.get("ConnectionStrings:Default") or data.get("ConnectionStrings", {}).get("Default")
        if not connection:
            raise RuntimeError("Configure ConnectionStrings:Default locally")
        settings = {}
        for match in re.finditer(r'''([^=;]+)=\s*("(?:[^"]|"")*"|'(?:[^']|'')*'|[^;]*)''', connection):
            value = match[2].strip()
            if value.startswith(('"', "'")):
                quote = value[0]
                value = value[1:-1].replace(quote * 2, quote)
            settings[match[1].strip().lower()] = value
        self.name = settings.get("database", "")
        if self.name != "zakypki_lr10" and not re.fullmatch(r"zakypki_lr12_test_[a-z0-9_]+", self.name):
            raise RuntimeError("Use zakypki_lr10 or a separate zakypki_lr12_test_<suffix> database")
        if len(self.name) > 63:
            raise RuntimeError("PostgreSQL database name is too long")
        self._connection = connection
        self._password = settings.get("password", "")
        self.env = os.environ.copy()
        self.env.update(PGHOST=settings.get("host", "127.0.0.1"), PGPORT=settings.get("port", "5432"),
                        PGUSER=settings.get("username", settings.get("user id", "postgres")),
                        PGPASSWORD=self._password, PGCLIENTENCODING="UTF8")
        self.psql = shutil.which("psql") or r"C:\Program Files\PostgreSQL\17\bin\psql.exe"

    def redact(self, text):
        text = text.replace(self._connection, "<connection redacted>")
        return text.replace(self._password, "<password redacted>") if self._password else text

    def run(self, sql, *, database=None):
        result = subprocess.run([self.psql, "-X", "-w", "-At", "-v", "ON_ERROR_STOP=1", "-d", database or self.name, "-f", "-"],
                                input=sql.encode("utf-8"), env=self.env, capture_output=True, timeout=60)
        output = result.stdout.decode("utf-8", errors="replace")
        notices = self.redact(result.stderr.decode("utf-8", errors="replace"))
        if result.returncode:
            raise RuntimeError("psql failed: " + notices[-2000:])
        return output.strip(), notices

    def scalar(self, sql):
        return self.run(sql)[0]

    def ensure_database(self):
        exists = self.run(f"SELECT count(*) FROM pg_database WHERE datname = '{self.name}';", database="postgres")[0]
        if exists == "0":
            self.run(f'CREATE DATABASE "{self.name}" TEMPLATE template0 ENCODING \'UTF8\';', database="postgres")
            print(f"Created new database {self.name}; existing databases were preserved")
        else:
            count = int(self.scalar("SELECT count(*) FROM pg_tables WHERE schemaname='public';"))
            history = self.scalar("SELECT to_regclass('public.\"__EFMigrationsHistory\"') IS NOT NULL;")
            if count and history != "t":
                raise RuntimeError("Database already contains unrelated tables; no changes made")
            print("Existing separate EF database found; no tables or data removed")

    def check_lr9_constraints(self):
        # Reuse the 99 LR9 checks without changing the historical SQL files.
        # Scope catalog counts to domain tables: EF also owns its history table.
        sql = (ROOT / "db/checks.sql").read_text(encoding="utf-8-sig")
        sql = sql.replace("current_database() !~ '^zakypki_lr09_test_[a-z0-9_]+$'", f"current_database() <> '{self.name}'")
        sql = sql.replace("WHERE table_schema = 'public' AND constraint_type =",
                          "WHERE table_schema = 'public' AND table_name IN ('roles','statuses','users','materials','purchase_requests') AND constraint_type =")
        _, notices = self.run(sql)
        count = notices.count("PASS:")
        if count != 99 or "FAIL:" in notices:
            raise RuntimeError("Unexpected LR9 constraint verification result")
        print("EF-created schema: 99 LR9 constraint checks passed (all probe changes rolled back)")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--create", action="store_true")
    parser.add_argument("--checks", action="store_true")
    args = parser.parse_args()
    db = Database()
    if args.create:
        db.ensure_database()
    if args.checks:
        db.check_lr9_constraints()
