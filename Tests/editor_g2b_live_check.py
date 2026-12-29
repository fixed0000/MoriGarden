"""G.2B: the redesigned Tamagochi Editor against the real running game on an isolated COPIED profile.
Usage: python Tests/editor_g2b_live_check.py <repo> <profile-dir> [<screenshot-dir>]
Covers: switching Tamagochi, stats, mood and personality, courtship readiness, Stars, live updates after
Tamagochi actions, a new Tamagochi appearing, disconnect and reconnect, persistence after a restart and the
display of young and adult Tamagochi. Never touches the personal garden."""
import importlib.util, json, os, subprocess, sys, time
from pathlib import Path

repo, profile = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve()
shots = Path(sys.argv[3]).resolve() if len(sys.argv) > 3 else None
personal = Path(os.environ["APPDATA"]) / "Godot" / "app_userdata" / "Mori · маленький сад"
if profile == personal or "artifacts" not in profile.parts:
    raise SystemExit("Use a copied profile inside artifacts, never the personal garden.")
engine = repo / ".tools/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe"
os.environ["MORI_SAVE_DIRECTORY"] = str(profile)
spec = importlib.util.spec_from_file_location("tamagochi_editor_g2b_live", repo / "Tools/tamagochi_editor.py")
module = importlib.util.module_from_spec(spec); spec.loader.exec_module(module)
import tkinter as tk
root = tk.Tk(); root.geometry("1240x760+20+20")
results = []


def log(ok, text):
    results.append((ok, text)); print(("PASS " if ok else "FAIL ") + text, flush=True)


def pump(seconds, until=None):
    end = time.time() + seconds
    while time.time() < end:
        root.update(); time.sleep(.05)
        if until and until():
            return True
    return bool(until and until())


def start_game():
    return subprocess.Popen([str(engine), "--path", str(repo), "--position", "1280,40", "--resolution", "900x560"],
                            env=dict(os.environ), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def focus_game():
    """Mori pauses itself when its window loses focus (GardenGame._Notification), so the live parts of the check
    hand the focus to the game window, the way a player clicks back into Mori after an edit."""
    import ctypes
    from ctypes import wintypes
    user = ctypes.windll.user32
    # The console executable is a wrapper: the game window belongs to its child process.
    listing = subprocess.run(["powershell", "-NoProfile", "-Command",
                              f"(Get-CimInstance Win32_Process -Filter 'ParentProcessId={game.pid}').ProcessId"],
                             capture_output=True, text=True).stdout.split()
    pids = {game.pid, *(int(p) for p in listing if p.isdigit())}
    found = []
    def visit(hwnd, _):
        pid = wintypes.DWORD()
        user.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
        name = ctypes.create_unicode_buffer(64)
        user.GetClassNameW(hwnd, name, 64)
        if pid.value in pids and user.IsWindowVisible(hwnd) and name.value == "Engine":
            found.append(hwnd)
        return True
    user.EnumWindows(ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)(visit), 0)
    root.attributes("-topmost", False)
    for _ in range(10):
        for hwnd in found:
            user.keybd_event(0x12, 0, 0, 0); user.keybd_event(0x12, 0, 2, 0)  # Alt lets this process hand over focus
            user.ShowWindow(hwnd, 9); user.SetForegroundWindow(hwnd)
        pump(.3)
        if user.GetForegroundWindow() in found:
            return True
    return False


def state():
    for _ in range(20):
        try:
            return json.loads((profile / "tamagochi-editor-state.json").read_text(encoding="utf-8"))
        except (OSError, ValueError):
            time.sleep(.05)
    raise RuntimeError("no snapshot")


def row(ident):
    return next((c for c in state()["tamagochi"] if c["id"] == ident), None)


def select(ident):
    editor.list.selection_clear(0, "end")
    editor.list.selection_set(editor.list_ids.index(ident))
    editor.select_tamagochi(None)
    pump(.5)


def confirmed(timeout=20):
    return pump(timeout, lambda: editor.pending is None) and state()["status"] == "Applied"


def shot(name, tab=None, help_name=None):
    if shots is None:
        return
    from PIL import ImageGrab
    if tab:
        editor.show_tab(tab)
    if help_name:
        editor.show_help(help_name)
    root.deiconify(); root.lift(); root.attributes("-topmost", True); pump(.8)
    x, y = root.winfo_rootx(), root.winfo_rooty()
    ImageGrab.grab(bbox=(x, y, x + root.winfo_width(), y + root.winfo_height()), all_screens=True).save(shots / f"{name}.png")
    root.attributes("-topmost", False)


