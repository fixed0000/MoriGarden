"""Read-only navigation diagnostics against isolated real Tk editor widgets."""
import unittest
from Tests import test_tamagochi_editor_personality as fixtures


class NavigationEditorTests(unittest.TestCase):
    setUp = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def publish(self):
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.refresh_navigation()

    def test_real_snapshot_only(self):
        self.assertIn('Unavailable', self.editor.navigation_text.get())
        self.rows[0]['navigation'] = dict(owner='Wander', activity='Wander',
                                          wander=dict(target='12.0, 4.0', replans=1, reached=9, safeCancels=2, lastFailure='blocked'),
                                          leisure=dict(active=False, completed=3))
        self.publish()
        text = self.editor.navigation_text.get()
        self.assertIn('Navigation owner: Wander', text)
        self.assertIn('Current target: 12.0, 4.0', text)
        self.assertIn('Reached destinations: 9', text)
        self.assertIn('Last navigation failure: blocked', text)
        self.assertIn('Completed routes: 3', text)

    def test_selected_pet_isolation(self):
        self.rows[0]['navigation'] = dict(owner='Leisure', wander={}, leisure=dict(destination='garden/leisure/route-0'))
        self.rows[1]['navigation'] = dict(owner='Wander', wander=dict(target='1.0, 2.0'), leisure={})
        self.publish()
        self.editor.selected = 'resident-1'
        self.editor.refresh_navigation()
        text = self.editor.navigation_text.get()
        self.assertIn('Navigation owner: Wander', text)
        self.assertNotIn('route-0', text)

    def test_missing_snapshot_unavailable(self):
        self.rows[0]['navigation'] = dict(owner='Wander', wander=dict(target='3.0, 3.0'))
        self.publish()
        self.rows[0]['navigation'] = None
        self.publish()
        self.assertIn('Unavailable', self.editor.navigation_text.get())
        self.assertNotIn('3.0, 3.0', self.editor.navigation_text.get())

    def test_diagnostics_never_in_outgoing_edit(self):
        self.rows[0]['navigation'] = dict(owner='Wander', wander=dict(reached=5))
        self.publish()
        self.editor.personality_vars['Curious'].set('20')
        self.editor.apply(personality_only=True)
        request = self.request()
        self.assertNotIn('navigation', request)
        self.assertNotIn('navigation', request['patch'])


if __name__ == '__main__':
    unittest.main()
