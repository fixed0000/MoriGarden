"""G.3B: the Tamagochi Editor's Health tab against the real running game on an isolated COPIED profile.
Usage: python Tests/editor_g3b_live_check.py <repo> <source-pet.json> <profile-dir-in-artifacts> [<screenshot-dir>]
Checks: the health of every Tamagochi is published and shown live; a change is sent only after the user's
confirmation (a declined confirmation sends nothing); an illness with a duration is applied by the game
through the bridge; an out-of-range duration is refused before sending; "Healthy" clears the illness.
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
patient = sorted(e["Id"] for e in data["GardenEggs"] if e.get("Hatched"))[0]
(profile / "pet.json").write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
for extra in ("pet.json.bak", "tamagochi-editor-state.json", "tamagochi-editor-request.json"):
    (profile / extra).unlink(missing_ok=True)

engine = repo / ".tools/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe"
os.environ["MORI_SAVE_DIRECTORY"] = str(profile)
spec = importlib.util.spec_from_file_location("tamagochi_editor_g3b_live", repo / "Tools/tamagochi_editor.py")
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
    editor.show_tab("Health")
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
snap = state()
log(all(c.get("health") is not None for c in snap["tamagochi"]) and len((snap.get("healthCatalog") or {}).get("illnesses", [])) == 6,
    "the game publishes the health of every Tamagochi and the six illnesses")
log((row(patient)["health"] or {}).get("illness") == "none", "the copied old save loads healthy")
select(patient)
editor.show_tab("Health")
log("Diagnosis: Healthy" in editor.health_text.get() and "Next onset check in" in editor.health_text.get(),
    "the Health tab shows the diagnosis and the next onset check")

# A declined confirmation sends nothing.
asked = []
editor.confirm = lambda title, text: (asked.append(text), False)[1]
editor.health_choice.set("Hiccups"); editor.health_minutes.set("25")
before = state()["lastRequest"]
editor.apply_health(); pump(2)
log(len(asked) == 1 and "Hiccups" in asked[0] and "25 min" in asked[0] and state()["lastRequest"] == before and
    (row(patient)["health"] or {}).get("illness") == "none", "a declined confirmation sends no change")

# An out-of-range duration is refused before sending (and before asking).
editor.health_minutes.set("500")
editor.apply_health(); pump(1)
log(len(asked) == 1 and state()["lastRequest"] == before and "minutes" in editor.status.get(), "an out-of-range duration is refused before sending")

# A confirmed illness is applied by the game.
editor.confirm = lambda title, text: (asked.append(text), True)[1]
editor.health_minutes.set("25")
editor.apply_health()
log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied", "a confirmed illness is applied by the game")
health = row(patient)["health"]
log(health["illness"] == "hiccups" and health["ill"] and abs(health["durationSeconds"] - 1500) < 1, "the game publishes hiccups for 25 min")
ill_for = health["illForSeconds"]
helpers["focus_game"]()
pump(8)
later = row(patient)["health"]
log(later["illForSeconds"] > ill_for + 4 and later["illness"] == "hiccups", f"the illness clock runs live ({ill_for:.1f} -> {later['illForSeconds']:.1f} s)")
select(patient)
log("Diagnosis: Hiccups" in editor.health_text.get() and "Symptom:" in editor.health_text.get(), "the Health tab shows the illness live")
shot("editor-health-ill")

# Healthy clears it; no symptom stays shown.
editor.health_choice.set("Healthy")
editor.apply_health()
log(pump(20, lambda: editor.pending is None) and state()["status"] == "Applied", "Healthy is applied by the game")
pump(1.5)
health = row(patient)["health"]
log(health["illness"] == "none" and not health["ill"] and not health["symptomActive"] and health["lastOutcome"] == "EditorCleared",
    "the illness is cleared, no symptom stays shown")
select(patient)
shot("editor-health-cleared")
stop_game()
log(Path(state()["profileDirectory"]).resolve() == profile, "only the copied profile was served")
root.destroy()
print("EDITOR_G3B_LIVE " + ("OK" if all(ok for ok, _ in results) else "FAILED"), flush=True)
sys.exit(0 if all(ok for ok, _ in results) else 1)
