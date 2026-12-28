# Release `GlobalAudioHandler._instanceLock` before enumerating input devices

- **Target Repository:** `YARC-Official/YARG.Core` (`master`)
- **Base Commit Verified:** `d29408e4` (`upstream/master`)
- **Patch File:** `pr-01-yarg-core-audio-lock-stall.patch`

---

## Suggested PR Title

`Release GlobalAudioHandler._instanceLock before enumerating input devices`

---

## Ready-to-Paste PR Body

### Summary

Releases `GlobalAudioHandler._instanceLock` after capturing a local reference to `_instance` in `GlobalAudioHandler.GetAllInputDevices()`, matching the lock pattern already used in `GlobalAudioHandler.CreateInputDeviceAsync()`.

### Problem

On the Unity side, `MicrophoneWatcher` polls `GlobalAudioHandler.GetAllInputDevices()` on a background thread (`UniTask.RunOnThreadPool`) so hardware channel probing does not block the main thread.

However, `GlobalAudioHandler.GetAllInputDevices()` held `_instanceLock` for the entire `GetAllInputDevices()` call. On Windows machines with virtual audio buses (such as Voicemeeter B1/B2/B3 or Virtual Cable) or Bluetooth Hands-Free endpoints, BASS input channel probing can take several seconds per silent or slow endpoint (up to ~22 seconds total at startup). While the background poll held `_instanceLock`, any main-thread `GlobalAudioHandler` call (`SetMasterVolume`, `LoadSfx`, `PlaySoundEffect`, etc.) blocked waiting on the same lock and froze Unity's main thread during startup and hot-plug polls.

### Fix

Copy `_instance` to a local `AudioManager` variable inside `lock (_instanceLock)` (throwing `NotInitializedException` if null) and invoke `instance.GetAllInputDevices()` outside the lock, identical to `CreateInputDeviceAsync` right below it.

### Testing

- Verified clean `git apply --check` and `dotnet build -c Release` against `YARC-Official/YARG.Core` `master`.
- Tested on Windows 11 with Voicemeeter virtual inputs and Bluetooth audio endpoints connected: main-thread lock contention during startup microphone enumeration dropped from ~22 seconds to 0 ms.
