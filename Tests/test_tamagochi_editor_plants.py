"""Plant editing uses the live profile protocol and stable garden plant identity."""
import unittest
import test_tamagochi_editor_personality as base


class EditorPlantsTests(unittest.TestCase):
    tearDown = base.PersonalityEditorTests.tearDown
    write = base.PersonalityEditorTests.write
    request = base.PersonalityEditorTests.request

    def setUp(self):
        base.PersonalityEditorTests.setUp(self)
        self.snapshot["plants"] = [
            dict(id="flower-1", title="Tide Bell", area="marble-isle", growth=.25, moisture=.51, stage="Leaves"),
            dict(id="tree-1", title="Garden Fruit", area="garden", growth=.80, moisture=.31, stage="Adult tree"),
        ]
        self.write()
        self.editor.refresh_roster()

    def test_stable_selection_and_patch(self):
        e = self.editor
        e.plant_choice.current(1)
        e.select_plant()
        e.plant_fields[0].set("60")
        e.plant_fields[1].set("100")
        self.snapshot["plants"].reverse()
        self.write()
        e.refresh_roster()
        self.assertEqual(e.plant_at()["id"], "flower-1")
        self.assertEqual(e.plant_fields[0].get(), "60")
        e.set_plant()
        sent = self.request()
        self.assertEqual(set(sent), {"session", "id", "plant"})
        self.assertEqual(sent["plant"], dict(id="flower-1", growth=.6, moisture=1))
        self.snapshot.update(lastRequest=sent["id"], status="Applied")
        next(row for row in self.snapshot["plants"] if row["id"] == "flower-1")["growth"] = .6
        self.write()
        e.check_plant(sent["id"], "test-session", 0)
        self.assertIsNone(e.pending)
        self.assertEqual(e.plant_fields[0].get(), "60.0")

    def test_bad_percentage_never_sends(self):
        e = self.editor
        for text in ("-1", "inf", "NaN", "100.1"):
            e.plant_fields[0].set(text)
            e.set_plant()
            self.assertFalse((self.directory/"tamagochi-editor-request.json").exists())
            self.assertIsNone(e.pending)
