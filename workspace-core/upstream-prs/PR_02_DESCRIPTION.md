# Fix startup audio stalls on silent virtual buses and Bluetooth Hands-Free mics

- **Target Repository:** `YARC-Official/YARG` (`dev`)
- **Base Commit Verified:** `a8f612f7` (`upstream/dev`)
- **Patch File:** `pr-02-yarg-startup-audio-and-bt-mic.patch`
- **Companion Core PR:** `pr-01-yarg-core-audio-lock-stall.patch` (`YARC-Official/YARG.Core`)

---

## Suggested PR Title

`Fix startup audio stalls on silent virtual buses and Bluetooth Hands-Free mics`

---

## Ready-to-Paste PR Body

### Summary

Eliminates three compounding Windows audio startup and Overshell microphone stalls affecting users with Voicemeeter / virtual audio cables or connected Bluetooth headsets:

1. **`BassMicChannelProbe.cs`: Break early when a working stream delivers digital-zero frames.**
   When a virtual or muted input bus (for example, an idle Voicemeeter output bus) opens cleanly and delivers valid PCM callbacks filled with `0` samples, `CountActiveChannels()` waits out its 400 ms window and returns `0`. Previously, `Probe()` continued looping through all 6 `(channels, sampleRate)` fallback configurations (`6 x 400 ms = 2.4 s` wasted per idle virtual bus). Tracking `_receivedAnyFrame` lets `Probe()` break immediately after the first valid all-zero stream instead of repeating five more guaranteed 400 ms timeouts on the same silent bus.

2. **`SettingsManager.Settings.cs`: Skip redundant startup audio teardown in `EffectsModeCallback`.**
   During boot, `GlobalAudioHandler` initializes BASS output before `SettingsManager.LoadSettings()` runs. Inside `LoadSettings()`, `SettingContainer.IsInitialized` is set to `true` right before `ForceInvokeCallback()` iterates over all settings. Because `EffectsModeCallback` lacked an initial-load guard (unlike `MetronomePreviewCallback`), every launch queued a full `ReleaseMicrophones()` + `GlobalAudioHandler.ReinitializeOutput()` + `ResolveMicrophones()` cycle two frames after settings load even though the configured effects mode had not changed. Tracking `_effectsModeInitialized` and `_lastAppliedEffectsMode` skips the no-op startup teardown while preserving runtime toggles between Quality and Performance modes.

3. **`MicMetering.cs`: Open free Overshell metering inputs asynchronously and skip Bluetooth HFP auto-open.**
   Opening the Overshell Microphones screen previously called `_game.OpenFreeMic(info)` synchronously on the main thread for every unassigned input device. On Windows, opening a Bluetooth Hands-Free Profile endpoint (`Headset (...)` / `Hands-Free`) triggers a ~5 second driver stall and can force the headset from stereo A2DP playback into low-bandwidth mono SCO hands-free mode. `OpenMissingFreeLevels()` now skips Bluetooth HFP endpoints during background tap metering and opens remaining free inputs asynchronously via `GlobalAudioHandler.CreateInputDeviceAsync()`, validating generation and listening state before registering the `MicLevel` on the main thread.

### Testing

- Verified clean `git apply --check` against `YARC-Official/YARG` `dev`.
- Profiled cold startup on Windows 11 with multiple Voicemeeter virtual buses and a paired Bluetooth headset:
  - Silent virtual bus channel-probe cost dropped from ~2.4 s per bus to ~400 ms per bus (and runs off the main thread without blocking `GlobalAudioHandler` when paired with the companion `YARG.Core` lock fix).
  - Redundant startup `ReinitializeOutput()` teardown during `LoadSettings()` is eliminated.
  - Opening and closing the Overshell Microphones card no longer freezes the UI or drops Bluetooth headphone output into Hands-Free telephony mode.
