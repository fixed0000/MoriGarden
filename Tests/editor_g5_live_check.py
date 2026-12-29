"""G.5 / G.5A: the Tamagochi Editor's Lessons tab (Drawing and the drawing album) against the real running game on an
isolated COPIED profile.
Usage: python Tests/editor_g5_live_check.py <repo> <source-pet.json> <profile-dir-in-artifacts> [<screenshot-dir>]
The source should be a copy that already has kept drawings (e.g. the profile a --drawing-check run saved).
Checks: Drawing is published as an implemented skill (level 0..5) with what the level means and the album;
the album lists every kept drawing and shows the picture the game rendered for it; a level is set through
the game (validated there), a level above 5 is refused before sending; a new level never changes the kept
drawings. Never touches the personal garden."""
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
hatched = [e for e in data["GardenEggs"] if e.get("Hatched")]
drawer = max(sorted(hatched, key=lambda e: e["Id"]), key=lambda e: len((e.get("Tamagochi") or {}).get("Drawings") or []))
kept = len((drawer.get("Tamagochi") or {}).get("Drawings") or [])
drawer = drawer["Id"]
(profile / "pet.json").write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
for extra in ("pet.json.bak", "tamagochi-editor-state.json", "tamagochi-editor-request.json"):
    (profile / extra).unlink(missing_ok=True)

engine = repo / ".tools/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe"
os.environ["MORI_SAVE_DIRECTORY"] = str(profile)
spec = importlib.util.spec_from_file_location("tamagochi_editor_g5_live", repo / "Tools/tamagochi_editor.py")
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


def drawing(ident):
    return next(s for s in row(ident)["lessons"]["skills"] if s["id"] == "drawing")


def select(ident):
    editor.list.selection_clear(0, "end")
    editor.list.selection_set(editor.list_ids.index(ident))
    editor.select_tamagochi(None)
    pump(.5)


def shot(name, tab="Lessons"):
    if shots is None:
        return
    from PIL import ImageGrab
    editor.show_tab(tab)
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
log(kept > 0, f"the copied profile has kept drawings ({kept})")
log(pump(90, lambda: editor.connection_state == "Connected" and editor.snapshot is not None), "editor connects to the running game")
draw = drawing(drawer)
details = (draw.get("creative") or {}).get("drawing") or {}
level = draw["level"]
log(draw["implemented"] and draw["maxLevel"] == 5 and (draw.get("creative") or {}).get("action") == "draw" and details.get("description"),
    f"the game publishes Drawing as an implemented skill (level {level} of 5) with what the level means")
album = details.get("album") or []
log(len(album) == kept == details.get("count") and all(Path(a["preview"]).is_file() for a in album),
    f"the album lists all {kept} kept drawings, each with a picture rendered by the game")
pictures = {a["id"]: Path(a["preview"]).read_bytes() for a in album}
select(drawer)
editor.show_tab("Lessons")
pump(1)
log("drawing" in editor.skill_variables and editor.skill_variables["drawing"][0].get() == str(level), "the Lessons tab has an editable Drawing level")
text = editor.lesson_text.get()
log(f"Drawing: level {level} of 5" in text and "Mastery:" in text and f"Finished drawings: {kept}" in text,
    "the Lessons tab shows the level, what it means and the number of finished drawings")
log(editor.album_list.size() == kept and editor.album_image is not None and "by " in editor.album_details.get(),
    "the album viewer lists the drawings and shows the selected picture with its author")
if kept > 1:
    editor.album_list.selection_clear(0, "end"); editor.album_list.selection_set(1); editor.show_album_drawing(); pump(.3)
    log(editor.album_image is not None and album[1]["title"] in editor.album_details.get(), "another drawing can be viewed")
    editor.album_list.selection_clear(0, "end"); editor.album_list.selection_set(0); editor.show_album_drawing()
shot("editor-lessons-drawing")

# G.5A: the face of every Tamagochi is explained by the running game: state, face, reason, controller, time, action.
published = state().get("expressions") or {c["id"]: c.get("expression") for c in state()["tamagochi"]}
faces = {k: v for k, v in published.items() if v}
log(faces and all(v.get("Reason") and v.get("Controller") and "RemainingSeconds" in v and v.get("ActiveAction") for v in faces.values()),
    f"the game explains the face of every shown Tamagochi ({len(faces)})")
seen = next(iter(faces), None)
select(seen)
text = editor.expression_text.get()
log(all(w in text for w in ("Emotional state:", "Final face:", "Why:", "Controlled by:", "Time left:", "Active action:")),
    "the editor shows emotional state, final face, reason, controller, time left and the active action")
print(text)
shot("editor-face-diagnostics", "Emotions")

# Above the maximum: refused before anything is sent.
before = state()["lastRequest"]
editor.skill_variables["drawing"][0].set("6")
editor.apply(); pump(1)
log(state()["lastRequest"] == before and "between 0 and 5" in editor.status.get(), "a level above 5 is refused before sending")

# A real level, set by the game; kept drawings stay as they were.
target = 1 if level != 1 else 4
select(drawer)
editor.skill_variables["drawing"][0].set(str(target))
editor.apply()
log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied", f"Drawing level {target} is applied by the game")
after = drawing(drawer)
log(after["level"] == target and after["creative"]["drawing"]["description"] != details["description"], f"the game publishes level {target} and its meaning")
log([a["id"] for a in after["creative"]["drawing"]["album"]] == [a["id"] for a in album] and
    all(Path(a["preview"]).read_bytes() == pictures[a["id"]] for a in after["creative"]["drawing"]["album"]),
    "a new level never changes the kept drawings")
helpers["focus_game"]()
pump(3)
select(drawer)
log(f"Drawing: level {target} of 5" in editor.lesson_text.get(), "the Lessons tab shows the new level")
stop_game()
log(Path(state()["profileDirectory"]).resolve() == profile, "only the copied profile was served")
root.destroy()
print("EDITOR_G5_LIVE " + ("OK" if all(ok for ok, _ in results) else "FAILED"), flush=True)
sys.exit(0 if all(ok for ok, _ in results) else 1)
