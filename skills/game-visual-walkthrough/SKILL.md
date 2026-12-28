---
name: game-visual-walkthrough
description: >-
  Provide real-time visual game walkthrough assistance by capturing fast 720p
  screenshots of the active game window, fetching and annotating online guide
  maps with pinpoint markers, and giving concise step-by-step directions. Use
  whenever the user asks to see their screen, locate an objective on a map, or
  walk through a quest step-by-step while playing.
---

# Live Visual Game Walkthrough & Map Annotation

Use this skill when the user is actively playing a game and asks for live navigation, quest help, or annotated maps.

## Fast Screen Capture (`scripts/screen_watcher.py` + `scripts/capture_and_annotate.py`)

**Zero-latency cache first:** Check if the lightweight background watcher is running—when active, `C:\Users\tycox\.gemini\antigravity\brain\game_watch_cache\latest.jpg` (plus `frame_1.jpg`..`frame_4.jpg` and `state.json`) is already updated every ~1.5 s on scene changes, so you can call `read_file` directly on `latest.jpg` with **zero capture delay**!

To start/check/stop the background watcher:
```powershell
python "C:\Users\tycox\.gemini\config\skills\game-visual-walkthrough\scripts\screen_watcher.py" start
python "C:\Users\tycox\.gemini\config\skills\game-visual-walkthrough\scripts\screen_watcher.py" status
python "C:\Users\tycox\.gemini\config\skills\game-visual-walkthrough\scripts\screen_watcher.py" stop
```

If the watcher isn't running, capture the active game window as a lightweight `1280x720` JPEG into the conversation's `scratch/` folder and inspect it immediately via `read_file`:

```powershell
python "C:\Users\tycox\.gemini\config\skills\game-visual-walkthrough\scripts\capture_and_annotate.py" capture --out "<artifactDir>\scratch\screen_now.jpg"
```

- Check the compass, quest markers, mini-map, or Journal/Map UI directly from the captured JPEG.
- If the user's camera is blocked by a wall or HUD is hidden, ask them to open their **Map** or **Journal** once so you can read exact markers and fog-of-war landmarks.

## Online Guide Map Lookup & Annotation

When a quest uses a vague search circle or the user asks "where is it on the map?":
1. Search online guides (`powerpyx`, `ign`, `inara.cz`, `mapgenie`, `fextralife`, etc.) for the exact location name and landmark cues.
2. Fetch the guide's full-resolution map screenshot (or take the user's own map screenshot) into the conversation's `scratch/` folder.
3. If the image isn't already clearly circled, annotate it with a bright red circle/arrow/label using:
   ```powershell
   python "C:\Users\tycox\.gemini\config\skills\game-visual-walkthrough\scripts\capture_and_annotate.py" annotate --in "<src>" --out "<artifactDir>\annotated-map.jpg" --x <px> --y <px> --r <radius> --label "<Name>"
   ```
4. Copy/save the final map into `<artifactDir>\` (not `scratch/`) so you can embed it directly in chat with `![Label](file:///...)` alongside 2–3 concise directional bullets relative to the user's own map markers.
