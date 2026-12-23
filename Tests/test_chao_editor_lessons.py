"""G.3A: the Chao Editor's Lessons tab against generated temporary IPC snapshots (never personal saves):
learned skills are editable for implemented lessons only, the academy session is read-only."""
import unittest

from Tests import test_chao_editor_personality as fixtures
from chao_editor_catalog import NOT_IMPLEMENTED


def skills(flute=0):
    return [
        dict(id="instrument-flute", title="Flute", category="Instrument", maxLevel=1, implemented=True, stage="G.3A",
             oneTime=True, level=flute),
        dict(id="singing", title="Singing", category="Singing", maxLevel=5, implemented=False, stage="G.4",
             oneTime=False, level=0),
    ]


class EditorLessonTests(unittest.TestCase):
    setUp_base = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def setUp(self):
        self.setUp_base()
        for index, row in enumerate(self.rows):
            row["lessons"] = dict(skills=skills(), enrollment=None)
        self.rows[0]["lessons"]["enrollment"] = dict(
            lessonId="instrument-flute", lessonTitle="Flute", level=1, seat=2, progressSeconds=150.0, lessonSeconds=600.0,
            secondsLeft=450.0, status="Learning", granted=False, homeArea="garden")
        self.snapshot["academy"] = dict(activeSeconds=150.0, lessonSeconds=600.0, scheduleSeconds=1800.0, seats=4, pupils=1,
                                        currentLesson="instrument-flute", currentTitle="Flute", nextChangeIn=1650.0)
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.reload(force=True)
        self.window.update_idletasks()

    def test_lessons_is_a_working_tab(self):
        self.assertNotIn("Lessons", NOT_IMPLEMENTED)
        self.assertIn("instrument-flute", self.editor.skill_variables)
        self.assertNotIn("singing", self.editor.skill_variables)  # planned lessons stay read-only

    def test_session_is_shown_read_only(self):
        text = self.editor.lesson_text.get()
        self.assertIn("Current lesson: Flute", text)
        self.assertIn("150 / 600 s", text)
        self.assertIn("time left 07:30", text)
        self.assertIn("Learning", text)
        self.assertIn("Garden home: garden", text)
        self.assertIn("next change in 27:30", text)

    def test_skill_level_is_sent_in_the_skills_section(self):
        e = self.editor
        e.skill_variables["instrument-flute"][0].set("1")
        e.apply()
        request = self.request()
        self.assertEqual(request["skills"], {"instrument-flute": 1})
        self.assertEqual(request["patch"], {})
        self.assertNotIn("academy", request)

    def test_out_of_range_skill_is_refused_locally(self):
        e = self.editor
        e.skill_variables["instrument-flute"][0].set("2")
        e.apply()
        self.assertFalse((self.directory / "chao-editor-request.json").exists())
        self.assertIn("between 0 and 1", e.status.get())

    def test_unchanged_skills_send_nothing(self):
        self.editor.apply()
        self.assertFalse((self.directory / "chao-editor-request.json").exists())

    def test_live_refresh_updates_the_session_only(self):
        e = self.editor
        e.skill_variables["instrument-flute"][0].set("1")
        self.rows[0]["lessons"]["enrollment"].update(progressSeconds=600.0, secondsLeft=0.0, status="Completed", granted=True)
        self.rows[0]["lessons"]["skills"] = skills(flute=1)
        self.write()
        e.update_roster(self.snapshot)
        e.refresh_lessons()
        self.assertIn("Completed, waiting at school", e.lesson_text.get())
        self.assertIn("skill granted: yes", e.lesson_text.get())
        self.assertEqual(e.skill_variables["instrument-flute"][0].get(), "1")  # the draft is kept


if __name__ == "__main__":
    unittest.main()
