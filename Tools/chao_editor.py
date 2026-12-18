import json
import os
import time
import tkinter as tk
from pathlib import Path
from tkinter import ttk
from uuid import uuid4
import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from chao_personality_editor import PersonalityEditorMixin, LEGACY
from chao_learned_editor import LearnedEditorMixin
from chao_memory_view import MemoryEditorMixin


LIVE_MS = 2500        # heartbeat newer than this: Connected
STALE_MS = 8000       # older than this (or the game process is gone): Disconnected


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


def shared_session_lines(shared, chao_id):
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
            text = f"Participant · {member['ChaoId']} · {member['Role']} · {consent} · {state} · action {member['ActionId']}"
            if member.get("Handover"):
                text += " · handed over"
            lines.append(text)
            if member.get("PendingInterruption"):
                lines.append(f"Interruption pending · {member['ChaoId']} · {member['PendingInterruption']}")
            if member.get("Outcome"):
                lines.append(f"Participant result · {member['ChaoId']} · {member['Outcome']} · {member.get('Reason', '')} · cleanup {member.get('Cleanup', '')}")
    for ended in shared.get("Recent", ())[:1]:
        if any(m.get("ChaoId") == chao_id for m in ended.get("Participants", ())):
            lines.append(f"Last shared session · {ended['Type']} · {ended.get('Outcome')} · {ended.get('EndReason', '')}")
            mine = next(m for m in ended["Participants"] if m.get("ChaoId") == chao_id)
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


