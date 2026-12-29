"""G.10: the DNA tab of the Tamagochi Editor against generated temporary IPC snapshots (never personal saves): both alleles
of every trait, what can show of them, the request that is sent, the look that is asked for, the odds of the children and
the search and change counter of the new window."""
import copy
import unittest

from Tests import test_tamagochi_editor_personality as fixtures
from tamagochi_dna_editor import child_odds, colours_that_can_show, look_key, rank_number, rank_text

COLOURS = ("Normal", "White", "Red", "Blue", "Yellow", "Pink", "Purple", "Cyan", "Orange", "Green", "Brown", "Gray", "Lime Green", "Black")
TITLES = {"Cyan": "Sky Blue", "Gray": "Grey"}
CATALOGUE = dict(colours=[dict(id=c, title=TITLES.get(c, c), paint="#a0b0c0") for c in COLOURS], tones=["Mono-tone", "Two-tone"],
                 looks="tamagochi-editor-looks", lookRevision=2, higherRankShare=.75)


def gene(first, second=None, shown=None):
    second = first if second is None else second
    return dict(first=first, second=second, shown=first if shown is None else shown)


def genes(**more):
    ranks = {name: dict(gene(2), now=2) for name in ("Swim", "Fly", "Run", "Power", "Stamina")}
    ranks.update({name: dict(gene(40), now=40) for name in ("Luck", "Intelligence")})
    return dict(dict(colour=gene("Red", "Blue"), tone=gene("Mono-tone", "Two-tone"), shiny=gene(False), ranks=ranks, raised="", parents=[],
                     look="Red_mono_plain_Child_Normal_Neutral"), **more)


