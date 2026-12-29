"""G.8A: the read-only reconciliation diagnostics on temporary, generated IPC snapshots."""
import unittest
from Tests import test_tamagochi_editor_personality as fixtures


class ReconciliationEditorTests(unittest.TestCase):
    setUp = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write

    def publish(self):
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.refresh_reconciliation()

    def row(self, **extra):
        return dict(dict(Active=False, Phase='Over', Partner='resident-1', Role='Initiator', Reply='Accept', Reaction='', PartnerReaction='',
                         Shared=True, RelationshipChange=3, Lost=4, Result='Made up', SecondsAgo=12.0,
                         LastOccasion='Thought of making up with resident-1: goes over (chance 41%)', Open=[]), **extra)

    def test_result_and_open_conflict(self):
        still = dict(Partner='resident-1', Cause='TakingItem', Mutual=True, Times=2, Lost=6, Attempts=1, MaxAttempts=3, CoolOffSeconds=0,
                     RetrySeconds=180, FadesInSeconds=4200, Desire=0.0, Avoidance=0.31)
        self.rows[0]['navigation'] = dict(reconciliation=self.row())
        self.rows[1]['navigation'] = dict(reconciliation=self.row(Partner='main', Role='Asked', Reply='Refuse', Result='Refused', RelationshipChange=0, Open=[still]))
        self.publish()
        text = self.editor.reconciliation_text.get()
        for part in ('Open conflicts: none', 'Initiator with resident-1', 'Answer: Accept, result: Made up (12 s ago)', 'Relationship change: +3 of 4 lost', 'goes over (chance 41%)'):
            self.assertIn(part, text)
        self.editor.selected = 'resident-1'
        self.editor.refresh_reconciliation()
        text = self.editor.reconciliation_text.get()
        for part in ('Open conflict with resident-1: TakingItem, quarrel, times 2, relationship lost 6', 'Attempts 1 of 3', 'next attempt in 180 s',
                     'fades in 4200 s', 'chance to avoid the partner 31%', 'result: Refused'):
            self.assertIn(part, text)

    def test_attempt_under_way(self):
        self.rows[0]['navigation'] = dict(reconciliation=self.row(Active=True, Phase='Meeting', Reaction='Offer', PartnerReaction='Listen', Result='Under way'))
        self.publish()
        self.assertIn('Attempt under way', self.editor.reconciliation_text.get())
        self.assertIn('Reaction: Offer / partner: Listen', self.editor.reconciliation_text.get())

    def test_missing_snapshot(self):
        self.rows[0]['navigation'] = dict(state='Idle')
        self.publish()
        self.assertIn('Unavailable', self.editor.reconciliation_text.get())


if __name__ == '__main__':
    unittest.main()
