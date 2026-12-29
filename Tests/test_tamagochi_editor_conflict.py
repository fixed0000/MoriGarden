"""G.8: the read-only conflict diagnostics on temporary, generated IPC snapshots."""
import unittest
from Tests import test_tamagochi_editor_personality as fixtures


class ConflictEditorTests(unittest.TestCase):
    setUp = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write

    def publish(self):
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.refresh_conflict()

    def row(self, **extra):
        return dict(dict(Active=True, Cause='TakingItem', Role='Offended', Partner='resident-1', Reply='Retort',
                         Reaction='Stomp', PartnerReaction='Listen', Emotion='Frustrated 0.48', PartnerEmotion='Afraid 0.40', Shared=True, Elapsed=3.25,
                         RelationshipChange=-4, RecoverySeconds=598, LastResult='Settled',
                         LastOccasion='TakingItem with resident-1: upset (chance 41%)'), **extra)

    def test_both_sides_are_shown(self):
        self.rows[0]['navigation'] = dict(conflict=self.row())
        self.rows[1]['navigation'] = dict(conflict=self.row(Role='Offender', Partner='main', Reaction='Listen', RelationshipChange=-2))
        self.publish()
        text = self.editor.conflict_text.get()
        for part in ('Cause: TakingItem', 'Partner: resident-1', 'Role: Offended', 'Reply of the other Pet: Retort', 'Reaction: Stomp',
                     "Partner's reaction: Listen", 'Feeling: Frustrated 0.48', 'Relationship change: -4', 'Recovery (s): 598', 'upset (chance 41%)'):
            self.assertIn(part, text)
        self.editor.selected = 'resident-1'
        self.editor.refresh_conflict()
        self.assertIn('Role: Offender', self.editor.conflict_text.get())
        self.assertIn('Relationship change: -2', self.editor.conflict_text.get())

    def test_missing_snapshot(self):
        self.assertIn('Unavailable', self.editor.conflict_text.get())
        self.rows[0]['navigation'] = dict(state='Idle')
        self.publish()
        self.assertIn('Unavailable', self.editor.conflict_text.get())


if __name__ == '__main__':
    unittest.main()
