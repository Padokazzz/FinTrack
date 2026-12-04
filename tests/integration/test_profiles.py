import base64
import secrets
import unittest
from concurrent.futures import ThreadPoolExecutor
from uuid import uuid4

from test_transfers import request


class ProfileIntegrationTests(unittest.TestCase):
    def call(self, method, route, status, token=None, body=None):
        actual, result = request(method, f"/api/{route}", body, token)
        self.assertEqual(status, actual, f"{method} {route}: {result}")
        return result

    def account(self):
        password = secrets.token_urlsafe(24)
        credentials = {"email": f"profile-{uuid4()}@example.com", "password": password}
        self.call("POST", "auth/register", 200, body={
            **credentials, "name": "Real account name", "confirmPassword": password,
        })
        return self.call("POST", "auth/login", 200, body=credentials)["token"], password

    @staticmethod
    def settings(name, **extra):
        return {"username": name, "displayName": "Apelido de teste", "bio": "Gosto de aprender.",
                **extra}

    def test_opt_in_directory_unique_handles_and_reversible_visibility(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        person = f"profiles/people/{handle}"
        self.call("GET", "profiles/directory", 401)
        self.call("GET", person, 401)
        self.call("GET", "profiles/me", 204, owner)
        self.call("PUT", "profiles/me", 400, owner, self.settings("inválido!"))
        self.call("PUT", "profiles/me", 204, owner, self.settings(handle.upper()))
        self.assertFalse(self.call("GET", "profiles/me", 200, owner)["visible"])
        self.call("PUT", "profiles/me", 409, viewer, self.settings(handle))
        self.assertEqual([], self.call("GET", f"profiles/directory?query={handle}", 200, viewer)["items"])
        self.call("GET", person, 404, viewer)
        self.call("PUT", "profiles/me", 204, owner, self.settings(handle, visible=True))
        self.assertEqual([{"username": handle, "displayName": "Apelido de teste", "avatarStyle": "photo",
                           "tagline": "", "hasContact": False}],
                         self.call("GET", f"profiles/directory?query={handle}", 200, viewer)["items"])
        self.assertEqual([], self.call("GET", f"profiles/directory?query={handle}&after={handle}", 200, viewer)["items"])
        profile = self.call("GET", person, 200, viewer)
        self.assertEqual({"username", "displayName", "bio", "photo", "showsBadges", "badges",
                          "applause", "applauded", "canApplaud", "ownProfile",
                          "avatarStyle", "palette", "cover", "tagline", "interests", "pinnedBadge",
                          "coverPhoto", "pageColor", "accentColor", "highlights", "contactUrl", "progress",
                          "followers", "following", "followed", "canFollow"}, set(profile))
        self.assertEqual("Apelido de teste", profile["displayName"])
        self.call("PUT", "profiles/me", 204, owner, self.settings(handle))
        self.call("GET", person, 404, viewer)

    def test_follow_is_idempotent_and_respects_profile_visibility(self):
        owner, password = self.account()
        viewer, viewer_password = self.account()
        owner_handle, viewer_handle = ("p_" + uuid4().hex[:16] for _ in range(2))
        person = f"profiles/people/{owner_handle}"
        follow = f"{person}/follow"
        directory = f"profiles/directory?following=true&query={owner_handle}"
        self.call("PUT", follow, 401)
        self.call("PUT", "profiles/me", 204, owner, self.settings(owner_handle, visible=True))
        self.call("PUT", follow, 404, viewer)
        self.call("PUT", follow, 404, owner)
        self.call("PUT", "profiles/me", 204, viewer, self.settings(viewer_handle, visible=True))

        with ThreadPoolExecutor(max_workers=2) as pool:
            list(pool.map(lambda _: self.call("PUT", follow, 204, viewer), range(2)))
        profile = self.call("GET", person, 200, viewer)
        self.assertTrue(profile["canFollow"])
        self.assertTrue(profile["followed"])
        self.assertEqual(1, profile["followers"])
        self.assertEqual(0, profile["applause"])
        self.assertEqual(1, self.call("GET", "profiles/me/view", 200, viewer)["profile"]["following"])
        self.assertEqual([owner_handle], [item["username"] for item in self.call("GET", directory, 200, viewer)["items"]])
        self.assertEqual([], self.call("GET", directory, 200, owner)["items"])
        exported = self.call("POST", "auth/privacy/export", 200, viewer, {"password": viewer_password})
        self.assertEqual([owner_handle], [item["username"] for item in exported["following"]])

        self.call("PUT", "profiles/me", 204, owner, self.settings(owner_handle))
        self.call("GET", person, 404, viewer)
        self.call("PUT", follow, 404, viewer)
        self.assertEqual([], self.call("GET", directory, 200, viewer)["items"])
        self.assertEqual(0, self.call("GET", "profiles/me/view", 200, viewer)["profile"]["following"])
        self.call("PUT", "profiles/me", 204, owner, self.settings(owner_handle, visible=True))
        self.assertTrue(self.call("GET", person, 200, viewer)["followed"])

        self.call("PUT", "profiles/me", 204, viewer, self.settings(viewer_handle))
        self.assertEqual(0, self.call("GET", person, 200, owner)["followers"])
        self.assertEqual([], self.call("GET", directory, 200, viewer)["items"])
        self.call("PUT", "profiles/me", 204, viewer, self.settings(viewer_handle, visible=True))
        self.call("DELETE", follow, 204, viewer)
        self.call("DELETE", follow, 204, viewer)
        self.assertEqual(0, self.call("GET", person, 200, viewer)["followers"])
        self.assertEqual([], self.call("GET", directory, 200, viewer)["items"])

        self.call("PUT", follow, 204, viewer)
        self.call("POST", "auth/privacy/delete", 204, owner, {"password": password})
        self.assertEqual(0, self.call("GET", "profiles/me/view", 200, viewer)["profile"]["following"])
        self.call("POST", "auth/privacy/delete", 204, viewer, {"password": viewer_password})

    def test_social_badges_and_applause_have_independent_privacy_controls(self):
        owner, password = self.account()
        viewer, viewer_password = self.account()
        owner_handle, viewer_handle = ("p_" + uuid4().hex[:16] for _ in range(2))
        person = f"profiles/people/{owner_handle}"
        applause = f"{person}/applause"
        settings = self.settings(owner_handle, visible=True, showBadges=False)
        self.call("PUT", "profiles/me", 204, owner, settings)
        account = self.call("POST", "accounts", 201, owner, {"name": "Private account", "type": 1, "initialBalance": 0})
        category = self.call("POST", "categories", 201, owner, {"name": "Private income", "type": 1})
        transaction = self.call("POST", "transactions", 201, owner, {
            "description": "Private movement", "amount": 1234, "date": "2025-01-01T12:00:00Z",
            "type": 1, "accountId": account["id"], "categoryId": category["id"],
        })
        goal = self.call("POST", "goals", 201, owner, {
            "name": "Private target", "description": "", "category": "Reserve", "target": 1234, "priority": 2,
        })
        self.call("POST", f"goals/{goal['id']}/allocations", 204, owner, {"transactionId": transaction["id"]})
        self.call("GET", "gamification", 200, owner)
        self.assertEqual([], self.call("GET", person, 200, viewer)["badges"])
        self.call("PUT", "profiles/me", 204, owner, {**settings, "showBadges": True})
        shared = self.call("GET", person, 200, viewer)
        self.assertIn({"title": "Meta alcançada", "track": "goals"}, shared["badges"])
        earned = self.call("GET", "profiles/me/badges", 200, owner)
        self.assertIn("goal-finisher", {badge["id"] for badge in earned})
        self.assertEqual([], self.call("GET", "profiles/me/badges", 200, viewer))
        self.call("PUT", "profiles/me", 400, viewer, {**self.settings(viewer_handle), "pinnedBadgeId": "goal-finisher"})
        personality = {**settings, "tagline": "Café antes dos gráficos", "interests": ["cafe", "livros"], "pinnedBadgeId": "goal-finisher"}
        self.call("PUT", "profiles/me", 204, owner, {**personality, "showBadges": True})
        customized = self.call("GET", person, 200, viewer)
        self.assertEqual("Café antes dos gráficos", customized["tagline"])
        self.assertEqual(["cafe", "livros"], customized["interests"])
        self.assertEqual({"title": "Meta alcançada", "track": "goals"}, customized["pinnedBadge"])
        self.call("PUT", "profiles/me", 204, owner, {**personality, "showBadges": False})
        self.assertIsNone(self.call("GET", person, 200, viewer)["pinnedBadge"])
        self.call("PUT", "profiles/me", 204, owner, {**personality, "showBadges": True, "pinnedBadgeId": ""})
        self.assertIsNone(self.call("GET", person, 200, viewer)["pinnedBadge"])
        self.call("PUT", "profiles/me", 400, owner, {**settings, "interests": ["cafe", "cafe"]})
        self.call("PUT", "profiles/me", 400, owner, {**settings, "interests": ["interesse-inexistente"]})
        self.assertTrue(all(set(badge) == {"title", "track"} for badge in shared["badges"]))
        self.assertNotIn("1234", str(shared))
        self.assertNotIn("Private target", str(shared))
        self.call("PUT", applause, 404, owner)
        self.call("PUT", applause, 404, viewer)
        self.call("PUT", "profiles/me", 204, viewer, self.settings(viewer_handle, visible=True))
        with ThreadPoolExecutor(max_workers=2) as pool:
            list(pool.map(lambda _: self.call("PUT", applause, 204, viewer), range(2)))
        self.assertEqual(1, self.call("GET", person, 200, owner)["applause"])
        self.assertTrue(self.call("GET", person, 200, viewer)["applauded"])
        exported = self.call("POST", "auth/privacy/export", 200, viewer, {"password": viewer_password})
        self.assertEqual(viewer_handle, exported["socialProfile"]["username"])
        self.assertEqual(owner_handle, exported["sentApplause"][0]["recipient"])
        self.call("PUT", "profiles/me", 204, viewer, self.settings(viewer_handle))
        self.assertEqual(0, self.call("GET", person, 200, owner)["applause"])
        self.call("PUT", applause, 404, viewer)
        self.call("PUT", "profiles/me", 204, viewer, self.settings(viewer_handle, visible=True))
        self.call("DELETE", applause, 204, viewer)
        self.assertEqual(0, self.call("GET", person, 200, owner)["applause"])
        self.call("PUT", applause, 204, viewer)
        self.call("POST", "auth/privacy/delete", 204, owner, {"password": password})
        self.call("GET", person, 404, viewer)

    def test_photo_is_validated_reencoded_and_hidden_with_private_profile(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        self.call("PUT", "profiles/me", 204, owner, self.settings(handle))
        self.call("PUT", "profiles/me/photo", 400, owner, {"pixels": "not pixels"})
        pixels = base64.b64encode(bytes([12, 34, 56, 255]) * 192 * 192).decode()
        self.call("PUT", "profiles/me/photo", 204, owner, {"pixels": pixels})
        photo = self.call("GET", "profiles/me", 200, owner)["photo"]
        self.assertTrue(base64.b64decode(photo).startswith(b"\x89PNG\r\n\x1a\n"))
        person = f"profiles/people/{handle}"
        self.call("GET", person, 404, viewer)
        self.call("PUT", "profiles/me", 204, owner, self.settings(handle, visible=True))
        self.assertEqual(photo, self.call("GET", person, 200, viewer)["photo"])
        self.call("DELETE", "profiles/me/photo", 404, viewer)
        self.call("DELETE", "profiles/me/photo", 204, owner)
        self.assertIsNone(self.call("GET", person, 200, viewer)["photo"])


    def test_appearance_is_preserved_and_a_dormant_photo_is_never_shared(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        person = f"profiles/people/{handle}"
        settings = self.settings(handle, visible=True)
        self.call("PUT", "profiles/me", 400, owner, {**settings, "avatarStyle": "external"})
        self.call("PUT", "profiles/me", 400, owner, {**settings, "cover": "url()"})
        pixels = base64.b64encode(bytes([15, 25, 35, 255]) * 192 * 192).decode()
        self.call("PUT", "profiles/me", 204, owner, {
            **settings, "avatarStyle": "capivara", "palette": "terracota", "cover": "orbita", "photoPixels": pixels,
        })
        stored = self.call("GET", "profiles/me", 200, owner)
        public = self.call("GET", person, 200, viewer)
        self.assertTrue(stored["photo"])
        self.assertIsNone(public["photo"])
        self.assertEqual(("capivara", "terracota", "orbita"), tuple(public[key] for key in ("avatarStyle", "palette", "cover")))
        self.call("PUT", "profiles/me", 204, owner, settings)
        self.assertEqual("capivara", self.call("GET", person, 200, viewer)["avatarStyle"])
        self.call("PUT", "profiles/me", 204, owner, {**settings, "avatarStyle": "photo"})
        self.assertEqual(stored["photo"], self.call("GET", person, 200, viewer)["photo"])
        self.call("PUT", "profiles/me", 204, owner, {**settings, "avatarStyle": "mare", "removePhoto": True})
        self.assertIsNone(self.call("GET", "profiles/me", 200, owner)["photo"])
        self.assertEqual("mare", self.call("GET", person, 200, viewer)["avatarStyle"])


    def test_new_animal_avatars_are_saved_and_visible_in_the_community(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        person = f"profiles/people/{handle}"
        settings = self.settings(handle, visible=True)
        for animal in ("panda", "panda-vermelho", "raposa", "canguru", "arara", "lontra"):
            with self.subTest(animal=animal):
                self.call("PUT", "profiles/me", 204, owner, {**settings, "avatarStyle": animal})
                public = self.call("GET", person, 200, viewer)
                self.assertEqual(animal, public["avatarStyle"])
                self.assertIsNone(public["photo"])


    def test_custom_cover_colors_and_ordered_highlights_respect_profile_visibility(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        person = f"profiles/people/{handle}"
        settings = self.settings(handle)
        highlights = [
            {"title": "Meu vídeo", "url": "https://youtu.be/M7lc1UVf-VE?t=20"},
            {"title": "Galeria", "url": "https://example.com/galeria"},
            {"title": "Outro site", "url": "https://youtube.com.example.com/watch?v=M7lc1UVf-VE"},
        ]
        self.call("PUT", "profiles/me", 400, owner, {**settings, "pageColor": "red"})
        self.call("PUT", "profiles/me", 400, owner, {
            **settings, "highlights": [{"title": "inválido", "url": "javascript:alert(1)"}],
        })
        self.call("PUT", "profiles/me", 400, owner, {
            **settings, "highlights": [highlights[0], {
                "title": "Mesmo vídeo", "url": "https://www.youtube.com/watch?v=M7lc1UVf-VE",
            }],
        })
        self.call("PUT", "profiles/me", 400, owner, {**settings, "coverPixels": "invalid"})
        cover = base64.b64encode(bytes([15, 25, 35, 255]) * 600 * 200).decode()
        avatar = base64.b64encode(bytes([10, 20, 30, 255]) * 192 * 192).decode()
        self.call("PUT", "profiles/me", 204, owner, {
            **settings, "cover": "upload", "coverPixels": cover, "photoPixels": avatar,
            "pageColor": "#224466", "accentColor": "#ffeeaa", "highlights": highlights,
        })
        self.call("GET", person, 404, viewer)
        owned = self.call("GET", "profiles/me", 200, owner)
        self.assertTrue(base64.b64decode(owned["coverPhoto"]).startswith(b"\x89PNG\r\n\x1a\n"))
        self.call("PUT", "profiles/me", 204, owner, {**settings, "visible": True})
        public = self.call("GET", person, 200, viewer)
        self.assertEqual(owned["coverPhoto"], public["coverPhoto"])
        self.assertEqual("#224466", public["pageColor"])
        self.assertEqual("#ffeeaa", public["accentColor"])
        self.assertEqual(["Meu vídeo", "Galeria", "Outro site"], [entry["title"] for entry in public["highlights"]])
        self.assertEqual("https://www.youtube.com/watch?v=M7lc1UVf-VE", public["highlights"][0]["url"])
        self.assertEqual(["M7lc1UVf-VE", None, None], [entry["videoId"] for entry in public["highlights"]])
        self.call("PUT", "profiles/me", 204, owner, {
            **settings, "visible": True, "cover": "mosaico", "highlights": [], "pageColor": "", "accentColor": "",
        })
        public = self.call("GET", person, 200, viewer)
        self.assertEqual("mosaico", public["cover"])
        self.assertIsNone(public["coverPhoto"])
        self.assertIsNone(public["pageColor"])
        self.assertEqual([], public["highlights"])
        self.assertTrue(self.call("GET", "profiles/me", 200, owner)["coverPhoto"])
        self.call("PUT", "profiles/me", 204, owner, {**settings, "removeCoverPhoto": True})
        self.assertIsNone(self.call("GET", "profiles/me", 200, owner)["coverPhoto"])


    def test_contact_is_opt_in_and_directory_never_exposes_the_destination(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        person = f"profiles/people/{handle}"
        settings = self.settings(handle)
        self.call("PUT", "profiles/me", 400, owner, {**settings, "contactUrl": "javascript:alert(1)"})
        self.call("PUT", "profiles/me", 400, owner, {**settings, "contactUrl": "https://someone@example.com/"})
        self.call("PUT", "profiles/me", 204, owner, {
            **settings, "contactUrl": "https://example.com/contato", "avatarStyle": "panda", "tagline": "Oi, comunidade!",
        })
        self.call("GET", person, 404, viewer)
        self.assertEqual([], self.call("GET", f"profiles/directory?query=%40{handle}", 200, viewer)["items"])
        self.call("PUT", "profiles/me", 204, owner, {**settings, "visible": True})
        cards = self.call("GET", f"profiles/directory?query=%40{handle}", 200, viewer)["items"]
        self.assertEqual([{
            "username": handle, "displayName": settings["displayName"], "avatarStyle": "panda",
            "tagline": "Oi, comunidade!", "hasContact": True,
        }], cards)
        self.assertEqual([], self.call("GET", "profiles/directory?query=%40Apelido", 200, viewer)["items"])
        self.assertEqual("https://example.com/contato", self.call("GET", person, 200, viewer)["contactUrl"])
        self.call("PUT", "profiles/me", 204, owner, {**settings, "visible": True, "contactUrl": ""})
        self.assertIsNone(self.call("GET", person, 200, viewer)["contactUrl"])


    def test_owner_view_reuses_community_projection_and_identity_uses_only_the_selected_avatar(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        person = f"profiles/people/{handle}"
        self.call("GET", "profiles/me/identity", 401)
        self.call("GET", "profiles/me/view", 401)
        self.call("GET", "profiles/me/identity", 204, owner)
        self.call("GET", "profiles/me/view", 204, owner)
        settings = self.settings(handle, avatarStyle="canguru", tagline="Café e código")
        pixels = base64.b64encode(bytes([1, 2, 3, 255]) * 192 * 192).decode()
        self.call("PUT", "profiles/me", 204, owner, {**settings, "photoPixels": pixels})
        identity = self.call("GET", "profiles/me/identity", 200, owner)
        self.assertEqual({"displayName": settings["displayName"], "avatarStyle": "canguru", "photo": None}, identity)
        private = self.call("GET", "profiles/me/view", 200, owner)
        self.assertFalse(private["visible"])
        self.assertEqual("Café e código", private["profile"]["tagline"])
        self.call("GET", person, 404, viewer)
        self.call("PUT", "profiles/me", 204, owner, {**settings, "visible": True, "avatarStyle": "photo"})
        visible = self.call("GET", "profiles/me/view", 200, owner)
        self.assertTrue(visible["visible"])
        guest = self.call("GET", person, 200, viewer)
        self.assertTrue(visible["profile"]["ownProfile"])
        self.assertFalse(guest["ownProfile"])
        self.assertIsNone(guest["progress"])
        self.assertEqual({**guest, "ownProfile": True, "progress": {"level": 1, "xp": 0}}, visible["profile"])
        identity = self.call("GET", "profiles/me/identity", 200, owner)
        self.assertTrue(identity["photo"])
        self.assertEqual(guest["photo"], identity["photo"])


    def test_profile_shows_ledger_experience_and_respects_sharing(self):
        owner, _ = self.account()
        viewer, _ = self.account()
        handle = "p_" + uuid4().hex[:16]
        person = f"profiles/people/{handle}"
        settings = self.settings(handle, visible=True)
        self.call("PUT", "profiles/me", 204, owner, settings)
        daily = self.call("GET", "gamification", 200, owner)
        self.assertTrue(any(mission["route"] == "/projections" for mission in daily["missions"]))
        scenario = {"initialAmount": 100, "contribution": 50, "months": 12, "contributionInterval": 1,
                    "target": 1000, "conservativeAnnualPercent": 2, "intermediateAnnualPercent": 4,
                    "optimisticAnnualPercent": 6, "annualInflationPercent": 0, "annualFeePercent": 0,
                    "gainsTaxPercent": 0, "compound": True}
        self.call("POST", "projections", 200, owner, scenario)
        expected = {"xp": 15, "level": 1}
        self.assertEqual(expected, self.call("GET", "profiles/me/view", 200, owner)["profile"]["progress"])
        self.assertEqual(expected, self.call("GET", "profiles/me", 200, owner)["progress"])
        self.assertIsNone(self.call("GET", person, 200, viewer)["progress"])
        self.call("PUT", "profiles/me", 204, owner, {**settings, "showBadges": True})
        self.assertEqual(expected, self.call("GET", person, 200, viewer)["progress"])
