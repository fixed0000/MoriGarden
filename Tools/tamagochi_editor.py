import json
import os
import time
import tkinter as tk
from pathlib import Path
from tkinter import messagebox, ttk
from uuid import uuid4
import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from tamagochi_personality_editor import PersonalityEditorMixin, LEGACY, TRAITS
from tamagochi_learned_editor import LearnedEditorMixin
from tamagochi_memory_view import MemoryEditorMixin
from tamagochi_dna_editor import DnaEditorMixin, DNA_HELP
from tamagochi_editor_theme import Theme, AMBER, CARD, INK, PAPER, SOFT
from tamagochi_editor_catalog import (HEALTH_HELP, LESSONS_HELP, PARAMETERS, TABS, NOT_IMPLEMENTED, STATISTICS, HIDDEN_STATS, STAT_FIELDS, STAT_HELP,
                                 PLAYER_HELP, describe)


LIVE_MS = 2500        # heartbeat newer than this: Connected
STAGE_SHORT = {"Second evolution": "Adult II"}
STALE_MS = 8000       # older than this (or the game process is gone): Disconnected


def scale(share, cells=10):
    """A part of the whole as a bar in a line of text: no figure to read, only how far it is."""
    full = max(0, min(cells, round(share * cells)))
    return "■" * full + "□" * (cells - full)


def process_alive(pid):
    """True while the game process that wrote the snapshot is still running."""
    try:
        pid = int(pid)
    except (TypeError, ValueError):
        return False
    if os.name != "nt":
        try:
            os.kill(pid, 0)
            return True
        except OSError:
            return False
    import ctypes
    kernel = ctypes.windll.kernel32
    handle = kernel.OpenProcess(0x00100000 | 0x1000, False, pid)  # SYNCHRONIZE | QUERY_LIMITED_INFORMATION
    if not handle:
        return False
    try:
        return kernel.WaitForSingleObject(handle, 0) == 0x102  # WAIT_TIMEOUT: still running
    finally:
        kernel.CloseHandle(handle)


def connection_state(snapshot, now_ms=None):
    """A snapshot only proves a connection while its game is alive and keeps beating."""
    if not snapshot or snapshot.get("heartbeat") is None or snapshot.get("pid") is None:
        return "Disconnected"
    if not process_alive(snapshot["pid"]):
        return "Disconnected"
    age = (time.time() * 1000 if now_ms is None else now_ms) - float(snapshot["heartbeat"])
    if age <= LIVE_MS:
        return "Connected"
    return "Connecting" if age <= STALE_MS else "Disconnected"


def physiology_lines(physiology):
    """U.6 shared physiology as published by the game (no editor-side computation)."""
    if not physiology:
        return []
    rest = physiology.get("rest") or {}
    carry = physiology.get("carry") or {}
    sleep = physiology.get("sleep") or {}
    step = physiology.get("lastStep") or {}
    meters = physiology.get("meters") or {}
    lines = [
        f"Physiology · {physiology.get('state')} · context {physiology.get('context')} · "
        f"{physiology.get('seconds')} s in {physiology.get('steps')} steps",
        "Meters · " + " · ".join(f"{name} {float(value):.1f}" for name, value in meters.items() if isinstance(value, (int, float))),
        f"Energy drain · {physiology.get('energyDrain') or 'none'} · recovery · {physiology.get('energyRecovery') or 'none'}",
        f"Last step · {float(step.get('seconds') or 0):.3f} s · Energy {float(step.get('energy') or 0):+.4f} · "
        f"Fullness {float(step.get('fullness') or 0):+.4f} · Fun {float(step.get('fun') or 0):+.4f}",
        f"Rest · {rest.get('kind')} · {rest.get('phase')} ({rest.get('physiological')}) · {rest.get('owner') or 'no executor'}"
        + (f" · {rest.get('place')}" if rest.get("place") else "")
        + f" · slept {rest.get('totalSleepSeconds')} s · wakes {rest.get('naturalWakes')} natural / {rest.get('disturbedWakes')} disturbed",
        f"Sleep · {'available' if sleep.get('ready') else 'not available'} · {sleep.get('reason')} · {sleep.get('place')}"
        + (" · critical fatigue" if sleep.get("criticalFatigue") else ""),
    ]
    if carry.get("phase") not in (None, "None"):
        lines.append(f"Carried · {carry.get('carrier')} · {carry.get('phase')} · {carry.get('heldSeconds')} s")
    if carry.get("lastSetDown") or carry.get("lastRefusal"):
        lines.append(f"Last set-down · {carry.get('lastSetDown') or '-'} · refusal · {carry.get('lastRefusal') or '-'}")
    if carry.get("recoveryRemaining", 0):
        lines.append(f"Set-down recovery · {carry['recoveryRemaining']:.2f} s remaining")
    if physiology.get("duplicateRefusals") or physiology.get("foreignRefusals"):
        lines.append(f"Refused updates · duplicate {physiology.get('duplicateRefusals')} · foreign {physiology.get('foreignRefusals')}")
    if physiology.get("lastEvent"):
        lines.append(f"Last physiological event · {physiology['lastEvent']}")
    return lines + [""]


def shared_session_lines(shared, tamagochi_id):
    """Read-only U.4.4 shared session view: role, participants, consent, phase, results, cleanup."""
    lines = []
    current = shared.get("Current")
    if current:
        lines.append(f"Shared session · {current['Type']} · {current['Id']} · {current['Phase']} · role {current.get('Role') or 'none'}")
        if current.get("Detail"):
            lines.append(f"Session phase · {current['Detail']}")
        for member in current.get("Participants", ()):
            consent = "consented" if member.get("Consented") else "awaiting consent"
            state = member.get("Outcome") or member.get("Phase")
            text = f"Participant · {member['TamagochiId']} · {member['Role']} · {consent} · {state} · action {member['ActionId']}"
            if member.get("Handover"):
                text += " · handed over"
            lines.append(text)
            if member.get("PendingInterruption"):
                lines.append(f"Interruption pending · {member['TamagochiId']} · {member['PendingInterruption']}")
            if member.get("Outcome"):
                lines.append(f"Participant result · {member['TamagochiId']} · {member['Outcome']} · {member.get('Reason', '')} · cleanup {member.get('Cleanup', '')}")
    for ended in shared.get("Recent", ())[:1]:
        if any(m.get("TamagochiId") == tamagochi_id for m in ended.get("Participants", ())):
            lines.append(f"Last shared session · {ended['Type']} · {ended.get('Outcome')} · {ended.get('EndReason', '')}")
            mine = next(m for m in ended["Participants"] if m.get("TamagochiId") == tamagochi_id)
            lines.append(f"Own result · {mine.get('Role')} · {mine.get('Outcome')} · {mine.get('Reason', '')} · cleanup {mine.get('Cleanup', '')}")
    registry = shared.get("Registry") or {}
    if registry.get("Started"):
        lines.append(f"Sessions · started {registry['Started']} · joins {registry.get('Joins', 0)} · leaves {registry.get('Leaves', 0)} · "
                     f"refused {registry.get('Refused', 0)} · stale calls {registry.get('StaleCalls', 0)} · active {registry.get('Active', 0)}")
    return lines


def expedition_lines(expedition):
    """Read-only U.4.5 expedition view: own action slot, water phase, discovery, counters."""
    if not expedition:
        return []
    lines = []
    companion = expedition.get("companion") or {}
    team = expedition.get("team") or {}
    head = f"Expedition · intent {companion.get('intent', 'Unknown')} · remaining {companion.get('remaining', 0):.1f}s"
    if companion.get("held"):
        head += " · held"
    if team.get("Ended"):
        head += f" · trip ended ({team.get('EndReason', '')})"
    lines.append(head)
    water = companion.get("water")
    if water:
        text = f"Water phase · {water['stage']} · {water['choice']}"
        if water.get("recoveryOnly"):
            text += " · emergency recovery"
        lines.append(text)
    study = (expedition.get("discovery") or {}).get("active")
    if study:
        lines.append(f"Discovery · {study['item']} · {study['phase']} · action {study.get('actionId')}")
    counters = companion.get("counters") or {}
    if counters:
        results = ", ".join(f"{k} {v}" for k, v in (counters.get("results") or {}).items()) or "none"
        lines.append(f"Expedition actions · started {counters.get('ActionsStarted', 0)} · goal updates {counters.get('GoalUpdates', 0)} · "
                     f"cancels {counters.get('CancelRequests', 0)} (stale {counters.get('StaleCancels', 0)}) · results {results}")
    return lines


class RosterList:
    """G.2B: the always-visible roster (name, colour, stage, location) with the Listbox interface the
    editor and its checks use (indices, curselection, selection_set, nearest, bbox)."""
    COLUMNS = (("name", "Name", 128), ("color", "Color", 62), ("stage", "Stage", 48), ("location", "Location", 58))

    def __init__(self, parent):
        self.frame = ttk.Frame(parent)
        self.tree = ttk.Treeview(self.frame, columns=[c for c, _, _ in self.COLUMNS], show="tree headings",
                                 selectmode="browse", height=12)
        self.tree.column("#0", width=44, minwidth=44, stretch=False)
        for key, title, width in self.COLUMNS:
            self.tree.heading(key, text=title, anchor="w")
            self.tree.column(key, width=width, minwidth=40, stretch=key == "name")
        scroll = ttk.Scrollbar(self.frame, orient="vertical", command=self.tree.yview)
        self.tree.configure(yscrollcommand=scroll.set)
        scroll.pack(side="right", fill="y")
        self.tree.pack(side="left", fill="both", expand=True)
        self.tree.tag_configure("empty", foreground="#b9ac9b")
        self.programmatic = None
        # In a narrow window the name matters most.
        self.tree.bind("<Configure>", lambda e: self.show_columns(e.width))

    def show_columns(self, width):
        shown = ("name", "color", "stage", "location") if width >= 300 else ("name", "stage") if width >= 215 else ("name",)
        if tuple(self.tree["displaycolumns"]) != shown:
            self.tree.configure(displaycolumns=shown)

    def pack(self, **kw):
        self.frame.pack(**kw)

    def rows(self):
        return list(self.tree.get_children())

    def delete(self, _first, _last=None):
        self.tree.delete(*self.rows())

    def insert(self, _where, name, color="", stage="", location="", empty=False):
        self.tree.insert("", "end", values=(name, color, stage, location), tags=("empty",) if empty else ())

    def update_row(self, index, values, empty=False):
        item = self.rows()[index]
        if tuple(self.tree.item(item, "values")) != tuple(str(v) for v in values):
            self.tree.item(item, values=values, tags=("empty",) if empty else ())

    def picture(self, index, image):
        """The small portrait in front of the name (kept alive by the theme)."""
        item = self.rows()[index]
        if str(self.tree.item(item, "image") or "") != f"['{image}']" and tuple(self.tree.item(item, "image") or ()) != (str(image),):
            self.tree.item(item, image=image or "")

    def curselection(self):
        rows = self.rows()
        return tuple(rows.index(item) for item in self.tree.selection() if item in rows)

    def selection_clear(self, _first=0, _last=None):
        self.programmatic = ()
        self.tree.selection_set(())

    def selection_set(self, index):
        rows = self.rows()
        if 0 <= index < len(rows):
            self.programmatic = (rows[index],)
            self.tree.selection_set(rows[index])
            self.tree.see(rows[index])

    def nearest(self, y):
        item = self.tree.identify_row(y)
        rows = self.rows()
        return rows.index(item) if item in rows else len(rows) - 1

    def bbox(self, index):
        rows = self.rows()
        return self.tree.bbox(rows[index]) or None if 0 <= index < len(rows) else None

    def bind(self, event, callback):
        if event == "<<ListboxSelect>>":
            def selected(e):
                # A selection the editor set itself is not a user choice (Listbox never reports those).
                if tuple(self.tree.selection()) == self.programmatic:
                    return
                self.programmatic = tuple(self.tree.selection())
                callback(e)
            self.tree.bind("<<TreeviewSelect>>", selected)
        else:
            self.tree.bind(event, callback)


class ScrollPage(ttk.Frame):
    """A tab page whose content scrolls vertically and follows the window width."""

    def __init__(self, parent):
        super().__init__(parent)
        self.configure(style="Ground.TFrame")
        self.canvas = tk.Canvas(self, highlightthickness=0, borderwidth=0, background=PAPER)
        bar = ttk.Scrollbar(self, orient="vertical", command=self.canvas.yview, style="Ground.Vertical.TScrollbar")
        self.canvas.configure(yscrollcommand=bar.set)
        bar.pack(side="right", fill="y")
        self.canvas.pack(side="left", fill="both", expand=True)
        self.body = ttk.Frame(self.canvas, padding=(2, 0, 6, 6), style="Ground.TFrame")
        window = self.canvas.create_window((0, 0), window=self.body, anchor="nw")
        self.body.bind("<Configure>", lambda _e: self.canvas.configure(scrollregion=self.canvas.bbox("all")))
        self.canvas.bind("<Configure>", lambda e: self.canvas.itemconfigure(window, width=e.width))
        for widget in (self.canvas, self.body):
            widget.bind("<Enter>", lambda _e: self.canvas.bind_all("<MouseWheel>", self.wheel))
            widget.bind("<Leave>", lambda _e: self.canvas.unbind_all("<MouseWheel>"))

    def show(self, widget):
        """Scrolls until the widget is in sight."""
        self.update_idletasks()
        top = widget.winfo_rooty() - self.body.winfo_rooty()
        whole = max(1, self.body.winfo_height())
        self.canvas.yview_moveto(max(0, top - 60) / whole)

    def wheel(self, event):
        # Over an open list or a text the wheel belongs to that; a page that fits stays where it is.
        if self.canvas.winfo_exists() and self.canvas.yview() != (0.0, 1.0):
            self.canvas.yview_scroll(int(-event.delta / 120), "units")


class Section(ttk.Frame):
    """A collapsible group of fields (header click folds it)."""

    def __init__(self, parent, title, open_=True, note=None):
        super().__init__(parent, style="Card.TFrame", padding=(10, 6, 10, 8))
        self.title = title
        self.opened = tk.BooleanVar(value=open_)
        self.header = ttk.Button(self, style="Section.TButton", command=self.toggle)
        self.header.pack(fill="x")
        self.body = ttk.Frame(self, padding=(10, 2, 4, 4))
        if note:
            ttk.Label(self.body, text=note, style="Soft.TLabel", wraplength=520, justify="left").grid(
                row=0, column=0, columnspan=4, sticky="w", pady=(0, 4))
        self.body.columnconfigure(1, weight=1)
        self.refresh()
        self.pack(fill="x", anchor="n", pady=(0, 8))

    def refresh(self):
        self.header.configure(text=("▾ " if self.opened.get() else "▸ ") + self.title)
        if self.opened.get():
            self.body.pack(fill="x")
        else:
            self.body.pack_forget()

    def toggle(self):
        self.opened.set(not self.opened.get())
        self.refresh()

    def next_row(self):
        return self.body.grid_size()[1]


