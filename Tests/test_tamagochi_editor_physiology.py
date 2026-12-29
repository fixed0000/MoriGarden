"""U.6: the editor shows the game's shared physiology snapshot read-only (no editor-side formulas)."""
import copy
import importlib.util
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location("physiology_editor_app", Path(__file__).resolve().parents[1]/"Tools/tamagochi_editor.py")
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


def snapshot(**changes):
    value = dict(state="Sleeping", lastAppliedState="Sleeping", context="expedition/windfall-meadow", seconds=12.5, steps=750,
                 duplicateRefusals=0, foreignRefusals=0, contextChanges=1,
                 meters=dict(energy=62.0, fullness=79.5, fun=70.0, joy=49.8, socialNeed=21.0, bond=40, courtshipReadiness=10.1),
                 energyDrain="", energyRecovery="Sleep +5/s (Sleep)",
                 lastStep=dict(seconds=0.0167, energy=0.0833, fullness=-0.0006, fun=0.0, joy=-0.0003, socialNeed=0.0),
                 rest=dict(kind="Sleep", phase="Sleeping", owner="ExpeditionCompanion", place="meadow grass", physiological="Sleeping",
                           totalSleepSeconds=12.5, naturalWakes=2, disturbedWakes=1),
                 carry=dict(phase="None", carrier="", heldSeconds=0, lastSetDown="set down", lastRefusal=""),
                 sleep=dict(context="expedition/windfall-meadow", ready=False, reason="Not tired enough to sleep",
                            place="Requires a safe resting surface of the area", criticalFatigue=False),
                 lastEvent="", lastEventAt=-1)
    value.update(changes)
    return value


class PhysiologyEditorTests(unittest.TestCase):
    def test_lines_show_the_published_state(self):
        text = "\n".join(module.physiology_lines(snapshot()))
        self.assertIn("Physiology · Sleeping · context expedition/windfall-meadow", text)
        self.assertIn("Energy drain · none · recovery · Sleep +5/s (Sleep)", text)
        self.assertIn("Rest · Sleep · Sleeping (Sleeping) · ExpeditionCompanion · meadow grass", text)
        self.assertIn("wakes 2 natural / 1 disturbed", text)
        self.assertIn("Sleep · not available · Not tired enough to sleep", text)
        self.assertIn("Last set-down · set down", text)

    def test_carry_refusals_and_events_are_listed(self):
        text = "\n".join(module.physiology_lines(snapshot(
            state="Held", carry=dict(phase="Held", carrier="Player", heldSeconds=3.5, lastSetDown="", lastRefusal="inside a wall, rock or log"),
            duplicateRefusals=2, foreignRefusals=1, lastEvent="Upset Thrown: Joy 46.0, Bond 39")))
        self.assertIn("Carried · Player · Held · 3.5 s", text)
        self.assertIn("refusal · inside a wall, rock or log", text)
        self.assertIn("Refused updates · duplicate 2 · foreign 1", text)
        self.assertIn("Last physiological event · Upset Thrown", text)

    def test_read_only_and_missing_snapshot(self):
        value = snapshot()
        before = copy.deepcopy(value)
        module.physiology_lines(value)
        self.assertEqual(value, before)
        self.assertEqual(module.physiology_lines(None), [])
        self.assertEqual(module.physiology_lines({}), [])


if __name__ == "__main__":
    unittest.main()