def stop_game():
    """The console executable is a wrapper: stop the whole tree so no game keeps serving the profile."""
    if game.poll() is None:
        subprocess.run(["taskkill", "/PID", str(game.pid), "/T", "/F"], capture_output=True)
        game.wait()


import atexit
game = start_game()
atexit.register(lambda: stop_game())  # also after a failing step: never leave a game on the copied profile
editor = module.TamagochiEditor(root)
log(pump(90, lambda: editor.connection_state == "Connected" and editor.snapshot is not None), "editor connects to the running game")
first_session = state()["session"]
ids = [i for i in editor.list_ids if i in editor.roster]
log(len(ids) >= 3, f"roster lists every Tamagochi ({len(ids)})")
tree_rows = [editor.list.tree.item(item, "values") for item in editor.list.tree.get_children()]
log(all(len(v) == 4 for v in tree_rows) and any(v[1] for v in tree_rows), "roster rows show name, colour, stage and location")

# 1. Switching between several Tamagochi: each selection shows its own values.
ok = True
for ident in ids[:4]:
    select(ident)
    ok &= editor.snapshot["target"] == ident and editor.variables["Name"].get() == editor.roster[ident]["Name"]
log(ok, "switching between several Tamagochi shows each one's own values")
shot("after-general", "General", "Joy")
shot("after-personality", "Personality")
shot("after-not-implemented", "DNA")

# 2. Stats: a preset edits Run only; Points, Level and Grade are sent as their own fields.
resident = ids[1]
select(resident)
editor.stat_preset("C"); editor.apply()
stat = (row(resident) or {}).get("statistics", {}).get("Run", {}) if confirmed() else {}
log(stat.get("Level") == 99 and stat.get("Grade") == 2 and stat.get("Points") == 99 * 19, f"Run statistics applied: {stat}")
shot("after-stats", "Stats")

# 3. Mood and personality.
select(resident)
editor.variables["Joy"].set("37"); editor.apply()
log(confirmed() and abs(float(row(resident)["parameters"]["Joy"]) - 37) < 1.0, "mood (Joy) edit applied")
trait = next(iter(editor.personality_vars))
old_trait = row(resident)["personality"][trait]
new_trait = 40 if old_trait != 40 else -40
editor.personality_vars[trait].set(str(new_trait)); editor.apply(personality_only=True)
log(confirmed() and row(resident)["personality"][trait] == new_trait, f"personality trait {trait} edit applied ({old_trait} -> {new_trait})")

# 4. Courtship readiness (G.2A): 100 lets a free Tamagochi bloom; the period then decays; 0 ends it.
#    A sleeping Tamagochi keeps its 100 without flowers and is not woken (G.2A rule), so the bloom runs on an awake one.
def activity(ident):
    return ((row(ident) or {}).get("navigation") or {}).get("activity")


def set_readiness(ident, value):
    select(ident)
    editor.variables["CourtshipReadiness"].set(str(value)); editor.apply()
    return confirmed()


log(focus_game(), "the game window has the focus (Mori pauses while unfocused)")
sleeper = next((i for i in ids if activity(i) == "Sleep"), None)
courting = next((i for i in [*ids[1:], "main"] if activity(i) != "Sleep"), None)
if courting is None:
    # Everyone sleeps: a rested Tamagochi wakes up on its own (natural wake), then it may bloom.
    courting = next(i for i in ids[1:] if i != sleeper) if len(ids) > 2 else ids[1]
    select(courting)
    editor.variables["Energy"].set("100"); editor.apply()
    log(confirmed(), f"Energy 100 applied to the sleeping {courting}")
    focus_game()
    log(pump(120, lambda: activity(courting) != "Sleep"), f"{courting} wakes up rested")
log(courting is not None, f"an awake Tamagochi for the bloom ({courting}); asleep now: {sleeper}")
for ident in filter(None, (courting, sleeper)):
    log(set_readiness(ident, 100), f"readiness 100 applied to {ident}")
