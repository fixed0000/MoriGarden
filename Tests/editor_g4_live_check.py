"""G.4: the Tamagochi Editor's Lessons tab (Singing) against the real running game on an isolated COPIED profile.
Usage: python Tests/editor_g4_live_check.py <repo> <source-pet.json> <profile-dir-in-artifacts> [<screenshot-dir>]
Checks: Singing is published as an implemented skill (level 0..5, the maximum shown) with its creative
details; a level is set through the game (validated there); a level above 5 is refused before sending;
the Lessons tab shows the level, the maximum and the singing details live; 0 is accepted again.
Never touches the personal garden."""
import importlib.util, json, os, subprocess, sys, time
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
singer = sorted(e["Id"] for e in data["GardenEggs"] if e.get("Hatched"))[0]
(profile / "pet.json").write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
for extra in ("pet.json.bak", "tamagochi-editor-state.json", "tamagochi-editor-request.json"):
    (profile / extra).unlink(missing_ok=True)

engine = repo / ".tools/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe"
os.environ["MORI_SAVE_DIRECTORY"] = str(profile)
spec = importlib.util.spec_from_file_location("tamagochi_editor_g4_live", repo / "Tools/tamagochi_editor.py")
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


def singing(ident):
    return next(s for s in row(ident)["lessons"]["skills"] if s["id"] == "singing")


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
sing = singing(singer)
log(sing["implemented"] and sing["maxLevel"] == 5 and sing["level"] == 0 and (sing.get("creative") or {}).get("action") == "sing",
    "the game publishes Singing as an implemented skill: level 0 of 5 for an old save, with its creative details")
select(singer)
editor.show_tab("Lessons")
log("singing" in editor.skill_variables and editor.skill_variables["singing"][0].get() == "0", "the Lessons tab has an editable Singing level")
log("Singing: level 0 of 5" in editor.lesson_text.get(), "the Lessons tab shows the singing level and its maximum")

# Above the maximum: refused before anything is sent.
before = state()["lastRequest"]
editor.skill_variables["singing"][0].set("6")
editor.apply(); pump(1)
log(state()["lastRequest"] == before and "between 0 and 5" in editor.status.get(), "a level above 5 is refused before sending")

# A real level, set by the game.
select(singer)
editor.skill_variables["singing"][0].set("3")
editor.apply()
log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied", "Singing level 3 is applied by the game")
log(singing(singer)["level"] == 3, "the game publishes level 3")
helpers["focus_game"]()
pump(3)
select(singer)
text = editor.lesson_text.get()
log("Singing: level 3 of 5" in text and "accuracy" in text and "confidence" in text, "the Lessons tab shows level 3 of 5 and the performance qualities")
shot("editor-lessons-singing")

# Back to 0 (the Tamagochi can no longer sing; a song in progress would end).
select(singer)
editor.skill_variables["singing"][0].set("0")
editor.apply()
log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied" and singing(singer)["level"] == 0, "level 0 is applied by the game")
stop_game()
log(Path(state()["profileDirectory"]).resolve() == profile, "only the copied profile was served")
root.destroy()
print("EDITOR_G4_LIVE " + ("OK" if all(ok for ok, _ in results) else "FAILED"), flush=True)
sys.exit(0 if all(ok for ok, _ in results) else 1)
