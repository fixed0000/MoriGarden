"""G.3A: the Tamagochi Editor's Lessons tab against the real running game on an isolated COPIED profile.
Usage: python Tests/editor_g3a_live_check.py <repo> <source-pet.json> <profile-dir-in-artifacts> [<screenshot-dir>]
The copy gets one resident enrolled in the flute lesson (300 s done). Checks: the session is published and
shown read-only, progress advances live while the game runs, a skill level edit is applied through the
bridge, and an invalid level is refused. Never touches the personal garden."""
import importlib.util, json, os, shutil, subprocess, sys, time
from pathlib import Path

repo, source, profile = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(), Path(sys.argv[3]).resolve()
shots = Path(sys.argv[4]).resolve() if len(sys.argv) > 4 else None
personal = Path(os.environ["APPDATA"]) / "Godot" / "app_userdata" / "Mori · маленький сад"
if profile == personal or "artifacts" not in profile.parts:
    raise SystemExit("Use a copied profile inside artifacts, never the personal garden.")
profile.mkdir(parents=True, exist_ok=True)
if shots:
    shots.mkdir(parents=True, exist_ok=True)
data = json.loads(source.read_text(encoding="utf-8-sig"))
pupil = sorted(e["Id"] for e in data["GardenEggs"] if e.get("Hatched"))[0]
data["Academy"] = {"ActiveSeconds": 300.0, "Receipts": [], "Students": [{
    "Id": "g3alivecheck", "TamagochiId": pupil, "LessonId": "instrument-flute", "Level": 1, "Seat": 0,
    "ProgressSeconds": 300.0, "Status": 0, "Granted": False, "HomeArea": "garden", "EnrolledAt": 0.0}]}
(profile / "pet.json").write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
for extra in ("pet.json.bak", "tamagochi-editor-state.json", "tamagochi-editor-request.json"):
    (profile / extra).unlink(missing_ok=True)

engine = repo / ".tools/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe"
os.environ["MORI_SAVE_DIRECTORY"] = str(profile)
spec = importlib.util.spec_from_file_location("tamagochi_editor_g3a_live", repo / "Tools/tamagochi_editor.py")
module = importlib.util.module_from_spec(spec); spec.loader.exec_module(module)
g2b = (repo / "Tests/editor_g2b_live_check.py").read_text(encoding="utf-8")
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


# The game-window helpers are the G.2B live check's (focus hand-over to the Godot child window).
helpers = {}
exec(g2b[g2b.index("def start_game"):g2b.index("def state")], {**globals(), "engine": engine, "repo": repo, "root": root,
     "pump": pump, "subprocess": subprocess, "os": os}, helpers)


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


def shot(name):
    if shots is None:
        return
    from PIL import ImageGrab
    editor.show_tab("Lessons")
    root.deiconify(); root.lift(); root.attributes("-topmost", True); pump(.8)
    x, y = root.winfo_rootx(), root.winfo_rooty()
    ImageGrab.grab(bbox=(x, y, x + root.winfo_width(), y + root.winfo_height()), all_screens=True).save(shots / f"{name}.png")
    root.attributes("-topmost", False)


import atexit
game = helpers["start_game"]()
helpers["focus_game"].__globals__["game"] = game


def stop_game():
    if game.poll() is None:
        subprocess.run(["taskkill", "/PID", str(game.pid), "/T", "/F"], capture_output=True)
        game.wait()


atexit.register(stop_game)
editor = module.TamagochiEditor(root)
log(pump(90, lambda: editor.connection_state == "Connected" and editor.snapshot is not None), "editor connects to the running game")
lessons = (row(pupil) or {}).get("lessons") or {}
log((lessons.get("enrollment") or {}).get("status") == "Learning" and state().get("academy", {}).get("pupils") == 1,
    "the game publishes the pupil's lesson and the academy")
select(pupil)
text = editor.lesson_text.get()
log("Current lesson: Flute" in text and "Learning" in text and "Garden home: garden" in text, "the Lessons tab shows the session read-only")
start = lessons["enrollment"]["progressSeconds"]
helpers["focus_game"]()
pump(6)
later = row(pupil)["lessons"]["enrollment"]["progressSeconds"]
log(later > start + 3, f"progress advances live while the game runs ({start:.1f} -> {later:.1f} s)")
editor.refresh_lessons()
shot("lessons-pupil")
other = next(i for i in editor.list_ids if i in editor.roster and i != pupil and i != "main")
select(other)
editor.skill_variables["instrument-flute"][0].set("1")
editor.apply()
log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied", "a skill level edit is applied by the game")
log(next(s for s in row(other)["lessons"]["skills"] if s["id"] == "instrument-flute")["level"] == 1, "the new level is published")
editor.skill_variables["instrument-flute"][0].set("3")
before = state()["lastRequest"]
editor.apply()
log(state()["lastRequest"] == before and "between 0 and 1" in editor.status.get(), "an out-of-range level is refused before sending")
shot("lessons-learned")
stop_game()
log(Path(state()["profileDirectory"]).resolve() == profile, "only the copied profile was served")
root.destroy()
print("EDITOR_G3A_LIVE " + ("OK" if all(ok for ok, _ in results) else "FAILED"), flush=True)
sys.exit(0 if all(ok for ok, _ in results) else 1)
