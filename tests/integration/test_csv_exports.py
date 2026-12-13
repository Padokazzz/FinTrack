import csv
import io
import secrets
import unittest
from time import monotonic, sleep
from urllib.request import Request, urlopen

from test_transfers import BASE_URL, request


class CsvExportTests(unittest.TestCase):
    def register(self):
        password = secrets.token_urlsafe(24)
        credentials = {"email": f"csv-{secrets.token_hex(8)}@example.com", "password": password}
        self.assertEqual(200, request("POST", "/api/auth/register", {
            **credentials, "name": "CSV test", "confirmPassword": password,
        })[0])
        status, result = request("POST", "/api/auth/login", credentials)
        self.assertEqual(200, status)
        return result["token"]

    def read_csv(self, path, token):
        with urlopen(Request(BASE_URL + path, headers={"Authorization": f"Bearer {token}"}), timeout=10) as file:
            self.assertEqual("text/csv", file.headers.get_content_type())
            self.assertIn("fintrack-2025-01.csv", file.headers["Content-Disposition"])
            return file.read()

    def test_export_csv_matches_sync_and_is_owner_scoped(self):
        owner, other = self.register(), self.register()
        status, account = request("POST", "/api/accounts", {"name": "CSV", "type": 1, "initialBalance": 0}, owner)
        self.assertEqual(201, status)
        status, category = request("POST", "/api/categories", {"name": "Income", "type": 1}, owner)
        self.assertEqual(201, status)
        self.assertEqual(201, request("POST", "/api/transactions", {
            "description": '=1+"2"', "amount": 42.5, "date": "2025-01-10T12:00:00Z", "type": 1,
            "accountId": account["id"], "categoryId": category["id"],
        }, owner)[0])

        path = "/api/reports/csv-exports"
        self.assertEqual(400, request("POST", path, {"month": 13, "year": 2025}, owner)[0])
        status, report = request("POST", path, {"month": 1, "year": 2025}, owner)
        if status in (404, 503):
            self.skipTest("Requires RabbitMQ-backed exports")
        self.assertEqual(202, status)
        self.assertEqual("pending", report["status"])

        report_path = f"{path}/{report['reportId']}"
        self.assertEqual(404, request("GET", report_path, token=other)[0])
        self.assertEqual(404, request("GET", f"{report_path}/file", token=other)[0])
        deadline = monotonic() + 45
        while monotonic() < deadline:
            status, state = request("GET", report_path, token=owner)
            self.assertEqual(200, status)
            if state["status"] == "ready":
                break
            self.assertEqual("pending", state["status"])
            sleep(0.5)
        else:
            self.fail("The worker did not complete the CSV export")

        content = self.read_csv(f"{report_path}/file", owner)
        self.assertEqual(self.read_csv("/api/reports/transactions.csv?month=1&year=2025", owner), content)
        rows = list(csv.DictReader(io.StringIO(content.decode("utf-8-sig"))))
        self.assertEqual(1, len(rows))
        self.assertEqual('\'=1+"2"', rows[0]["description"])
        self.assertEqual("42.50", rows[0]["amount"])
