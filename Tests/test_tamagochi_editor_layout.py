"""G.2B: the redesigned Tamagochi Editor (three panes, grouped tabs, help, catalogue) against generated
temporary IPC snapshots, never personal saves."""
import time
import tkinter as tk
import unittest

from Tests import test_tamagochi_editor_personality as fixtures
from tamagochi_editor_catalog import PARAMETERS, TABS, NOT_IMPLEMENTED, inventory, describe


class EditorLayoutTests(unittest.TestCase):
    setUp_base = fixtures.PersonalityEditorTests.setUp
    tearDown = fixtures.PersonalityEditorTests.tearDown
    write = fixtures.PersonalityEditorTests.write
    request = fixtures.PersonalityEditorTests.request

    def setUp(self):
        self.setUp_base()
        colors = ("White", "Pink", "Black", "Yellow")
        stages = ("Adult", "Child", "Adult", "Egg")
        for index, row in enumerate(self.rows):
            row["parameters"].update(CourtshipReadiness=40.0 + index, CourtshipBlooming=index == 1, BloomRemaining=0.0,
                                     GardenSleepAvailability="Not probed", Form="seed", Bond=10, BagFruit=2)
            row["summary"] = dict(name=row["parameters"]["Name"], color=colors[index], stage=stages[index],
                                  location="mori-garden", parents=["main", "resident-2"] if index == 3 else [],
                                  children=["resident-3"] if index == 0 else [])
            row["lifeCycle"] = dict(stage=stages[index], ageSeconds=10.0, ageYears=0, adultSeconds=0.0, secondEvolutionProgress=0.0)
            row["courtship"] = dict(phase="Blooming" if index == 1 else "Accumulating", readiness=40.0 + index,
                                    blooming=index == 1, secondsLeft=123.0 if index == 1 else 0.0, secondsToReady=4000.0,
                                    bloomSeconds=300.0, decayPerSecond=100 / 300, accumulationPerSecond=1 / 72)
            row["navigation"] = dict(courtship=dict(phase="Waiting for partner" if index == 1 else "Accumulating",
                                                    flowers=index == 1, paired=False, started=3, resumed=1, expired=1,
                                                    pairs=1, cancelledPairs=0, eggs=1, lastEvent="bloom began"))
        self.write()
        self.editor.update_roster(self.snapshot)
        self.editor.reload(force=True)
        self.window.update_idletasks()

    def select(self, index):
        e = self.editor
        e.list.selection_clear(0, "end")
        e.list.selection_set(index)
        e.select_tamagochi(None)

    def test_roster_shows_name_color_stage_location_and_selection(self):
        tree = self.editor.list.tree
        rows = [tree.item(item, "values") for item in tree.get_children()]
        self.assertEqual(rows[1], ("White Tamagochi", "Pink", "Child", "mori-garden"))
        self.assertEqual(len(rows), 4)
        self.select(2)
        self.assertEqual(self.editor.selected, "resident-2")
        self.assertEqual(self.editor.list.curselection(), (2,))
        self.assertIn("Black Tamagochi", self.editor.subject.get())

    def test_tab_order_and_every_parameter_has_one_control(self):
        e = self.editor
        titles = [e.tabs.tab(t, "text") for t in e.tabs.tabs()]
        self.assertEqual(titles, list(TABS))
        self.assertEqual(set(e.variables), set(self.rows[0]["parameters"]))
        for name in ("CourtshipReadiness", "Bond", "BagFruit", "Form"):
            self.assertIn(name, e.variables)

    def test_read_only_fields_are_never_sent(self):
        e = self.editor
        e.variables["CourtshipBlooming"].set(True)
        e.variables["GardenSleepAvailability"].set("edited")
        e.variables["Joy"].set("61")
        e.apply()
        self.assertEqual(self.request()["patch"], {"Joy": 61.0})

    def test_slider_and_field_stay_in_sync_and_range_is_validated(self):
        e = self.editor
        e.variables["CourtshipReadiness"].set("100")
        e.apply()
        self.assertEqual(self.request()["patch"], {"CourtshipReadiness": 100.0})
        e.pending = None
        (self.directory / "tamagochi-editor-request.json").unlink()
        e.variables["CourtshipReadiness"].set("140")
        e.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertIn("between 0 and 100", e.status.get())

    def test_slider_moves_the_field(self):
        e = self.editor
        page = e.sections[("Reproduction", "Courtship readiness")].body
        scales = [w for w in page.winfo_children()[0:] for w in [w, *w.winfo_children()] if w.winfo_class() == "TScale"]
        self.assertTrue(scales)
        scales[0].set(73.4)
        self.window.update()
        self.assertIn(e.variables["CourtshipReadiness"].get(), ("73.4", "73"))

    def test_stats_points_slider_changes_only_points(self):
        e = self.editor
        fields = e.stat_variables["Run"]
        before = {key: var.get() for key, var in fields.items()}
        fields["Points"].set("50")
        self.assertEqual(fields["Level"].get(), before["Level"])
        self.assertEqual(fields["Grade"].get(), before["Grade"])
        scales = [w for w in e.sections[("Stats", "Statistics")].body.winfo_children() if w.winfo_class() == "TScale"]
        self.assertEqual(len(scales), len(e.stat_variables))

    def test_switching_tamagochi_discards_unsent_edits(self):
        e = self.editor
        e.variables["Joy"].set("5")
        self.select(1)
        self.assertEqual(e.selected, "resident-1")
        self.assertEqual(e.variables["Joy"].get(), str(self.rows[1]["parameters"]["Joy"]))
        self.assertIn("discarded", e.status.get())
        self.select(0)
        self.assertEqual(e.variables["Joy"].get(), str(self.rows[0]["parameters"]["Joy"]))

    def test_game_updates_do_not_overwrite_a_field_being_edited(self):
        e = self.editor
        e.variables["Joy"].set("12")
        self.rows[0]["parameters"]["Joy"] = 99.0
        self.write()
        e.refresh_roster()
        self.assertEqual(e.variables["Joy"].get(), "12")

    def test_disconnected_game_blocks_apply(self):
        e = self.editor
        self.snapshot["heartbeat"] = time.time() * 1000 - 60_000
        self.snapshot["pid"] = 1
        self.write_stale()
        e.variables["Joy"].set("33")
        e.apply()
        self.assertFalse((self.directory / "tamagochi-editor-request.json").exists())
        self.assertTrue(e.apply_button.instate(("disabled",)))

    def write_stale(self):
        import json
        (self.directory / "tamagochi-editor-state.json").write_text(json.dumps(self.snapshot), encoding="utf-8")

    def test_reproduction_tab_shows_the_lifecycle(self):
        e = self.editor
        self.select(1)
        text = e.reproduction_text.get()
        self.assertIn("Waiting for partner", text)
        self.assertIn("Period left: 123 s", text)
        self.assertIn("Flowers shown: yes", text)
        self.select(3)
        self.assertIn("Parents: Mori, Black Tamagochi", e.family_text.get())

    def test_not_implemented_sections_have_no_editors(self):
        e = self.editor
        for tab, (title, _text) in NOT_IMPLEMENTED.items():
            section = e.sections[(tab, title + " — Not implemented")]
            kinds = {w.winfo_class() for w in section.body.winfo_children()}
            self.assertFalse(kinds & {"TEntry", "TScale", "TCombobox", "TCheckbutton", "TSpinbox"}, tab)

    def test_help_panel_describes_the_focused_field(self):
        e = self.editor
        e.show_help("CourtshipReadiness")
        text = e.help_text.get("1.0", "end")
        self.assertIn("Range: 0 – 100", text)
        self.assertIn("300 s", text)
        self.assertIn("Editable: yes", text)
        e.show_help("CourtshipBlooming")
        self.assertIn("read-only", e.help_text.get("1.0", "end"))

    def test_three_panes_fit_the_minimum_window(self):
        self.window.deiconify()
        self.window.geometry("710x540")
        self.window.update()
        e = self.editor
        for widget in (e.list.tree, e.tabs, e.help_text):
            self.assertTrue(widget.winfo_ismapped())
            self.assertGreater(widget.winfo_width(), 100)
            self.assertLessEqual(widget.winfo_rootx() + widget.winfo_width(), self.window.winfo_rootx() + self.window.winfo_width())
        self.assertLessEqual(e.list.tree.winfo_rootx() + e.list.tree.winfo_width(), e.tabs.winfo_rootx())
        self.assertLessEqual(e.tabs.winfo_rootx() + e.tabs.winfo_width(), e.help_text.winfo_rootx())

    def test_every_tab_button_is_visible_at_any_width(self):
        # The live screenshot cut "Lessons" off: rows of the tab bar shared grid column widths.
        self.window.deiconify()
        e = self.editor
        for geometry in ("1240x760", "960x640", "710x540"):
            self.window.geometry(geometry)
            self.window.update()
            right = e.tab_bar.winfo_rootx() + e.tab_bar.winfo_width()
            bottom = e.tabs.winfo_rooty()
            for button in e.tab_buttons:
                self.assertTrue(button.winfo_ismapped(), geometry)
                self.assertLessEqual(button.winfo_rootx() + button.winfo_width(), right, (geometry, button.cget("text")))
                self.assertLessEqual(button.winfo_rooty() + button.winfo_height(), bottom, (geometry, button.cget("text")))

    def test_statistics_fields_keep_their_size(self):
        # The live screenshot squeezed the Grade column until its value disappeared.
        self.window.deiconify()
        e = self.editor
        e.show_tab("Stats")
        for geometry in ("1240x760", "710x540"):
            self.window.geometry(geometry)
            self.window.update()
            fields = []
            stack = [e.pages["Stats"]] if hasattr(e, "pages") and "Stats" in e.pages else [e.tabs]
            while stack:
                widget = stack.pop()
                stack.extend(widget.winfo_children())
                if widget.winfo_class() in ("TCombobox", "TSpinbox"):
                    fields.append(widget)
            self.assertGreaterEqual(len(fields), 28)
            for field in fields:
                self.assertGreaterEqual(field.winfo_width(), field.winfo_reqwidth() - 2, geometry)

    def test_read_only_values_follow_the_game_live(self):
        e = self.editor
        self.select(0)
        self.assertIn("False", e.readonly_labels["CourtshipBlooming"].cget("text"))
        self.rows[0]["parameters"]["CourtshipBlooming"] = True
        self.write()
        e.refresh_roster()
        self.assertIn("True", e.readonly_labels["CourtshipBlooming"].cget("text"))

    def test_catalogue_is_consistent(self):
        for name, row in PARAMETERS.items():
            self.assertIn(row["tab"], TABS, name)
            self.assertIn(row["kind"], ("text", "int", "float", "bool", "choice"), name)
            if row["kind"] == "choice":
                self.assertTrue(row["choices"], name)
            self.assertTrue(describe(name).startswith(row["label"]))
        self.assertGreaterEqual(len(inventory()), len(PARAMETERS) + 8)


if __name__ == "__main__":
    unittest.main()
