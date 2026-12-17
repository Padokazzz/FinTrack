import base64
import os
import secrets
import unittest

from test_transfers import request


class NotificationHttpTests(unittest.TestCase):
    def user(self):
        password = secrets.token_urlsafe(24)
        credentials = {"email": f"notify-{secrets.token_hex(8)}@example.test", "password": password}
        self.assertEqual(200, request("POST", "/api/auth/register", {
            "name": "Notification test", "confirmPassword": password, **credentials
        })[0])
        status, result = request("POST", "/api/auth/login", credentials)
        self.assertEqual(200, status)
        return result["token"]

    def test_capabilities_require_authentication_and_hide_configuration(self):
        self.assertEqual(401, request("GET", "/api/notifications/capabilities")[0])
        token = self.user()
        status, result = request("GET", "/api/notifications/capabilities", token=token)
        self.assertEqual(200, status)
        enabled = os.getenv("FINTRACK_TEST_NOTIFICATIONS_ENABLED") == "true"
        self.assertEqual({"notificationsEnabled": enabled, "pushAvailable": enabled}, result)
        route = "/api/notifications/push/subscriptions"
        self.assertEqual(404, request("DELETE", route, {"endpoint": self.endpoint()}, token)[0])

    @unittest.skipUnless(os.getenv("FINTRACK_TEST_NOTIFICATIONS_ENABLED") == "true",
                         "Requires an isolated API with Web Push enabled for its test accounts.")
    def test_device_routes_hide_credentials_and_enforce_ownership(self):
        first, second = self.user(), self.user()
        route = "/api/notifications/push/subscriptions"
        endpoint = self.endpoint()
        public_key = self.encode(bytes([4]) + bytes(64))
        auth = self.encode(secrets.token_bytes(16))
        body = {"endpoint": endpoint, "keys": {"p256dh": public_key, "auth": auth}, "activated": True}
        status, result = request("POST", route, body, first)
        self.assertEqual(200, status)
        self.assertEqual({"id"}, set(result))
        old_id = result["id"]

        status, prefs = request("GET", "/api/notifications/preferences", token=first)
        self.assertEqual(200, status)
        self.assertEqual({"id", "userAgent", "createdAt", "lastSeenAt", "lastSuccessAt"}, set(prefs["devices"][0]))
        self.assertEqual(old_id, prefs["devices"][0]["id"])
        self.assertEqual(204, request("PUT", "/api/notifications/preferences", {
            "pushEnabled": True, "priceEnabled": True,
        }, first)[0])

        self.assertEqual(404, request("DELETE", route, {"endpoint": endpoint}, second)[0])
        self.assertEqual(409, request("POST", route, {**body, "activated": False}, second)[0])
        status, transferred = request("POST", route, body, second)
        self.assertEqual(200, status)
        self.assertNotEqual(old_id, transferred["id"])
        self.assertEqual(404, request("DELETE", route, {"endpoint": endpoint}, first)[0])
        self.assertEqual(204, request("DELETE", route, {"endpoint": endpoint}, second)[0])

    @staticmethod
    def endpoint():
        return f"https://fcm.googleapis.com/synthetic-{secrets.token_hex(12)}"

    @staticmethod
    def encode(value):
        return base64.urlsafe_b64encode(value).rstrip(b"=").decode()
