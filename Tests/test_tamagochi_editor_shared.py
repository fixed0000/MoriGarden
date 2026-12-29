"""U.4.4 shared session lines in Experience -> Decisions (read-only, generated snapshots)."""
import unittest
from Tools.tamagochi_editor import shared_session_lines


def member(tamagochi, role, outcome=None, consented=True, handover=False):
    return dict(TamagochiId=tamagochi, ActionId=f'action-{tamagochi}', Role=role, Handover=handover, Consented=consented,
                Phase='Executing', ExecutionPhase='Fetch', Outcome=outcome, Reason='Declined the ball invitation' if outcome else '',
                PendingInterruption=None, Cleanup='Released' if outcome else 'Not started')


class SharedSessionLinesTests(unittest.TestCase):
    def test_current_session_roles_consent_and_results(self):
        shared = dict(Current=dict(Id='s1', Type='BallPlay', Executor='TamagochiBallGame', Phase='Active', Detail='Fetch', Role='Initiator',
                                   Participants=[member('main', 'Initiator'), member('r1', 'Invited', 'Declined', consented=False)]),
                      Recent=[], Registry=dict(Started=2, Joins=1, Leaves=1, Refused=0, StaleCalls=0, Active=1))
        lines = shared_session_lines(shared, 'main')
        self.assertIn('Shared session · BallPlay · s1 · Active · role Initiator', lines)
        self.assertIn('Participant · r1 · Invited · awaiting consent · Declined · action action-r1', lines)
        self.assertTrue(any(line.startswith('Participant result · r1 · Declined') for line in lines))
        self.assertTrue(any(line.startswith('Sessions · started 2 · joins 1 · leaves 1') for line in lines))

    def test_last_session_and_empty_snapshot(self):
        ended = dict(Id='s0', Type='MusicEnsemble', Outcome='Success', EndReason='Finished prescribed play time',
                     Participants=[member('main', 'Initiator', 'Success', handover=True)])
        lines = shared_session_lines(dict(Current=None, Recent=[ended], Registry=dict(Started=0)), 'main')
        self.assertEqual(lines[0], 'Last shared session · MusicEnsemble · Success · Finished prescribed play time')
        self.assertEqual(shared_session_lines({}, 'main'), [])
        self.assertEqual(shared_session_lines(dict(Recent=[ended]), 'other'), [])


if __name__ == '__main__':
    unittest.main()