class TamagochiEditor(DnaEditorMixin, MemoryEditorMixin, LearnedEditorMixin, PersonalityEditorMixin):
    def __init__(self, window):
        self.window = window
        personal = Path(os.environ["APPDATA"]) / "Godot" / "app_userdata" / "Mori · маленький сад"
        selected = os.environ.get("MORI_SAVE_DIRECTORY") or os.environ.get("MORI_EDITOR_DIRECTORY")
        self.directory = Path(selected).resolve() if selected else personal
        profile = "Personal garden" if self.directory == personal else self.directory.name
        self.snapshot = None
        self.variables = {}
        self.stat_variables = {}
        self.statistics_rows = {}
        self.roster = {}
        self.relationship_rows = {}
        self.relationship_peer = None
        self.selected = None
        self.personality_drafts = {}
        self.pending = None
        self.status = tk.StringVar(value="Start Mori, then click Read from game.")
        self.connection = tk.StringVar(value="Connecting…")
        self.connection_state = "Connecting"
        self.started_ms = time.time() * 1000
        window.title("Mori — Tamagochi Editor · " + profile)
        window.geometry(f"{min(1400, max(1000, window.winfo_screenwidth() - 80))}x{min(860, max(640, window.winfo_screenheight() - 120))}")
        window.minsize(710, 540)
        self.theme = Theme(window)
        style = self.theme.style
        self.wanted_looks = {}
        self.live_session = None
        self.dna_rows, self.dna_catalogue, self.dna_vars = {}, None, {}
        self.special_mark_rows = {}
        self.summary_rows = {}
        self.courtship_rows = {}
        self.help_name = None
        self.discarded = None
        self.build_header(window, profile)
        self.build_actions(window)
        panes = ttk.PanedWindow(window, orient="horizontal")
        panes.pack(fill="both", expand=True, padx=10)
        self.panes = panes
        # Left: every Tamagochi of the garden, always visible; the player's own data below it.
        column = ttk.Frame(panes, style="Ground.TFrame")
        sidebar = ttk.Frame(column, style="Card.TFrame", padding=6)
        sidebar.pack(fill="both", expand=True)
        ttk.Label(sidebar, text="Tamagochi in your garden", style="Strong.TLabel").pack(anchor="w", padx=6, pady=(2, 4))
        self.list = RosterList(sidebar)
        self.list.pack(fill="both", expand=True)
        self.list.bind("<<ListboxSelect>>", self.select_tamagochi)
        self.list.bind("<Button-3>", self.slot_menu)
        self.build_player(column)
        self.new_menu = tk.Menu(window, tearoff=False)
        self.new_menu.add_command(label="New Tamagochi", command=lambda: self.create_tamagochi("tamagochi"))
        self.new_menu.add_command(label="New Egg", command=lambda: self.create_tamagochi("egg"))
        # Centre: grouped tabs of the selected Tamagochi. The tab titles wrap onto as many rows as the
        # width needs (a button bar over a notebook whose own headers are hidden).
        style.layout("Pages.TNotebook.Tab", [])
        style.configure("Pages.TNotebook", tabmargins=0, background=PAPER, bordercolor=PAPER, lightcolor=PAPER, darkcolor=PAPER)
        style.layout("Pages.TNotebook", [("Notebook.client", {"sticky": "nswe"})])
        centre = ttk.Frame(panes, padding=(6, 0), style="Ground.TFrame")
        self.tab_bar = ttk.Frame(centre, style="Ground.TFrame")
        self.tab_bar.pack(fill="x", pady=(0, 4))
        self.tab_choice = tk.StringVar()
        self.tab_buttons = []
        self.readonly_labels = {}
        self.tabs = ttk.Notebook(centre, style="Pages.TNotebook")
        self.tabs.pack(fill="both", expand=True)
        self.tabs.enable_traversal()
        self.tabs.bind("<<NotebookTabChanged>>", lambda _e: (self.sync_tab_bar(), self.show_tab_help()))
        self.tab_bar.bind("<Configure>", lambda _e: self.flow_tab_bar())
        # Right: what the selected field means.
        help_frame = ttk.Frame(panes, style="Card.TFrame", padding=6)
        ttk.Label(help_frame, text="What is this?", style="Strong.TLabel").pack(anchor="w", padx=6, pady=(2, 0))
        self.help_text = tk.Text(help_frame, width=30, wrap="word", relief="flat", background=CARD, foreground=INK,
                                 font=("Segoe UI", 9), padx=6, pady=6, takefocus=False, spacing1=1, spacing3=2)
        self.help_text.tag_configure("title", font=("Segoe UI Semibold", 11), spacing3=4)
        help_scroll = ttk.Scrollbar(help_frame, orient="vertical", command=self.help_text.yview)
        self.help_text.configure(yscrollcommand=help_scroll.set, state="disabled")
        help_scroll.pack(side="right", fill="y")
        self.help_text.pack(side="left", fill="both", expand=True)
        panes.add(column, weight=0)
        panes.add(centre, weight=1)
        panes.add(help_frame, weight=0)
        self.set_help("Select a field to see what it means, its range and what changes in the game.")
        panes.bind("<Configure>", self.place_sashes, add="+")
        self.compact = False
        window.bind("<Configure>", self.fit_height, add="+")
        self.reload()
        self.window.after(1000, self.refresh_roster)

    # ---- the head of the window: who it is, how it feels, one search for everything ----
    def build_header(self, window, profile):
        outer = ttk.Frame(window, padding=(12, 10, 12, 8), style="Ground.TFrame")
        outer.pack(fill="x")
        card = ttk.Frame(outer, style="Card.TFrame", padding=(12, 8))
        card.pack(fill="x")
        self.portrait = ttk.Label(card)
        self.portrait.pack(side="left", padx=(0, 12))
        right = ttk.Frame(card)
        right.pack(side="right", fill="y")
        self.connection_label = ttk.Label(right, textvariable=self.connection, anchor="e")
        self.connection_label.pack(anchor="e")
        self.garden_label = ttk.Label(right, text="Garden: " + profile, style="Soft.TLabel", anchor="e")
        self.garden_label.pack(anchor="e")
        self.search_text = tk.StringVar()
        find = ttk.Frame(right)
        find.pack(anchor="e", pady=(8, 0))
        self.head_find = find
        ttk.Label(find, text="Find", style="Soft.TLabel").pack(side="left", padx=(0, 6))
        self.search_entry = ttk.Entry(find, textvariable=self.search_text, width=22)
        self.search_entry.pack(side="left")
        self.search_text.trace_add("write", lambda *_a: self.search_changed())
        for key, step in (("<Down>", 1), ("<Up>", -1)):
            self.search_entry.bind(key, lambda _e, s=step: self.search_move(s))
        self.search_entry.bind("<Return>", lambda _e: self.search_open())
        self.search_entry.bind("<Escape>", lambda _e: self.search_close())
        self.search_entry.bind("<FocusOut>", lambda _e: self.window.after(150, self.search_close))
        self.search_list = None
        self.search_hits = []
        middle = ttk.Frame(card)
        middle.pack(side="left", fill="both", expand=True)
        self.head_outer, self.head_card, self.head_middle = outer, card, middle
        self.subject = tk.StringVar(value="Tamagochi")
        ttk.Label(middle, textvariable=self.subject, style="Subject.TLabel").pack(anchor="w")
        self.about = tk.StringVar()
        ttk.Label(middle, textvariable=self.about, style="Soft.TLabel").pack(anchor="w")
        needs = ttk.Frame(middle)
        needs.pack(anchor="w", pady=(8, 0))
        self.head_needs = needs
        self.need_bars = {}
        for column, (name, title) in enumerate((("Joy", "Happiness"), ("Fullness", "Fullness"), ("Energy", "Energy"), ("Fun", "Fun"))):
            cell = ttk.Frame(needs)
            cell.grid(row=0, column=column, padx=(0, 14))
            text = tk.StringVar(value=title)
            ttk.Label(cell, textvariable=text, style="Soft.TLabel").pack(anchor="w")
            bar = ttk.Progressbar(cell, maximum=100, length=92, style=name + ".Horizontal.TProgressbar")
            bar.pack(anchor="w")
            self.need_bars[name] = (title, text, bar)

    def fit_height(self, event):
        """A low window belongs to the page: the head keeps only the name and the search."""
        if event.widget is not self.window or self.compact == (event.height < 640):
            return
        self.compact = not self.compact
        if self.compact:
            self.portrait.pack_forget()
            self.head_needs.pack_forget()
            self.garden_label.pack_forget()
        else:
            self.portrait.pack(side="left", padx=(0, 12), before=self.head_middle)
            self.head_needs.pack(anchor="w", pady=(8, 0))
            self.garden_label.pack(anchor="e", after=self.connection_label)
        self.head_outer.configure(padding=(12, 4, 12, 4) if self.compact else (12, 10, 12, 8))
        self.head_card.configure(padding=(12, 3) if self.compact else (12, 8))
        self.head_find.pack_configure(pady=(2, 0) if self.compact else (8, 0))
        self.foot.configure(padding=(14, 3, 12, 4) if self.compact else (14, 6, 12, 10))

    # ---- the foot: what is not sent yet, and the two things to do with it ----
    def build_actions(self, window):
        foot = ttk.Frame(window, padding=(14, 6, 12, 10), style="Ground.TFrame")
        foot.pack(side="bottom", fill="x")
        self.foot = foot
        self.apply_button = ttk.Button(foot, text="Apply changes", command=self.apply, style="Accent.TButton")
        self.apply_button.pack(side="right")
        self.discard_button = ttk.Button(foot, text="Undo edits", command=self.discard_edits, style="Bottom.TButton")
        self.discard_button.pack(side="right", padx=8)
        ttk.Button(foot, text="Refresh", command=self.reload, style="Bottom.TButton").pack(side="right")
        self.status_label = ttk.Label(foot, textvariable=self.status, style="Ground.TLabel", wraplength=600)
        self.status_label.pack(side="left", fill="x", expand=True)
        foot.bind("<Configure>", lambda e: self.status_label.configure(wraplength=max(200, e.width - 380)))
        self.changed_marks = {}
        for keys, action in (("<Control-s>", self.apply), ("<F5>", self.reload), ("<Control-f>", self.search_focus)):
            window.bind(keys, lambda _e, run=action: (run(), "break")[1])

    def refresh_header(self):
        life = getattr(self, "life_rows", {}).get(self.selected) or {}
        row = self.summary_rows.get(self.selected) or {}
        data = (self.dna_rows or {}).get(self.selected)
        words = [life.get("form") or row.get("stage") or ""]
        if life.get("specialization"):
            words.append(life["specialization"])
        if life.get("alignment"):
            words.append(life["alignment"])
        coat = row.get("color") or ""
        if data:
            coat += (" · Two-tone" if data["tone"]["shown"] == "Two-tone" else "") + (" · Shiny" if data["shiny"]["shown"] else "")
        text = " · ".join(w for w in (*words, coat, row.get("location") or "") if w and w != "unknown")
        if self.about.get() != text:
            self.about.set(text)
        values = self.roster.get(self.selected) or {}
        for name, (title, label, bar) in self.need_bars.items():
            value = values.get(name)
            known = isinstance(value, (int, float)) and not isinstance(value, bool)
            caption = f"{title} {value:.0f}" if known else title
            if label.get() != caption:
                label.set(caption)
                bar.configure(value=max(0, min(100, value)) if known else 0)
        picture = self.look_image(data["look"], "-card") if data else None
        if getattr(self, "portrait_shown", None) is not picture:
            self.portrait_shown = picture
            self.portrait.configure(image=picture or "")
        for index, key in enumerate(getattr(self, "list_ids", [])):
            genes = (self.dna_rows or {}).get(key)
            if genes:
                self.list.picture(index, self.look_image(genes["look"], "-icon"))
        self.ask_for_looks()

    # ---- what was changed and not sent ----
    def mark_changes(self):
        """Marks every changed field in its own colour and counts them on the button."""
        if self.snapshot is None or not self.snapshot.get("parameters") or not hasattr(self, "apply_button"):
            return
        values, stats, relation = self.unrelated_draft()
        for name, label in list(getattr(self, "field_labels", {}).items()):
            if label.winfo_exists():
                want = "Changed.TLabel" if name in values else "TLabel"
                if str(label.cget("style")) != want:
                    label.configure(style=want)
        count = len(values) + len(stats) + (1 if relation else 0) + len({t for t, _p in self.dna_draft()}) + sum(len(f) for f in self.people_draft().values())
        for draft in (self.active_personality_draft(), self.active_learned_draft()):
            if draft is not None and draft.dirty:
                try:
                    changed = draft.patch()
                    count += sum(len(v) if isinstance(v, dict) else 1 for v in changed.values())
                except ValueError:
                    count += 1
        for skill_id, (var, _skill) in getattr(self, "skill_variables", {}).items():
            count += var.get().strip() != str(self.skill_snapshot.get(skill_id))
        text = "Apply changes" if count == 0 else f"Apply {count} change" + ("s" if count != 1 else "")
        if self.apply_button.cget("text") != text:
            self.apply_button.configure(text=text)
        self.changes = count

    # ---- one search over every tab ----
    def search_index(self):
        rows = [(row["label"], row["tab"], ("field", name), row["help"]) for name, row in PARAMETERS.items() if name in self.variables]
        rows += [(name, "Stats", ("section", "Stats", "Statistics"), "grade level points") for name in STATISTICS]
        rows += [(name, "DNA", ("section", "DNA", where), words) for name, where, words in (
            ("Colour of the coat", "Coat", "color paint red blue egg"), ("Two-tone or Mono-tone", "Coat", "tone"), ("Shiny coat", "Coat", "gloss"),
            ("Inherited ranks", "Ranks", "grade allele gene"), ("Parents and children", "Family", "pedigree breeding"))]
        rows += [(trait, "Personality", ("tab", "Personality"), text) for trait, text in TRAITS.items()]
        rows += [(title, tab, ("tab", tab), words) for title, tab, words in (
            ("Illness", "Health", "healthy cure doctor"), ("Lessons and skills", "Lessons", "singing drawing dancing flute"),
            ("Drawing album", "Lessons", "pictures"), ("Affinity to other Pets", "Relationships", "love hate friend"),
            ("Learned tastes", "Experience", "toys fruit places habits"), ("Cocoon", "Evolution", "grow chaos"))]
        return rows

    def search_changed(self):
        words = self.search_text.get().lower().split()
        self.search_hits = []
        if words and self.snapshot is not None and self.snapshot.get("parameters"):
            scored = []
            for label, tab, target, text in self.search_index():
                title, whole = label.lower(), f"{label} {tab} {text}".lower()
                if all(w in whole for w in words):
                    scored.append((not title.startswith(words[0]), not all(w in title for w in words), label, tab, target))
            self.search_hits = [(label, tab, target) for _a, _b, label, tab, target in sorted(scored, key=lambda row: row[:3])[:9]]
        if not self.search_hits:
            self.search_close()
            return
        if self.search_list is None or not self.search_list.winfo_exists():
            self.search_list = tk.Listbox(self.window, activestyle="none", exportselection=False, relief="flat", highlightthickness=1,
                                          highlightbackground="#e2d5c1", background=CARD, foreground=INK, selectbackground="#fbe3e8", selectforeground=INK, borderwidth=0)
            self.search_list.bind("<ButtonRelease-1>", lambda _e: self.search_open())
        self.search_list.delete(0, "end")
        for label, tab, _target in self.search_hits:
            self.search_list.insert("end", f"  {label}  ·  {tab}")
        self.search_list.configure(height=len(self.search_hits))
        self.search_list.selection_set(0)
        entry = self.search_entry
        width = 300
        x = entry.winfo_rootx() - self.window.winfo_rootx() + entry.winfo_width() - width
        self.search_list.place(x=max(4, x), y=entry.winfo_rooty() - self.window.winfo_rooty() + entry.winfo_height() + 3, width=width)
        self.search_list.lift()

    def search_focus(self):
        self.search_entry.focus_set()
        self.search_entry.selection_range(0, "end")

    def search_move(self, step):
        if self.search_hits:
            now = (self.search_list.curselection() or (0,))[0]
            self.search_list.selection_clear(0, "end")
            self.search_list.selection_set((now + step) % len(self.search_hits))

    def search_close(self):
        if self.search_list is not None and self.search_list.winfo_exists():
            self.search_list.place_forget()

    def search_open(self):
        if not self.search_hits:
            return
        _label, tab, target = self.search_hits[(self.search_list.curselection() or (0,))[0]]
        self.search_close()
        self.show_target(tab, target)

    def show_target(self, tab, target):
        """Opens the tab and the card of a parameter and puts the cursor into its field."""
        self.show_tab(tab)
        if target[0] == "field":
            row = PARAMETERS[target[1]]
            place = "Individual preferences and values" if row["tab"] == "Personality" else row["section"]
        elif target[0] == "section":
            place = target[2]
        else:
            return
        section = self.sections.get((tab, place))
        if section is not None and not section.opened.get():
            section.toggle()
        widget = self.field_controls.get(target[1]) if target[0] == "field" else section
        page = self.pages.get(tab)
        if widget is not None and hasattr(page, "show"):
            page.show(widget)
        if target[0] == "field" and widget is not None:
            inner = [w for w in (widget, *widget.winfo_children()) if w.winfo_class() in ("TEntry", "TCombobox", "TCheckbutton")]
            if inner:
                inner[0].focus_set()
            self.show_help(target[1], row)

    def read(self):
        for attempt in range(4):
            try:
                snapshot = json.loads((self.directory / "tamagochi-editor-state.json").read_text(encoding="utf-8"))
                break
            except PermissionError:
                if attempt == 3:
                    raise
                time.sleep(.01)  # Windows/OneDrive can briefly hold the atomic snapshot replacement.
        if snapshot.get("profileDirectory") and Path(snapshot["profileDirectory"]).resolve() != self.directory.resolve():
            raise ValueError("This snapshot belongs to a different garden profile.")
        return snapshot

    def update_connection(self, snapshot):
        state = connection_state(snapshot)
        if state == "Disconnected" and snapshot is None and time.time() * 1000 - self.started_ms < STALE_MS:
            state = "Connecting"
        self.connection_state = state
        self.live_session = (snapshot or {}).get("session")
        self.connection_label.configure(foreground={"Connected": "#477f69", "Connecting": SOFT, "Disconnected": AMBER}[state])
        text = {"Connected": "● Connected to Mori", "Connecting": "◌ Connecting…",
                "Disconnected": "○ Disconnected — start Mori with this garden"}[state]
        self.connection.set(text)
        self.refresh_player_controls()
        button = getattr(self, "apply_button", None)
        if button is not None:
            # Nothing is sent to a game that is not connected (Apply re-checks as well).
            button.configure(state="normal" if state == "Connected" and self.pending is None else "disabled")
        return state

    def require_connection(self):
        try:
            state = self.update_connection(self.read())
        except (OSError, ValueError):
            state = self.update_connection(None)
        if state != "Connected":
            self.status.set("Mori is not connected. Start the game with this garden and wait for “Connected”.")
            return False
        return True

    def update_roster(self, snapshot):
        roster = {tamagochi["id"]: tamagochi["parameters"] for tamagochi in snapshot.get("tamagochi", [])}
        names = [(key, values["Name"]) for key, values in roster.items()]
        self.slot_rows = {row["Index"]: row for row in snapshot.get("slots", [])}
        self.slot_can_create = snapshot.get("canCreate", False)
        if self.slot_rows:
            names = [("main", roster["main"]["Name"])] if "main" in roster else []
            names += [(row["Id"] or f"empty:{index}", f"Slot {index+1:02d} · {row['Name']}") for index,row in sorted(self.slot_rows.items())]
            present = {key for key,_ in names}
            names += [(key, values["Name"]) for key,values in roster.items() if key not in present]
        rows_by_id = {tamagochi["id"]: tamagochi for tamagochi in snapshot.get("tamagochi", [])}
        self.special_mark_rows = {key: row.get("specialMarks") or [] for key, row in rows_by_id.items()}
        self.summary_rows = {key: row.get("summary") or {} for key, row in rows_by_id.items()}
        self.courtship_rows = {key: row.get("courtship") for key, row in rows_by_id.items()}
        self.dna_rows = {key: row.get("genome") for key, row in rows_by_id.items()}
        self.dna_catalogue = snapshot.get("dnaCatalogue")

        def columns(key, name):
            summary = self.summary_rows.get(key) or {}
            life = (rows_by_id.get(key) or {}).get("lifeCycle") or {}
            empty = key.startswith("empty:")
            stage = summary.get("stage") or life.get("stage", "" if empty else "Egg slot")
            shown = name[5:] if name.startswith("Slot ") else name  # "01 · White Tamagochi"
            return (shown, summary.get("color", ""), STAGE_SHORT.get(stage, stage), summary.get("location", "")), empty
        if names != getattr(self, "list_names", []):
            self.list.delete(0, "end")
            for key, name in names:
                values, empty = columns(key, name)
                self.list.insert("end", *values, empty=empty)
        else:
            for index, (key, name) in enumerate(names):
                values, empty = columns(key, name)
                self.list.update_row(index, values, empty)
        self.list_names = names
        self.list_ids = [key for key,_ in names]
        # Canonical personality is carried by the game; the editor sends only patches.
        self.place_rows = {tamagochi["id"]: tamagochi.get("placePreferences", {}) for tamagochi in snapshot.get("tamagochi", [])}
        self.social_rows = {tamagochi["id"]: tamagochi.get("socialPreferences", {}) for tamagochi in snapshot.get("tamagochi", [])}
        self.voice_rows = {tamagochi["id"]: tamagochi.get("voice") for tamagochi in snapshot.get("tamagochi", [])}
        self.gesture_rows = {tamagochi["id"]: tamagochi.get("idleGestures") for tamagochi in snapshot.get("tamagochi", [])}
        self.expression_rows = {tamagochi["id"]: tamagochi.get("expression") for tamagochi in snapshot.get("tamagochi", [])}
        self.people_rows = {tamagochi["id"]: {key: tamagochi.get(key) for key in ("characters", "sharedMemories")} for tamagochi in snapshot.get("tamagochi", [])}
        self.life_rows = {tamagochi["id"]: tamagochi.get("lifeCycle") for tamagochi in snapshot.get("tamagochi", [])}
        self.rhythm_rows = {tamagochi["id"]: tamagochi.get("dailyRhythm", {}) for tamagochi in snapshot.get("tamagochi", [])}
        self.habit_rows = {tamagochi["id"]: tamagochi.get("activityHabits", {}) for tamagochi in snapshot.get("tamagochi", [])}
        self.learned_rows = {tamagochi["id"]: tamagochi.get("learnedPreferences", {}) for tamagochi in snapshot.get("tamagochi", [])}
        self.personality_rows = {tamagochi["id"]: tamagochi.get("personality") for tamagochi in snapshot.get("tamagochi", [])}
        self.statistics_rows = {tamagochi["id"]: tamagochi.get("statistics", {}) for tamagochi in snapshot.get("tamagochi", [])}
        self.roster = roster
        self.relationship_rows = {tamagochi["id"]: tamagochi.get("relationships", []) for tamagochi in snapshot.get("tamagochi", [])}
        self.walk_rows = {tamagochi["id"]: tamagochi.get("companionWalk") for tamagochi in snapshot.get("tamagochi", [])}
        self.casual_rows = {tamagochi["id"]: tamagochi.get("casualSocial") for tamagochi in snapshot.get("tamagochi", [])}
        self.garden_decision_rows = {
            tamagochi["id"]: (tamagochi.get("currentState") or {}).get("gardenDecisions") or {}
            for tamagochi in snapshot.get("tamagochi", [])
        }
        self.expedition_decision_rows = {
            tamagochi["id"]: (tamagochi.get("navigation") or {}).get("decision")
            for tamagochi in snapshot.get("tamagochi", [])
        }
        self.thought_rows = {tamagochi["id"]: (tamagochi.get("currentState") or {}).get("deliberation") for tamagochi in snapshot.get("tamagochi", [])}
        self.decision_rows = {tamagochi["id"]: (tamagochi.get("currentState") or {}).get("activity") for tamagochi in snapshot.get("tamagochi", [])}
        self.physiology_rows = {tamagochi["id"]: (tamagochi.get("currentState") or {}).get("physiology") for tamagochi in snapshot.get("tamagochi", [])}
        self.navigation_rows = {tamagochi["id"]: tamagochi.get("navigation") for tamagochi in snapshot.get("tamagochi", [])}
        self.lesson_rows = {tamagochi["id"]: tamagochi.get("lessons") for tamagochi in snapshot.get("tamagochi", [])}
        self.academy_row = snapshot.get("academy")
        self.health_rows = {tamagochi["id"]: tamagochi.get("health") for tamagochi in snapshot.get("tamagochi", [])}
        self.health_catalog = snapshot.get("healthCatalog")
        draft = self.active_personality_draft()
        if self.selected not in self.list_ids and not self.editor_dirty():
            self.selected = next(iter(roster), None)
        if self.selected in self.list_ids:
            index = self.list_ids.index(self.selected)
            if self.list.curselection() != (index,):
                self.list.selection_clear(0, "end")
                self.list.selection_set(index)
        self.sync_personality_snapshot(snapshot)
        self.sync_learned_snapshot(snapshot)
        self.sync_memory_snapshot(snapshot)
        self.refresh_header()

    def refresh_roster(self):
        try:
            snapshot = self.read()
            if self.update_connection(snapshot) == "Disconnected":
                raise ValueError("No running game on this garden profile.")
            previous = self.selected
            self.update_roster(snapshot)
            self.update_player(snapshot)
            button = getattr(self, "create_button", None)
            if button is not None and button.winfo_exists():
                button.configure(state="normal" if self.slot_can_create and self.pending is None else "disabled")
            self.refresh_daily_rhythm()
            self.refresh_life_cycle()
            self.refresh_expression()
            self.refresh_idle_gestures()
            self.refresh_voice()
            self.refresh_casual_social()
            self.refresh_companion_walk()
            self.refresh_conflict()
            self.refresh_reconciliation()
            self.refresh_navigation()
            self.refresh_decisions()
            self.refresh_summary()
            self.refresh_reproduction()
            self.refresh_lessons()
            self.refresh_health()
            self.refresh_readonly()
            self.mark_changes()
            if self.snapshot is None or previous != self.selected or snapshot["session"] != self.snapshot["session"]:
                draft = self.active_personality_draft()
                if not self.editor_dirty():
                    self.reload(force=True)
                else:
                    self.status.set("Game restarted. Unsaved personality draft retained; Read from game to continue.")
        except (OSError, ValueError):
            if self.connection_state != "Disconnected":
                self.update_connection(None)
            self.update_player(None)
            self.memory_unavailable()
        finally:
            # One broken panel must never stop the connection polling.
            self.window.after(1000, self.refresh_roster)

    # Player: the game owns the Stars balance. The editor only shows the last value the
    # running game published and sends one explicit "player" request per click; nothing is
    # ever sent automatically and nothing can be sent while the game is not connected.
    def build_player(self, parent):
        self.player_row = None
        self.stars_dirty = False
        self.stars_loading = False
        frame = ttk.Frame(parent, style="Card.TFrame", padding=(12, 6, 10, 10))
        frame.pack(fill="x", pady=(8, 0))
        self.stars_balance = tk.StringVar(value="Stars: —")
        ttk.Label(frame, text="Player", style="Strong.TLabel").pack(anchor="w")
        ttk.Label(frame, textvariable=self.stars_balance).pack(anchor="w")
        row = ttk.Frame(frame)
        row.pack(fill="x", pady=(4, 0))
        self.stars_var = tk.StringVar(value="")
        self.stars_var.trace_add("write", self.stars_edited)
        self.stars_entry = ttk.Entry(row, textvariable=self.stars_var, width=12)
        self.stars_entry.pack(side="left")
        self.stars_button = ttk.Button(row, text="Set Stars", command=self.set_stars, state="disabled")
        self.stars_button.pack(side="left", padx=(6, 0))
        self.build_plants(parent)

    def build_plants(self, parent):
        self.plant_rows = []
        panel = ttk.Frame(parent, style="Card.TFrame", padding=(12, 8, 10, 10))
        panel.pack(fill="x", pady=(8, 0))
        ttk.Label(panel, text="Garden plants", style="Strong.TLabel").pack(anchor="w")
        self.plant_choice = ttk.Combobox(panel, state="readonly", width=45)
        self.plant_choice.pack(fill="x", pady=(4, 3))
        self.plant_choice.bind("<<ComboboxSelected>>", self.select_plant)
        self.plant_info = tk.StringVar(value="No planted species")
        ttk.Label(panel, textvariable=self.plant_info).pack(anchor="w")
        fields = ttk.Frame(panel)
        fields.pack(fill="x", pady=(3, 0))
        self.plant_fields = [tk.StringVar(), tk.StringVar()]
        for title, variable in zip(("Growth %", "Moisture %"), self.plant_fields):
            ttk.Label(fields, text=title).pack(side="left")
            ttk.Entry(fields, textvariable=variable, width=6).pack(side="left", padx=(3, 8))
        self.plant_apply = ttk.Button(panel, text="Apply plant values", command=self.set_plant, state="disabled")
        self.plant_apply.pack(anchor="w", pady=(5, 0))

    def plant_at(self):
        index = self.plant_choice.current()
        return self.plant_rows[index] if 0 <= index < len(self.plant_rows) else None

    def select_plant(self, _event=None):
        row = self.plant_at()
        for key, variable in zip(("growth", "moisture"), self.plant_fields):
            variable.set(f"{float(row[key]) * 100:.1f}" if row else "")

    def update_plants(self, snapshot):
        old = self.plant_at()
        key = (old or {}).get("id")
        rows = (snapshot or {}).get("plants") or []
        self.plant_rows = sorted(rows, key=lambda row: (row["area"], row["title"], row["id"]))
        self.plant_choice["values"] = [
            f"{row['title']}  /  {row['area']}  /  {row['id'][:7]}" for row in self.plant_rows]
        if self.plant_rows:
            index = next((i for i, row in enumerate(self.plant_rows) if row["id"] == key), 0)
            self.plant_choice.current(index)
            row = self.plant_rows[index]
            if row["id"] != key:
                self.select_plant()
            self.plant_info.set(f"{row['stage']}    Growth {row['growth']:.0%}    Soil {row['moisture']:.0%}")
        else:
            self.plant_choice.set("")
            self.plant_info.set("No planted species")
            self.select_plant()
        self.plant_apply.configure(state="normal" if self.connection_state == "Connected" and self.plant_rows and self.pending is None else "disabled")

    def set_plant(self):
        row = self.plant_at()
        if not row or self.pending is not None or not self.require_connection():
            return
        try:
            growth, moisture = (float(field.get()) / 100 for field in self.plant_fields)
            if not all(0 <= value <= 1 for value in (growth, moisture)):
                raise ValueError("Growth and moisture must be 0–100%.")
            snapshot = self.read()
            if not any(plant["id"] == row["id"] for plant in (snapshot.get("plants") or [])):
                raise ValueError("This plant no longer exists.")
            session = snapshot["session"]
            request_id = uuid4().hex
            cmd = self.directory / "tamagochi-editor-request.json"
            temporary = cmd.with_suffix(".tmp")
            temporary.write_text(json.dumps({"session": session, "id": request_id,
                "plant": {"id": row["id"], "growth": growth, "moisture": moisture}}, allow_nan=False), encoding="utf-8")
            temporary.replace(cmd)
            self.pending = request_id
            self.status.set("Waiting for the game to update the plant…")
            self.plant_apply.configure(state="disabled")
            self.window.after(400, lambda: self.check_plant(request_id, session, 16))
        except (OSError, ValueError) as error:
            self.status.set(str(error))

    def check_plant(self, request_id, session, attempts):
        if self.pending != request_id:
            return
        try:
            snapshot = self.read()
            if snapshot["session"] != session or snapshot["lastRequest"] == request_id:
                self.pending = None
                self.update_plants(snapshot)
                self.select_plant()
                self.status.set(snapshot["status"] if snapshot["session"] == session else "The game restarted. Check the plant before retrying.")
                return
        except (OSError, ValueError):
            pass
        if attempts > 0:
            self.window.after(400, lambda: self.check_plant(request_id, session, attempts - 1))
        else:
            self.pending = None
            self.status.set("Plant update was not confirmed.")
            self.refresh_player_controls()

    def stars_edited(self, *_args):
        if not self.stars_loading:
            self.stars_dirty = True

    def show_stars_value(self, value):
        self.stars_loading = True
        try:
            self.stars_var.set(value)
        finally:
            self.stars_loading = False

    def update_player(self, snapshot):
        row = snapshot.get("player") if snapshot else None
        self.player_row = row if isinstance(row, dict) and isinstance(row.get("stars"), int) else None
        if self.player_row is None:
            self.stars_balance.set("Stars: —")
        else:
            self.stars_balance.set(f"Stars: {self.player_row['stars']:,}")
            if not self.stars_dirty:
                self.show_stars_value(str(self.player_row["stars"]))
        self.refresh_player_controls()
        self.update_plants(snapshot)

    def refresh_player_controls(self):
        button = getattr(self, "stars_button", None)
        if button is None:
            return
        ready = self.connection_state == "Connected" and self.player_row is not None and self.pending is None
        button.configure(state="normal" if ready else "disabled")
        self.plant_apply.configure(state="normal" if self.connection_state == "Connected" and self.plant_rows and self.pending is None else "disabled")

    def parse_stars(self, text):
        text = text.strip()
        maximum = (self.player_row or {}).get("maxStars", 999_999_999)
        if not text.isascii() or not text.isdigit():
            raise ValueError(f"Stars must be a whole number from 0 to {maximum:,}.")
        stars = int(text)
        if stars > maximum:
            raise ValueError(f"Stars must be a whole number from 0 to {maximum:,}.")
        return stars

    def set_stars(self):
        if self.pending is not None:
            return
        if not self.require_connection():
            self.refresh_player_controls()
            return
        try:
            current = self.read()
            self.update_player(current)
            if self.player_row is None:
                raise ValueError("This game does not publish the player balance.")
            stars = self.parse_stars(self.stars_var.get())
            request_id = uuid4().hex
            request = {"session": current["session"], "id": request_id, "player": {"stars": stars}}
            command = self.directory / "tamagochi-editor-request.json"
            temporary = command.with_suffix(".tmp")
            temporary.write_text(json.dumps(request, allow_nan=False), encoding="utf-8")
            temporary.replace(command)
            self.pending = request_id
            self.refresh_player_controls()
            self.status.set("Waiting for the game to set Stars…")
            session = current["session"]
            self.window.after(400, lambda: self.check_player(request_id, session, stars, 16))
        except (OSError, ValueError) as error:
            self.status.set(str(error))

    def check_player(self, request_id, session, stars, attempts):
        if self.pending != request_id:
            return
        try:
            snapshot = self.read()
            if snapshot["session"] != session:
                self.pending = None
                self.update_player(snapshot)
                self.status.set("The game restarted. Stars were not confirmed; check the balance and try again.")
                return
            if snapshot["lastRequest"] == request_id:
                self.pending = None
                if snapshot["status"] == "Applied":
                    self.stars_dirty = False
                    self.update_player(snapshot)
                    self.status.set(f"Stars set to {stars:,}.")
                else:
                    self.update_player(snapshot)
                    self.status.set(snapshot["status"])
                return
        except (OSError, ValueError):
            pass
        if attempts > 0:
            self.window.after(400, lambda: self.check_player(request_id, session, stars, attempts - 1))
        else:
            self.pending = None
            self.refresh_player_controls()
            self.status.set("No reply. Check that Mori is still open.")

    def select_tamagochi(self, _event):
        selection = self.list.curselection()
        if self.pending is not None:
            self.list.selection_clear(0, "end")
            if self.selected in self.roster:
                self.list.selection_set(self.list_ids.index(self.selected))
            self.status.set("Wait for the current request before switching Tamagochi.")
            return
        if selection and self.pending is None:
            target = self.list_ids[selection[0]]
            if target == self.selected:
                return
            if target != self.selected and not self.guard_editor_navigation():
                self.list.selection_clear(0, "end")
                self.list.selection_set(self.list_ids.index(self.selected))
                return
            if self.snapshot is not None and self.snapshot.get("target") in self.roster:
                values, stats, relation = self.unrelated_draft()
                if values or stats or relation or self.dna_draft() or self.people_draft():
                    # Unsent edits belong to the Tamagochi they were typed for: never carried to another one.
                    self.discarded = self.snapshot["parameters"].get("Name", self.snapshot["target"])
            self.selected = target
            self.reload(force=True)

    def reload(self, force=False):
        if not force and not self.guard_editor_navigation():
            return
        try:
            snapshot = self.read()
            self.update_roster(snapshot)
            self.update_player(snapshot)
        except (OSError, ValueError):
            self.status.set("No game snapshot yet. Open Mori and click Read from game.")
            return
        if self.selected is None:
            self.status.set("Waiting for the Tamagochi list from Mori.")
            return
        if self.selected not in self.roster:
            self.show_empty_slot(snapshot)
            return
        self.snapshot = dict(session=snapshot["session"], target=self.selected,
                             parameters=self.roster[self.selected], statistics=self.statistics_rows.get(self.selected, {}),
                             personality=self.personality_rows.get(self.selected),
                             learnedPreferences=self.learned_rows.get(self.selected, {}),
                             placePreferences=self.place_rows.get(self.selected, {}),
                             socialPreferences=self.social_rows.get(self.selected, {}),
                             activityHabits=self.habit_rows.get(self.selected, {}),
                             dailyRhythm=self.rhythm_rows.get(self.selected, {}),
                             expression=self.expression_rows.get(self.selected),
                             relationships=self.relationship_rows.get(self.selected, []),
                             characters=self.people_rows.get(self.selected, {}).get("characters"),
                             sharedMemories=self.people_rows.get(self.selected, {}).get("sharedMemories"))
        tab_name = self.current_tab_name() or "General"
        for widget in self.tabs.winfo_children():
            widget.destroy()
        self.variables.clear()
        self.readonly_labels = {}
        self.stat_variables.clear()
        self.subject.set(self.snapshot["parameters"].get("Name", "Mori"))
        self.field_labels, self.field_controls = {}, {}
        self.pages = {}
        self.sections = {}
        for tab in TABS:
            if tab == "Experience":
                continue  # built by the learned-preference editor below
            if tab == "Personality":
                # The innate-trait editor fills the tab; individual values fold below it.
                self.personality_host = ttk.Frame(self.tabs)
                self.tabs.add(self.personality_host, text=tab)
                bottom = ttk.Frame(self.personality_host, padding=(6, 0))
                bottom.pack(side="bottom", fill="x")
                self.pages[tab] = type("Host", (), {"body": bottom})()
                continue
            if tab == "Diagnostics":
                # Read-only views owned by the executors, one section each (memory joins below).
                host = ttk.Frame(self.tabs, padding=(0, 4, 0, 0))
                self.tabs.add(host, text=tab)
                self.diagnostic_sections = ttk.Notebook(host)
                self.diagnostic_sections.pack(fill="both", expand=True)
                self.diagnostic_sections.enable_traversal()
                page = ScrollPage(self.diagnostic_sections)
                self.diagnostic_sections.add(page, text="Runtime values")
                self.pages[tab] = page
                continue
            page = ScrollPage(self.tabs)
            self.tabs.add(page, text=tab)
            self.pages[tab] = page
        # Every published parameter gets exactly one control (and one variable) in its tab.
        for name, value in self.snapshot["parameters"].items():
            row = PARAMETERS.get(name)
            tab, section = (row["tab"], row["section"]) if row else ("General", "Other published values")
            if tab == "Personality":
                section = "Individual preferences and values"  # one folded group under the trait editor
            self.add_field(self.section(tab, section, open_=tab != "Personality"), name, value, row)
        self.build_general_extras()
        self.build_statistics(self.section("Stats", "Statistics").body)
        self.build_reproduction()
        self.build_personality()
        self.build_people(self.section("Relationships", "With the hero and the heroine").body)
        self.build_relationships(self.section("Relationships", "With other Tamagochi").body)
        self.build_learned_preferences()
        self.build_toys_extras()
        self.build_lessons()
        self.build_health()
        self.build_dna()
        self.build_not_implemented()
        self.build_memory(self.diagnostic_sections)
        self.order_tabs()
        self.build_tab_bar()
        self.show_tab(tab_name)
        self.status.set("Edit the values you want to change. Applies to the running game.")
        self.refresh_header()
        self.mark_changes()
        if self.discarded:
            self.status.set(f"Unsaved edits of {self.discarded} were discarded (not sent, not carried over).")
            self.discarded = None

    # ---- G.2B layout helpers ----
    def place_sashes(self, _event=None):
        """Keeps the roster and the help panel narrow and gives the rest to the tabs at every size."""
        try:
            width = self.panes.winfo_width()
            if width < 50:
                return
            if getattr(self, "pane_width", None) == width:
                return
            self.pane_width = width
            left = 366 if width >= 1100 else 220 if width >= 900 else 165
            right = 260 if width >= 1100 else 210 if width >= 900 else 150
            self.panes.sashpos(0, left)
            self.panes.sashpos(1, max(left + 200, width - right))
        except tk.TclError:
            pass

    def set_help(self, text):
        self.help_text.configure(state="normal")
        self.help_text.delete("1.0", "end")
        head, _sep, rest = text.partition("\n\n")
        if rest and "\n" not in head and len(head) < 60:
            self.help_text.insert("1.0", head + "\n", "title")
            self.help_text.insert("end", rest)
        else:
            self.help_text.insert("1.0", text)
        self.help_text.configure(state="disabled")

    def show_help(self, name, row=None):
        self.help_name = name
        self.set_help(describe(name, row))

    def show_tab_help(self):
        name = self.current_tab_name()
        texts = {
            "General": "General: name, age, life stage, location and happiness of the selected Tamagochi.",
            "Stats": STAT_HELP, "Evolution": "Evolution: stage, specialization, Alignment, the progress of the present stage and the cocoons.",
            "Personality": "Innate personality traits (13). Changes are sent with their own Apply button.",
            "Experience": "Learned preferences and habits from real experience; biases are edited separately.",
            "Emotions": "Needs (hunger, fatigue, fun, social need) and the current mood (read-only).",
            "Relationships": "What it has with each playable character, and its affinity toward every other Tamagochi.",
            "Reproduction": "Courtship lifecycle (G.2A): accumulation → flowers → partner search → courtship → egg, "
                            "or the end of the readiness period without an egg.",
            "Lessons": LESSONS_HELP, "Health": HEALTH_HELP, "DNA": DNA_HELP,
            "Diagnostics": "Read-only runtime views owned by the game's executors: action, thought, route, reservations, "
                           "memory and physiology.",
        }
        if name and self.help_name is None:
            self.set_help(texts.get(name, NOT_IMPLEMENTED.get(name, ("", name))[1]))
        self.help_name = None

    def current_tab_name(self):
        try:
            return self.tabs.tab(self.tabs.select(), "text") if self.tabs.select() else None
        except tk.TclError:
            return None

    def show_tab(self, name):
        """Selects a tab (or a Diagnostics / Experience section) by its title."""
        for tab in self.tabs.tabs():
            if self.tabs.tab(tab, "text") == name:
                self.tabs.select(tab)
                return True
        for notebook, owner in ((getattr(self, "diagnostic_sections", None), "Diagnostics"),
                                (getattr(self, "experience_sections", None), "Experience")):
            if notebook is None or not notebook.winfo_exists():
                continue
            for tab in notebook.tabs():
                if notebook.tab(tab, "text") == name:
                    self.show_tab(owner)
                    notebook.select(tab)
                    return True
        return False

    def build_tab_bar(self):
        for button in self.tab_buttons:
            button.destroy()
        self.tab_buttons = []
        for tab in self.tabs.tabs():
            title = self.tabs.tab(tab, "text")
            button = ttk.Radiobutton(self.tab_bar, text=title, value=title, variable=self.tab_choice,
                                     style="Tab.Toolbutton", command=lambda t=title: self.show_tab(t))
            self.tab_buttons.append(button)
        self.tab_bar_width = None
        self.flow_tab_bar()
        self.sync_tab_bar()

    def flow_tab_bar(self):
        width = max(1, self.tab_bar.winfo_width())
        if getattr(self, "tab_bar_width", None) == width or not self.tab_buttons:
            return
        self.tab_bar_width = width
        # Each row flows on its own (a grid would share column widths between rows and overflow).
        x = y = height = 0
        for button in self.tab_buttons:
            need, tall = button.winfo_reqwidth(), button.winfo_reqheight()
            if x and x + need > width:
                x, y, height = 0, y + height + 2, 0
            button.place(x=x, y=y)
            x += need + 2
            height = max(height, tall)
        self.tab_bar.configure(height=y + height + 2)

    def sync_tab_bar(self):
        name = self.current_tab_name()
        if name:
            self.tab_choice.set(name)

    def order_tabs(self):
        """Only a tab that stands elsewhere is moved: Tk 8.6 may lay a notebook out for ever when a tab is moved
        before its first layout, so every page is put into its own place when it is made."""
        wanted = [title for title in TABS if any(self.tabs.tab(tab, "text") == title for tab in self.tabs.tabs())]
        for index, title in enumerate(wanted):
            tabs = self.tabs.tabs()
            place = next(i for i, tab in enumerate(tabs) if self.tabs.tab(tab, "text") == title)
            if place != index:
                self.tabs.insert(index, tabs[place])
        diagnostics = getattr(self, "diagnostic_sections", None)
        if diagnostics is not None:
            tabs = diagnostics.tabs()
            place = next((i for i, tab in enumerate(tabs) if diagnostics.tab(tab, "text") == "Runtime values"), None)
            if place is not None and place != len(tabs) - 1:
                diagnostics.insert("end", tabs[place])

    def section(self, tab, title, note=None, open_=True):
        key = (tab, title)
        if key not in self.sections:
            self.sections[key] = Section(self.pages[tab].body, title, open_=open_, note=note)
        return self.sections[key]

    def help_on(self, widget, name, row=None):
        for event in ("<FocusIn>", "<Enter>"):
            widget.bind(event, lambda _e, n=name, r=row: self.show_help(n, r), add="+")

    def help_text_on(self, widget, text):
        for event in ("<FocusIn>", "<Enter>"):
            widget.bind(event, lambda _e: self.set_help(text), add="+")

    def add_field(self, section, name, value, row):
        body = section.body
        r = section.next_row()
        label = ttk.Label(body, text=(row or {}).get("label", name))
        label.grid(row=r, column=0, sticky="w", pady=3, padx=(0, 10))
        self.help_on(label, name, row)
        self.field_labels[name] = label
        readonly = name in LEGACY or (row or {}).get("readonly", False)
        if isinstance(value, bool):
            var = tk.BooleanVar(value=value)
        else:
            var = tk.StringVar(value="" if value is None else str(value))
        self.variables[name] = var
        var.trace_add("write", lambda *_a: self.mark_changes())
        if readonly:
            control = ttk.Label(body, text=self.readonly_text(name, value), foreground=SOFT, wraplength=360)
            self.readonly_labels[name] = control
        elif isinstance(value, bool):
            control = ttk.Checkbutton(body, variable=var)
        elif row and row["kind"] == "choice":
            choices = tuple(row["choices"]) + (() if (value or "") in row["choices"] else (value or "",))
            control = ttk.Combobox(body, textvariable=var, state="readonly", values=choices, width=22)
        elif row and row["kind"] in ("float", "int") and row["range"] and row["range"][1] - row["range"][0] <= 1000:
            control = self.slider(body, var, row, name)
        else:
            control = ttk.Entry(body, textvariable=var, width=18)
        control.grid(row=r, column=1, sticky="w", pady=3)
        self.field_controls[name] = control
        self.help_on(control, name, row)
        for child in control.winfo_children():
            self.help_on(child, name, row)

    @staticmethod
    def readonly_text(name, value):
        return f"{value}" + (" (Personality — read-only adapter)" if name in LEGACY else " · read-only")

    def refresh_readonly(self):
        """Read-only values are never edited, so they follow the game live."""
        values = self.roster.get(self.selected) or {}
        for name, label in list(getattr(self, "readonly_labels", {}).items()):
            if not label.winfo_exists():
                del self.readonly_labels[name]
            elif name in values:
                text = self.readonly_text(name, values[name])
                if label.cget("text") != text:
                    label.configure(text=text)

    def slider(self, parent, var, row, name):
        """A numeric field and a slider that always show the same value."""
        frame = ttk.Frame(parent)
        low, high = row["range"]
        entry = ttk.Entry(frame, textvariable=var, width=9)
        entry.pack(side="left")
        number = tk.DoubleVar()
        syncing = [False]

        def parse(text):
            try:
                return float(text)
            except ValueError:
                return None

        def from_entry(*_):
            if syncing[0]:
                return
            value = parse(var.get())
            if value is not None and low <= value <= high:
                syncing[0] = True
                number.set(value)
                syncing[0] = False

        def from_scale(raw):
            if syncing[0]:
                return
            value = float(raw)
            syncing[0] = True
            var.set(str(int(round(value))) if row["kind"] == "int" else f"{value:.1f}")
            syncing[0] = False

        from_entry()
        var.trace_add("write", from_entry)
        scale = ttk.Scale(frame, from_=low, to=high, variable=number, command=from_scale, length=170)
        scale.pack(side="left", padx=(8, 4), fill="x", expand=True)
        ttk.Label(frame, text=f"{low}–{high}", foreground=SOFT).pack(side="left")
        return frame

    def text_block(self, section, variable, width=520):
        label = ttk.Label(section.body, textvariable=variable, wraplength=width, justify="left")
        label.grid(row=section.next_row(), column=0, columnspan=4, sticky="w", pady=4)
        section.body.bind("<Configure>", lambda e: label.configure(wraplength=max(260, e.width - 20)), add="+")
        return label

    def build_general_extras(self):
        info = self.section("General", "Where and what", open_=True)
        self.summary_text = tk.StringVar()
        self.text_block(info, self.summary_text)
        self.refresh_summary()
        life = self.section("General", "Life cycle")
        self.life_text = tk.StringVar()
        self.text_block(life, self.life_text)
        self.refresh_life_cycle()
        self.build_evolution()
        mood = self.section("Emotions", "Mood (read-only)", open_=True)
        self.expression_text = tk.StringVar()
        self.text_block(mood, self.expression_text)
        self.refresh_expression()

    def build_evolution(self):
        """G.9A: progress of the present stage, what decides the specialization, and the two cocoons."""
        if "Evolution" not in self.pages:
            return
        progress = self.section("Evolution", "Progress of evolution (live)", open_=True)
        self.evolution_text = tk.StringVar()
        self.text_block(progress, self.evolution_text)
        self.evolution_bar = ttk.Progressbar(progress.body, maximum=100, length=320)
        self.evolution_bar.grid(row=progress.next_row(), column=0, columnspan=4, sticky="w", pady=(2, 6))
        line = progress.next_row()
        self.grow_button = ttk.Button(progress.body, text="Start the growing-up cocoon…", command=lambda: self.apply_cocoon("grow"))
        self.grow_button.grid(row=line, column=0, sticky="w", padx=(0, 8))
        self.chaos_button = ttk.Button(progress.body, text="Start the Chaos cocoon…", command=lambda: self.apply_cocoon("chaos"))
        self.chaos_button.grid(row=line, column=1, sticky="w")
        self.refresh_evolution()

    def refresh_evolution(self):
        if not hasattr(self, "evolution_text") or not self.evolution_bar.winfo_exists():
            return
        data = getattr(self, "life_rows", {}).get(self.selected) or {}
        if "evolutionProgress" not in data:
            self.evolution_text.set("Unavailable: this game version publishes no evolution.")
            self.evolution_bar.configure(value=0)
            for button in (self.grow_button, self.chaos_button):
                button.configure(state="disabled")
            return
        percent = data["evolutionProgress"] * 100
        stage, cocoon = data["form"], data.get("cocoon")
        now = {"Egg": "hatching", "Child": "growing up", "Adult": "adult development", "Chaos": "complete"}[stage]
        if cocoon:
            now = ("Chaos" if cocoon == "chaos" else "growing-up") + f" cocoon, {data['cocoonSecondsLeft']:.1f} s left"
        practice = " · ".join(f"{name} {value}" for name, value in data["development"].items())
        rule = data["specializationRule"]
        lines = [f"Stage: {stage} · {now}",
                 f"Specialization: {data['specialization'] or 'not decided yet'}"
                 + ("" if data["specialization"] else f" (the cocoon would choose {data['dominantAbility']} now)"),
                 f"Practice (100 = one level): {practice}",
                 f"An ability stands out from {rule['floor']} (ten levels), clearly ahead of the next one.",
                 f"Alignment: {data['alignment']} ({data['alignmentValue']:+.1f}; Light from {data['alignmentThreshold']:.0f}, "
                 f"Dark from −{data['alignmentThreshold']:.0f})",
                 f"Chaos form in the garden: {data['chaosNatural']['Reason']}"]
        self.evolution_text.set("\n".join(lines))
        self.evolution_bar.configure(value=percent)
        self.grow_button.configure(state="normal" if stage == "Child" and not cocoon else "disabled")
        self.chaos_button.configure(state="normal" if data["chaosEditor"]["Available"] else "disabled")

    def apply_cocoon(self, kind):
        if self.selected not in self.roster or self.snapshot is None or self.pending is not None:
            return
        if not self.require_connection():
            return
        try:
            current = self.read()
            if current["session"] != self.snapshot["session"]:
                self.status.set("The game restarted. Read the new values first.")
                return
            name = self.snapshot["parameters"].get("Name", "this Pet")
            what = "take the Chaos form. It keeps its specialization and Alignment" if kind == "chaos" else \
                "grow up. Its specialization is decided for good when the cocoon opens"
            if not self.confirm("Start a cocoon", f"{name} will close in a cocoon and {what}. Start it now?"):
                self.status.set("The cocoon was not started.")
                return
            request_id = uuid4().hex
            command = self.directory / "tamagochi-editor-request.json"
            temporary = command.with_suffix(".tmp")
            request = {"session": current["session"], "id": request_id, "target": self.snapshot["target"], "evolution": {"cocoon": kind}}
            temporary.write_text(json.dumps(request, allow_nan=False), encoding="utf-8")
            temporary.replace(command)
            self.pending_other_draft = None
            self.pending_sections = set()
            self.pending = request_id
            self.status.set("Waiting for the game…")
            self.window.after(400, lambda: self.check(16))
        except (OSError, ValueError) as error:
            self.status.set(f"Could not send changes: {error}")

    def refresh_summary(self):
        if not hasattr(self, "summary_text"):
            return
        row = self.summary_rows.get(self.selected) or {}
        life = getattr(self, "life_rows", {}).get(self.selected) or {}
        self.summary_text.set(f"Stage: {row.get('stage') or life.get('stage', 'Unavailable')}\n"
                              f"Shell colour: {row.get('color') or 'Unavailable'}\n"
                              f"Last area: {row.get('location') or 'Unavailable'}\n"
                              f"ID: {self.selected}")

    def build_reproduction(self):
        state = self.section("Reproduction", "Lifecycle state (read-only)")
        self.reproduction_text = tk.StringVar()
        self.text_block(state, self.reproduction_text)
        family = self.section("Reproduction", "Offspring and parents (read-only)")
        self.family_text = tk.StringVar()
        self.text_block(family, self.family_text)
        self.refresh_reproduction()

    def refresh_reproduction(self):
        if not hasattr(self, "reproduction_text"):
            return
        data = self.courtship_rows.get(self.selected)
        garden = ((getattr(self, "navigation_rows", {}) or {}).get(self.selected) or {}).get("courtship") or {}
        if not data:
            self.reproduction_text.set("Unavailable: this game version publishes no courtship lifecycle.")
        else:
            lines = [f"Phase: {garden.get('phase') or data['phase']}",
                     f"Readiness: {data['readiness']:.1f} / 100 · blooming: {'yes' if data['blooming'] else 'no'}"]
            if data["blooming"]:
                lines.append(f"Period left: {data['secondsLeft']:.0f} s of game time (−{data['decayPerSecond']:.3f}/s, "
                             f"{data['bloomSeconds']:.0f} s per period)")
            elif data["phase"] == "Accumulating":
                lines.append(f"Ready in: {data['secondsToReady']:.0f} s (+{data['accumulationPerSecond']:.4f}/s)")
            if garden:
                lines.append(f"Flowers shown: {'yes' if garden.get('flowers') else 'no'} · in courtship: {'yes' if garden.get('paired') else 'no'}")
                lines.append(f"Garden totals: blooms {garden.get('started', 0)} · resumed {garden.get('resumed', 0)} · "
                             f"expired {garden.get('expired', 0)} · pairs {garden.get('pairs', 0)} "
                             f"(cancelled {garden.get('cancelledPairs', 0)}) · eggs {garden.get('eggs', 0)}")
                if garden.get("lastEvent"):
                    lines.append(f"Last garden event: {garden['lastEvent']}")
            self.reproduction_text.set("\n".join(lines))
        row = self.summary_rows.get(self.selected) or {}
        names = {key: values.get("Name", key) for key, values in self.roster.items()}
        parents = [names.get(p, p) for p in row.get("parents") or []]
        children = [names.get(c, c) for c in row.get("children") or []]
        self.family_text.set(f"Parents: {', '.join(parents) or 'unknown (bought or first egg)'}\n"
                             f"Children: {', '.join(children) or 'none'}\n"
                             "Their genes and the odds of the next egg are in DNA.")

    def build_toys_extras(self):
        pass

    # G.3A: learned skills (editable for implemented lessons) and the academy session (read-only).
    def build_lessons(self):
        self.skill_variables = {}
        self.skill_snapshot = {}
        if "Lessons" not in self.pages:
            return
        lessons = (getattr(self, "lesson_rows", {}) or {}).get(self.selected)
        skills = self.section("Lessons", "Learned skills", note="0 = not learned. A new level counts from the next song, drawing or dance.", open_=True)
        if not lessons:
            ttk.Label(skills.body, text="Unavailable: this game version publishes no lessons.",
                      foreground=AMBER).grid(row=skills.next_row(), column=0, sticky="w")
        else:
            for skill in lessons.get("skills", []):
                row = skills.next_row()
                ttk.Label(skills.body, text=f"{skill['title']} ({skill['category']})").grid(row=row, column=0, sticky="w", padx=(0, 12))
                if skill.get("implemented"):
                    var = tk.StringVar(value=str(skill["level"]))
                    spin = ttk.Spinbox(skills.body, from_=0, to=skill["maxLevel"], textvariable=var, width=6)
                    spin.grid(row=row, column=1, sticky="w")
                    self.skill_variables[skill["id"]] = (var, skill)
                    self.skill_snapshot[skill["id"]] = skill["level"]
                    note = f"of {skill['maxLevel']}" + (" · one-time lesson" if skill.get("oneTime") else "")
                    if skill.get("creative"):
                        note += f" · creative skill, 0 = cannot {skill['creative']['action']}"
                else:
                    ttk.Label(skills.body, text=f"{skill['level']}").grid(row=row, column=1, sticky="w")
                    note = f"of {skill['maxLevel']} · planned ({skill.get('stage') or 'later'}), not editable"
                ttk.Label(skills.body, text=note, foreground=SOFT).grid(row=row, column=2, sticky="w", padx=(8, 0))
        session = self.section("Lessons", "Tamagochi Academy (read-only)", open_=True)
        self.lesson_text = tk.StringVar()
        self.text_block(session, self.lesson_text)
        self.build_drawing_album()
        self.refresh_lessons()

    # G.5: the selected Tamagochi's drawing album (read-only): a list of kept drawings and the picture the game
    # rendered for each one (PNG in the profile's preview cache).
    def build_drawing_album(self):
        self.album_ids = []
        self.album_rows = []
        self.album_image = None
        album = self.section("Lessons", "Drawing album (read-only)", open_=True)
        self.album_summary = tk.StringVar()
        self.text_block(album, self.album_summary)
        row = album.next_row()
        self.album_list = tk.Listbox(album.body, height=8, width=34, exportselection=False)
        self.album_list.grid(row=row, column=0, columnspan=2, sticky="nw", pady=4)
        self.album_list.bind("<<ListboxSelect>>", lambda _e: self.show_album_drawing())
        self.album_picture = ttk.Label(album.body, text="")
        self.album_picture.grid(row=row, column=2, columnspan=2, sticky="nw", padx=(10, 0), pady=4)
        self.album_details = tk.StringVar()
        self.text_block(album, self.album_details)

    def drawing_rows(self):
        lessons = (getattr(self, "lesson_rows", {}) or {}).get(self.selected) or {}
        for skill in lessons.get("skills", []):
            drawing = (skill.get("creative") or {}).get("drawing")
            if drawing is not None:
                return drawing
        return None

    def refresh_drawing_album(self):
        if not hasattr(self, "album_list") or not self.album_list.winfo_exists():
            return
        drawing = self.drawing_rows()
        if drawing is None:
            self.album_summary.set("Unavailable: this game version publishes no drawings.")
            rows = []
        else:
            rows = drawing.get("album") or []
            self.album_summary.set(f"Finished drawings kept: {drawing.get('count', len(rows))} of {drawing.get('capacity', 120)}"
                                   + ("" if rows else " · nothing drawn yet"))
        ids = [r["id"] for r in rows]
        self.album_rows = rows
        if ids != self.album_ids:
            selected = self.selected_album_id()
            self.album_ids = ids
            self.album_list.delete(0, "end")
            for r in rows:
                self.album_list.insert("end", f"{r['title']} · level {r['level']}")
            if ids:
                index = ids.index(selected) if selected in ids else 0
                self.album_list.selection_set(index)
            self.show_album_drawing()

    def selected_album_id(self):
        chosen = self.album_list.curselection() if hasattr(self, "album_list") else ()
        return self.album_ids[chosen[0]] if chosen and chosen[0] < len(self.album_ids) else None

    def show_album_drawing(self):
        drawing_id = self.selected_album_id()
        row = next((r for r in self.album_rows if r["id"] == drawing_id), None)
        if row is None:
            self.album_image = None
            self.album_picture.configure(image="", text="")
            self.album_details.set("")
            return
        self.album_image = None
        preview = row.get("preview") or ""
        if preview and os.path.isfile(preview):
            try:
                self.album_image = tk.PhotoImage(file=preview)
            except tk.TclError:
                self.album_image = None
        if self.album_image is not None:
            self.album_picture.configure(image=self.album_image, text="")
        else:
            self.album_picture.configure(image="", text="Picture not ready yet.")
        hours, rest = divmod(int(max(0, row.get("createdAt", 0))), 3600)
        minutes, seconds = divmod(rest, 60)
        lines = [f"{row['title']} by {row.get('author') or '?'}",
                 f"Theme: {row.get('themeTitle') or row.get('theme')} · drawing level {row['level']}",
                 f"Drawn at garden time {hours:02d}:{minutes:02d}:{seconds:02d}"]
        if row.get("story"):
            lines.insert(1, row["story"])
        if row.get("memory"):
            lines.append(f"Remembering: {row['memory']}")
        self.album_details.set("\n".join(lines))

    def refresh_lessons(self):
        if not hasattr(self, "lesson_text"):
            return
        lessons = (getattr(self, "lesson_rows", {}) or {}).get(self.selected) or {}
        academy = getattr(self, "academy_row", None) or {}
        lines = []
        pupil = lessons.get("enrollment")
        if pupil:
            minutes, seconds = divmod(int(round(pupil["secondsLeft"])), 60)
            lines.append(f"Current lesson: {pupil['lessonTitle']} · booked level {pupil['level']} · seat {pupil['seat']}")
            lines.append(f"Progress: {pupil['progressSeconds']:.0f} / {pupil['lessonSeconds']:.0f} s "
                         f"({100*pupil['progressSeconds']/max(1, pupil['lessonSeconds']):.0f}%) · time left {minutes:02d}:{seconds:02d}")
            status = {"Learning": "Learning (cannot be taken home yet)",
                      "Completed": "Completed, waiting at school to be taken home"}.get(pupil["status"], pupil["status"])
            lines.append(f"Status: {status} · skill granted: {'yes' if pupil.get('granted') else 'not yet'}")
            lines.append(f"Garden home: {pupil.get('homeArea') or 'garden'}")
        elif lessons:
            lines.append("Not at school.")
        for skill in lessons.get("skills", []) if lessons else []:
            creative = skill.get("creative")
            if not creative:
                continue
            lines.append("")
            lines.append(f"{skill['title']}: level {skill['level']} of {creative['maxLevel']} · "
                         + ("performing now" if creative.get("performing") else "not performing"))
            drawing = creative.get("drawing")
            if drawing is not None:
                lines.append(f"  Mastery: {drawing.get('description', '')}")
                if skill["level"] > 0:
                    lines.append(f"  line accuracy {creative['accuracy']:.0%} · detail {creative['complexity']:.0%} · "
                                 f"confidence {creative['confidence']:.0%} · colour and expression {creative['expressiveness']:.0%}")
                active = drawing.get("active")
                if active:
                    lines.append(f"  Drawing now: {active['title']} (level {active['level']}) · {active['phase']} · "
                                 f"{100*active.get('progress', 0):.0f}% drawn")
                lines.append(f"  Finished drawings: {drawing.get('count', 0)}")
            elif creative.get("dance") is not None:
                # G.6: what the level means, every quality of the shared scale, the dance in progress.
                dance = creative["dance"]
                lines.append(f"  Mastery: {dance.get('description', '')}")
                if skill["level"] > 0:
                    lines.append(f"  accuracy {creative['accuracy']:.0%} · rhythm {creative['rhythm']:.0%} · length "
                                 f"{creative['length']:.0%} · complexity {creative['complexity']:.0%} · confidence "
                                 f"{creative['confidence']:.0%} · expressiveness {creative['expressiveness']:.0%}")
                    lines.append(f"  Favourite dance: {dance.get('favourite', '')}")
                active = dance.get("active")
                if active:
                    lines.append(f"  Dancing now: {active['title']} (level {active['level']}) · {active['phase']} · "
                                 f"{active['progress']:.0%}{' · sitting' if active.get('sitting') else ''} · watching {active.get('watchers', 0)}")
            elif skill["level"] > 0:
                lines.append(f"  accuracy {creative['accuracy']:.0%} · rhythm {creative['rhythm']:.0%} · phrase length "
                             f"{creative['length']:.0%} · confidence {creative['confidence']:.0%} · expressiveness {creative['expressiveness']:.0%}")
            if pupil and pupil.get("lessonId") == skill["id"]:
                lines.append(f"  {skill['title']} lesson in progress: booked level {pupil['level']}, "
                             f"{100*pupil['progressSeconds']/max(1, pupil['lessonSeconds']):.0f}% done")
        if academy:
            minutes, seconds = divmod(int(round(academy.get("nextChangeIn", 0))), 60)
            lines.append("")
            lines.append(f"Academy now teaches: {academy.get('currentTitle', '?')} · next change in {minutes:02d}:{seconds:02d}")
            lines.append(f"Pupils: {academy.get('pupils', 0)} of {academy.get('seats', 4)} · lesson "
                         f"{academy.get('lessonSeconds', 600)/60:.0f} min · rotation {academy.get('scheduleSeconds', 1800)/60:.0f} min")
        self.lesson_text.set("\n".join(lines) or "Unavailable: this game version publishes no academy.")
        self.refresh_drawing_album()

    # G.3B: health — the live record (read-only) and one confirmed change (illness / healthy, duration).
    def build_health(self):
        self.health_choice = None
        if "Health" not in self.pages:
            return
        current = self.section("Health", "Current health (live)", open_=True)
        self.health_text = tk.StringVar()
        self.text_block(current, self.health_text)
        change = self.section("Health", "Change health", open_=True)
        catalog = getattr(self, "health_catalog", None) or {}
        row = (getattr(self, "health_rows", {}) or {}).get(self.selected)
        if not catalog or row is None:
            ttk.Label(change.body, text="Unavailable: this game version publishes no health.",
                      foreground=AMBER).grid(row=change.next_row(), column=0, sticky="w")
            self.refresh_health()
            return
        self.health_ids = ["none"] + [i["id"] for i in catalog.get("illnesses", [])]
        titles = ["Healthy"] + [i["title"] for i in catalog.get("illnesses", [])]
        self.health_titles = dict(zip(self.health_ids, titles))
        line = change.next_row()
        ttk.Label(change.body, text="Illness").grid(row=line, column=0, sticky="w", padx=(0, 12))
        self.health_choice = tk.StringVar(value=self.health_titles.get(row.get("illness", "none"), "Healthy"))
        ttk.Combobox(change.body, textvariable=self.health_choice, values=titles, state="readonly", width=18).grid(row=line, column=1, sticky="w")
        line = change.next_row()
        low, high = catalog["editorMinDuration"] / 60, catalog["editorMaxDuration"] / 60
        ttk.Label(change.body, text="Total duration (min)").grid(row=line, column=0, sticky="w", padx=(0, 12))
        minutes = row["durationSeconds"] / 60 if row.get("ill") else (catalog["minDuration"] + catalog["maxDuration"]) / 120
        self.health_minutes = tk.StringVar(value=f"{minutes:.0f}")
        ttk.Spinbox(change.body, from_=low, to=high, textvariable=self.health_minutes, width=8).grid(row=line, column=1, sticky="w")
        ttk.Label(change.body, text=f"{low:.0f}–{high:.0f} min, counted from the start of the illness",
                  foreground=SOFT).grid(row=line, column=2, sticky="w", padx=(8, 0))
        self.health_snapshot = (row.get("illness", "none"), round(row.get("durationSeconds", 0)))
        line = change.next_row()
        self.health_button = ttk.Button(change.body, text="Apply health change…", command=self.apply_health)
        self.health_button.grid(row=line, column=0, columnspan=2, sticky="w", pady=(6, 0))
        self.refresh_health()

    def refresh_health(self):
        if not hasattr(self, "health_text"):
            return
        row = (getattr(self, "health_rows", {}) or {}).get(self.selected)
        if not row:
            self.health_text.set("Unavailable: this game version publishes no health.")
            return
        def span(seconds):
            seconds = max(0, int(round(seconds)))
            return f"{seconds // 60:d} min {seconds % 60:02d} s"
        lines = [f"Diagnosis: {row['title']}"]
        if row.get("ill"):
            lines.append(f"Ill for {span(row['illForSeconds'])} of {span(row['durationSeconds'])} · "
                         f"recovers by itself in {span(row['remainingSeconds'])} without treatment")
            lines.append(f"Symptom: {row.get('symptom', '')}")
            lines.append("Symptom now: " + (f"showing ({self.health_titles_for(row['symptomShowing'])})" if row.get("symptomActive")
                                            else f"not showing · next in about {span(row['nextSymptomIn'])}"))
            lines.append(f"Symptoms shown so far: {row.get('symptomsShown', 0)}")
        else:
            lines.append("No symptoms.")
            lines.append(f"Next onset check in {span(row['nextCheckIn'])} (check {row.get('checks', 0) + 1})")
        if row.get("protectedFor", 0) > 0:
            lines.append(f"After treatment/recovery: protected from a new illness for {span(row['protectedFor'])}")
        if row.get("lastIllness"):
            outcome = {"Treated": "treated by the doctor", "Recovered": "got well on its own",
                       "EditorCleared": "cleared in the editor"}.get(row.get("lastOutcome"), row.get("lastOutcome"))
            lines.append(f"Last illness: {self.health_titles_for(row['lastIllness'])} — {outcome}")
        lines.append(f"Doctor's examinations: {row.get('examinations', 0)} · health clock {span(row.get('activeSeconds', 0))}")
        self.health_text.set("\n".join(lines))

    def health_titles_for(self, illness):
        return (getattr(self, "health_titles", None) or {}).get(illness, illness)

    # Asked before a health change is sent (tests replace it).
    def confirm(self, title, text):
        return messagebox.askyesno(title, text, parent=self.window)

    def health_change(self):
        """The one health change of the form, or None when nothing changed (raises on invalid input)."""
        if getattr(self, "health_choice", None) is None:
            return None
        title = self.health_choice.get()
        illness = next((key for key, value in self.health_titles.items() if value == title), None)
        if illness is None:
            raise ValueError("Choose an illness or Healthy.")
        if illness == "none":
            return {"illness": "none"} if self.health_snapshot[0] != "none" else None
        try:
            minutes = float(str(self.health_minutes.get()).strip())
        except ValueError:
            raise ValueError("Illness duration must be a number of minutes.")
        catalog = self.health_catalog
        seconds = round(minutes * 60)
        if not catalog["editorMinDuration"] <= seconds <= catalog["editorMaxDuration"]:
            raise ValueError(f"Illness duration must be {catalog['editorMinDuration']/60:.0f}–{catalog['editorMaxDuration']/60:.0f} minutes.")
        if (illness, seconds) == self.health_snapshot:
            return None
        return {"illness": illness, "durationSeconds": seconds}

    def apply_health(self):
        if self.selected not in self.roster or self.snapshot is None or self.pending is not None:
            return
        if not self.require_connection():
            return
        try:
            change = self.health_change()
            if change is None:
                self.status.set("No health change to apply.")
                return
            current = self.read()
            if current["session"] != self.snapshot["session"]:
                self.status.set("The game restarted. Read the new values first.")
                return
            name = self.snapshot["parameters"].get("Name", "this Tamagochi")
            what = "make " + name + " healthy" if change["illness"] == "none" else \
                f"give {name} {self.health_titles_for(change['illness'])} for {change['durationSeconds'] / 60:.0f} min in total"
            if not self.confirm("Apply health change", f"Do you want to {what}? The running game applies it at once."):
                self.status.set("Health change cancelled.")
                return
            request_id = uuid4().hex
            command = self.directory / "tamagochi-editor-request.json"
            temporary = command.with_suffix(".tmp")
            request = {"session": current["session"], "id": request_id, "target": self.snapshot["target"], "health": change}
            temporary.write_text(json.dumps(request, allow_nan=False), encoding="utf-8")
            temporary.replace(command)
            self.pending_other_draft = None
            self.pending_sections = set()
            self.pending = request_id
            self.status.set("Waiting for the game…")
            self.window.after(400, lambda: self.check(16))
        except (OSError, ValueError) as error:
            self.status.set(f"Could not send changes: {error}")

    def skills_patch(self):
        changes = {}
        for skill_id, (var, skill) in getattr(self, "skill_variables", {}).items():
            raw = str(var.get()).strip()
            if not raw.lstrip("-").isdigit():
                raise ValueError(f"{skill['title']}: the level must be a whole number.")
            level = int(raw)
            if not 0 <= level <= skill["maxLevel"]:
                raise ValueError(f"{skill['title']}: level must be between 0 and {skill['maxLevel']}.")
            if level != self.skill_snapshot.get(skill_id):
                changes[skill_id] = level
        return changes

    def build_not_implemented(self):
        for tab, (title, text) in NOT_IMPLEMENTED.items():
            if tab not in self.pages:
                continue
            section = self.section(tab, title + " — Not implemented", note=text, open_=True)
            ttk.Label(section.body, text="Editing disabled", foreground=AMBER).grid(row=section.next_row(), column=0, sticky="w")

    def discard_edits(self):
        if self.pending is not None:
            return
        self.reload(force=True)
        self.status.set("Edits undone; values re-read from the game.")

    def selected_empty_slot(self):
        if not isinstance(self.selected, str) or not self.selected.startswith("empty:"):
            return None
        index = int(self.selected.split(":", 1)[1])
        row = getattr(self, "slot_rows", {}).get(index)
        return index if row is not None and row.get("Id") is None else None

    def show_empty_slot(self, snapshot):
        for widget in self.tabs.winfo_children():
            widget.destroy()
        self.variables.clear()
        self.readonly_labels = {}
        self.stat_variables.clear()
        self.snapshot = dict(session=snapshot["session"], target=self.selected, parameters={}, statistics={}, relationships=[])
        self.dna_vars, self.dna_original, self.field_labels, self.field_controls, self.sections, self.pages = {}, {}, {}, {}, {}, {}
        page = ttk.Frame(self.tabs, padding=20, style="Card.TFrame")
        self.tabs.add(page, text="Slot")
        self.build_tab_bar()
        index = self.selected_empty_slot()
        self.subject.set(f"Empty slot {index+1:02d}" if index is not None else "Unhatched egg")
        ttk.Label(page, text="Empty garden slot" if index is not None else "This egg has not hatched yet.").pack(anchor="w")
        if index is not None:
            self.create_button = ttk.Button(page, text="Create Tamagochi", command=lambda: self.create_tamagochi("tamagochi"),
                       state="normal" if self.slot_can_create and self.pending is None else "disabled")
            self.create_button.pack(anchor="w", pady=16)
        self.status.set("Right-click a free slot for New Tamagochi / New Egg." if index is not None else "This occupied egg slot cannot be overwritten.")

    def slot_menu(self, event):
        index = self.list.nearest(event.y)
        if index < 0 or index >= len(self.list_ids) or self.pending is not None:
            return
        bounds = self.list.bbox(index)
        if bounds is None or not bounds[1] <= event.y < bounds[1] + bounds[3]:
            return
        self.list.selection_clear(0, "end")
        self.list.selection_set(index)
        self.select_tamagochi(None)
        allowed = self.selected_empty_slot() is not None and self.slot_can_create and self.pending is None
        for entry in (0, 1):
            self.new_menu.entryconfigure(entry, state="normal" if allowed else "disabled")
        try:
            self.new_menu.tk_popup(event.x_root, event.y_root)
        finally:
            self.new_menu.grab_release()

    def create_tamagochi(self, kind):
        if self.pending is not None:
            return
        if not self.require_connection():
            return
        slot = self.selected_empty_slot()
        if slot is None or not self.slot_can_create or kind not in ("tamagochi", "egg"):
            self.status.set("Select an available empty garden slot.")
            return
        try:
            current = self.read()
            if not current.get("canCreate") or not any(r["Index"] == slot and r["Id"] is None for r in current.get("slots", [])):
                raise ValueError("Selected slot is no longer available.")
            if current["session"] != self.snapshot["session"]:
                raise ValueError("Game restarted. Read from game first.")
            request_id = uuid4().hex
            request = dict(session=current["session"], id=request_id, create=dict(slot=slot, kind=kind))
            command = self.directory / "tamagochi-editor-request.json"
            temporary = command.with_suffix(".tmp")
            temporary.write_text(json.dumps(request, allow_nan=False), encoding="utf-8")
            temporary.replace(command)
            self.pending = request_id
            self.pending_create = True
            if getattr(self, "create_button", None) is not None and self.create_button.winfo_exists():
                self.create_button.configure(state="disabled")
            self.pending_sections = set()
            self.pending_other_draft = None
            self.status.set("Waiting for the game to create this slot…")
            self.window.after(400, lambda: self.check(16))
        except (OSError, ValueError) as error:
            self.status.set(str(error))

    def build_special_marks(self, panel):
        scrollbar = ttk.Scrollbar(panel)
        scrollbar.pack(side="right", fill="y")
        body = tk.Text(panel, wrap="word", height=12, relief="flat",
                       yscrollcommand=scrollbar.set, padx=8, pady=6)
        body.pack(fill="both", expand=True)
        scrollbar.config(command=body.yview)
        rows = getattr(self, "special_mark_rows", {}).get(self.selected, [])
        for mark in rows:
            body.insert("end", f"{mark['Name']}  |  {mark['Category']}\n", "title")
            body.insert("end", f"{mark['Description']}\n")
            pet_id = mark.get("RelatedPetId")
            if pet_id:
                name = self.roster.get(pet_id, {}).get("Name")
                body.insert("end", f"Pet: {name} ({pet_id})\n" if name else f"Pet: {pet_id}\n")
            if mark.get("RelatedCharacterId"):
                body.insert("end", f"Character: {mark['RelatedCharacterId']}\n")
            if mark.get("EventOrMissionId"):
                body.insert("end", f"Event or mission: {mark['EventOrMissionId']}\n")
            body.insert("end", f"Recorded at {mark['EarnedAtSeconds']:,.0f} s of active life\n"
                               f"{mark['Circumstances']}\n\n")
        if not rows:
            body.insert("end", "No special marks yet.")
        body.tag_configure("title", font=("TkDefaultFont", 11, "bold"))
        body.config(state="disabled")

    def build_learned_preferences(self):
        page = ttk.Frame(self.tabs, padding=12)
        # Its own place at once (see order_tabs).
        names = [self.tabs.tab(tab, "text") for tab in self.tabs.tabs()]
        self.tabs.insert(next((i for i, name in enumerate(names) if name in TABS[TABS.index("Experience") + 1:]), "end"), page, text="Experience")
        section_choice = ttk.Combobox(page, state="readonly")
        section_choice.pack(fill="x", pady=(0, 4))
        sections = ttk.Notebook(page)
        sections.pack(fill="both", expand=True)
        sections.enable_traversal()
        self.experience_sections = sections
        self.prepare_learned_widgets()
        item_editor = ttk.Frame(sections)
        sections.add(item_editor, text="Item preferences")
        self.build_learned_page(item_editor, ("toys", "fruits"))
        panel = ttk.Frame(sections)
        sections.add(panel, text="Personality and items")
        places = ttk.Frame(sections, padding=6)
        sections.add(places, text="Garden places")
        self.build_place_preferences(places)
        partners = ttk.Frame(sections, padding=6)
        sections.add(partners, text="Social partners")
        self.build_social_preferences(partners)
        habits = ttk.Frame(sections, padding=6)
        sections.add(habits, text="Activity habits")
        habit_sections = ttk.Notebook(habits)
        habit_sections.pack(fill="both", expand=True)
        habit_history = ttk.Frame(habit_sections)
        habit_edit = ttk.Frame(habit_sections)
        habit_sections.add(habit_history, text="Real experience")
        habit_sections.add(habit_edit, text="Adjust Bias")
        self.build_activity_habits(habit_history)
        self.build_learned_page(habit_edit, ("habits",))
        rhythm = ttk.Frame(sections, padding=6)
        sections.add(rhythm, text="Daily rhythm")
        self.build_daily_rhythm(rhythm)
        marks = ttk.Frame(sections, padding=10)
        sections.add(marks, text="Special Marks")
        self.build_special_marks(marks)
        # G.2B: the read-only executor views live in Diagnostics.
        diagnostics = self.diagnostic_sections
        decisions = ttk.Frame(diagnostics, padding=6)
        diagnostics.insert(0, decisions, text="Action and decisions")
        navigation = ttk.Frame(diagnostics, padding=6)
        diagnostics.insert(1, navigation, text="Route")
        self.navigation_text = tk.StringVar()
        self.navigation_label = ttk.Label(navigation, textvariable=self.navigation_text, wraplength=440, justify="left")
        self.navigation_label.pack(anchor="w", fill="x")
        navigation.bind("<Configure>", lambda e: self.navigation_label.configure(wraplength=max(240,e.width-12)))
        self.refresh_navigation()
        social = ttk.Frame(diagnostics, padding=6)
        diagnostics.add(social, text="Social executors")
        self.casual_text = tk.StringVar()
        self.casual_label = ttk.Label(social, textvariable=self.casual_text, wraplength=440, justify="left")
        self.casual_label.pack(anchor="w", fill="x")
        # G.8: the last or current conflict of this Pet
        self.conflict_text = tk.StringVar()
        ttk.Label(social, textvariable=self.conflict_text, wraplength=440, justify="left").pack(anchor="w", pady=(8, 0))
        self.refresh_conflict()
        # G.8A: open conflicts and attempts to make up
        self.reconciliation_text = tk.StringVar()
        ttk.Label(social, textvariable=self.reconciliation_text, wraplength=440, justify="left").pack(anchor="w", pady=(8, 0))
        self.refresh_reconciliation()
        self.walk_text = tk.StringVar()
        walk_label = ttk.Label(social, textvariable=self.walk_text, wraplength=440, justify="left")
        walk_label.pack(anchor="w", fill="x", pady=(10, 0))
        social.bind("<Configure>", lambda e: (self.casual_label.configure(wraplength=max(240,e.width-12)), walk_label.configure(wraplength=max(240,e.width-12))))
        self.refresh_casual_social()
        self.refresh_companion_walk()
        voice_panel = ttk.Frame(diagnostics, padding=6)
        diagnostics.add(voice_panel, text="Voice")
        self.voice_text = tk.StringVar()
        ttk.Label(voice_panel, textvariable=self.voice_text, wraplength=650, justify="left").pack(anchor="w")
        self.refresh_voice()
        gestures = ttk.Frame(diagnostics, padding=6)
        diagnostics.add(gestures, text="Idle gestures")
        self.gesture_text = tk.StringVar()
        ttk.Label(gestures, textvariable=self.gesture_text, wraplength=660, justify="left").pack(anchor="w", pady=8)
        self.refresh_idle_gestures()
        self.decision_text = tk.StringVar()
        self.garden_decision_view = ttk.Combobox(decisions, state="readonly", width=27)
        self.garden_decision_view.pack(anchor="nw", pady=(0, 4))
        self.garden_decision_view.bind("<<ComboboxSelected>>", lambda _e: self.refresh_decisions())
        decision_panel = ttk.Frame(decisions)
        decision_panel.pack(fill="both", expand=True)
        decision_body = tk.Text(decision_panel, width=1, height=12, wrap="word", state="disabled")
        decision_scroll = ttk.Scrollbar(decision_panel, orient="vertical", command=decision_body.yview)
        decision_body.configure(yscrollcommand=decision_scroll.set)
        decision_scroll.pack(side="right", fill="y")
        decision_body.pack(side="left", fill="both", expand=True)

        def render_decision(*_args):
            current = self.decision_text.get()
            if not decision_body.winfo_exists():
                return  # an empty-slot page replaced the tabs
            if decision_body.get("1.0", "end-1c") == current:
                return
            position = decision_body.yview()[0]
            decision_body.configure(state="normal")
            decision_body.delete("1.0", "end")
            decision_body.insert("1.0", current)
            decision_body.configure(state="disabled")
            decision_body.yview_moveto(position)

        self.decision_text.trace_add("write", render_decision)
        self.refresh_decisions()
        section_choice.configure(values=[sections.tab(t, "text") for t in sections.tabs()])
        section_choice.current(0)
        section_choice.bind("<<ComboboxSelected>>", lambda _e: sections.select(section_choice.current()))
        sections.bind("<<NotebookTabChanged>>", lambda _e: section_choice.current(sections.index(sections.select())))
        ttk.Label(panel, text="Innate personality — read-only").pack(anchor="w")
        traits = self.snapshot.get("personality") or {}
        ttk.Label(panel, text=", ".join(f"{name}: {value}" for name, value in traits.items()), wraplength=690).pack(anchor="w", pady=(3, 10))
        data = self.snapshot.get("learnedPreferences") or {}
        favorites = data.get("fixedFavorites") or {}
        ttk.Label(panel, text="Fixed favorites").pack(anchor="w")
        ttk.Label(panel, text=" · ".join(f"{key}: {value}" for key, value in favorites.items()), wraplength=690).pack(anchor="w", pady=(3, 10))
        ttk.Label(panel, text="Learned preferences — read-only · active Tamagochi seconds").pack(anchor="w")
        table_frame = ttk.Frame(panel)
        table_frame.pack(fill="both", expand=True, pady=5)
        columns = ("group", "id", "bias", "count", "last", "fixed")
        table = ttk.Treeview(table_frame, columns=columns, show="headings", height=10)
        for key, title, width in zip(columns, ("Group", "Item type", "Effective bias", "Experiences", "Last credit (s)", "Fixed favorite"), (55, 175, 88, 78, 95, 80)):
            table.heading(key, text=title)
            table.column(key, width=width, minwidth=45)
        scroll = ttk.Scrollbar(table_frame, orient="vertical", command=table.yview)
        table.configure(yscrollcommand=scroll.set)
        scroll.pack(side="right", fill="y")
        table.pack(side="left", fill="both", expand=True)
        for entry in data.get("entries", []):
            last = entry.get("lastCreditSeconds")
            table.insert("", "end", values=(entry["group"], entry["id"], f"{entry['effectiveBias']:+.3f}", entry["experienceCount"], "—" if last is None else f"{last:.1f}", "Yes" if entry["fixedFavorite"] else ""))

    def refresh_companion_walk(self):
        if not hasattr(self, "walk_text"):
            return
        data = getattr(self, "walk_rows", {}).get(self.selected)
        if not data:
            self.walk_text.set("Companion walk — read-only\nUnavailable: no current runtime snapshot.")
            return
        tag = data.get("Tag")
        rows = [f"{key}: {value:.2f}" if isinstance(value, float) else f"{key}: {value}"
                for key, value in data.items() if key != "Tag"]
        if tag:
            rows.insert(0, f"Pet tag: {tag}")
        self.walk_text.set("Companion walk — read-only\n" + "\n".join(rows))

    def refresh_conflict(self):
        if not hasattr(self, "conflict_text"):
            return
        data = ((getattr(self, "navigation_rows", {}) or {}).get(self.selected) or {}).get("conflict")
        if not data:
            self.conflict_text.set("Pet conflicts — read-only\nUnavailable: no current garden snapshot.")
            return
        labels = {"Active": "Active", "Cause": "Cause", "Role": "Role", "Partner": "Partner", "Reply": "Reply of the other Pet",
                  "Shared": "Shared action (both quarrel)", "Reaction": "Reaction", "PartnerReaction": "Partner's reaction",
                  "Emotion": "Feeling", "PartnerEmotion": "Partner's feeling", "Elapsed": "Elapsed (s)",
                  "RelationshipChange": "Relationship change", "RecoverySeconds": "Recovery (s)",
                  "LastResult": "Last result", "LastOccasion": "Last occasion"}
        def show(value):
            return f"{value:.1f}" if isinstance(value, float) and value != int(value) else "—" if value == "" else str(value)
        self.conflict_text.set("Pet conflicts — read-only\n" + "\n".join(
            f"{label}: {show(data.get(key, 'Unavailable'))}" for key, label in labels.items()))

    def refresh_reconciliation(self):
        if not hasattr(self, "reconciliation_text"):
            return
        data = ((getattr(self, "navigation_rows", {}) or {}).get(self.selected) or {}).get("reconciliation")
        if not data:
            self.reconciliation_text.set("Pet reconciliation — read-only\nUnavailable: no current garden snapshot.")
            return
        lines = []
        for item in data.get("Open") or []:
            lines.append(f"Open conflict with {item.get('Partner')}: {item.get('Cause')}, {'quarrel' if item.get('Mutual') else 'one-sided'}, "
                         f"times {item.get('Times')}, relationship lost {item.get('Lost')}")
            lines.append(f"  Attempts {item.get('Attempts')} of {item.get('MaxAttempts')}, cool-off {item.get('CoolOffSeconds', 0):.0f} s, "
                         f"next attempt in {item.get('RetrySeconds', 0):.0f} s, fades in {item.get('FadesInSeconds', 0):.0f} s")
            lines.append(f"  Wish to make up {item.get('Desire', 0):.0%}, chance to avoid the partner {item.get('Avoidance', 0):.0%}")
        if not lines:
            lines.append("Open conflicts: none")
        if data.get("Partner"):
            lines.append(f"{'Attempt under way' if data.get('Active') else 'Last attempt'}: {data.get('Role')} with {data.get('Partner')}, {data.get('Phase')}")
            if data.get("Reaction") or data.get("PartnerReaction"):
                lines.append(f"  Reaction: {data.get('Reaction') or '—'} / partner: {data.get('PartnerReaction') or '—'}")
            lines.append(f"  Answer: {data.get('Reply') or '—'}, result: {data.get('Result')} ({data.get('SecondsAgo', 0):.0f} s ago)")
            lines.append(f"  Relationship change: {data.get('RelationshipChange', 0):+d} of {data.get('Lost', 0)} lost")
        else:
            lines.append("Last attempt: none yet")
        lines.append(f"Last thought: {data.get('LastOccasion') or '—'}")
        self.reconciliation_text.set("Pet reconciliation — read-only\n" + "\n".join(lines))

    def refresh_casual_social(self):
        if not hasattr(self, "casual_text"):
            return
        data = getattr(self, "casual_rows", {}).get(self.selected)
        if not data:
            self.casual_text.set("Casual social encounters — read-only\nUnavailable: no current garden executor snapshot.")
            return
        labels = {"Active": "Active", "InitiatorId": "Initiator ID", "PartnerId": "Partner ID", "Phase": "Phase", "Elapsed": "Elapsed (s)",
                  "Distance": "Distance", "CurrentAvailability": "Availability / last check", "LastCompletedPair": "Last completed pair (executor)",
                  "PairCooldownRemaining": "Pair cooldown (s)", "ActorCooldownRemaining": "Actor cooldown (s)", "LastCancellationReason": "Last cancellation reason",
                  "SuccessfulEncounters": "Successful encounters (executor)", "CancelledEncounters": "Cancelled encounters (executor)"}
        self.casual_text.set("Casual social encounters — read-only\n"+"\n".join(f"{label}: {data.get(key, 'Unavailable')}" for key,label in labels.items()))

    def refresh_decisions(self):
        if not hasattr(self, "decision_text"):
            return
        activity = getattr(self, "decision_rows", {}).get(self.selected) or {}
        decision = activity.get("LastDecision")
        lines = physiology_lines((getattr(self, "physiology_rows", {}) or {}).get(self.selected))
        navigation = getattr(self, "navigation_rows", {}).get(self.selected) or {}
        visual = navigation.get("visual") or {}
        if visual:
            lines.append(f"Pose · {visual.get('Pose')} · air phase {visual.get('AirPhase')}")
            if visual.get("RejectedPose"):
                lines.append(f"Rejected pose · {visual['RejectedPose']}")
            if visual.get("Visibility"):
                lines.append(f"Last sight check · {visual['Visibility']} · eyes {visual.get('SightEyes')}")
            if visual.get("AttentionOwner"):
                lines.append(f"Gaze · {visual['AttentionOwner']} · priority {visual['AttentionPriority']} · {visual['AttentionTarget']}")
                lines.append(f"Gaze token · {visual.get('AttentionToken')}")
            if visual.get("GripOwner"):
                lines.append(f"Hands · {visual['GripOwner']}")
            if visual.get("Symbol"):
                lines.append(f"Orb · {visual['Symbol']}")
        reservations = navigation.get("reservations") or {}
        for lease in reservations.get("Active", ()):
            key, owner = lease["Key"], lease["Owner"]
            lines.append(f"Reserved · {key['Kind']} · {key['Area']} / {key['Identity']} · {lease['Scope']}")
            lines.append(f"{owner['Executor']} · action {owner['ActionId']} · reservation {lease['ReservationId']} · {lease['Cleanup']}")
        if reservations.get("LastRefusal"):
            lines.append(f"Last reservation refusal · {reservations['LastRefusal']}")
        if navigation.get("heldItems"):
            lines.append("Held · " + ", ".join(navigation["heldItems"]))
        expedition = navigation.get("expedition") or {}
        lines.extend(shared_session_lines(navigation.get("shared") or expedition.get("shared") or {}, self.selected))
        lines.extend(expedition_lines(expedition))
        lifecycle = activity.get("lifecycle") or (expedition.get("companion") or {}).get("lifecycle") or {}
        active_action = lifecycle.get("Active")
        previous_action = lifecycle.get("Last")
        if active_action:
            lines.append(f"Runtime · {active_action['Type']} · {active_action['Id']} · {active_action['Owner']}")
            lines.append(f"{active_action['Phase']} · {active_action['Target']} · {active_action['Interruptibility']}")
            if active_action.get("ExecutionPhase"):
                lines.append(f"Executor phase · {active_action['ExecutionPhase']}")
            lines.append(active_action["StartReason"])
            if active_action.get("Navigation"):
                lines.append(f"Route · {active_action['Navigation']} · replans {active_action.get('NavigationReplans', 0)}")
            if active_action.get("PendingInterruption"):
                lines.append(f"Interruption pending · {active_action['PendingInterruption']}")
        if previous_action:
            lines.append(f"Runtime result · {previous_action['Type']} · {previous_action['Outcome']} · {previous_action['EndReason']}")
            lines.append(f"Cleanup · {previous_action['Cleanup']}")
        current = activity.get("SelectedActivity")
        if current is not None:
            executor = activity.get("CurrentExecutor") or "pending"
            lines.append(f"Active activity · {current} · {executor}")
        if activity.get("LastOutcome"):
            kind = activity.get("LastFinishedActivity")
            lines.append(f"Last activity outcome · {kind} · {activity['LastOutcome']} · {activity.get('LastOutcomeReason', '')}")
        thought = getattr(self, "thought_rows", {}).get(self.selected)
        if thought:
            profile = thought["Profile"]
            context = profile["Context"]
            lines.extend((
                f"{thought['State']} · {context['Action']} · {context['Reason']}",
                f"Duration {profile['Seconds']:.2f}s · remaining {thought['Remaining']:.2f}s",
                f"Initiative {profile['InitiativeAdjustment']:+.2f}s · personality {profile['PersonalityAdjustment']:+.2f}s",
                f"Novelty {context['Novelty']:.2f} · familiarity {context['Familiarity']:.2f} · risk {context['PerceivedRisk']:.2f}",
            ))
            reason = thought["EndReason"] or profile["DirectReason"]
            if reason:
                lines.append(reason)
            lines.append("")
        expedition = getattr(self, "expedition_decision_rows", {}).get(self.selected)
        garden = getattr(self, "garden_decision_rows", {}).get(self.selected) or {}
        snapshot = expedition
        view = getattr(self, "garden_decision_view", None)
        if view is not None and not view.winfo_exists():
            view = None  # an empty-slot page replaced the tabs
        if view is not None:
            choices = ("Expedition",) if expedition else ("Category", *sorted(garden))
            view.configure(values=choices)
            if view.get() not in choices:
                view.current(0)
            if not expedition:
                snapshot = garden.get(view.get())
        if snapshot:
            self.decision_text.set("\n".join(lines + self.describe_decision_snapshot(snapshot)))
            return
        if not decision:
            lines.append("No garden decision recorded for this Tamagochi.")
            self.decision_text.set("\n".join(lines))
            return
        selected = decision.get("Selected") or {}
        lines.append(f"Last choice · {selected.get('ActionId', 'None')}  |  {decision['Reason']}")
        for row in activity.get("DecisionScores", []):
            evaluation = row.get("Assessment") or {}
            option = evaluation.get("Option") or {}
            factors = evaluation.get("Factors") or {}
            name = option.get("ActionId", row["Availability"]["Activity"])
            target = option.get("TargetId")
            if target:
                name += f" → {target}"
            if option.get("Feasibility") == 0:
                lines.append(f"{name} · unavailable · {option.get('AvailabilityReason', '')}")
                continue
            lines.append(
                f"{name} · base {row['BaseScore']:.3f} (needs {factors.get('Need', 0):+.3f})  "
                f"personality {row['PersonalityAdjustment']:+.3f}  habit {row['HabitAdjustment']:+.3f}  "
                f"preference {factors.get('Preference', 0):+.3f}  experience {factors.get('Experience', 0):+.3f}\n"
                f"    rhythm {row['RhythmAdjustment']:+.3f}  repeat −{row['RepeatPenalty']:.3f}  "
                f"choice score {row['Score']:.3f}  Fickle {row['RandomVariation']:+.3f}"
            )
            perception = evaluation.get("Assessment")
            if perception:
                values = [f"{key.lower()} {perception[key]:.2f}" for key in ("Risk", "Success", "Difficulty")
                          if perception.get(key) is not None]
                if values:
                    lines.append("    Perceived " + " · ".join(values))
        self.decision_text.set("\n".join(lines))

    @staticmethod
    def describe_decision_snapshot(snapshot):
        picked = snapshot.get("Decision") or {}
        chosen = picked.get("Selected") or {}
        name = chosen.get("ActionId", "None")
        if chosen.get("TargetId"):
            name += f" → {chosen['TargetId']}"
        lines = [f"{snapshot['Context']} · {name} · {picked.get('Reason', '')}"]
        if snapshot.get("Status"):
            lines.append(f"Decision status · {snapshot['Status']}" + (f" · {snapshot['Outcome']}" if snapshot.get("Outcome") else ""))
        measure = snapshot.get("Measure")
        if measure:
            lines.append(measure)
        chance = snapshot.get("Probability")
        if chance is not None:
            lines.append(f"Absolute probability {chance:.1%}")
        variation = snapshot.get("Variation") or {}
        weights = snapshot.get("UsedWeights") or {}
        for row in snapshot.get("Options", []):
            option = row["Option"]
            name = option["ActionId"]
            target = option.get("TargetId")
            label = f"{name} → {target}" if target else name
            if option["Feasibility"] == 0:
                lines.append(f"{label} · unavailable · {option['AvailabilityReason']}")
                continue
            factors = row["Factors"]
            scores = " · ".join(f"{key.lower()} {factors[key]:+.3f}" for key in (
                "Baseline", "Need", "Personality", "Initiative", "Habit", "Preference", "Experience"))
            jitter = variation.get(name, 0)
            used = f" · draw weight {weights[target]:.5g}" if target in weights else ""
            lines.append(f"{label} · score {row['FinalScore'] + jitter:.4f}{used} · variation {jitter:+.3f}\n    {scores}")
            for title, data, keys in (
                ("Objective", option, ("DurationSeconds", "Difficulty", "Effort", "Risk", "PhysicalDanger", "EstimatedSuccess", "Novelty")),
                ("Perceived", row.get("Assessment") or {}, ("Difficulty", "Risk", "Success", "Confidence")),
            ):
                values = [f"{key} {data[key]:.2f}" for key in keys if data.get(key) is not None]
                if values:
                    lines.append(f"    {title} · " + " · ".join(values))
        return lines

    def refresh_navigation(self):
        if not hasattr(self, "navigation_text"):
            return
        data = getattr(self, "navigation_rows", {}).get(self.selected)
        if not data:
            self.navigation_text.set("Navigation — read-only\nUnavailable: no current garden navigation snapshot.")
            return
        wander = data.get("wander") or {}
        leisure = data.get("leisure") or {}
        lines = [f"Tamagochi ID: {self.selected}", f"Current activity: {data.get('activity', 'Unavailable')}",
                 f"Navigation owner: {data.get('owner', 'Unavailable')}"]
        labels = {"target": "Current target", "waypoint": "Current waypoint", "remainingWaypoints": "Remaining waypoints",
                  "status": "Route status", "replanReason": "Last replan reason", "cancelReason": "Last cancellation reason",
                  "noProgressTime": "No progress (s)", "detour": "Current detour", "detourSide": "Detour side", "blockedTime": "BlockedTime (s)", "stallTime": "Navigation stall (s)",
                  "replans": "Replans for this goal", "lastFailure": "Last navigation failure", "lastPick": "Last goal choice",
                  "reached": "Reached destinations", "safeCancels": "Safe cancellations", "totalReplans": "Total replans"}
        lines.append("Ground route")
        lines += [f"  {label}: {wander[key]}" for key, label in labels.items() if key in wander]
        leisure_labels = {"active": "Active", "destination": "Destination", "waypoint": "Current waypoint", "remainingWaypoints": "Remaining waypoints",
                          "detour": "Current detour", "stallTime": "Navigation stall (s)", "replans": "Replans for this waypoint",
                          "completed": "Completed routes", "safeCancels": "Safe cancellations", "lastFailure": "Last navigation failure", "outcome": "Last outcome"}
        if leisure:
            lines.append("Leisure route")
            lines += [f"  {label}: {leisure.get(key, 'Unavailable')}" for key, label in leisure_labels.items()]
        self.navigation_text.set("Navigation — read-only\n" + "\n".join(lines))

    def refresh_voice(self):
        if not hasattr(self, "voice_text"):
            return
        data = self.voice_rows.get(self.selected)
        if not data:
            self.voice_text.set("Voice and vocal reactions — read-only\nUnavailable: no active vocal executor.")
            return
        self.voice_text.set("Voice and vocal reactions — read-only · actual TamagochiVocal\n\n" + "\n".join(f"{key}: {value}" for key, value in data.items()))

    def refresh_idle_gestures(self):
        if not hasattr(self, "gesture_text"):
            return
        data = self.gesture_rows.get(self.selected)
        if not data:
            self.gesture_text.set("Idle gestures — read-only\nUnavailable: no active visual controller.")
            return
        self.gesture_text.set("Idle gestures — read-only · actual visual model\n\n" +
            f"Gesture: {data['CurrentIdleGesture']}\nElapsed: {data['GestureElapsed']:.2f}s / {data['GestureDuration']:.2f}s\n" +
            f"Next eligible attempt: {data['TimeUntilNextGesture']:.2f}s\nAmplitude: {data['CurrentGestureAmplitude']:.4f} rad\n\n" +
            f"Curious chance contribution: {data['CuriousContribution']:+.3f}\n" +
            f"Energetic chance contribution: {data['EnergeticContribution']:+.3f}\n" +
            f"Carefree chance contribution: {data['CarefreeContribution']:+.3f}\n" +
            f"Solitude pose adjustment: {data['SolitudePoseAdjustment']:.4f} rad\n\n" +
            f"Pose: {data['CurrentPose']}\nSuppressed: {data['Suppressed']}\nReason: {data['SuppressionReason'] or 'None'}\n" +
            f"Started: {data['Started']} · Completed: {data['Completed']}\n\n" +
            "Decorative only. No activity, needs, emotion or memory credit.")

    def refresh_expression(self):
        if not hasattr(self, "expression_text"):
            return
        data = self.expression_rows.get(self.selected)
        if not data:
            self.expression_text.set("Expression — read-only\nNo active visual model for this Tamagochi.")
            return
        self.expression_text.set("Expression — read-only · current live model\n\n" +
            self.face_summary(data) +
            f"Mood: {data['DominantEmotion']} · intensity: {data['EmotionIntensity']:.3f}\n" +
            f"Valence: {data['Valence']:.3f} · Arousal: {data['Arousal']:.3f}\n\n" +
            f"Expression: {data['CurrentExpression']}\nPose: {data['CurrentPose']}\nSource: {data['Source']}\n" +
            f"Personality multiplier: {data['AppliedPersonalityMultiplier']:.3f}\n" +
            f"Target visual intensity: {data['FinalVisualIntensity']:.3f}\nSmoothed intensity: {data['SmoothedVisualIntensity']:.3f}\n" +
            f"Blink: {data['BlinkAmount']:.3f}\nProtected animation: {data['ProtectedAnimation']}\n" +
            f"Mood suppression: {data['SuppressionReason'] or 'None'}\n\n" +
            "Visual state belongs to the active model; it is not saved or editable.")

    @staticmethod
    def face_summary(data):
        """G.5A: which face is shown, why, what controls it, for how long, and what the Tamagochi is doing.

        Read from the game's own expression layer; an older game version simply does not publish it."""
        if "Reason" not in data:
            return ""
        left = data.get("RemainingSeconds")
        return (f"Emotional state: {data.get('DominantEmotion') or 'Calm'}\n"
                f"Final face: {data['CurrentExpression']} · eyes: {data.get('EyePicture') or 'Open'}\n"
                f"Why: {data['Reason'] or 'No particular reason'}\n"
                f"Controlled by: {data.get('Controller') or 'Ordinary face'}\n"
                f"Time left: {'—' if left is None else f'{left:.1f} s'}\n"
                f"Active action: {data.get('ActiveAction') or 'None'}\n\n")

    def refresh_life_cycle(self):
        self.refresh_evolution()
        if not hasattr(self, "life_text"):
            return
        data = getattr(self, "life_rows", {}).get(self.selected)
        if not data:
            self.life_text.set("Life diagnostics unavailable")
            return
        self.life_text.set(f"Stage: {data['stage']} · Age: {data['ageYears']} years ({data['ageSeconds']:.1f} active seconds)\n"
                           f"Adult time: {data['adultSeconds']:.1f}s · Second evolution: {scale(data['secondEvolutionProgress'])}\n"
                           "Read-only diagnostics. Aging does not remove or reincarnate Tamagochi.")

    def build_daily_rhythm(self, panel):
        self.rhythm_text = tk.StringVar()
        ttk.Label(panel, textvariable=self.rhythm_text, wraplength=660, justify="left").pack(anchor="w", pady=8)
        self.refresh_daily_rhythm()

    def refresh_daily_rhythm(self):
        if not hasattr(self, "rhythm_text"):
            return
        data = self.rhythm_rows.get(self.selected, {})
        cycle = data.get("cycle") or {}
        phase = cycle.get("CurrentPhase", "Inactive")
        if isinstance(phase, int):
            phase = ("Dawn", "Day", "Dusk", "Night")[phase]
        lines = ["Daily rhythm — read-only · shared garden time", ""]
        if data.get("active"):
            lines += [f"Garden: {data['gardenSeconds']:.1f}s · cycle: {cycle['CyclePosition']:.2f}/600 · {phase}",
                      f"Daylight: {cycle['DaylightIntensity']:.3f} · Night: {cycle['NightIntensity']:.3f}"]
        else:
            lines += ["Inactive outside permanent gardens"]
        lines += [f"Personal phase offset: {data.get('personalPhaseOffset', 0):+.2f}s", f"Energy: {data.get('energy', 0):.1f}",
                  (data.get("restEligibility") or {}).get("Reason", "Waiting for game context"),
                  "Last safe-place probe: " + data.get("safePlace", "Not available"), "", "Activity       Rhythm adjustment"]
        for row in data.get("adjustments", []):
            lines.append(f"{row['Activity']:<14} {row['Adjustment']:+.4f}")
        lines += ["", "Current learned habits (unchanged)"]
        for row in (data.get("habits") or {}).get("entries", []):
            lines.append(f"{row['activity']}: {row['effectiveBias']:+.4f}")
        lines += ["", "Night rest also requires a safe, free dry place.", "No required schedule. Needs remain authoritative."]
        self.rhythm_text.set("\n".join(lines))

    def build_activity_habits(self, panel):
        data = self.snapshot.get("activityHabits") or {}
        ttk.Label(panel, text="Learned activity habits — read-only · active Tamagochi seconds").pack(anchor="w")
        credit = data.get("LastCreditTime")
        ttk.Label(panel, text=f"Last credit: {data.get('LastCreditedCategory') or 'None'} · {'—' if credit is None else f'{credit:.1f}s'}\nLast rejected credit: {data.get('LastRejectedReason', 'None')}", wraplength=670).pack(anchor="w", pady=8)
        columns = ("activity", "bias", "count", "credit", "update")
        table = ttk.Treeview(panel, columns=columns, show="headings", height=5)
        for key, label, width in zip(columns, ("Activity", "Effective bias", "Experiences", "Last credit (s)", "Last update (s)"), (125, 125, 100, 125, 125)):
            table.heading(key, text=label)
            table.column(key, width=width, minwidth=70)
        table.pack(fill="both", expand=True)
        for row in data.get("entries", []):
            table.insert("", "end", values=(row["activity"], f"{row['effectiveBias']:+.4f}", row["experienceCount"], "—" if row["lastCreditSeconds"] is None else f"{row['lastCreditSeconds']:.1f}", "—" if row["lastUpdateSeconds"] is None else f"{row['lastUpdateSeconds']:.1f}"))
        ttk.Label(panel, text="Only completed Play, Socialize and Leisure can teach habits. Needs and availability remain authoritative.", wraplength=670).pack(anchor="w", pady=6)

    def build_social_preferences(self, panel):
        data = self.snapshot.get("socialPreferences") or {}
        ttk.Label(panel, text="Directional relationships + personal memories · read-only", wraplength=670).pack(anchor="w")
        ttk.Label(panel, text=f"Last activity: {data.get('lastInteraction', 'None')}\nLast choice: {data.get('lastChosenPartner') or 'None'}\nLast completed partner: {data.get('lastCompletedPartner') or 'None'}", wraplength=670).pack(anchor="w", pady=8)
        columns = ("id", "name", "score", "status", "memory", "relationship", "experience", "weight", "last", "available")
        table = ttk.Treeview(panel, columns=columns, show="headings", height=9)
        for key, label, width in zip(columns, ("Partner ID", "Name", "Relation", "Status", "PartnerBias", "Rel. part", "Memory part", "Partner weight", "Last final weight", "Eligible at last scan"), (210, 105, 60, 100, 85, 75, 85, 100, 110, 130)):
            table.heading(key, text=label)
            table.column(key, width=width, minwidth=50, stretch=False)
        scroll = ttk.Scrollbar(panel, orient="horizontal", command=table.xview)
        table.configure(xscrollcommand=scroll.set)
        table.pack(fill="both", expand=True)
        scroll.pack(fill="x")
        for row in data.get("partners", []):
            score, last = row["score"], row.get("lastSelection")
            table.insert("", "end", values=(row["id"], row["name"], score["Relationship"], score["Status"], f"{score['PartnerBias']:+.3f}", f"{score['RelationshipContribution']:+.3f}", f"{score['MemoryContribution']:+.3f}", f"{score['PartnerWeight']:.3f}", "—" if last is None else f"{last['FinalWeight']:.3f}", "Unknown" if last is None else "Yes" if last["Available"] else "No"))
        ttk.Label(panel, text="Partner weight excludes distance and temporary repetition. Eligibility is an observation, not a reservation.", wraplength=670).pack(anchor="w", pady=6)
        # U.7: the shared eligibility filter of the last choice, the last refusal and the social journal.
        eligibility = data.get("eligibility") or []
        filtered = "; ".join(f"{row['Id']}: {row['Reason']}" for row in eligibility) or "None"
        ttk.Label(panel, text=f"Last filter ({data.get('lastContext') or '—'}): {filtered}\nLast refusal: {data.get('lastRefusal') or 'None'}", wraplength=670).pack(anchor="w", pady=4)
        journal = ttk.Treeview(panel, columns=("clock", "kind", "activity", "partner", "detail"), show="headings", height=5)
        for key, label, width in (("clock", "Memory clock (s)", 110), ("kind", "Event", 90), ("activity", "Activity", 110), ("partner", "Partner", 150), ("detail", "Detail", 210)):
            journal.heading(key, text=label)
            journal.column(key, width=width, minwidth=50, stretch=False)
        journal.pack(fill="both", expand=True)
        for row in data.get("journal") or []:
            journal.insert("", "end", values=(f"{row['Clock']:.1f}", row["Kind"], row["Activity"], row["Partner"], row["Detail"]))

    def build_place_preferences(self, panel):
        data = self.snapshot.get("placePreferences") or {}
        current = data.get("current") or {}
        ttk.Label(panel, text="Leisure destinations of Mori Garden and Coastal Cove · memory-derived · read-only").pack(anchor="w")
        ttk.Label(panel, text=f"Current: {current.get('CurrentId') or 'None'}\nLast outcome: {current.get('Outcome', 'None')}\nRecent route: {current.get('RecentRoute') or 'None'} · Recent sky: {current.get('RecentSky') or 'None'}", wraplength=680).pack(anchor="w", pady=8)
        columns = ("id", "type", "available", "learned", "spatial", "total", "weight")
        table = ttk.Treeview(panel, columns=columns, show="headings", height=9)
        for key, label, width in zip(columns, ("Destination", "Type", "Available", "Learned", "Spatial", "Total", "Weight"), (210, 45, 65, 65, 65, 65, 60)):
            table.heading(key, text=label)
            table.column(key, width=width, minwidth=40)
        table.pack(fill="both", expand=True)
        for item in data.get("destinations", []):
            table.insert("", "end", values=(item["Id"], str(item["Type"]), "Yes" if item["Available"] else "No", f"{item['LearnedBias']:.3f}", f"{item['SpatialBias']:+.3f}", f"{item['TotalBias']:+.3f}", f"{item['SelectionWeight']:.3f}"))
        ttk.Label(panel, text="Availability comes from the active leisure executor; no targets are unlocked here.", wraplength=680).pack(anchor="w", pady=6)

    def build_statistics(self, panel):
        for child in panel.winfo_children():
            child.destroy()
        for column, text in enumerate(("Ability", "Grade", "Level / 99", "Points", "Progress / 99", "Points (slider)")):
            ttk.Label(panel, text=text).grid(row=0, column=column, padx=5, pady=8)
        # Fields keep their size in a narrow window; only the slider column gives way.
        for column in range(5):
            panel.columnconfigure(column, weight=0, minsize=0)
        panel.columnconfigure(5, weight=1, minsize=60)
        for row, (name, values) in enumerate(self.snapshot["statistics"].items(), 1):
            hidden = name in ("Luck", "Intelligence")
            limit = 4000 if hidden else 3266
            ttk.Label(panel, text=name + (" (hidden)" if hidden else "")).grid(row=row, column=0, sticky="w")
            variables = {}
            for column, key in enumerate(("Grade", "Level", "Points", "Progress"), 1):
                value = values[key]
                var = tk.StringVar(value="EDCBAS"[value] if key == "Grade" and not hidden else str(value))
                variables[key] = var
                var.trace_add("write", lambda *_a: self.mark_changes())
                if key == "Grade" and not hidden:
                    control = ttk.Combobox(panel, textvariable=var, values=tuple("EDCBAS"), state="readonly", width=4)
                else:
                    maximum = (255 if hidden else 5) if key == "Grade" else limit if key == "Points" else 99
                    control = ttk.Spinbox(panel, textvariable=var, from_=0, to=maximum, width=6)
                control.grid(row=row, column=column, padx=5, pady=5)
                if hasattr(self, "help_text"):
                    for event in ("<FocusIn>", "<Enter>"):
                        control.bind(event, lambda _e, n=name, k=key: self.set_help(
                            f"{n} · {k}\n\n{STAT_FIELDS[k]}\n\n{STAT_HELP}"), add="+")
            # G.2B: the Points slider shows the same value as the Points field (never Level or Grade).
            self.stat_slider(panel, variables["Points"], limit).grid(row=row, column=5, padx=7, sticky="ew")
            self.stat_variables[name] = variables
        row = len(self.stat_variables) + 1
        ttk.Label(panel, text="Points determine ability. Level and grade do not directly set strength. Max: 3266 (Luck and Intelligence 4000).",
                  wraplength=560).grid(row=row, column=0, columnspan=6, sticky="w", pady=14)
        preset = ttk.Frame(panel)
        preset.grid(row=row+1, column=0, columnspan=6, sticky="w")
        for grade in ("E", "C", "S"):
            ttk.Button(preset, text=f"Run Lv99 / {grade}", command=lambda g=grade: self.stat_preset(g)).pack(side="left", padx=4)
        ttk.Label(panel, text="Presets change fields only. Click Apply changes to send them.").grid(row=row+2, column=0, columnspan=6, sticky="w", pady=8)

    def stat_slider(self, panel, var, limit):
        number = tk.DoubleVar()
        syncing = [False]

        def from_entry(*_):
            if syncing[0]:
                return
            try:
                value = int(var.get())
            except ValueError:
                return
            if 0 <= value <= limit:
                syncing[0] = True
                number.set(value)
                syncing[0] = False

        def from_scale(raw):
            if not syncing[0]:
                syncing[0] = True
                var.set(str(int(round(float(raw)))))
                syncing[0] = False

        from_entry()
        var.trace_add("write", from_entry)
        return ttk.Scale(panel, from_=0, to=limit, variable=number, command=from_scale, length=150)

    def stat_preset(self, grade):
        fields = self.stat_variables.get("Run")
        if fields:
            for key, value in dict(Grade=grade, Level=99, Points=99*(13+3*"EDCBAS".index(grade)), Progress=0).items():
                fields[key].set(str(value))

    def statistics_patch(self):
        changes = {}
        for name, fields in self.stat_variables.items():
            hidden = name in ("Luck", "Intelligence")
            values = {key: ("EDCBAS".index(var.get()) if key == "Grade" and not hidden else int(var.get())) for key, var in fields.items()}
            maximum = 4000 if hidden else 3266
            if not (0 <= values["Grade"] <= (255 if hidden else 5) and 0 <= values["Level"] <= 99 and 0 <= values["Points"] <= maximum and 0 <= values["Progress"] <= 99):
                raise ValueError(f"{name}: value outside the displayed limits.")
            if values["Level"] == 0 and values["Points"] != 0:
                raise ValueError(f"{name}: level zero has zero points.")
            old = self.snapshot["statistics"][name]
            unchanged_baseline = all(values[key] == old[key] for key in ("Grade", "Level", "Points"))
            lower = max(0, values["Level"]-1)*11
            upper = min(maximum, (400 if hidden else 326) + values["Level"]*(15+3*values["Grade"]))
            if not unchanged_baseline and not lower <= values["Points"] <= upper:
                raise ValueError(f"{name}: points do not fit this level/grade. Use a preset.")
            if values != self.snapshot["statistics"][name]:
                changes[name] = values
        return changes

    PEOPLE_FIELDS = (("bond", "Bond", int, 0, 100_000, "Attachment. Care, meals and presents from this character raise it; 6 is enough to answer their call, 25 makes a friend, 70 a devoted one."),
                     ("affection", "Affection", float, -100, 100, "How much the Pet likes this character. At -20 and below it is wary of them."),
                     ("trust", "Trust", float, -100, 100, "Hurt more by one bad moment than one good moment mends. At -20 and below the Pet is wary; at -50 it no longer comes when called."),
                     ("familiarity", "Familiarity", float, 0, 100, "How well the Pet knows this character, liked or not. Below 5 they are strangers."),
                     ("good", "Good moments", int, 0, 1_000_000, "How many pleasant moments there have been with this character."),
                     ("bad", "Bad moments", int, 0, 1_000_000, "How many unpleasant moments there have been with this character."))

    def build_people(self, parent):
        """One card for each playable character. Editing one never changes another."""
        self.people_variables = {}
        rows = self.snapshot.get("characters") or []
        panel = ttk.Frame(parent)
        panel.grid(row=parent.grid_size()[1], column=0, columnspan=4, sticky="ew")
        if not rows:
            ttk.Label(panel, text="This version of the game does not tell its characters apart.").pack(anchor="w")
            return
        for index, person in enumerate(rows):
            card = ttk.LabelFrame(panel, text=person["title"] + ("  (playing now)" if person.get("active") else ""), padding=10)
            card.grid(row=index // 2, column=index % 2, sticky="nsew", padx=(0, 10), pady=(0, 10))
            answers = "answers the call" if person.get("answersCall") else "does not answer the call"
            ttk.Label(card, text=f"{person['attitude']}  ·  {answers}").grid(row=0, column=0, columnspan=2, sticky="w", pady=(0, 6))
            fields = self.people_variables[person["id"]] = {}
            for line, (key, title, kind, low, high, about) in enumerate(self.PEOPLE_FIELDS, 1):
                label = ttk.Label(card, text=title)
                label.grid(row=line, column=0, sticky="w", pady=2, padx=(0, 10))
                var = tk.StringVar(value=self.person_text(person, key, kind))
                box = ttk.Spinbox(card, from_=low, to=high, textvariable=var, width=9)
                box.grid(row=line, column=1, sticky="w", pady=2)
                text = f"{title} · {person['title']}\n\n{about}\n\nRange {low} to {high}."
                self.help_text_on(label, text)
                self.help_text_on(box, text)
                fields[key] = var
            ttk.Label(card, text="Memories of their own").grid(row=8, column=0, columnspan=2, sticky="w", pady=(8, 2))
            self.memory_lines(card, person.get("memories")).grid(row=9, column=0, columnspan=2, sticky="w")
        shared = self.snapshot.get("sharedMemories") or []
        if shared:
            box = ttk.LabelFrame(panel, text="Shared memories: from before the two were told apart", padding=10)
            box.grid(row=len(rows) // 2 + 1, column=0, columnspan=2, sticky="ew", padx=(0, 10), pady=(0, 10))
            self.memory_lines(box, shared).pack(anchor="w")

    @staticmethod
    def memory_lines(parent, rows):
        lines = [("+ " if row["valence"] > 0 else "– " if row["valence"] < 0 else "· ") + row["description"]
                 + (f"  ×{row['occurrences']}" if row.get("occurrences", 1) > 1 else "") for row in (rows or [])[:6]]
        return ttk.Label(parent, text="\n".join(lines) if lines else "None yet", wraplength=330, justify="left")

    @staticmethod
    def person_text(person, key, kind):
        value = person[key]
        return str(int(value)) if kind is int else f"{value:.1f}".rstrip("0").rstrip(".") if value else "0"

    def people_draft(self):
        """The typed texts that differ from the game: {character: {field: text}}."""
        draft = {}
        for person in (self.snapshot or {}).get("characters") or []:
            fields = getattr(self, "people_variables", {}).get(person["id"], {})
            for key, _title, kind, *_rest in self.PEOPLE_FIELDS:
                if key in fields and fields[key].get().strip() != self.person_text(person, key, kind):
                    draft.setdefault(person["id"], {})[key] = fields[key].get()
        return draft

    def restore_people_draft(self, draft):
        for who, fields in (draft or {}).items():
            for key, text in fields.items():
                if who in self.people_variables:
                    self.people_variables[who][key].set(text)

    def people_patch(self):
        patch = {}
        titles = {person["id"]: person["title"] for person in self.snapshot.get("characters") or []}
        rules = {key: (title, kind, low, high) for key, title, kind, low, high, _about in self.PEOPLE_FIELDS}
        for who, fields in self.people_draft().items():
            for key, text in fields.items():
                title, kind, low, high = rules[key]
                try:
                    value = kind(text)
                except ValueError:
                    raise ValueError(f"{title} of the {titles[who]} must be a {'whole ' if kind is int else ''}number.") from None
                if not low <= value <= high:
                    raise ValueError(f"{title} of the {titles[who]} must be between {low} and {high}.")
                patch.setdefault(who, {})[key] = value
        return patch

    def build_relationships(self, parent=None):
        if parent is None:
            panel = ttk.Frame(self.tabs, padding=12)
            self.tabs.add(panel, text="Relationships")
        else:
            panel = ttk.Frame(parent)
            panel.grid(row=parent.grid_size()[1], column=0, columnspan=4, sticky="ew")
        rows = self.snapshot["relationships"]
        if not rows:
            self.relationship_peer = None
            ttk.Label(panel, text="No other hatched Tamagochi.").pack(anchor="w")
            return
        ttk.Label(panel, text="Choose a Tamagochi to inspect").pack(anchor="w")
        picker = ttk.Combobox(panel, values=tuple(row["name"] for row in rows), state="readonly", width=32)
        picker.pack(anchor="w", pady=(4, 12))
        self.relation_status = tk.StringVar()
        ttk.Label(panel, textvariable=self.relation_status).pack(anchor="w")
        self.relation_meter = tk.DoubleVar(value=100)
        ttk.Progressbar(panel, maximum=200, length=350, variable=self.relation_meter).pack(anchor="w", pady=(8, 0))
        ttk.Label(panel, text="Hate                         Neutral                         Love").pack(anchor="w", pady=(0, 8))
        controls = ttk.LabelFrame(panel, text="Details", padding=10)
        controls.pack(anchor="w", fill="x", pady=6)
        self.relation_met = tk.BooleanVar()
        ttk.Checkbutton(controls, text="Introduced", variable=self.relation_met).pack(side="left", padx=(0, 15))
        self.relation_score = tk.StringVar()
        ttk.Label(controls, text="Affinity").pack(side="left")
        ttk.Spinbox(controls, from_=-100, to=100, textvariable=self.relation_score, width=6).pack(side="left", padx=7)
        self.relation_score.trace_add("write", self.update_relation_meter)

        def select_peer(_event=None):
            index = picker.current()
            if index < 0:
                return
            row = rows[index]
            self.relationship_peer = row["id"]
            self.relation_status.set(row["status"])
            self.relation_met.set(row["met"])
            self.relation_score.set(str(row["score"]))

        picker.bind("<<ComboboxSelected>>", select_peer)
        picker.current(next((i for i, row in enumerate(rows) if row["id"] == self.relationship_peer), 0))
        select_peer()

    def update_relation_meter(self, *_args):
        try:
            self.relation_meter.set(max(-100, min(100, int(self.relation_score.get()))) + 100)
        except ValueError:
            pass

    def unrelated_draft(self):
        values = {k: var.get() for k, var in self.variables.items() if k not in LEGACY and var.get() != (self.snapshot["parameters"][k] if isinstance(self.snapshot["parameters"][k], bool) else str(self.snapshot["parameters"][k] if self.snapshot["parameters"][k] is not None else ""))}
        stats = {}
        for name, fields in self.stat_variables.items():
            for key, var in fields.items():
                old = self.snapshot["statistics"][name][key]
                expected = "EDCBAS"[old] if key == "Grade" and name not in ("Luck", "Intelligence") else str(old)
                if var.get() != expected:
                    stats[(name, key)] = var.get()
        relation = None
        old = next((r for r in self.snapshot["relationships"] if r["id"] == self.relationship_peer), None)
        if old and (self.relation_met.get() != old["met"] or self.relation_score.get() != str(old["score"])):
            relation = (self.relation_met.get(), self.relation_score.get())
        return values, stats, relation

    def restore_unrelated_draft(self, draft):
        values, stats, relation = draft
        for key, value in values.items():
            if key in self.variables:
                self.variables[key].set(value)
        for (name, key), value in stats.items():
            if name in self.stat_variables:
                self.stat_variables[name][key].set(value)
        if relation:
            self.relation_met.set(relation[0])
            self.relation_score.set(relation[1])

    def apply(self, personality_only=False, learned_only=False, drafts_only=False):
        if self.selected not in self.roster:
            self.status.set("Select a Tamagochi before editing.")
            return
        if self.snapshot is None or self.pending is not None:
            return
        if not self.require_connection():
            return
        if self.snapshot["target"] != getattr(self, "selected", self.snapshot["target"]):
            self.status.set("Selected Tamagochi changed. Read its values before applying.")
            return
        try:
            current = self.read()
            if current["session"] != self.snapshot["session"]:
                self.status.set("The game restarted. Read the new values first.")
                return
            if not any(tamagochi["id"] == self.snapshot["target"] for tamagochi in current["tamagochi"]):
                self.status.set("This Tamagochi is no longer in the garden.")
                return
            scoped = personality_only or learned_only or drafts_only
            patch = {}
            for key, old in ({} if scoped else self.snapshot["parameters"]).items():
                row = PARAMETERS.get(key) or {}
                if key in LEGACY or row.get("readonly"):
                    continue  # read-only: owned by the game's executors or a personality adapter
                value = self.variables[key].get()
                if isinstance(old, bool):
                    value = bool(value)
                elif key in {"Fullness", "Joy", "Energy", "AgeSeconds", "EggSeconds", "ChildSeconds", "CocoonSeconds"}:
                    value = float(value)
                elif isinstance(old, int):
                    value = int(value)
                elif isinstance(old, float):
                    value = float(value)
                elif key == "RecentAnimalSkill":
                    value = value or None
                limits = row.get("range")
                if limits and row.get("kind") in ("int", "float") and not limits[0] <= value <= limits[1]:
                    raise ValueError(f"{row.get('label', key)} must be between {limits[0]} and {limits[1]}.")
                if limits and row.get("kind") == "text" and not limits[0] <= len(str(value).strip()) <= limits[1]:
                    raise ValueError(f"{row.get('label', key)} must have {limits[0]}–{limits[1]} characters.")
                if value != old:
                    patch[key] = value
            relationship = {}
            old_relation = next((row for row in self.snapshot["relationships"]
                                 if row["id"] == self.relationship_peer), None)
            if old_relation is not None and not scoped:
                met = self.relation_met.get()
                score = int(self.relation_score.get())
                if not -100 <= score <= 100:
                    raise ValueError("Affinity must be between -100 and 100.")
                if met != old_relation["met"]:
                    relationship["met"] = met
                if score != old_relation["score"]:
                    relationship["score"] = score
            statistics = {} if scoped else self.statistics_patch()
            personality = {} if learned_only else self.personality_patch()
            learned = {} if personality_only else self.learned_patch()
            skills = {} if scoped else self.skills_patch()
            genome = {} if scoped else self.dna_patch()
            people = {} if scoped else self.people_patch()
            if not patch and not relationship and not statistics and not personality and not learned and not skills and not genome and not people:
                self.status.set("No changes to apply.")
                return
            request_id = uuid4().hex
            command = self.directory / "tamagochi-editor-request.json"
            temporary = command.with_suffix(".tmp")
            request = {"session": current["session"], "id": request_id,
                       "target": self.snapshot["target"], "patch": patch, "statistics": statistics}
            if personality:
                request["personality"] = personality
                request["personalityRevision"] = self.active_personality_draft().revision
            if learned:
                request["learnedAdjustments"] = learned
                request["learnedRevision"] = self.active_learned_draft().revision
            if relationship:
                request["relationship"] = {"other": self.relationship_peer, **relationship}
            if people:
                request["characters"] = people
            if skills:
                request["skills"] = skills
            if genome:
                request["genome"] = genome
            temporary.write_text(json.dumps(request, allow_nan=False), encoding="utf-8")
            temporary.replace(command)
            self.pending_other_draft = self.unrelated_draft() if scoped else None
            self.pending_dna_draft = self.dna_draft() if scoped else None
            self.pending_people_draft = self.people_draft() if scoped else None
            self.pending_sections = {key for key in ("personality", "learnedAdjustments") if key in request}
            self.pending = request_id
            self.refresh_personality_controls()
            self.refresh_learned_controls()
            self.status.set("Waiting for the game…")
            self.window.after(400, lambda: self.check(16))
        except (OSError, ValueError) as error:
            self.status.set(f"Could not send changes: {error}")

    def check(self, attempts):
        try:
            snapshot = self.read()
            if snapshot["session"] != self.snapshot["session"]:
                self.pending = None
                self.pending_create = False
                self.sync_personality_snapshot(snapshot)
                self.sync_learned_snapshot(snapshot)
                self.status.set("The game restarted. Draft retained. Read from game before applying.")
                return
            if snapshot["lastRequest"] == self.pending:
                self.pending = None
                if snapshot["status"] == "Applied":
                    if getattr(self, "pending_create", False):
                        self.pending_create = False
                        self.selected = snapshot.get("createdId") or self.selected
                    sent = getattr(self, "pending_sections", {"personality"})
                    self.sync_personality_snapshot(snapshot, confirmed="personality" in sent)
                    self.sync_learned_snapshot(snapshot, confirmed="learnedAdjustments" in sent)
                    self.reload(force=True)
                    if getattr(self, "pending_other_draft", None) is not None:
                        self.restore_unrelated_draft(self.pending_other_draft)
                        self.restore_dna_draft(getattr(self, "pending_dna_draft", None))
                        self.restore_people_draft(getattr(self, "pending_people_draft", None))
                else:
                    self.pending_create = False
                    self.refresh_personality_controls()
                    self.refresh_learned_controls()
                self.status.set(snapshot["status"])
                return
        except (OSError, ValueError):
            pass
        if attempts > 0:
            self.window.after(400, lambda: self.check(attempts - 1))
        else:
            self.pending = None
            self.pending_create = False
            self.refresh_personality_controls()
            self.refresh_learned_controls()
            self.status.set("No reply. Check that Mori is still open.")


if __name__ == "__main__":
    app = tk.Tk()
    TamagochiEditor(app)
    app.mainloop()
