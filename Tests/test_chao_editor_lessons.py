"""G.3A: the Chao Editor's Lessons tab against generated temporary IPC snapshots (never personal saves):
learned skills are editable for implemented lessons only, the academy session is read-only."""
import unittest

from Tests import test_chao_editor_personality as fixtures
from chao_editor_catalog import NOT_IMPLEMENTED


def creative(level, performing=False):
    return dict(action="sing", maxLevel=5, performing=performing, accuracy=.2 * level, rhythm=.2 * level, length=.2 * level,
                complexity=.2 * level, confidence=.2 * level, expressiveness=.2 * level, cooldownSeconds=150)


def skills(flute=0, singing=0, performing=False):
    return [
        dict(id="instrument-flute", title="Flute", category="Instrument", maxLevel=1, implemented=True, stage="G.3A",
             oneTime=True, level=flute, creative=None),
        dict(id="singing", title="Singing", category="Singing", maxLevel=5, implemented=True, stage="G.4",
             oneTime=False, level=singing, creative=creative(singing, performing)),
        dict(id="drawing", title="Drawing", category="Drawing", maxLevel=5, implemented=False, stage="later",
             oneTime=False, level=0, creative=None),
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
        self.assertIn("singing", self.editor.skill_variables)  # G.4: singing is editable
        self.assertNotIn("drawing", self.editor.skill_variables)  # planned lessons stay read-only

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

    def test_singing_level_is_editable_up_to_five(self):
        e = self.editor
        e.skill_variables["singing"][0].set("4")
        e.apply()
        self.assertEqual(self.request()["skills"], {"singing": 4})

    def test_singing_above_five_is_refused_locally(self):
        e = self.editor
        e.skill_variables["singing"][0].set("6")
        e.apply()
        self.assertFalse((self.directory / "chao-editor-request.json").exists())
        self.assertIn("between 0 and 5", e.status.get())

    def test_singing_details_and_lesson_progress_are_shown(self):
        e = self.editor
        self.rows[0]["lessons"]["skills"] = skills(singing=3, performing=True)
        self.rows[0]["lessons"]["enrollment"].update(lessonId="singing", lessonTitle="Singing", level=4, progressSeconds=300.0,
                                                     secondsLeft=300.0)
        self.write()
        e.update_roster(self.snapshot)
        e.refresh_lessons()
        text = e.lesson_text.get()
        self.assertIn("Singing: level 3 of 5 · performing now", text)
        self.assertIn("Singing lesson in progress: booked level 4, 50% done", text)
        self.assertIn("Current lesson: Singing", text)


if __name__ == "__main__":
    unittest.main()