class EditorDnaTests(unittest.TestCase):
    setUp_base = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def setUp(self):
        self.setUp_base()
        self.rows[0]["genome"] = genes()
        self.rows[1]["genome"] = genes(colour=gene("Normal", "Green", "Green"), parents=[dict(id="x", name="Mori", here=True), dict(id="gone", name="", here=False)])
        self.snapshot["dnaCatalogue"] = copy.deepcopy(CATALOGUE)
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.reload(force=True)
        self.window.update_idletasks()

    def set(self, trait, part, value):
        self.editor.dna_vars[trait, part].set(value)

    def shown(self, trait):
        return self.editor.dna_vars[trait, "shown"].get()

    def pills(self, trait):
        return [w.cget("text") for w in self.editor.dna_swatches[trait].winfo_children()]

    def test_rules_match_the_game(self):
        self.assertEqual(colours_that_can_show("Red", "Blue"), ["Red", "Blue"])
        self.assertEqual(colours_that_can_show("Normal", "Blue"), ["Blue"])
        self.assertEqual(colours_that_can_show("Normal", "Normal"), ["Normal"])
        self.assertEqual([rank_text("Run", v) for v in range(6)], list("EDCBAS"))
        self.assertEqual((rank_number("Run", "S"), rank_number("Luck", "255")), (5, 255))
        for name, text in (("Run", "F"), ("Run", ""), ("Luck", "256"), ("Luck", "-1"), ("Luck", "½")):
            with self.assertRaises(ValueError):
                rank_number(name, text)
        self.assertEqual(look_key("Lime Green", True, False, "Adult", "Run", "Dark"), "Lime-Green_two_plain_Adult_Run_Dark")
        self.assertEqual(look_key("Red", False, True, "Child", "Run", "Light"), "Red_mono_shiny_Child_Normal_Light")
        self.assertEqual(look_key("Red", False, True, "Egg", "Normal", "Light"), "Red_mono_shiny_Egg_Normal_Neutral")

    def test_odds_of_children(self):
        red, blue = genes(colour=gene("Red"), tone=gene("Mono-tone"), shiny=gene(True, False, True)), genes(colour=gene("Blue", "Normal"), tone=gene("Two-tone"))
        red["ranks"]["Run"], blue["ranks"]["Run"] = gene(5), gene(0)
        odds = child_odds(red, blue)
        self.assertEqual(dict(odds["colour"]), {"Red": .75, "Blue": .25})      # never a mixture
        self.assertEqual(dict(odds["tone"]), {"Mono-tone": .5, "Two-tone": .5})
        self.assertEqual(odds["shiny"], .5)
        self.assertEqual(dict(odds["ranks"]["Run"]), {5: .75, 0: .25})
        for counter in (odds["colour"], odds["tone"], odds["ranks"]["Run"]):
            self.assertAlmostEqual(sum(counter.values()), 1)

    def test_what_shows_follows_the_alleles(self):
        self.assertEqual(self.pills("colour"), ["Red", "Blue"])
        self.set("colour", "shown", "Blue")
        self.assertIn(("colour", "shown"), self.editor.dna_draft())
        self.set("colour", "second", "Normal")               # Blue is gone: only Red is left to show
        self.assertEqual((self.shown("colour"), self.pills("colour")), ("Red", ["Red"]))
        self.set("shiny", "second", "Shiny")
        self.assertEqual(self.shown("shiny"), "Shiny")        # dominant
        self.set("Run", "second", "A")
        self.assertEqual(self.shown("Run"), "C")              # the inborn rank stays while it is one of the two
        self.set("Run", "first", "S")
        self.assertEqual(self.shown("Run"), "S")              # it is gone: the higher of the two
        self.assertEqual(tuple(self.editor.dna_rank_boxes["Run"].cget("values")), ("S", "A"))
        self.editor.reset_dna()
        self.assertEqual((self.editor.dna_draft(), self.shown("colour")), ({}, "Red"))

    def test_request_carries_only_what_changed(self):
        self.editor.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.set("colour", "first", "Sky Blue")
        self.set("shiny", "first", "Shiny")
        self.set("Luck", "second", "200")
        self.assertEqual(self.editor.changes, 3)
        self.assertIn("3 changes", self.editor.apply_button.cget("text"))
        self.editor.apply()
        request = self.request()
        self.assertEqual(request["target"], "main")
        self.assertEqual(request["genome"], {"colour": gene("Cyan", "Blue"), "shiny": gene(True, False, True), "ranks": {"Luck": gene(40, 200)}})
        self.assertNotIn("parameters", {k: v for k, v in request.items() if v})

    def test_wrong_number_is_refused_before_sending(self):
        self.set("Intelligence", "first", "300")
        self.editor.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("Intelligence", self.editor.status.get())

    def test_quick_paint_and_look(self):
        self.editor.paint_dna("Black")
        self.assertEqual([self.editor.dna_vars["colour", p].get() for p in ("first", "second", "shown")], ["Black"] * 3)
        self.editor.look_stage.set("Chaos")
        self.editor.look_type.set("Fly")
        self.editor.look_mood.set("Dark")
        self.assertEqual(self.editor.dna_look(), "Black_mono_plain_Chaos_Fly_Dark")
        self.editor.show_dna_look()
        self.assertIn("Black_mono_plain_Chaos_Fly_Dark", self.editor.wanted_looks)
        self.assertEqual({("colour", p) for p in ("first", "second", "shown")}, set(self.editor.dna_draft()))   # the look alone changes nothing

    def test_family(self):
        e = self.editor
        self.assertIn("none known", e.dna_family.get())
        e.list.selection_clear(0, "end")
        e.list.selection_set(1)
        e.select_tamagochi(None)
        self.assertIn("Mori and a Pet that has left the garden", e.dna_family.get())
        self.assertIn("Colour:", e.dna_odds.get())

    def test_older_game_without_dna(self):
        for row in self.rows:
            row.pop("genome", None)
        self.snapshot.pop("dnaCatalogue", None)
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.reload(force=True)
        self.assertEqual(self.editor.dna_draft(), {})
        self.assertEqual(self.editor.dna_patch(), {})

    def test_the_layout_settles_at_every_width(self):
        """The two halves of the coat once changed places for ever, because their own width decided it."""
        self.editor.show_tab("DNA")
        for width in range(960, 1500, 60):
            self.window.geometry(f"{width}x760")
            self.window.update()
        page = self.editor.pages["DNA"]
        self.assertLessEqual(page.body.winfo_reqwidth(), page.canvas.winfo_width() + 4)

    def test_search_leads_to_the_field(self):
        self.editor.search_text.set("shiny")
        self.assertEqual(self.editor.search_hits[0][1], "DNA")
        self.editor.search_open()
        self.assertEqual(self.editor.current_tab_name(), "DNA")
        self.editor.search_text.set("nothing like this")
        self.assertEqual(self.editor.search_hits, [])


if __name__ == "__main__":
    unittest.main()
