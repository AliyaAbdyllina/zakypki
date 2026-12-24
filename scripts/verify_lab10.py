"""Integration checks against the separate LR10 database; no database deletion."""
from concurrent.futures import ThreadPoolExecutor
import json
import os
import re
import shutil
import socket
import subprocess
import time
import urllib.error
import urllib.request

from lab10_db import Database, ROOT

BASE = "http://localhost:5000"


class Api:
    def __init__(self, overrides=None):
        self.overrides = overrides or {}
        self.process = None

    def start(self):
        opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
        with socket.socket() as probe:
            if probe.connect_ex(("127.0.0.1", 5000)) == 0:
                raise RuntimeError("Port 5000 is already in use; stop that API manually")
        env = os.environ.copy()
        env.update(ASPNETCORE_ENVIRONMENT="Development", DOTNET_ENVIRONMENT="Development", ASPNETCORE_URLS=BASE)
        env.update(self.overrides)
        self.process = subprocess.Popen([shutil.which("dotnet"), str(ROOT / "backend/bin/Debug/net10.0/backend.dll")],
                                        cwd=ROOT / "backend", env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                        creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        for _ in range(100):
            if self.process.poll() is not None:
                raise RuntimeError("API process exited before startup; no secret values were logged")
            try:
                with opener.open(BASE + "/health", timeout=1) as response:
                    if response.status == 200:
                        return self.process.pid
            except (urllib.error.URLError, TimeoutError):
                time.sleep(0.1)
        raise RuntimeError("API startup timeout")

    def stop(self):
        if self.process and self.process.poll() is None:
            self.process.terminate()
            try:
                self.process.wait(timeout=10)
            except subprocess.TimeoutExpired:
                self.process.kill()
                self.process.wait(timeout=10)
        self.process = None


class Verification:
    def __init__(self):
        self.db = Database()
        self.checks = []
        self.results = {}
        self.opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))

    def http(self, label, method, path, expected, body=None, actor=1, raw=None):
        headers = {} if actor is None else {"X-User-Id": str(actor)}
        if body is not None:
            raw = json.dumps(body, ensure_ascii=False)
        if raw is not None:
            headers["Content-Type"] = "application/json"
        request = urllib.request.Request(BASE + path, method=method, headers=headers,
                                         data=raw.encode("utf-8") if raw is not None else None)
        try:
            response = self.opener.open(request, timeout=30)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            text = response.read().decode("utf-8")
            data = json.loads(text) if "json" in response.headers.get("Content-Type", "") and text else text
            assert response.status == expected, (label, response.status, expected, data)
            self.checks.append({"check": label, "status": response.status})
        return data

    def create(self, title):
        return self.http(title, "POST", "/api/purchase-requests", 201,
                         {"title": title, "materialId": 2, "description": "Учебная проверка сохранения данных через EF Core."})

    def collection(self):
        collection = json.loads((ROOT / "docs/api-collection/purchase-requests.postman_collection.json").read_text(encoding="utf-8-sig"))
        variables = {entry["key"]: str(entry["value"]) for entry in collection["variable"]}
        def expand(value):
            return re.sub(r"\{\{([^}]+)\}\}", lambda match: variables[match[1]], value)
        for i, item in enumerate(collection["item"]):
            request = item["request"]
            expected = int(re.search(r"\b(200|201|400|404|409)\b", item["name"])[1])
            headers = {h["key"]: expand(h["value"]) for h in request.get("header", [])}
            path = expand(request["url"]).removeprefix(BASE)
            raw = expand(request["body"]["raw"]) if "body" in request else None
            data = self.http("Postman scenario %02d" % (i + 1), request["method"], path, expected,
                             actor=headers.get("X-User-Id"), raw=raw)
            if i == 0:
                assert isinstance(data["id"], int) and re.fullmatch("ЗК-\d+", data["number"])
                assert data["status"] == "New" and data["assigneeUserId"] is None
                assert set(data) == {"id", "number", "title", "materialId", "materialName", "description", "status", "createdByUserId", "assigneeUserId", "assigneeFullName", "createdAt"}
                variables["requestId"] = str(data["id"])
            if i in (1, 3, 4, 8):
                assert isinstance(data["errors"], dict)
                field = {3: "materialId", 4: "description", 8: "assigneeUserId"}.get(i)
                if field:
                    assert isinstance(data["errors"][field], list)
            if i == 5:
                assert isinstance(data, list) and any(str(x["id"]) == variables["requestId"] for x in data)
            if i == 6:
                assert str(data["id"]) == variables["requestId"]
            if i == 7:
                assert data["title"]
            if i == 10:
                assert data["assigneeUserId"] == 5 and data["status"] == "New"
            if i in (12, 13):
                assert data["status"] == {12: "InProgress", 13: "Closed"}[i]
            if i in (9, 11, 14):
                scripts = [line for event in item["event"] for line in event["script"]["exec"]]
                detail = next(re.search(r"detail\)\.to\.eql\('([^']+)'\)", line)[1] for line in scripts if "detail).to.eql('" in line)
                assert data["detail"] == detail
        self.results["postman_scenarios"] = len(collection["item"])

    def run(self):
        api = Api()
        try:
            self.results["first_api_pid"] = api.start()
            spec = self.http("OpenAPI", "GET", "/openapi/v1.json", 200)
            assert "weatherforecast" not in json.dumps(spec).lower()
            for path, methods in spec["paths"].items():
                assert "delete" not in methods
            self.http("removed template", "GET", "/weatherforecast", 404)
            self.http("Swagger", "GET", "/swagger", 200)
            self.http("health", "GET", "/health", 200)
            self.http("info", "GET", "/info", 200)
            self.collection()
            self.http("missing actor", "GET", "/api/purchase-requests", 400, actor=None)
            self.http("unknown actor", "GET", "/api/purchase-requests", 400, actor=999999)
            for label, patch in [("long title", {"title": "x" * 81}), ("fraction material", {"materialId": 1.5}),
                                 ("zero material", {"materialId": 0}), ("long description", {"description": "x" * 501})]:
                body = {"title": "Проверка полей", "materialId": 2, "description": "Описание проверки полей"}
                self.http(label, "POST", "/api/purchase-requests", 400, {**body, **patch})
            self.http("specialist cannot create", "POST", "/api/purchase-requests", 409,
                      {"title": "Проверка роли", "materialId": 2, "description": "Описание проверки роли"}, actor=5)
            created = self.create("Рестарт-тест ЛР10: закупка материала")
            request_id = created["id"]
            self.results["post_before_restart"] = created
            assigned = self.http("assign restart request", "PATCH", f"/api/purchase-requests/{request_id}/assignee", 200,
                                 {"assigneeUserId": 5}, actor=2)
            assert assigned["status"] == "New" and assigned["assigneeUserId"] == 5
            before = self.http("start restart request", "PATCH", f"/api/purchase-requests/{request_id}/status", 200,
                               {"status": "InProgress"}, actor=5)
            self.results["before_restart"] = before

            with ThreadPoolExecutor(max_workers=8) as pool:
                concurrent = list(pool.map(lambda i: self.create(f"Параллельная заявка ЛР10 {i:02}"), range(20)))
            assert len({x["id"] for x in concurrent}) == 20 and len({x["number"] for x in concurrent}) == 20
            ids = ",".join(str(x["id"]) for x in concurrent)
            assert self.db.scalar(f"SELECT count(DISTINCT number) FROM purchase_requests WHERE id IN ({ids});") == "20"
            self.results["parallel_creates"] = 20

            collision_number = int(created["number"].split("-")[1])
            try:
                self.db.scalar(f"SELECT setval('purchase_request_number_seq', {collision_number}, false);")
                self.http("duplicate number becomes 409", "POST", "/api/purchase-requests", 409,
                          {"title": "Проверка конфликта номера", "materialId": 2, "description": "Контролируемая проверка ограничения UNIQUE."})
            finally:
                self.db.scalar("SELECT setval('purchase_request_number_seq', (SELECT max(substring(number FROM 4)::integer) FROM purchase_requests), true);")
            self.results["number_collision_status"] = 409

            api.stop()
            with socket.socket() as probe:
                assert probe.connect_ex(("127.0.0.1", 5000)) != 0, "Old API is still listening"
            self.results["second_api_pid"] = api.start()
            after = self.http("same request after full restart", "GET", f"/api/purchase-requests/{request_id}", 200)
            assert before == after
            self.results["after_restart"] = after
            row = json.loads(self.db.scalar(f"SELECT row_to_json(t) FROM (SELECT id, number, title, status, assignee_user_id FROM purchase_requests WHERE id={request_id}) t;"))
            assert row == {"id": after["id"], "number": after["number"], "title": after["title"], "status": after["status"], "assignee_user_id": after["assigneeUserId"]}
            self.results["separate_select_after_restart"] = row
            self.results["post_after_restart"] = self.create("Заявка после перезапуска ЛР10")
            assert self.results["post_after_restart"]["number"] not in {x["number"] for x in concurrent} | {created["number"]}
            own = self.http("specialist list", "GET", "/api/purchase-requests", 200, actor=5)
            assert own and all(x["assigneeUserId"] == 5 for x in own)
            self.http("wrong specialist cannot read", "GET", f"/api/purchase-requests/{request_id}", 409, actor=6)
            self.http("assignment after New forbidden", "PATCH", f"/api/purchase-requests/{request_id}/assignee", 409, {"assigneeUserId": 6}, actor=2)
            self.http("unknown status", "PATCH", f"/api/purchase-requests/{request_id}/status", 400, {"status": "Done"}, actor=5)
            self.http("malformed JSON", "POST", "/api/purchase-requests", 400, raw="{")
            self.results["total_database_requests"] = int(self.db.scalar("SELECT count(*) FROM purchase_requests;"))
        finally:
            api.stop()

        # A separate API process gets an unavailable port only through its env.
        # The actual PostgreSQL server and saved user-secrets stay unchanged.
        invalid_connection = re.sub(r"(?i)\bPort\s*=\s*[^;]+", "Port=1", self.db._connection)
        if invalid_connection == self.db._connection:
            invalid_connection += ";Port=1"
        unavailable_api = Api({"ConnectionStrings__Default": invalid_connection})
        try:
            unavailable_api.start()
            problem = self.http("safe 500 for unavailable database", "GET", "/api/purchase-requests", 500)
            assert problem["status"] == 500 and problem["type"] == "about:blank"
            serialized = json.dumps(problem)
            assert self.db._connection not in serialized and "stackTrace" not in serialized
            if self.db._password:
                assert self.db._password not in serialized
            self.results["safe_database_error_status"] = 500
        finally:
            unavailable_api.stop()

        self.results["http_checks"] = len(self.checks)
        self.results["checks"] = self.checks
        print(json.dumps(self.results, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    Verification().run()
