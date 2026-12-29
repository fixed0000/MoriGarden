"""G.6: the Tamagochi Editor's Lessons tab (Dancing) against the real running game on an isolated COPIED profile.
Usage: python Tests/editor_g6_live_check.py <repo> <source-pet.json> <profile-dir-in-artifacts> [<screenshot-dir>]
Checks: Dancing is published as an implemented skill (0..5) with the meaning of the level and the six qualities;
a Pet in the dancing class shows its lesson; a dance that begins by itself is seen while it goes on; 0 stops it
without other effects; a level above 5 is refused before sending; only the selected Pet changes; the level is
kept after the game is closed and started again; nothing is written while the game is not connected.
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
hatched = sorted((e for e in data["GardenEggs"] if e.get("Hatched") and e.get("Tamagochi")), key=lambda e: e["Id"])
pupil = hatched[0]["Id"]
dancers = [e["Id"] for e in hatched[1:]]
for egg in hatched[1:]:  # masters in good spirits, so that a dance begins by itself soon
    egg["Tamagochi"].setdefault("Skills", {})["dancing"] = 5
    egg["Tamagochi"].update(Energy=95, Fullness=95, Joy=75, Fun=35)
hatched[0]["Tamagochi"].setdefault("Skills", {})["dancing"] = 1
data["Academy"] = {"ActiveSeconds": 5500, "Receipts": [], "Students": [{"Id": "g6-live-pupil", "TamagochiId": pupil, "LessonId": "dancing",
    "Level": 2, "Seat": 0, "ProgressSeconds": 90, "Status": "Learning", "Granted": False, "HomeArea": "garden", "EnrolledAt": 5410}]}
(profile / "pet.json").write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
for extra in ("pet.json.bak", "tamagochi-editor-state.json", "tamagochi-editor-request.json"):
    (profile / extra).unlink(missing_ok=True)

engine = repo / ".tools/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe"
os.environ["MORI_SAVE_DIRECTORY"] = str(profile)
spec = importlib.util.spec_from_file_location("tamagochi_editor_g6_live", repo / "Tools/tamagochi_editor.py")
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


def dancing(ident):
    return next(s for s in row(ident)["lessons"]["skills"] if s["id"] == "dancing")


def active(ident):
    return ((dancing(ident).get("creative") or {}).get("dance") or {}).get("active")


def set_level(ident, value):
    select(ident)
    editor.skill_variables["dancing"][0].set(str(value))
    editor.apply()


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


def start():
    global game
    game = helpers["start_game"]()
    helpers["focus_game"].__globals__["game"] = game


def stop_game():
    if game.poll() is None:
        subprocess.run(["taskkill", "/PID", str(game.pid), "/T", "/F"], capture_output=True)
        game.wait()


start()
atexit.register(stop_game)
editor = module.TamagochiEditor(root)
log(pump(90, lambda: editor.connection_state == "Connected" and editor.snapshot is not None), "editor connects to the running game")
first = dancing(dancers[0])
details = (first.get("creative") or {}).get("dance") or {}
log(first["implemented"] and first["maxLevel"] == 5 and first["level"] == 5 and first["creative"].get("action") == "dance" and details.get("description"),
    "the game publishes Dancing as an implemented skill (5 of 5) with what the level means")
select(dancers[0]); editor.show_tab("Lessons"); pump(1)
text = editor.lesson_text.get()
log("Dancing: level 5 of 5" in text and details["description"] in text and
    all(w in text for w in ("accuracy", "rhythm", "length", "complexity", "confidence", "expressiveness", "Favourite dance:")),
    "the Lessons tab shows the level, its meaning, the six qualities and the favourite dance")
select(pupil)
text = editor.lesson_text.get()
log("Dancing lesson in progress: booked level 2" in text and "Learning" in text, "the lesson of a pupil in the dancing class is shown with the booked level")
shot("editor-lessons-dancing-pupil")
log(dancing(pupil)["level"] == 1, "watching the lesson changes nothing")

# A dance that begins by itself.
# (Mori pauses itself without the focus: when its time stands still, the window gets the focus back.)
helpers["focus_game"]()
seen = []
clock = {"at": None, "since": time.time(), "again": 0}


def performing():
    at = state()["academy"]["activeSeconds"]
    if at != clock["at"]:
        clock.update(at=at, since=time.time())
    elif time.time() - clock["since"] > 8 and clock["again"] < 20:
        clock.update(since=time.time(), again=clock["again"] + 1)
        helpers["focus_game"]()
    for ident in dancers:
        now = active(ident)
        if now and now["phase"] == "Dance" and 0.03 < now["progress"] < .4:
            seen.append((ident, now)); return True
    return False


pump(420, performing)
print(f"garden time {state()['academy']['activeSeconds']-5500:.0f} s, focus given back {clock['again']} times", flush=True)
log(bool(seen), "a dance begins by itself in the running game" + (f": {seen[0][1]['title']} (level {seen[0][1]['level']})" if seen else ""))
if seen:
    who = seen[0][0]
    select(who)
    log("performing now" in editor.lesson_text.get() and "Dancing now:" in editor.lesson_text.get(), "the editor shows the dance in progress")
    shot("editor-lessons-dancing-now")
    before = {c["id"]: dancing(c["id"])["level"] for c in state()["tamagochi"]}
    pending = active(who) is not None
    set_level(who, 0)
    log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied", "Dancing 0 is applied by the game" + ("" if pending else " (the dance had just ended)"))
    helpers["focus_game"](); pump(2)
    log(active(who) is None and not dancing(who)["creative"]["performing"] and dancing(who)["level"] == 0, "level 0 ends the dance")
    log(all(dancing(i)["level"] == v for i, v in before.items() if i != who), "only the selected Pet changed")
else:
    who = dancers[0]

request = state()["lastRequest"]
select(who); editor.skill_variables["dancing"][0].set("6"); editor.apply(); pump(1)
log(state()["lastRequest"] == request and "between 0 and 5" in editor.status.get(), "a level above 5 is refused before sending")
set_level(who, 4)
log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied" and dancing(who)["level"] == 4, "level 4 is applied by the game")
helpers["focus_game"](); pump(4)
select(who)
log("Dancing: level 4 of 5" in editor.lesson_text.get(), "the Lessons tab shows the new level")
shot("editor-lessons-dancing-level4")

# Closed: nothing is written. Started again: the level is still there.
stop_game()
log(pump(40, lambda: editor.connection_state != "Connected"), "the editor notices that the game is closed")
files = {f: (profile / f).read_bytes() for f in ("pet.json", "tamagochi-editor-request.json") if (profile / f).exists()}
editor.skill_variables["dancing"][0].set("1"); editor.apply(); pump(1)
log(all((profile / f).read_bytes() == b for f, b in files.items()), "without a connection nothing is written")
saved = json.loads((profile / "pet.json").read_text(encoding="utf-8-sig"))
log(next(e for e in saved["GardenEggs"] if e["Id"] == who)["Tamagochi"]["Skills"].get("dancing") == 4, "the level is in the save")
start()
log(pump(90, lambda: editor.connection_state == "Connected" and row(who) is not None) and dancing(who)["level"] == 4, "after a restart the game still has level 4")
stop_game()
log(Path(state()["profileDirectory"]).resolve() == profile, "only the copied profile was served")
root.destroy()
print("EDITOR_G6_LIVE " + ("OK" if all(ok for ok, _ in results) else "FAILED"), flush=True)
sys.exit(0 if all(ok for ok, _ in results) else 1)
