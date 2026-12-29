"""G.3A: the Tamagochi Editor's Lessons tab against generated temporary IPC snapshots (never personal saves):
learned skills are editable for implemented lessons only, the academy session is read-only."""
import struct
import unittest
import zlib

from Tests import test_tamagochi_editor_personality as fixtures
from tamagochi_editor_catalog import NOT_IMPLEMENTED


def creative(level, performing=False):
    return dict(action="sing", maxLevel=5, performing=performing, accuracy=.2 * level, rhythm=.2 * level, length=.2 * level,
                complexity=.2 * level, confidence=.2 * level, expressiveness=.2 * level, cooldownSeconds=150)


def png(path, width=8, height=6):
    """A tiny valid PNG like the game's preview cache writes."""
    raw = b"".join(b"\x00" + b"\xff\xee\xdd\xff" * width for _ in range(height))
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xffffffff)
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))
    return str(path)


def drawing_creative(level, album=(), active=None):
    data = creative(level, active is not None)
    data["action"] = "draw"
    data["drawing"] = dict(description=["Has not learned to draw yet.", "Scribbles: circles, lines and blobs of colour.",
                                        "Recognisable things with funny proportions.", "Confident simple pictures.",
                                        "Pictures with details and careful colours.",
                                        "Whole little scenes, still a child's drawing."][level],
                           count=len(album), capacity=120, active=active, album=list(album))
    return data


def dance_creative(level, active=None):
    data = creative(level, active is not None)
    data["action"] = "dance"
    data["dance"] = dict(description=["Cannot dance yet.", "Sways, pats its paws and tries a step or two, with shy pauses.",
                                      "Joins a few steps together, a little steadier.", "Dances a whole simple phrase.",
                                      "Confident combinations with flowing changes and a bow.",
                                      "A little performance of several phrases."][level],
                         favourite="Pebble Path", active=active)
    return data


