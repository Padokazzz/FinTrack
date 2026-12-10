import secrets
import unittest
from uuid import uuid4

from test_transfers import request


class InvestmentIntegrationTests(unittest.TestCase):
    def call(self, method, path, expected, body=None, token=None):
        status, result = request(method, f"/api/{path}", body, token)
        self.assertEqual(status, expected, f"{method} {path}: {result}")
        return result

    def register(self):
        password = secrets.token_urlsafe(24)
        credentials = {"email": f"investments-{uuid4()}@example.com", "password": password}
        self.call("POST", "auth/register", 200, {
            "name": "Investment integration", "confirmPassword": password, **credentials,
        })
        return self.call("POST", "auth/login", 200, credentials)["token"]

    def assert_only_transaction_bonus(self, progress):
        history = progress["history"]
        self.assertIn([item["activity"] for item in history], ([], ["FirstTransaction"]))
        self.assertEqual(5 if history else 0, progress["xp"])

    def test_history_position_idempotency_reversal_and_isolation(self):
        self.call("GET", "investments", 401)
        owner, other = self.register(), self.register()
        asset = self.call("POST", "investments", 201, {
            "name": "Integration asset", "symbol": "TEST", "class": 13, "currency": "BRL",
        }, owner)
        path = f"investments/{asset['id']}"
        movement = {"requestId": str(uuid4()), "kind": 1, "date": "2025-01-01",
                    "quantity": 2, "unitPrice": 100, "fees": 10}

        self.assertEqual([], self.call("GET", "investments", 200, token=other))
        self.call("GET", f"{path}/movements", 404, token=other)
        self.call("POST", f"{path}/movements", 404, movement, other)

        purchase = self.call("POST", f"{path}/movements", 200, movement, owner)
        self.assertEqual(purchase, self.call("POST", f"{path}/movements", 200, movement, owner))
        self.call("POST", f"{path}/movements", 409, {**movement, "quantity": 3}, owner)
        sale = self.call("POST", f"{path}/movements", 200, {
            **movement, "requestId": str(uuid4()), "kind": 3, "date": "2025-01-02",
            "quantity": 1, "unitPrice": 150, "fees": 5,
        }, owner)

        position = self.call("GET", "investments", 200, token=owner)[0]["position"]
        self.assertEqual(1, position["quantity"])
        self.assertEqual(105, position["averageCost"])
        self.assertEqual(40, position["realizedResult"])
        price = {"asOf": "2025-01-02", "unitPrice": 200}
        self.call("POST", f"{path}/manual-prices", 404, price, other)
        self.call("POST", f"{path}/manual-prices", 204, price, owner)
        portfolio = self.call("GET", "investments/portfolio", 200, token=owner)[0]
        self.assertEqual(200, portfolio["currentValue"])
        self.assertEqual(95, portfolio["unrealizedResult"])
        self.assertTrue(portfolio["holdings"][0]["quote"]["stale"])
        self.assertEqual([], self.call("GET", "investments/portfolio/history", 200, token=other))
        self.assertEqual(30, len(self.call("GET", "investments/portfolio/history", 200, token=owner)))

        self.call("POST", f"{path}/movements/{purchase['id']}/reversal", 409, token=owner)
        self.call("POST", f"{path}/movements/{sale['id']}/reversal", 204, token=owner)
        self.call("POST", f"{path}/movements/{purchase['id']}/reversal", 204, token=owner)
        self.call("POST", f"{path}/movements/{purchase['id']}/reversal", 204, token=owner)
        history = self.call("GET", f"{path}/movements", 200, token=owner)
        self.assertEqual(2, len(history))
        self.assertTrue(all(entry["reversedAt"] for entry in history))

    def test_goal_allocation_and_journal_update_experience_once_and_isolate_data(self):
        owner, other = self.register(), self.register()
        account = self.call("POST", "accounts", 201, {
            "name": "Savings", "type": 2, "initialBalance": 0,
        }, owner)
        category = self.call("POST", "categories", 201, {"name": "Income", "type": 1}, owner)
        income = self.call("POST", "transactions", 201, {
            "description": "Savings contribution", "amount": 100, "date": "2025-01-01T12:00:00Z",
            "type": 1, "accountId": account["id"], "categoryId": category["id"],
        }, owner)
        goal = {"name": "Reserva", "description": "", "category": "Reserva", "target": 100, "priority": 2}
        first = self.call("POST", "goals", 201, goal, owner)
        second = self.call("POST", "goals", 201, {**goal, "name": "Viagem"}, owner)
        path = f"goals/{first['id']}/allocations"
        allocation = {"transactionId": income["id"]}
        self.call("POST", path, 404, allocation, other)
        self.call("POST", path, 204, allocation, owner)
        self.call("POST", path, 204, allocation, owner)
        self.call("POST", f"goals/{second['id']}/allocations", 409, allocation, owner)
        goals = {item["id"]: item for item in self.call("GET", "goals", 200, token=owner)}
        self.assertEqual(100, goals[first["id"]]["currentAmount"])
        self.assertEqual("Completed", goals[first["id"]]["status"])
        self.assertEqual(0, goals[second["id"]]["currentAmount"])
        self.assertEqual([], self.call("GET", "goals", 200, token=other))

        reflection = {
            "title": "Planejamento", "text": "Revisei as despesas e registrei o que mudou neste mês.",
            "goalId": first["id"], "assetId": None,
        }
        self.call("POST", "journal", 404, reflection, other)
        entry = self.call("POST", "journal", 201, reflection, owner)
        self.call("PUT", f"journal/{entry['id']}", 404, reflection, other)
        self.call("POST", "journal", 201, reflection, owner)
        self.assertEqual([], self.call("GET", "journal", 200, token=other))

        self.call("POST", "investments", 201, {
            "name": "Existing investment", "symbol": "TEST", "class": 13, "currency": "BRL",
        }, owner)
        progress = self.call("GET", "gamification", 200, token=owner)
        self.assertTrue(progress["missions"])
        self.assertFalse({"cash-flow", "fixed-variable", "goal-basics"} &
                         {mission["id"] for mission in progress["missions"]})
        self.assert_only_transaction_bonus(progress)
        self.assertEqual(4, len(progress["achievements"]))
        badges = {badge["id"]: badge for badge in progress["badges"]}
        self.assertEqual(1, badges["three-goals"]["progress"])
        self.assertIsNone(badges["three-goals"]["unlockedAt"])
        self.assertIsNotNone(badges["goal-finisher"]["unlockedAt"])
        other_progress = self.call("GET", "gamification", 200, token=other)
        self.assertEqual(0, other_progress["xp"])
        self.assertTrue(all(badge["unlockedAt"] is None for badge in other_progress["badges"]))
        self.call("DELETE", f"{path}/{income['id']}", 204, token=owner)
        self.call("POST", f"goals/{second['id']}/allocations", 204, allocation, owner)
        after = self.call("GET", "gamification", 200, token=owner)
        self.assert_only_transaction_bonus(after)
        updated = {badge["id"]: badge for badge in after["badges"]}
        self.assertEqual(2, updated["three-goals"]["progress"])
        self.assertEqual(badges["goal-finisher"]["unlockedAt"], updated["goal-finisher"]["unlockedAt"])

    def test_check_in_and_monthly_comparison_do_not_award_xp(self):
        owner = self.register()
        for _ in range(2):
            self.call("POST", "gamification/check-in", 204, token=owner)
        periods = {"first": "2025-01-01", "second": "2025-02-01"}
        self.call("POST", "gamification/monthly-comparison", 200, periods, owner)
        self.assertEqual(0, self.call("GET", "gamification", 200, token=owner)["xp"])

        account = self.call("POST", "accounts", 201, {"name": "Checking", "type": 1, "initialBalance": 0}, owner)
        category = self.call("POST", "categories", 201, {"name": "Income", "type": 1}, owner)
        for period in periods.values():
            self.call("POST", "transactions", 201, {
                "description": "Income in period", "amount": 100, "date": f"{period}T12:00:00Z",
                "type": 1, "accountId": account["id"], "categoryId": category["id"],
            }, owner)
        comparison = self.call("POST", "gamification/monthly-comparison", 200, periods, owner)
        self.assertEqual([100, 100], [month["totalIncome"] for month in comparison])
        self.call("POST", "gamification/monthly-comparison", 200,
                  {"first": periods["second"], "second": periods["first"]}, owner)
        self.assert_only_transaction_bonus(self.call("GET", "gamification", 200, token=owner))

    def test_daily_missions_on_new_accounts_and_idempotent_completion(self):
        from concurrent.futures import ThreadPoolExecutor

        self.call("GET", "gamification", 401)
        owner, other = self.register(), self.register()
        with ThreadPoolExecutor(max_workers=2) as pool:
            first, second = pool.map(lambda _: self.call("GET", "gamification", 200, token=owner), range(2))
        self.assertEqual(first["missions"], second["missions"])
        self.assertEqual(0, first["xp"])
        self.assertEqual(3, len(first["missions"]))
        self.assertEqual(8, len({badge["track"] for badge in first["badges"]}))
        self.assertTrue({"level-25", "level-50", "market-missions-10", "active-days-3", "all-categories"}
                        <= {badge["id"] for badge in first["badges"]})
        self.assertNotEqual(first["day"], first["resetsAt"][:10])
        self.assertEqual(len(first["missions"]), len({mission["category"] for mission in first["missions"]}))

        quiz = next(mission for mission in first["missions"] if mission["lesson"])
        self.assertNotIn("correctAnswer", quiz)
        self.assertNotIn("correctAnswer", quiz["lesson"])
        self.assertIsNone(quiz["feedback"])
        path = f"gamification/missions/{quiz['id']}/complete"
        self.call("POST", path, 401, {"answer": 0})
        self.call("POST", path, 409, {"answer": 0, "day": "2020-01-01"}, owner)
        self.call("POST", "gamification/missions/unknown/complete", 404, {"answer": 0}, owner)
        self.call("POST", path, 404, {"answer": 0}, other)
        self.call("POST", path, 422, {"answer": -1}, owner)
        self.assertEqual(0, self.call("GET", "gamification", 200, token=owner)["xp"])
        def submit(answer):
            return request("POST", f"/api/{path}", {"answer": answer}, owner)

        for answer in range(len(quiz["lesson"]["choices"])):
            with ThreadPoolExecutor(max_workers=2) as pool:
                attempts = list(pool.map(submit, (answer, answer)))
            statuses = [status for status, _ in attempts]
            if statuses == [200, 200]:
                self.assertCountEqual([True, False], [result["awarded"] for _, result in attempts])
                for _, result in attempts:
                    self.assertEqual(quiz["lesson"]["choices"][answer], result["feedback"]["correctAnswer"])
                    self.assertTrue(result["feedback"]["explanation"])
                self.assertFalse(self.call("POST", path, 200, {"answer": answer}, owner)["awarded"])
                break
            self.assertEqual([422, 422], statuses)
            for _, result in attempts:
                feedback = result["feedback"]
                self.assertIn(feedback["correctAnswer"], quiz["lesson"]["choices"])
                self.assertNotEqual(quiz["lesson"]["choices"][answer], feedback["correctAnswer"])
                self.assertTrue(feedback["explanation"])
        else:
            self.fail("No correct quiz answer was accepted")
        progress = self.call("GET", "gamification", 200, token=owner)
        self.assertEqual(quiz["points"], progress["xp"])
        self.assertEqual([quiz["id"]], [event["activity"] for event in progress["history"]])
        self.assertTrue(next(item for item in progress["missions"] if item["id"] == quiz["id"])["completed"])
        self.assertEqual(0, self.call("GET", "gamification", 200, token=other)["xp"])

        practice = next(mission for mission in first["missions"] if mission["route"] == "/projections")
        self.call("POST", f"gamification/missions/{practice['id']}/complete", 409, {"answer": None}, owner)
        scenario = {"initialAmount": 100, "contribution": 50, "months": 12, "contributionInterval": 1,
                    "target": 500, "conservativeAnnualPercent": 2, "intermediateAnnualPercent": 4,
                    "optimisticAnnualPercent": 6, "annualInflationPercent": 0, "annualFeePercent": 0,
                    "gainsTaxPercent": 0, "compound": True}
        self.call("POST", "projections", 400, {**scenario, "months": 0}, owner)
        self.assertEqual(quiz["points"], self.call("GET", "gamification", 200, token=owner)["xp"])
        for _ in range(2):
            self.call("POST", "projections", 200, scenario, owner)
        progress = self.call("GET", "gamification", 200, token=owner)
        self.assertEqual(quiz["points"] + practice["points"], progress["xp"])
        daily = next(item for item in progress["badges"] if item["id"] == "daily-trio")
        self.assertEqual(2, daily["progress"])
        self.assertIsNone(daily["unlockedAt"])
        last = next(mission for mission in progress["missions"] if not mission["completed"])
        last_path = f"gamification/missions/{last['id']}/complete"
        for candidate in range(len(last["lesson"]["choices"])):
            if request("POST", f"/api/{last_path}", {"answer": candidate}, owner)[0] == 200:
                break
        else:
            self.fail("No answer completed the third mission")
        badge_states = [
            next(item for item in self.call("GET", "gamification", 200, token=owner)["badges"]
                 if item["id"] == "daily-trio") for _ in range(2)
        ]
        self.assertEqual(3, badge_states[0]["progress"])
        self.assertIsNotNone(badge_states[0]["unlockedAt"])
        self.assertIsNotNone(badge_states[0]["earnedAt"])
        self.assertEqual(badge_states[0]["unlockedAt"], badge_states[1]["unlockedAt"])
        expanded = {item["id"]: item for item in self.call("GET", "gamification", 200, token=owner)["badges"]}
        self.assertEqual(1, expanded["full-days-5"]["progress"])
        self.assertEqual(1, expanded["active-days-3"]["progress"])
        self.assertEqual(3, expanded["all-categories"]["progress"])

    def test_market_series_requires_authentication_and_valid_range(self):
        route = "market/series?source=BCB%20SGS&symbol=INEXISTENTE"
        self.call("GET", route, 401)
        owner = self.register()
        self.call("GET", route + "&days=2", 400, token=owner)
        for days in (1, 7, 30, 90, 365):
            series = self.call("GET", route + f"&days={days}", 200, token=owner)
            self.assertEqual([], series["points"])
            self.assertEqual(0, series["observationCount"])
            self.assertIsNone(series["low"])
            self.assertIsNotNone(series["requestedFrom"])
        maximum = self.call("GET", route, 200, token=owner)
        self.assertIsNone(maximum["requestedFrom"])

    def test_comparison_history_is_public_and_favorites_stay_private(self):
        path = "market/comparison-history?source=brapi&symbol=INEXISTENTE"
        self.assertEqual([], self.call("GET", path, 200))
        self.call("GET", "market/comparison-history?source=private&symbol=PETR4", 400)
        self.call("GET", "market/public-quotes", 200)
        self.call("GET", "market/favorites", 401)
        self.call("GET", "investments/portfolio", 401)

    def test_public_market_catalog_validates_pagination(self):
        self.call("GET", "market/catalog", 200)
        owner = self.register()
        self.call("GET", "market/catalog?page=0", 400, token=owner)
        self.call("GET", "market/catalog?size=101", 400, token=owner)
        result = self.call("GET", "market/catalog?source=inexistente&page=2&size=10", 200, token=owner)
        self.assertEqual({"items": [], "total": 0, "page": 2}, result)

    def test_portfolio_history_returns_daily_flows_with_fees_and_isolation(self):
        from datetime import datetime
        from zoneinfo import ZoneInfo

        owner, other = self.register(), self.register()
        asset = self.call("POST", "investments", 201, {
            "name": "Ativo para fluxo", "symbol": "FLUXO", "class": 13, "currency": "BRL",
        }, owner)
        path = f"investments/{asset['id']}/movements"
        date = datetime.now(ZoneInfo("America/Sao_Paulo")).date().isoformat()
        request = {"date": date, "quantity": 2, "unitPrice": 100, "fees": 10}
        self.call("POST", path, 200, {**request, "kind": 1, "requestId": str(uuid4())}, owner)
        self.call("POST", path, 200, {
            **request, "quantity": 1, "unitPrice": 120, "fees": 5, "kind": 3, "requestId": str(uuid4()),
        }, owner)
        self.assertEqual([], self.call("GET", "investments/portfolio/history", 200, token=other))
        points = self.call("GET", "investments/portfolio/history", 200, token=owner)
        day = next(point for point in points if point["date"] == date and point["currency"] == "BRL")
        self.assertEqual(210, day["contributions"])
        self.assertEqual(115, day["redemptions"])
        self.assertEqual(105, day["remainingCost"])
