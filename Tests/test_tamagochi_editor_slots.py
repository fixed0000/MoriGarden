import unittest
from Tests import test_tamagochi_editor_personality as fixtures


class SlotEditorTests(unittest.TestCase):
    setUp_base = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def setUp(self):
        self.setUp_base()
        self.snapshot['canCreate'] = True
        self.snapshot['slots'] = [dict(Index=i, Id=f'resident-{i+1}' if i<3 else None, Name=self.rows[i+1]['parameters']['Name'] if i<3 else 'Empty slot', Egg=False) for i in range(12)]
        self.write();self.editor.update_roster(self.snapshot)

    def empty(self, index=8):
        self.editor.selected=f'empty:{index}'
        self.editor.reload(force=True)

    def test_live_refresh_survives_an_empty_slot_page(self):
        # G.2B live check: the empty-slot page replaced the tabs and the next poll hit a dead diagnostics combobox.
        errors = []
        self.editor.window.report_callback_exception = lambda *exc: errors.append(exc[1])
        self.editor.selected = 'main'; self.editor.reload(force=True)
        self.empty()
        self.editor.decision_text.set('a new decision while the slot page is shown')
        self.editor.refresh_roster()
        for name in [n for n in dir(self.editor) if n.startswith('refresh_') and n != 'refresh_roster']:
            getattr(self.editor, name)()
        self.assertEqual(errors, [])
        self.assertEqual(self.editor.connection_state, 'Connected')

    def test_empty_slot_button_and_exact_request(self):
        self.assertEqual(len(self.editor.list_ids),13)
        self.empty()
        self.assertEqual(self.editor.create_button.cget('text'),'Create Tamagochi')
        self.editor.create_button.invoke()
        self.assertEqual(self.request()['create'],dict(slot=8,kind='tamagochi'))
        self.assertNotIn('patch', self.request())
        self.assertEqual(self.editor.new_menu.entrycget(0,'label'),'New Tamagochi')
        self.assertEqual(self.editor.new_menu.entrycget(1,'label'),'New Egg')

    def test_new_egg_and_creation_ack_selection(self):
        self.empty(6);self.editor.create_tamagochi('egg')
        self.assertEqual(self.request()['create'],dict(slot=6,kind='egg'))
        row=dict(self.rows[1]);row['id']='new-unique';row['parameters']=dict(row['parameters'],Name='Created Tamagochi');self.rows.append(row)
        self.snapshot['slots'][6].update(Id='new-unique',Name='Created Tamagochi',Egg=True)
        self.snapshot.update(lastRequest=self.editor.pending,status='Applied',createdId='new-unique')
        self.write();self.editor.check(0)
        self.assertEqual(self.editor.selected,'new-unique')
        self.assertEqual(self.editor.snapshot['target'],'new-unique')

    def test_stale_occupied_and_full_slots(self):
        self.empty(8);self.snapshot['slots'][8]['Id']='taken';self.write();self.editor.create_tamagochi('tamagochi')
        self.assertFalse((self.directory/'tamagochi-editor-request.json').exists())
        self.assertIn('no longer available',self.editor.status.get())
        self.snapshot['canCreate']=False;self.snapshot['slots'][8]['Id']=None;self.write();self.editor.update_roster(self.snapshot);self.empty(8)
        self.assertTrue(self.editor.create_button.instate(('disabled',)))