class ChaoEditor(MemoryEditorMixin, LearnedEditorMixin, PersonalityEditorMixin):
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
        window.title("Mori — Chao Editor · " + profile)
        window.geometry("960x690")
        window.minsize(710, 540)
        ttk.Label(window, text="Profile: " + profile + " · " + str(self.directory), padding=(12, 6), wraplength=900).pack(fill="x")
        toolbar = ttk.Frame(window, padding=12)
        toolbar.pack(fill="x")
        ttk.Button(toolbar, text="Read from game", command=self.reload).pack(side="left")
        ttk.Button(toolbar, text="Apply changes", command=self.apply).pack(side="left", padx=8)
        self.connection_label = ttk.Label(toolbar, textvariable=self.connection, padding=(12, 0))
        self.connection_label.pack(side="left")
        self.subject = tk.StringVar(value="Current Chao")
        ttk.Label(toolbar, textvariable=self.subject).pack(side="right")
        content = ttk.Frame(window, padding=(12, 0, 12, 0))
        content.pack(fill="both", expand=True)
        column = ttk.Frame(content)
        column.pack(side="left", fill="y", padx=(0, 12))
        sidebar = ttk.LabelFrame(column, text="Chao in your garden", padding=6)
        sidebar.pack(fill="both", expand=True)
        self.build_player(column)
        self.list = tk.Listbox(sidebar, width=22, exportselection=False)
        scroll = ttk.Scrollbar(sidebar, orient="vertical", command=self.list.yview)
        self.list.configure(yscrollcommand=scroll.set)
        scroll.pack(side="right", fill="y")
        self.list.pack(side="left", fill="both", expand=True)
        self.list.bind("<<ListboxSelect>>", self.select_chao)
        self.list.bind("<Button-3>", self.slot_menu)
        self.new_menu = tk.Menu(window, tearoff=False)
        self.new_menu.add_command(label="New Chao", command=lambda: self.create_chao("chao"))
        self.new_menu.add_command(label="New Egg", command=lambda: self.create_chao("egg"))
        self.tabs = ttk.Notebook(content)
        self.tabs.pack(fill="both", expand=True)
        self.tabs.enable_traversal()
        ttk.Label(window, textvariable=self.status, padding=12, wraplength=550).pack(fill="x")
        self.reload()
        self.window.after(1000, self.refresh_roster)

    def read(self):
        for attempt in range(4):
            try:
                snapshot = json.loads((self.directory / "chao-editor-state.json").read_text(encoding="utf-8"))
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
        text = {"Connected": "● Connected to Mori", "Connecting": "◌ Connecting…",
                "Disconnected": "○ Disconnected — start Mori with this garden"}[state]
        self.connection.set(text)
        self.refresh_player_controls()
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
        roster = {chao["id"]: chao["parameters"] for chao in snapshot.get("chao", [])}
        names = [(key, values["Name"]) for key, values in roster.items()]
        self.slot_rows = {row["Index"]: row for row in snapshot.get("slots", [])}
        self.slot_can_create = snapshot.get("canCreate", False)
        if self.slot_rows:
            names = [("main", roster["main"]["Name"])] if "main" in roster else []
            names += [(row["Id"] or f"empty:{index}", f"Slot {index+1:02d} · {row['Name']}") for index,row in sorted(self.slot_rows.items())]
            present = {key for key,_ in names}
            names += [(key, values["Name"]) for key,values in roster.items() if key not in present]
        if names != getattr(self, "list_names", []):
            self.list.delete(0, "end")
            for _, name in names:
                self.list.insert("end", name)
        self.list_names = names
        self.list_ids = [key for key,_ in names]
        # Canonical personality is carried by the game; the editor sends only patches.
        self.place_rows = {chao["id"]: chao.get("placePreferences", {}) for chao in snapshot.get("chao", [])}
        self.social_rows = {chao["id"]: chao.get("socialPreferences", {}) for chao in snapshot.get("chao", [])}
        self.voice_rows = {chao["id"]: chao.get("voice") for chao in snapshot.get("chao", [])}
        self.gesture_rows = {chao["id"]: chao.get("idleGestures") for chao in snapshot.get("chao", [])}
        self.expression_rows = {chao["id"]: chao.get("expression") for chao in snapshot.get("chao", [])}
        self.life_rows = {chao["id"]: chao.get("lifeCycle") for chao in snapshot.get("chao", [])}
        self.rhythm_rows = {chao["id"]: chao.get("dailyRhythm", {}) for chao in snapshot.get("chao", [])}
        self.habit_rows = {chao["id"]: chao.get("activityHabits", {}) for chao in snapshot.get("chao", [])}
        self.learned_rows = {chao["id"]: chao.get("learnedPreferences", {}) for chao in snapshot.get("chao", [])}
        self.personality_rows = {chao["id"]: chao.get("personality") for chao in snapshot.get("chao", [])}
        self.statistics_rows = {chao["id"]: chao.get("statistics", {}) for chao in snapshot.get("chao", [])}
        self.roster = roster
        self.relationship_rows = {chao["id"]: chao.get("relationships", []) for chao in snapshot.get("chao", [])}
        self.walk_rows = {chao["id"]: chao.get("companionWalk") for chao in snapshot.get("chao", [])}
        self.casual_rows = {chao["id"]: chao.get("casualSocial") for chao in snapshot.get("chao", [])}
        self.garden_decision_rows = {
            chao["id"]: (chao.get("currentState") or {}).get("gardenDecisions") or {}
            for chao in snapshot.get("chao", [])
        }
        self.expedition_decision_rows = {
            chao["id"]: (chao.get("navigation") or {}).get("decision")
            for chao in snapshot.get("chao", [])
        }
        self.thought_rows = {chao["id"]: (chao.get("currentState") or {}).get("deliberation") for chao in snapshot.get("chao", [])}
        self.decision_rows = {chao["id"]: (chao.get("currentState") or {}).get("activity") for chao in snapshot.get("chao", [])}
        self.physiology_rows = {chao["id"]: (chao.get("currentState") or {}).get("physiology") for chao in snapshot.get("chao", [])}
        self.navigation_rows = {chao["id"]: chao.get("navigation") for chao in snapshot.get("chao", [])}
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
            self.refresh_navigation()
            self.refresh_decisions()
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
        self.window.after(1000, self.refresh_roster)

    # Player: the game owns the Stars balance. The editor only shows the last value the
    # running game published and sends one explicit "player" request per click; nothing is
    # ever sent automatically and nothing can be sent while the game is not connected.
    def build_player(self, parent):
        self.player_row = None
        self.stars_dirty = False
        self.stars_loading = False
        frame = ttk.LabelFrame(parent, text="Player", padding=6)
        frame.pack(fill="x", pady=(8, 0))
        self.stars_balance = tk.StringVar(value="Stars: —")
        ttk.Label(frame, textvariable=self.stars_balance).pack(anchor="w")
        row = ttk.Frame(frame)
        row.pack(fill="x", pady=(4, 0))
        self.stars_var = tk.StringVar(value="")
        self.stars_var.trace_add("write", self.stars_edited)
        self.stars_entry = ttk.Entry(row, textvariable=self.stars_var, width=12)
        self.stars_entry.pack(side="left")
        self.stars_button = ttk.Button(row, text="Set Stars", command=self.set_stars, state="disabled")
        self.stars_button.pack(side="left", padx=(6, 0))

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

    def refresh_player_controls(self):
        button = getattr(self, "stars_button", None)
        if button is None:
            return
        ready = self.connection_state == "Connected" and self.player_row is not None and self.pending is None
        button.configure(state="normal" if ready else "disabled")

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
            command = self.directory / "chao-editor-request.json"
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

    def select_chao(self, _event):
        selection = self.list.curselection()
        if self.pending is not None:
            self.list.selection_clear(0, "end")
            if self.selected in self.roster:
                self.list.selection_set(self.list_ids.index(self.selected))
            self.status.set("Wait for the current request before switching Chao.")
            return
        if selection and self.pending is None:
            target = self.list_ids[selection[0]]
            if target == self.selected:
                return
            if target != self.selected and not self.guard_editor_navigation():
                self.list.selection_clear(0, "end")
                self.list.selection_set(self.list_ids.index(self.selected))
                return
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
            self.status.set("Waiting for the Chao list from Mori.")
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
                             relationships=self.relationship_rows.get(self.selected, []))
        tab_index = self.tabs.index("current") if self.tabs.select() else 1
        for widget in self.tabs.winfo_children():
            widget.destroy()
        self.variables.clear()
        self.stat_variables.clear()
        self.subject.set("Current Chao: " + self.snapshot["parameters"].get("Name", "Mori"))
        groups = {
            "Stats": set(),
            "Favorites": {"FavoriteToy", "FavoriteFruit", "FavoriteInstrument"},
            "Hidden": {"Initiative", "Agility", "Intelligence", "Luck", "Kindness", "Manners", "CourtshipReadiness", "BloomRemaining", "Sociability", "ActivityPreference", "Clumsy", "Dexterous", "Aggressiveness", "Curiosity"},
            "Care": {"Fullness", "Joy", "Energy", "Fun", "SocialNeed", "Bond", "Care", "LikesToyCars", "Glutton", "Crybaby"},
            "Life": {"IsEgg", "InCocoon", "AgeSeconds", "EggSeconds", "ChildSeconds", "AdultSeconds", "EvolutionFoodSeconds", "CocoonSeconds", "Form", "RecentAnimalSkill"},
        }
        pages = {}
        counts = {}
        for tab in ("General", *groups):
            pages[tab] = ttk.Frame(self.tabs, padding=12)
            self.tabs.add(pages[tab], text=tab)
            counts[tab] = 0
        for name, value in self.snapshot["parameters"].items():
            tab = next((tab for tab, fields in groups.items() if name in fields), "General")
            fields = pages[tab]
            index = counts[tab]
            counts[tab] += 1
            row, pair = divmod(index, 2)
            column = pair * 2
            ttk.Label(fields, text=name).grid(row=row, column=column, sticky="w", pady=4)
            if name in LEGACY:
                var = tk.StringVar(value=str(value))
                control = ttk.Label(fields, text=f"{value} (Personality — read-only adapter)", wraplength=180)
            elif isinstance(value, bool):
                var = tk.BooleanVar(value=value)
                control = ttk.Checkbutton(fields, variable=var)
            else:
                var = tk.StringVar(value="" if value is None else str(value))
                if name == "Form":
                    control = ttk.Combobox(fields, textvariable=var, state="readonly",
                                           values=("seed", "bloom", "comet", "tide", "swift", "stone"), width=13)
                elif name in groups["Favorites"]:
                    choices = {
                        "FavoriteToy": ("", "Toy Car", "Rattle", "Beach Ball"),
                        "FavoriteFruit": ("Blue Square Fruit", "Yellow Triangle Fruit", "Red Round Fruit", "Green Diamond Fruit"),
                        "FavoriteInstrument": ("Flute", "Electric Guitar", "Synthesizer", "Drums", "None"),
                    }
                    control = ttk.Combobox(fields, textvariable=var, state="readonly",
                                           values=choices[name], width=22 if name == "FavoriteFruit" else 14)
                elif name == "RecentAnimalSkill":
                    control = ttk.Combobox(fields, textvariable=var, state="readonly",
                                           values=("", "Swim", "Fly", "Run", "Power"), width=13)
                else:
                    control = ttk.Entry(fields, textvariable=var, width=15)
            control.grid(row=row, column=column + 1, sticky="w", padx=(10, 24), pady=4)
            self.variables[name] = var
        self.life_text = tk.StringVar()
        ttk.Label(pages["Life"], textvariable=self.life_text, wraplength=620).grid(row=(counts["Life"]+1)//2+1, column=0, columnspan=4, sticky="w", pady=10)
        self.refresh_life_cycle()
        self.build_statistics(pages["Stats"])
        self.build_personality()
        self.build_relationships()
        self.build_learned_preferences()
        self.build_memory()
        self.tabs.select(tab_index)
        self.status.set("Edit the values you want to change. Applies to the running game.")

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
        self.stat_variables.clear()
        self.snapshot = dict(session=snapshot["session"], target=self.selected, parameters={}, statistics={}, relationships=[])
        page = ttk.Frame(self.tabs, padding=20)
        self.tabs.add(page, text="Slot")
        index = self.selected_empty_slot()
        self.subject.set(f"Empty slot {index+1:02d}" if index is not None else "Unhatched egg")
        ttk.Label(page, text="Empty garden slot" if index is not None else "This egg has not hatched yet.").pack(anchor="w")
        if index is not None:
            self.create_button = ttk.Button(page, text="Create Chao", command=lambda: self.create_chao("chao"),
                       state="normal" if self.slot_can_create and self.pending is None else "disabled")
            self.create_button.pack(anchor="w", pady=16)
        self.status.set("Right-click a free slot for New Chao / New Egg." if index is not None else "This occupied egg slot cannot be overwritten.")

    def slot_menu(self, event):
        index = self.list.nearest(event.y)
        if index < 0 or index >= len(self.list_ids) or self.pending is not None:
            return
        bounds = self.list.bbox(index)
        if bounds is None or not bounds[1] <= event.y < bounds[1] + bounds[3]:
            return
        self.list.selection_clear(0, "end")
        self.list.selection_set(index)
        self.select_chao(None)
        allowed = self.selected_empty_slot() is not None and self.slot_can_create and self.pending is None
        for entry in (0, 1):
            self.new_menu.entryconfigure(entry, state="normal" if allowed else "disabled")
        try:
            self.new_menu.tk_popup(event.x_root, event.y_root)
        finally:
            self.new_menu.grab_release()

    def create_chao(self, kind):
        if self.pending is not None:
            return
        if not self.require_connection():
            return
        slot = self.selected_empty_slot()
        if slot is None or not self.slot_can_create or kind not in ("chao", "egg"):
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
            command = self.directory / "chao-editor-request.json"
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

    def build_learned_preferences(self):
        page = ttk.Frame(self.tabs, padding=12)
        self.tabs.add(page, text="Experience")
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
        expression = ttk.Frame(sections, padding=6)
        sections.add(expression, text="Expression")
        self.expression_text = tk.StringVar()
        ttk.Label(expression, textvariable=self.expression_text, wraplength=660, justify="left").pack(anchor="w", pady=8)
        self.refresh_expression()
        voice_panel = ttk.Frame(self.tabs, padding=12)
        self.tabs.add(voice_panel, text="Voice and vocal reactions")
        self.voice_text = tk.StringVar()
        ttk.Label(voice_panel, textvariable=self.voice_text, wraplength=650, justify="left").pack(anchor="w")
        self.refresh_voice()
        gestures = ttk.Frame(sections, padding=6)
        sections.add(gestures, text="Idle gestures")
        self.gesture_text = tk.StringVar()
        ttk.Label(gestures, textvariable=self.gesture_text, wraplength=660, justify="left").pack(anchor="w", pady=8)
        self.refresh_idle_gestures()
        self.refresh_voice()
        casual = ttk.Frame(sections, padding=6)
        sections.add(casual, text="Casual social encounters")
        self.casual_text = tk.StringVar()
        self.casual_label = ttk.Label(casual, textvariable=self.casual_text, wraplength=440, justify="left")
        self.casual_label.pack(anchor="w", fill="x")
        casual.bind("<Configure>", lambda e: self.casual_label.configure(wraplength=max(240,e.width-12)))
        self.refresh_casual_social()
        walks = ttk.Frame(sections, padding=6)
        sections.add(walks, text="Companion walk")
        self.walk_text = tk.StringVar()
        walk_label = ttk.Label(walks, textvariable=self.walk_text, wraplength=440, justify="left")
        walk_label.pack(anchor="w", fill="x")
        walks.bind("<Configure>", lambda e: walk_label.configure(wraplength=max(240,e.width-12)))
        self.refresh_companion_walk()
        navigation = ttk.Frame(sections, padding=6)
        sections.add(navigation, text="Navigation")
        self.navigation_text = tk.StringVar()
        self.navigation_label = ttk.Label(navigation, textvariable=self.navigation_text, wraplength=440, justify="left")
        self.navigation_label.pack(anchor="w", fill="x")
        navigation.bind("<Configure>", lambda e: self.navigation_label.configure(wraplength=max(240,e.width-12)))
        self.refresh_navigation()
        decisions = ttk.Frame(sections, padding=6)
        sections.add(decisions, text="Decisions")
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
        ttk.Label(panel, text="Learned preferences — read-only · active Chao seconds").pack(anchor="w")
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
        self.walk_text.set("Companion walk — read-only\n" + "\n".join(f"{key}: {value:.2f}" if isinstance(value, float) else f"{key}: {value}" for key, value in data.items()))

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
            lines.append("No garden decision recorded for this Chao.")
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
        lines = [f"Chao ID: {self.selected}", f"Current activity: {data.get('activity', 'Unavailable')}",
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
        self.voice_text.set("Voice and vocal reactions — read-only · actual ChaoVocal\n\n" + "\n".join(f"{key}: {value}" for key, value in data.items()))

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
            self.expression_text.set("Expression — read-only\nNo active visual model for this Chao.")
            return
        self.expression_text.set("Expression — read-only · current live model\n\n" +
            f"Mood: {data['DominantEmotion']} · intensity: {data['EmotionIntensity']:.3f}\n" +
            f"Valence: {data['Valence']:.3f} · Arousal: {data['Arousal']:.3f}\n\n" +
            f"Expression: {data['CurrentExpression']}\nPose: {data['CurrentPose']}\nSource: {data['Source']}\n" +
            f"Personality multiplier: {data['AppliedPersonalityMultiplier']:.3f}\n" +
            f"Target visual intensity: {data['FinalVisualIntensity']:.3f}\nSmoothed intensity: {data['SmoothedVisualIntensity']:.3f}\n" +
            f"Blink: {data['BlinkAmount']:.3f}\nProtected animation: {data['ProtectedAnimation']}\n" +
            f"Mood suppression: {data['SuppressionReason'] or 'None'}\n\n" +
            "Visual state belongs to the active model; it is not saved or editable.")

    def refresh_life_cycle(self):
        if not hasattr(self, "life_text"):
            return
        data = getattr(self, "life_rows", {}).get(self.selected)
        if not data:
            self.life_text.set("Life diagnostics unavailable")
            return
        self.life_text.set(f"Stage: {data['stage']} · Age: {data['ageYears']} years ({data['ageSeconds']:.1f} active seconds)\n"
                           f"Adult time: {data['adultSeconds']:.1f}s · Second evolution: {data['secondEvolutionProgress']*100:.1f}%\n"
                           "Read-only diagnostics. Aging does not remove or reincarnate Chao.")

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
        ttk.Label(panel, text="Learned activity habits — read-only · active Chao seconds").pack(anchor="w")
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
        for column, text in enumerate(("Ability", "Grade", "Level / 99", "Points", "Progress / 99")):
            ttk.Label(panel, text=text).grid(row=0, column=column, padx=7, pady=8)
        for row, (name, values) in enumerate(self.snapshot["statistics"].items(), 1):
            hidden = name in ("Luck", "Intelligence")
            limit = 4000 if hidden else 3266
            ttk.Label(panel, text=name + (" (hidden)" if hidden else "")).grid(row=row, column=0, sticky="w")
            variables = {}
            for column, key in enumerate(("Grade", "Level", "Points", "Progress"), 1):
                value = values[key]
                var = tk.StringVar(value="EDCBAS"[value] if key == "Grade" and not hidden else str(value))
                variables[key] = var
                if key == "Grade" and not hidden:
                    control = ttk.Combobox(panel, textvariable=var, values=tuple("EDCBAS"), state="readonly", width=5)
                else:
                    maximum = (255 if hidden else 5) if key == "Grade" else limit if key == "Points" else 99
                    control = ttk.Spinbox(panel, textvariable=var, from_=0, to=maximum, width=9)
                control.grid(row=row, column=column, padx=7, pady=5)
            ttk.Label(panel, text=f"max {limit}").grid(row=row, column=5)
            self.stat_variables[name] = variables
        row = len(self.stat_variables) + 1
        ttk.Label(panel, text="Points determine ability. Level and grade do not directly set strength.").grid(row=row, column=0, columnspan=6, sticky="w", pady=14)
        preset = ttk.Frame(panel)
        preset.grid(row=row+1, column=0, columnspan=6, sticky="w")
        for grade in ("E", "C", "S"):
            ttk.Button(preset, text=f"Run Lv99 / {grade}", command=lambda g=grade: self.stat_preset(g)).pack(side="left", padx=4)
        ttk.Label(panel, text="Presets change fields only. Click Apply changes to send them.").grid(row=row+2, column=0, columnspan=6, sticky="w", pady=8)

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

    def build_relationships(self):
        panel = ttk.Frame(self.tabs, padding=12)
        self.tabs.add(panel, text="Relationships")
        rows = self.snapshot["relationships"]
        if not rows:
            self.relationship_peer = None
            ttk.Label(panel, text="No other hatched Chao.").pack(anchor="w")
            return
        ttk.Label(panel, text="Choose a Chao to inspect").pack(anchor="w")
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
            self.status.set("Select a Chao before editing.")
            return
        if self.snapshot is None or self.pending is not None:
            return
        if not self.require_connection():
            return
        if self.snapshot["target"] != getattr(self, "selected", self.snapshot["target"]):
            self.status.set("Selected Chao changed. Read its values before applying.")
            return
        try:
            current = self.read()
            if current["session"] != self.snapshot["session"]:
                self.status.set("The game restarted. Read the new values first.")
                return
            if not any(chao["id"] == self.snapshot["target"] for chao in current["chao"]):
                self.status.set("This Chao is no longer in the garden.")
                return
            scoped = personality_only or learned_only or drafts_only
            patch = {}
            for key, old in ({} if scoped else self.snapshot["parameters"]).items():
                if key in LEGACY:
                    continue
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
            if not patch and not relationship and not statistics and not personality and not learned:
                self.status.set("No changes to apply.")
                return
            request_id = uuid4().hex
            command = self.directory / "chao-editor-request.json"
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
            temporary.write_text(json.dumps(request, allow_nan=False), encoding="utf-8")
            temporary.replace(command)
            self.pending_other_draft = self.unrelated_draft() if scoped else None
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
    ChaoEditor(app)
    app.mainloop()
