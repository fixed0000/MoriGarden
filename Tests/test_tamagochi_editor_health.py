"""G.3B: the Tamagochi Editor's Health tab against generated temporary IPC snapshots (never personal saves):
the live record is read-only; one change (an illness or Healthy, a duration) is sent only after the
user confirms, only to the selected Tamagochi, only while connected, and validated before sending."""
import unittest

from Tests import test_tamagochi_editor_personality as fixtures
from tamagochi_editor_catalog import NOT_IMPLEMENTED, TABS

CATALOG = dict(
    illnesses=[dict(id=i, title=t, symptom="", treatment="") for i, t in (
        ("cough", "Cough"), ("cold", "Cold"), ("rash", "Rash"), ("runny-nose", "Runny Nose"),
        ("hiccups", "Hiccups"), ("stomach-ache", "Stomach Ache"))],
    minDuration=2400.0, maxDuration=7200.0, editorMinDuration=60.0, editorMaxDuration=14400.0,
    baseChancePer30Minutes=0.01, checkSeconds=300.0, chancePerCheck=0.00167, protectionSeconds=1800.0)


def healthy():
    return dict(illness="none", title="Healthy", symptom="", ill=False, illForSeconds=0.0, durationSeconds=0.0,
                remainingSeconds=0.0, symptomActive=False, symptomShowing=None, nextSymptomIn=0.0, symptomsShown=0,
                activeSeconds=420.0, nextCheckIn=180.0, checks=1, protectedFor=0.0, lastIllness=None,
                lastOutcome="None", lastEndedAgo=-1.0, examinations=0, status="Healthy")


def ill(kind="cold", title="Cold"):
    row = healthy()
    row.update(illness=kind, title=title, symptom="Sneezes and shivers for a moment.", ill=True, illForSeconds=600.0,
               durationSeconds=3000.0, remainingSeconds=2400.0, symptomActive=True, symptomShowing=kind, symptomsShown=4)
    return row


class EditorHealthTests(unittest.TestCase):
    setUp_base = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def setUp(self):
        self.setUp_base()
        for row in self.rows:
            row["health"] = healthy()
        self.rows[0]["health"] = ill()
        self.snapshot["healthCatalog"] = CATALOG
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.reload(force=True)
        self.window.update_idletasks()
        self.asked = []
        self.answer = True
        self.editor.confirm = lambda title, text: (self.asked.append(text), self.answer)[1]

    def test_health_is_a_working_tab(self):
        self.assertIn("Health", TABS)
        self.assertNotIn("Health", NOT_IMPLEMENTED)
        self.assertIsNotNone(self.editor.health_choice)

    def test_live_record_is_shown_read_only(self):
        text = self.editor.health_text.get()
        self.assertIn("Diagnosis: Cold", text)
        self.assertIn("Ill for 10 min 00 s of 50 min 00 s", text)
        self.assertIn("Symptom now: showing (Cold)", text)
        self.assertIn("recovers by itself in 40 min 00 s", text)

    def test_make_healthy_is_confirmed_and_sent_alone(self):
        e = self.editor
        e.health_choice.set("Healthy")
        e.apply_health()
        request = self.request()
        self.assertEqual(request["health"], {"illness": "none"})
        self.assertEqual(request["target"], self.rows[0]["id"])
        self.assertNotIn("patch", request)
        self.assertEqual(len(self.asked), 1)
        self.assertIn("healthy", self.asked[0])

    def test_cancelled_confirmation_sends_nothing(self):
        e = self.editor
        self.answer = False
        e.health_choice.set("Rash")
        e.apply_health()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("cancelled", e.status.get())

    def test_illness_with_duration_is_sent(self):
        e = self.editor
        e.health_choice.set("Hiccups")
        e.health_minutes.set("25")
        e.apply_health()
        self.assertEqual(self.request()["health"], {"illness": "hiccups", "durationSeconds": 1500})

    def test_out_of_range_duration_is_refused_locally(self):
        e = self.editor
        e.health_choice.set("Rash")
        e.health_minutes.set("500")
        e.apply_health()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("1–240 minutes", e.status.get())
        self.assertEqual(self.asked, [])

    def test_unchanged_health_sends_nothing(self):
        self.editor.apply_health()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("No health change", self.editor.status.get())

    def test_live_refresh_follows_a_cure(self):
        e = self.editor
        self.rows[0]["health"] = healthy()
        self.rows[0]["health"].update(lastIllness="cold", lastOutcome="Treated", protectedFor=1700.0, examinations=1)
        self.write()
        e.update_roster(self.snapshot)
        e.refresh_health()
        text = e.health_text.get()
        self.assertIn("Diagnosis: Healthy", text)
        self.assertIn("Last illness: Cold — treated by the doctor", text)
        self.assertIn("protected from a new illness", text)
        self.assertIn("No symptoms.", text)


if __name__ == "__main__":
    unittest.main()
