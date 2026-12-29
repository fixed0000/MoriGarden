"""The relationships of a Pet with each playable character in the Tamagochi Editor (generated snapshots only)."""
import unittest

from Tests import test_tamagochi_editor_personality as fixtures


def person(ident, title, **values):
    row = dict(id=ident, title=title, active=ident == "hero", known=True, attitude="Friend", bond=30, affection=12.5, trust=8.0,
               familiarity=40.0, good=31, bad=2, answersCall=True, memories=[])
    row.update(values)
    return row


class PeopleTests(unittest.TestCase):
    setUp_base = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def setUp(self):
        self.setUp_base()
        for row in self.rows:
            row["characters"] = [person("hero", "Hero"), person("heroine", "Heroine", attitude="Wary", bond=3, affection=-31.25, trust=-44.0, good=1, bad=20,
                                 answersCall=False, memories=[dict(description="Had an upsetting moment with the heroine.", area="garden", valence=-.6, occurrences=3, ageSeconds=5)])]
            row["sharedMemories"] = [dict(description="Enjoyed spending time with you.", area="garden", valence=.6, occurrences=1, ageSeconds=9)]
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.reload(force=True)

    def test_each_character_has_its_own_values(self):
        people = self.editor.people_variables
        self.assertEqual(set(people), {"hero", "heroine"})
        self.assertEqual((people["hero"]["bond"].get(), people["heroine"]["bond"].get()), ("30", "3"))
        self.assertEqual((people["hero"]["affection"].get(), people["heroine"]["trust"].get()), ("12.5", "-44"))

    def test_only_the_changed_character_is_sent(self):
        people = self.editor.people_variables
        people["heroine"]["trust"].set("15.5")
        people["heroine"]["bond"].set("40")
        self.editor.mark_changes()
        self.assertEqual(self.editor.changes, 2)
        self.editor.apply()
        self.assertEqual(self.request()["characters"], {"heroine": {"bond": 40, "trust": 15.5}})
        self.assertEqual(self.request()["patch"], {})

    def test_both_in_one_request(self):
        self.editor.people_variables["hero"]["affection"].set("-60")
        self.editor.people_variables["heroine"]["affection"].set("60")
        self.editor.apply()
        self.assertEqual(self.request()["characters"], {"hero": {"affection": -60.0}, "heroine": {"affection": 60.0}})

    def test_wrong_values_are_refused_here(self):
        for key, text in (("trust", "101"), ("bond", "-1"), ("bond", "2.5"), ("affection", "much"), ("familiarity", "-3")):
            self.editor.people_variables["hero"][key].set(text)
            self.editor.apply()
            self.assertIn("Could not send changes", self.editor.status.get())
            self.assertIsNone(self.editor.pending)
            self.editor.reload(force=True)

    def test_nothing_changed_sends_nothing(self):
        self.editor.apply()
        self.assertEqual(self.editor.status.get(), "No changes to apply.")

    def test_a_snapshot_of_an_older_game_still_opens(self):
        for row in self.rows:
            row.pop("characters")
            row.pop("sharedMemories")
        self.write()
        self.editor.reload(force=True)
        self.assertEqual(self.editor.people_draft(), {})


if __name__ == "__main__":
    unittest.main()
