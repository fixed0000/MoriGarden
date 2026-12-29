import unittest

from Tools.tamagochi_editor import expedition_lines


class ExpeditionLinesTests(unittest.TestCase):
    def test_action_water_discovery_and_counters(self):
        expedition = dict(
            companion=dict(intent='Follow', remaining=4.25, held=False,
                           water=dict(stage='Think', choice='Swim', recoveryOnly=False),
                           counters=dict(ActionsStarted=5, GoalUpdates=12, CancelRequests=2, StaleCancels=1,
                                         results=dict(Interrupted=2, PeriodElapsed=2))),
            discovery=dict(active=dict(item='meadow-flower', phase='Travel', actionId='a-1')),
            team=dict(Ended=False, EndReason='', Order='Follow'))
        lines = expedition_lines(expedition)
        self.assertEqual(lines[0], 'Expedition · intent Follow · remaining 4.2s')
        self.assertIn('Water phase · Think · Swim', lines)
        self.assertIn('Discovery · meadow-flower · Travel · action a-1', lines)
        self.assertIn('Expedition actions · started 5 · goal updates 12 · cancels 2 (stale 1) · results Interrupted 2, PeriodElapsed 2', lines)

    def test_recovery_held_end_and_empty(self):
        expedition = dict(companion=dict(intent='Observe', remaining=0, held=True,
                                         water=dict(stage='Retreat', choice='Wade', recoveryOnly=True)),
                          team=dict(Ended=True, EndReason='Team replaced'))
        lines = expedition_lines(expedition)
        self.assertEqual(lines[0], 'Expedition · intent Observe · remaining 0.0s · held · trip ended (Team replaced)')
        self.assertIn('Water phase · Retreat · Wade · emergency recovery', lines)
        self.assertEqual(expedition_lines({}), [])
        self.assertEqual(expedition_lines(None), [])


if __name__ == '__main__':
    unittest.main()