def skills(flute=0, singing=0, performing=False, drawing=0, album=(), active=None, dancing=0, dance=None):
    return [
        dict(id="instrument-flute", title="Flute", category="Instrument", maxLevel=1, implemented=True, stage="G.3A",
             oneTime=True, level=flute, creative=None),
        dict(id="singing", title="Singing", category="Singing", maxLevel=5, implemented=True, stage="G.4",
             oneTime=False, level=singing, creative=creative(singing, performing)),
        dict(id="drawing", title="Drawing", category="Drawing", maxLevel=5, implemented=True, stage="G.5",
             oneTime=False, level=drawing, creative=drawing_creative(drawing, album, active)),
        dict(id="dancing", title="Dancing", category="Dancing", maxLevel=5, implemented=True, stage="G.6",
             oneTime=False, level=dancing, creative=dance_creative(dancing, dance)),
        dict(id="instrument-drums", title="Drums", category="Instrument", maxLevel=1, implemented=False, stage="later",
             oneTime=True, level=0, creative=None),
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
        self.assertIn("drawing", self.editor.skill_variables)  # G.5: drawing is editable
        self.assertIn("dancing", self.editor.skill_variables)  # G.6: dancing is editable
        self.assertNotIn("instrument-drums", self.editor.skill_variables)  # planned lessons stay read-only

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
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("between 0 and 1", e.status.get())

    def test_unchanged_skills_send_nothing(self):
        self.editor.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())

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
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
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

    def test_drawing_level_is_editable_up_to_five(self):
        e = self.editor
        e.skill_variables["drawing"][0].set("5")
        e.apply()
        self.assertEqual(self.request()["skills"], {"drawing": 5})

    def test_drawing_above_five_is_refused_locally(self):
        e = self.editor
        e.skill_variables["drawing"][0].set("6")
        e.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("between 0 and 5", e.status.get())

    def test_drawing_details_active_drawing_and_lesson_are_shown(self):
        e = self.editor
        active = dict(title="A Flower", theme="flower", phase="Draw", progress=.4, level=3)
        self.rows[0]["lessons"]["skills"] = skills(drawing=3, active=active)
        self.rows[0]["lessons"]["enrollment"].update(lessonId="drawing", lessonTitle="Drawing", level=4, progressSeconds=150.0,
                                                     secondsLeft=450.0)
        self.write()
        e.update_roster(self.snapshot)
        e.refresh_lessons()
        text = e.lesson_text.get()
        self.assertIn("Drawing: level 3 of 5 · performing now", text)
        self.assertIn("Mastery: Confident simple pictures.", text)
        self.assertIn("Drawing now: A Flower (level 3) · Draw · 40% drawn", text)
        self.assertIn("Finished drawings: 0", text)
        self.assertIn("Drawing lesson in progress: booked level 4, 25% done", text)

    def dance_request(self, level):
        e = self.editor
        self.rows[0]["lessons"]["skills"] = skills(dancing=2)
        self.write()
        e.update_roster(self.snapshot)
        e.reload(force=True)
        e.skill_variables["dancing"][0].set(level)
        e.apply()
        request = self.request()
        self.assertEqual(request["skills"], {"dancing": int(level)})
        self.assertEqual(request["target"], self.rows[0]["id"])  # the selected Pet, no other

    def test_dancing_level_is_a_partial_request(self):
        self.dance_request("5")

    def test_dancing_can_be_set_to_zero(self):
        self.dance_request("0")

    def test_dancing_above_five_is_refused_locally(self):
        e = self.editor
        e.skill_variables["dancing"][0].set("6")
        e.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("between 0 and 5", e.status.get())

    def test_dancing_details_active_dance_and_lesson_are_shown(self):
        e = self.editor
        active = dict(title="Pebble Path", phase="Dance", progress=.5, level=3, sitting=True, watchers=1)
        self.rows[0]["lessons"]["skills"] = skills(dancing=3, dance=active)
        self.rows[0]["lessons"]["enrollment"].update(lessonId="dancing", lessonTitle="Dancing", level=4, progressSeconds=150.0,
                                                     secondsLeft=450.0)
        self.write()
        e.update_roster(self.snapshot)
        e.refresh_lessons()
        text = e.lesson_text.get()
        self.assertIn("Dancing: level 3 of 5 · performing now", text)
        self.assertIn("Mastery: Dances a whole simple phrase.", text)
        self.assertIn("accuracy 60% · rhythm 60% · length 60% · complexity 60% · confidence 60% · expressiveness 60%", text)
        self.assertIn("Favourite dance: Pebble Path", text)
        self.assertIn("Dancing now: Pebble Path (level 3) · Dance · 50% · sitting · watching 1", text)
        self.assertIn("Dancing lesson in progress: booked level 4, 25% done", text)

    def test_dancing_is_not_written_while_disconnected(self):
        e = self.editor
        e.skill_variables["dancing"][0].set("4")
        (self.directory / "tamagochi-editor-state.json").unlink()
        e.reload(force=True)
        e.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())

    def test_album_lists_drawings_and_shows_the_picture(self):
        e = self.editor
        album = [dict(id="d-2", title="Me and Pip", theme="friends", themeTitle="Friends", level=5, author="Mori",
                      createdAt=3725.0, seed=7, version=1, memory="Played tag with Pip.", preview=png(self.directory / "d-2.png")),
                 dict(id="d-1", title="A Tree", theme="tree", themeTitle="Trees", level=2, author="Mori",
                      createdAt=60.0, seed=3, version=1, memory="", preview=str(self.directory / "missing.png"))]
        self.rows[0]["lessons"]["skills"] = skills(drawing=5, album=album)
        self.write()
        e.update_roster(self.snapshot)
        e.refresh_lessons()
        self.window.update_idletasks()
        self.assertEqual(e.album_list.size(), 2)
        self.assertEqual(e.album_list.get(0), "Me and Pip · level 5")
        self.assertIn("Finished drawings kept: 2 of 120", e.album_summary.get())
        details = e.album_details.get()
        self.assertIn("Me and Pip by Mori", details)
        self.assertIn("Theme: Friends · drawing level 5", details)
        self.assertIn("garden time 01:02:05", details)
        self.assertIn("Remembering: Played tag with Pip.", details)
        self.assertIsNotNone(e.album_image)
        e.album_list.selection_clear(0, "end")
        e.album_list.selection_set(1)
        e.show_album_drawing()
        self.assertIsNone(e.album_image)  # a missing preview never breaks the view
        self.assertIn("A Tree by Mori", e.album_details.get())
        # Viewing is read-only: nothing is sent to the game.
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())

    def test_empty_album_says_so(self):
        e = self.editor
        self.rows[0]["lessons"]["skills"] = skills(drawing=1)
        self.write()
        e.update_roster(self.snapshot)
        e.refresh_lessons()
        self.assertIn("nothing drawn yet", e.album_summary.get())
        self.assertEqual(e.album_list.size(), 0)


if __name__ == "__main__":
    unittest.main()
