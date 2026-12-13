import os
import subprocess
import time
import unittest
from datetime import date, timedelta
from urllib.error import HTTPError
from urllib.request import urlopen
from uuid import uuid4

from test_transfers import BASE_URL

import test_investments


class AlertIntegrationTests(unittest.TestCase):
    call = test_investments.InvestmentIntegrationTests.call
    register = test_investments.InvestmentIntegrationTests.register

    def test_validate_targets_and_scope_personal_alerts(self):
        owner, other = self.register(), self.register()
        goal = self.call("POST", "goals", 201, {
            "name": "Reserva", "description": "", "category": "Reserva", "target": 100, "priority": 1,
        }, owner)
        path = "market/alerts"
        progress = {"kind": 3, "goalId": goal["id"], "threshold": 50, "above": True}
        self.call("POST", path, 401, progress)
        self.call("POST", path, 400, progress, other)
        self.call("POST", path, 400, {**progress, "kind": 4, "threshold": 3, "above": False}, owner)
        self.call("POST", path, 400, {**progress, "kind": 2, "assetId": str(uuid4())}, owner)
        alert = self.call("POST", path, 201, progress, owner)
        self.call("PUT", f"{path}/{alert['id']}", 404, {"enabled": False}, other)
        self.call("PUT", f"{path}/{alert['id']}", 204, {"enabled": False}, owner)
        result = self.call("GET", path, 200, token=owner)
        self.assertFalse(result["alerts"][0]["enabled"])
        self.assertEqual("Reserva", result["alerts"][0]["targetName"])
        self.assertEqual({"alerts": [], "history": []}, self.call("GET", path, 200, token=other))

    @unittest.skipUnless(os.getenv("FINTRACK_ALERT_TEST_PSQL"), "Requires isolated market data")
    def test_stored_tracking_remains_shared_outside_the_requested_window(self):
        symbol = "PAST" + uuid4().hex[:6].upper()
        subprocess.run([os.environ["FINTRACK_ALERT_TEST_PSQL"], "-v", "ON_ERROR_STOP=1",
                        "-h", os.environ["FINTRACK_INTEGRITY_TEST_PG_SOCKET"], "-U", "fintrack", "-d", "postgres",
                        "-c", f'''INSERT INTO "MarketObservations"
                        ("Source","Symbol","Unit","Value","ObservedAt","FetchedAt","Category") VALUES
                        ('CoinCap','{symbol}','USD',11,now()-interval '2 days',now()-interval '2 days','crypto'),
                        ('CoinCap','{symbol}','USD',10,now()-interval '2 days 12 hours',now()-interval '2 days','crypto');'''],
                       check=True, capture_output=True)
        quote = self.call("GET", f"market/public-quotes?search={symbol}", 200)[0]
        self.assertEqual(11, quote["value"])
        self.assertTrue(quote["stale"])
        path = f"market/series?source=CoinCap&symbol={symbol}&days=1"
        first = self.call("GET", path, 200, token=self.register())
        second = self.call("GET", path, 200, token=self.register())
        self.assertEqual(first["points"], second["points"])
        self.assertEqual([10, 11], [point["value"] for point in first["points"]])
        self.assertTrue(first["historicalFallback"])
        self.assertLess(first["lastObservedAt"], first["requestedFrom"])

    @unittest.skipUnless(os.getenv("FINTRACK_ALERT_TEST_PSQL"), "Requires isolated market data")
    def test_catalog_comparison_uses_history_without_a_tracking_snapshot(self):
        slug = "integration-" + uuid4().hex[:12]
        subprocess.run([os.environ["FINTRACK_ALERT_TEST_PSQL"], "-v", "ON_ERROR_STOP=1",
                        "-h", os.environ["FINTRACK_INTEGRITY_TEST_PG_SOCKET"], "-U", "fintrack", "-d", "postgres",
                        "-c", f'''INSERT INTO "MarketCatalogAssets" ("Source","ProviderId","Symbol","Unit","SyncedAt")
                        VALUES ('CoinCap','{slug}','BTC','USD',now());
                        INSERT INTO "MarketHistoricalPrices"
                        ("Source","ProviderId","Granularity","Unit","ObservedAt","FetchedAt","Value") VALUES
                        ('CoinCap','{slug}','d1','USD',now()-interval '1 day',now(),11),
                        ('CoinCap','{slug}','d1','USD',now()-interval '2 days',now(),10);'''],
                       check=True, capture_output=True)
        endpoint = "market/comparison-history?source=CoinCap&symbol="
        self.assertEqual([10, 11], [point["value"] for point in self.call("GET", f"{endpoint}BTC&providerId={slug}", 200)])
        self.assertEqual([], self.call("GET", f"{endpoint}ETH&providerId={slug}", 200))

    @unittest.skipUnless(os.getenv("FINTRACK_ALERT_TEST_PSQL"), "Requires isolated market data and a fast local alert worker")
    def test_worker_evaluates_all_alerts_and_rearms_after_crossing(self):
        owner = self.register()
        symbol = "AL" + uuid4().hex[:7].upper()
        path = "market/alerts"

        def observation(relative, value):
            subprocess.run([os.environ["FINTRACK_ALERT_TEST_PSQL"], "-v", "ON_ERROR_STOP=1",
                            "-h", os.environ["FINTRACK_INTEGRITY_TEST_PG_SOCKET"], "-U", "fintrack", "-d", "postgres",
                            "-c", f'''INSERT INTO "MarketObservations"
                            ("Source","Symbol","Unit","Value","ObservedAt","FetchedAt","Category")
                            VALUES ('brapi','{symbol}','BRL',{value},now()-interval '{relative}',now(),'stock')'''],
                           check=True, capture_output=True)

        def wait_for_count(alert_id, expected):
            for _ in range(80):
                history = self.call("GET", path, 200, token=owner)["history"]
                entries = [item for item in history if item["alertId"] == alert_id]
                if len(entries) == expected:
                    return entries[0]["value"]
                time.sleep(.15)
            self.fail(f"Expected {expected} event(s) for {alert_id}, got {entries}")

        observation("25 hours", 100)
        observation("20 seconds", 120)
        price_id = self.call("POST", path, 201, {"symbol": symbol, "threshold": 115, "above": True}, owner)["id"]
        change_id = self.call("POST", path, 201, {"symbol": symbol, "threshold": 10, "above": True, "kind": 1}, owner)["id"]
        self.assertEqual(120, wait_for_count(price_id, 1))
        self.assertEqual(20, wait_for_count(change_id, 1))
        observation("10 seconds", 101)
        time.sleep(2)
        observation("1 second", 125)
        try:
            with urlopen(f"{BASE_URL}/health/rabbitmq", timeout=5):
                async_alerts = True
        except HTTPError as error:
            if error.code not in (404, 503):
                raise
            async_alerts = error.code == 503

        if async_alerts:
            self.assertEqual(20, wait_for_count(change_id, 1))
        else:
            self.assertEqual(25, wait_for_count(change_id, 2))

        today = date.today()
        goal = self.call("POST", "goals", 201, {
            "name": "Viagem", "description": "", "category": "Viagem", "target": 100, "priority": 1,
            "dueDate": str(today + timedelta(days=2)),
        }, owner)
        due_id = self.call("POST", path, 201, {"kind": 4, "goalId": goal["id"], "threshold": 3, "above": False}, owner)["id"]
        self.assertIn(wait_for_count(due_id, 1), (2, 3))
        progress_id = self.call("POST", path, 201, {"kind": 3, "goalId": goal["id"], "threshold": 50, "above": True}, owner)["id"]
        account = self.call("POST", "accounts", 201, {"name": "Conta", "type": 2, "initialBalance": 0}, owner)
        category = self.call("POST", "categories", 201, {"name": "Receita", "type": 1}, owner)
        income = self.call("POST", "transactions", 201, {
            "description": "Aporte", "amount": 75, "date": f"{today}T00:00:00Z",
            "type": 1, "accountId": account["id"], "categoryId": category["id"],
        }, owner)
        self.call("POST", f"goals/{goal['id']}/allocations", 204, {"transactionId": income["id"]}, owner)
        self.assertEqual(75, wait_for_count(progress_id, 1))

        asset = self.call("POST", "investments", 201, {"name": "Posição", "symbol": "TEST", "class": 13, "currency": "BRL"}, owner)
        self.call("POST", f"investments/{asset['id']}/movements", 200, {
            "requestId": str(uuid4()), "kind": 1, "date": str(today), "quantity": 2, "unitPrice": 100, "fees": 0,
        }, owner)
        self.call("POST", f"investments/{asset['id']}/manual-prices", 204, {"asOf": str(today), "unitPrice": 100}, owner)
        exposure_id = self.call("POST", path, 201, {"kind": 2, "assetId": asset["id"], "threshold": 80, "above": True}, owner)["id"]
        self.assertEqual(100, wait_for_count(exposure_id, 1))
