"""Actual Tk read-only presentation on temporary, generated IPC snapshots."""
import unittest
from Tests import test_tamagochi_editor_personality as fixtures


class CompanionWalkEditorTests(unittest.TestCase):
    setUp = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def publish(self):
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.refresh_companion_walk()

    def test_tag_partner_and_end_reason(self):
        self.rows[0]['companionWalk'] = dict(Tag='Chaser with resident-1, 4.2s, touches 2, Chase')
        self.rows[1]['companionWalk'] = dict(Tag='Runner with main, 9.0s, touches 3, Time up')
        self.publish()
        self.assertIn('Pet tag: Chaser with resident-1', self.editor.walk_text.get())
        self.editor.selected = 'resident-1'
        self.editor.refresh_companion_walk()
        self.assertIn('Runner with main, 9.0s, touches 3, Time up', self.editor.walk_text.get())
        self.assertNotIn('Chaser', self.editor.walk_text.get())

    def test_actual_pair_and_missing_snapshot(self):
        self.assertIn('Unavailable', self.editor.walk_text.get())
        self.rows[0]['companionWalk'] = dict(Active=True, LeaderId='main', CompanionId='resident-1', Target='24, 0, 14', Phase='Walking', Distance=1.25)
        self.publish()
        self.assertIn('CompanionId: resident-1', self.editor.walk_text.get())
        self.assertIn('Distance: 1.25', self.editor.walk_text.get())
        self.rows[0]['companionWalk'] = None
        self.publish()
        self.assertIn('Unavailable', self.editor.walk_text.get())

    def test_pet_isolation_and_request(self):
        self.rows[0]['companionWalk'] = dict(Phase='Walking')
        self.rows[1]['companionWalk'] = dict(Phase='Inactive')
        self.publish()
        self.editor.selected = 'resident-1'
        self.editor.refresh_companion_walk()
        self.assertIn('Phase: Inactive', self.editor.walk_text.get())
        self.editor.selected = 'main'
        self.editor.personality_vars['Curious'].set('12')
        self.editor.apply(personality_only=True)
        self.assertNotIn('companionWalk', self.request())
        self.assertNotIn('companionWalk', self.request()['patch'])


if __name__ == '__main__':
    unittest.main()
