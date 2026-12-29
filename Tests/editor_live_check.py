"""Real two-application check: a running Mori game and the real Tamagochi Editor on an isolated
copied profile. Usage: python Tests/editor_live_check.py <repo> <profile-dir>
The profile directory must hold a COPY of pet.json (never the personal garden). It starts
the real game twice, a duplicate game once, and drives the real Tk editor."""
import importlib.util, json, os, subprocess, sys, time
from pathlib import Path

repo, profile = Path(sys.argv[1]), Path(sys.argv[2])
engine = repo / ".tools/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe"
os.environ["MORI_SAVE_DIRECTORY"] = str(profile)

spec = importlib.util.spec_from_file_location("tamagochi_editor_live", repo / "Tools/tamagochi_editor.py")
module = importlib.util.module_from_spec(spec); spec.loader.exec_module(module)
import tkinter as tk
root = tk.Tk(); root.withdraw()
results = []

def log(ok, text):
    results.append((ok, text)); print(("PASS " if ok else "FAIL ") + text, flush=True)

def pump(seconds, until=None):
    end = time.time() + seconds
    while time.time() < end:
        root.update(); time.sleep(.05)
        if until and until(): return True
    return bool(until and until())

def start_game():
    env = dict(os.environ)
    return subprocess.Popen([str(engine), "--path", str(repo)], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

def state():
    return json.loads((profile / "tamagochi-editor-state.json").read_text(encoding="utf-8"))

game = start_game()
editor = module.TamagochiEditor(root)
log(editor.connection_state in ("Connecting", "Disconnected"), f"editor starts as {editor.connection_state} before the game publishes")
connected = pump(60, lambda: editor.connection_state == "Connected" and editor.snapshot is not None)
log(connected, "editor detects the running game on the copied profile: Connected")
first_session = state()["session"]
log("main" in editor.roster and len(editor.roster) >= 2, f"roster received from the game: {list(editor.roster)[:4]}")

def edit_joy(value):
    editor.selected = "main"; editor.reload(force=True); pump(1)
    editor.variables["Joy"].set(str(value)); editor.apply()
    applied = pump(15, lambda: editor.pending is None)
    snap = state()
    main = next(c for c in snap["tamagochi"] if c["id"] == "main")
    return applied and snap["status"] == "Applied" and abs(float(main["parameters"]["Joy"]) - value) < 1.0

log(edit_joy(41), "edit sent from the editor is applied by the game and confirmed back (Joy=41)")
pump(3)
saved = json.loads((profile / "pet.json").read_text(encoding="utf-8"))
log(abs(float(saved["Joy"]) - 41) < 1.5, "the game saved the confirmed edit into the copied profile only")

game.kill(); game.wait()
gone = pump(12, lambda: editor.connection_state == "Disconnected")
log(gone, "after the game stops, the stale snapshot is no longer treated as a connection: Disconnected")
editor.variables["Joy"].set("55"); editor.apply()
log(editor.pending is None and "not connected" in editor.status.get(), "edits are refused while disconnected instead of waiting for a dead game")

game = start_game()
back = pump(60, lambda: editor.connection_state == "Connected" and editor.snapshot is not None and editor.snapshot.get("session") == state()["session"] != first_session)
log(back, "after restart the editor reconnects to the new session without deleting files")
log(edit_joy(63), "edit after reconnection is applied and confirmed (Joy=63)")

second = start_game()
pump(20)
log(state()["session"] == editor.snapshot["session"] and editor.connection_state == "Connected",
    "a second game on the same profile does not take over the editor connection")
second.kill(); second.wait()

game.kill(); game.wait()
log(Path(state()["profileDirectory"]).resolve() == profile.resolve(), "the game served only the copied profile, never the personal garden")
root.destroy()
print("EDITOR_LIVE " + ("OK" if all(ok for ok, _ in results) else "FAILED"), flush=True)
sys.exit(0 if all(ok for ok, _ in results) else 1)