log(focus_game(), "the game window has the focus again")
bloomed = pump(150, lambda: (row(courting) or {}).get("courtship", {}).get("blooming"))
if not bloomed:
    r = row(courting) or {}
    (profile / "bloom-wait-row.json").write_text(json.dumps(r, indent=1), encoding="utf-8")
    print("  courtship:", r.get("courtship"), "| activity:", activity(courting), flush=True)
first = (row(courting) or {}).get("courtship", {}).get("readiness", 100)
pump(6)
later = (row(courting) or {}).get("courtship", {}).get("readiness", 100)
log(bloomed and later < first, f"the Tamagochi blooms and the readiness decays ({first:.2f} -> {later:.2f})")
if sleeper and activity(sleeper) == "Sleep":
    c = (row(sleeper) or {}).get("courtship", {})
    log(not c.get("blooming") and c.get("readiness") == 100, f"the sleeping Tamagochi keeps 100 without flowers and sleeps on ({c})")
select(courting)
editor.refresh_reproduction()
shot("after-reproduction", "Reproduction", "CourtshipReadiness")
log(set_readiness(courting, 0) and pump(10, lambda: not (row(courting) or {}).get("courtship", {}).get("blooming")),
    "readiness 0 ends the bloom")
if sleeper:
    log(set_readiness(sleeper, 0), "the sleeper's readiness reset")

# 5. Stars.
editor.stars_var.set("1234"); editor.set_stars()
log(pump(20, lambda: editor.pending is None) and state()["player"]["stars"] == 1234, "Stars set to 1234")

# 6. Live updates after Tamagochi actions: published needs move without any edit.
log(focus_game(), "the game window has the focus again")
before = float(row("main")["parameters"]["Fullness"])
pump(20, lambda: float(row("main")["parameters"]["Fullness"]) != before)
pump(1.5)
after = float(row("main")["parameters"]["Fullness"])
select("main")
log(after != before and abs(float(editor.roster["main"]["Fullness"]) - after) < 1.0, f"needs update live ({before:.3f} -> {after:.3f})")

# 7. A new Tamagochi appears (an empty slot creates a newborn child) and young / adult stages display.
empty = next((i for i in editor.list_ids if i.startswith("empty:")), None)
if empty:
    select(empty)
    count = len(editor.roster)
    editor.create_tamagochi("tamagochi")
    created = pump(25, lambda: editor.pending is None and len(editor.roster) > count)
    new_id = editor.selected
    log(created and new_id in editor.roster, f"a new Tamagochi appears in the roster ({new_id})")
    pump(2)
    values = editor.list.tree.item(editor.list.tree.get_children()[editor.list_ids.index(new_id)], "values")
    log(values[2] in ("Child", "Egg slot", "Egg"), f"a young Tamagochi shows its stage: {values[2]}")
else:
    log(False, "no empty slot for a new Tamagochi")
adult = next((i for i in ids if editor.summary_rows.get(i, {}).get("stage") in ("Adult", "Second evolution")), None)
log(adult is not None, f"an adult Tamagochi shows its stage ({adult})")

# 8. Disconnect, refusal, reconnect and persistence after a restart.
select(resident)
stop_game()
log(pump(15, lambda: editor.connection_state == "Disconnected"), "Disconnected after the game stops")
log(editor.apply_button.instate(("disabled",)), "Apply is disabled while disconnected")
editor.variables["Joy"].set("55"); editor.apply()
log(editor.pending is None and "not connected" in editor.status.get(), "edits are refused while disconnected")
game = start_game()
log(pump(90, lambda: editor.connection_state == "Connected" and editor.snapshot is not None
                     and editor.snapshot["session"] == state()["session"] != first_session), "the editor reconnects to the new session")
r = row(resident)
log(r is not None and abs(float(r["parameters"]["Joy"]) - 37) < 1.5 and r["statistics"]["Run"]["Level"] == 99 and
    r["personality"][trait] == new_trait and state()["player"]["stars"] == 1234, "edits persisted after the restart")
shot("after-diagnostics", "Diagnostics")
stop_game()
log(Path(state()["profileDirectory"]).resolve() == profile, "only the copied profile was served")
root.destroy()
print("EDITOR_G2B_LIVE " + ("OK" if all(ok for ok, _ in results) else "FAILED"), flush=True)
sys.exit(0 if all(ok for ok, _ in results) else 1)
