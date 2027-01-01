"""G.9A: the Tamagochi Editor's Evolution tab against generated temporary IPC snapshots (never personal saves):
stage, specialization and Alignment are separate fields, the live progress is shown, and the two cocoons are
started only after a confirmation."""
import unittest

from Tests import test_tamagochi_editor_personality as fixtures
from tamagochi_editor_catalog import PARAMETERS, SPECIALIZATIONS, STAGES


def life(form="Child", specialization="", cocoon="", value=12.5, alignment="Neutral"):
    grown = form in ("Adult", "Chaos")
    return dict(stage="Cocoon" if cocoon else form, ageSeconds=10.0, ageYears=0, adultSeconds=0.0, secondEvolutionProgress=0.0,
                form=form, cocoon=cocoon, cocoonSecondsLeft=4.5 if cocoon else 0.0, evolutionProgress=0.5, specialization=specialization,
                dominantAbility="Fly", development=dict(Swim=10, Fly=220, Run=40, Power=0),
                specializationRule=dict(floor=100, lead=60, share=0.2), alignment=alignment, alignmentValue=value, alignmentThreshold=30.0,
                chaosEditor=dict(Available=form == "Adult" and not cocoon, Reason="x"),
                chaosNatural=dict(Available=False, Reason="The natural conditions are not agreed yet." if grown else "Only an adult can take the Chaos form."))


class EditorEvolutionTests(unittest.TestCase):
    setUp_base = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def setUp(self):
        self.setUp_base()
        self.stage(0, "Child")
        self.stage(1, "Adult", "Fly", value=55.0, alignment="Light")
        self.stage(2, "Adult", "Normal", cocoon="chaos", value=-40.0, alignment="Dark")
        self.stage(3, "Chaos", "Run")
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.reload(force=True)
        self.window.update_idletasks()
        self.asked, self.answer = [], True
        self.editor.confirm = lambda title, text: (self.asked.append(text), self.answer)[1]

    def stage(self, index, form, specialization="", **more):
        row = self.rows[index]
        row["lifeCycle"] = life(form, specialization, **more)
        row["parameters"].update(Stage=form, Specialization=specialization, AlignmentValue=row["lifeCycle"]["alignmentValue"], Form="seed")

    def select(self, index):
        e = self.editor
        e.list.selection_clear(0, "end")
        e.list.selection_set(index)
        e.select_tamagochi(None)

    def buttons(self):
        return [str(b.cget("state")) for b in (self.editor.grow_button, self.editor.chaos_button)]

    def test_catalogue(self):
        self.assertEqual(STAGES, ("Egg", "Child", "Adult", "Chaos"))
        self.assertEqual(SPECIALIZATIONS, ("Normal", "Swim", "Fly", "Run", "Power"))
        self.assertTrue(PARAMETERS["Form"]["readonly"])
        self.assertEqual(PARAMETERS["AlignmentValue"]["range"], (-100, 100))

    def test_progress_and_buttons_follow_the_selected_pet(self):
        e = self.editor
        text = e.evolution_text.get()
        self.assertIn("growing up", text)
        self.assertNotIn("%", text)
        self.assertEqual(float(e.evolution_bar.cget("value")), 50)
        self.assertIn("would choose Fly", text)
        self.assertIn("Fly 220", text)
        self.assertEqual(self.buttons(), ["normal", "disabled"])
        self.select(1)
        self.assertIn("Specialization: Fly", e.evolution_text.get())
        self.assertIn("Alignment: Light (+55.0", e.evolution_text.get())
        self.assertIn("not agreed yet", e.evolution_text.get())
        self.assertEqual(self.buttons(), ["disabled", "normal"])
        self.select(2)
        self.assertIn("Chaos cocoon, 4.5 s left", e.evolution_text.get())
        self.assertEqual(self.buttons(), ["disabled", "disabled"])
        self.select(3)
        self.assertIn("Stage: Chaos · complete", e.evolution_text.get())
        self.assertEqual(self.buttons(), ["disabled", "disabled"])

    def test_the_three_parameters_are_sent_apart(self):
        e = self.editor
        self.select(1)
        e.variables["AlignmentValue"].set("-62.5")
        e.apply()
        self.assertEqual(self.request()["patch"], {"AlignmentValue": -62.5})
        e.pending = None
        e.variables["AlignmentValue"].set("55.0")
        e.variables["Specialization"].set("Power")
        e.apply()
        self.assertEqual(self.request()["patch"], {"Specialization": "Power"})
        e.pending = None
        e.variables["Specialization"].set("Fly")
        e.variables["Stage"].set("Chaos")
        e.variables["Form"].set("stone")
        e.apply()
        self.assertEqual(self.request()["patch"], {"Stage": "Chaos"})

    def test_alignment_out_of_range_is_not_sent(self):
        e = self.editor
        e.variables["AlignmentValue"].set("140")
        e.apply()
        self.assertIsNone(e.pending)
        self.assertIn("between", e.status.get())

    def test_cocoons_are_confirmed_and_sent_alone(self):
        e = self.editor
        self.answer = False
        e.apply_cocoon("grow")
        self.assertIsNone(e.pending)
        self.assertEqual(len(self.asked), 1)
        self.answer = True
        e.apply_cocoon("grow")
        request = self.request()
        self.assertEqual(request["evolution"], {"cocoon": "grow"})
        self.assertNotIn("patch", request)
        e.pending = None
        self.select(1)
        e.apply_cocoon("chaos")
        self.assertEqual(self.request()["evolution"], {"cocoon": "chaos"})
        self.assertEqual(self.request()["target"], "resident-1")

    def test_older_game_without_evolution(self):
        for row in self.rows:
            row["lifeCycle"] = dict(stage="Child", ageSeconds=1.0, ageYears=0, adultSeconds=0.0, secondEvolutionProgress=0.0)
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.refresh_life_cycle()
        self.assertIn("Unavailable", self.editor.evolution_text.get())
        self.assertEqual(self.buttons(), ["disabled", "disabled"])


if __name__ == "__main__":
    unittest.main()
