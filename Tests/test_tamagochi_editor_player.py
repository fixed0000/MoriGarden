"""Player Stars section: real Tk widgets against temporary IPC snapshots, never personal saves."""
import json
import time
import unittest

import test_tamagochi_editor_personality as base


class PlayerStarsEditorTests(unittest.TestCase):
    # Same generated four-Tamagochi garden as the personality tests, without their test methods.
    tearDown = base.PersonalityEditorTests.tearDown
    write = base.PersonalityEditorTests.write
    request = base.PersonalityEditorTests.request

    def setUp(self):
        base.PersonalityEditorTests.setUp(self)
        self.snapshot["player"] = dict(stars=250, maxStars=999_999_999)
        self.write()
        self.editor.refresh_roster()
        self.window.update_idletasks()

    def request_path(self):
        return self.directory/"tamagochi-editor-request.json"

    def test_shows_balance_and_sends_only_a_player_request(self):
        e = self.editor
        self.assertEqual(e.stars_balance.get(), "Stars: 250")
        self.assertEqual(e.stars_var.get(), "250")
        self.assertEqual(str(e.stars_button.cget("state")), "normal")
        for value in (0, 1, 100, 10000):
            e.pending = None
            e.stars_var.set(str(value))
            e.set_stars()
            sent = self.request()
            self.assertEqual(set(sent), {"session", "id", "player"})
            self.assertEqual(sent["player"], {"stars": value})
            self.assertEqual(sent["session"], "test-session")
            self.assertEqual(str(e.stars_button.cget("state")), "disabled")

    def test_rejects_bad_input_without_sending(self):
        e = self.editor
        for text in ("-1", "1.5", "abc", "", "1e3", "１２", "1000000000", " 5 x"):
            e.stars_var.set(text)
            e.set_stars()
            self.assertFalse(self.request_path().exists(), text)
            self.assertIsNone(e.pending)
            self.assertIn("whole number", e.status.get())

    def test_no_send_while_disconnected(self):
        e = self.editor
        self.snapshot["heartbeat"] = time.time() * 1000 - 60000
        self.snapshot["pid"] = 999999
        (self.directory/"tamagochi-editor-state.json").write_text(json.dumps(self.snapshot), encoding="utf-8")
        e.refresh_roster()
        self.assertEqual(str(e.stars_button.cget("state")), "disabled")
        self.assertEqual(e.stars_balance.get(), "Stars: —")
        e.stars_var.set("777")
        e.set_stars()
        self.assertFalse(self.request_path().exists())
        # Reconnecting never sends the typed value by itself.
        self.snapshot["pid"] = __import__("os").getpid()
        self.write()
        e.refresh_roster()
        self.assertEqual(str(e.stars_button.cget("state")), "normal")
        self.assertFalse(self.request_path().exists())
        self.assertEqual(e.stars_var.get(), "777")

    def test_typing_survives_refresh_and_balance_follows_the_game(self):
        e = self.editor
        e.stars_var.set("900")
        self.snapshot["player"]["stars"] = 238  # a purchase in the game
        self.write()
        e.refresh_roster()
        self.assertEqual(e.stars_balance.get(), "Stars: 238")
        self.assertEqual(e.stars_var.get(), "900")
        self.assertFalse(self.request_path().exists())

    def test_applied_and_rejected_replies(self):
        e = self.editor
        e.stars_var.set("100")
        e.set_stars()
        sent = self.request()
        self.snapshot.update(lastRequest=sent["id"], status="Applied")
        self.snapshot["player"]["stars"] = 100
        self.write()
        e.check_player(sent["id"], "test-session", 100, 0)
        self.assertIsNone(e.pending)
        self.assertEqual(e.stars_balance.get(), "Stars: 100")
        self.assertEqual(e.status.get(), "Stars set to 100.")
        self.snapshot["player"]["stars"] = 112  # a reward afterwards updates the untouched entry
        self.write()
        e.refresh_roster()
        self.assertEqual(e.stars_var.get(), "112")
        e.stars_var.set("5")
        e.set_stars()
        sent = self.request()
        self.snapshot.update(lastRequest=sent["id"], status="Stars must be between 0 and 999999999.")
        self.write()
        e.check_player(sent["id"], "test-session", 5, 0)
        self.assertIsNone(e.pending)
        self.assertEqual(e.stars_balance.get(), "Stars: 112")
        self.assertIn("between", e.status.get())

    def test_switching_tamagochi_keeps_the_balance(self):
        e = self.editor
        e.list.selection_clear(0, "end")
        e.list.selection_set(2)
        e.select_tamagochi(None)
        e.refresh_roster()
        self.assertEqual(e.stars_balance.get(), "Stars: 250")
        self.assertFalse(self.request_path().exists())


if __name__ == "__main__":
    unittest.main()
