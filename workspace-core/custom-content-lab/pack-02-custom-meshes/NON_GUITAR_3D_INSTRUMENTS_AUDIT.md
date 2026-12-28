# Non-Guitar 3D Venue Instruments Audit (`YARG.Venue.Instruments` & `YARG.Venue.Characters`)

> **Scope:** Read-only architectural inspection of `C:\Dev\YARG-RealGuitar\Assets\Script\Venue\Instruments\*`, `Assets\Script\Venue\Characters\*`, `Assets\Editor\InstrumentAnchors\*`, `Assets\Script\Tour\ShopCosmeticApplier.cs`, `DefaultBass.prefab`, and `Microphone.prefab`.  
> **Workstream:** `custom-3d-pack-02` (`100%` isolated inside `C:\Dev\YARG-Workspace\custom-content-lab\pack-02-custom-meshes\`)

---

## 1. Runtime `.yarginst` Support Matrix Across All 5 Performer Roles

| `VenueCharacter.CharacterType` | Enum Value | `.yarginst` Runtime Loader (`CustomInstrumentResolver`) | Required Root Anchor Component (`InstrumentAnchorValidation`) | Required `MountKind` & Child Transforms | Shop Applier (`ShopCosmeticApplier`) | Live Status & Caveats |
| :--- | :---: | :---: | :--- | :--- | :---: | :--- |
| **`Bass`** | `0` | **100% Supported** (`SELECTABLE_ROLES`) | `GuitarInstrumentAnchors` (`guid: 6be262b6984f44f40ba6afcbc3bd7f8b`) | `HandheldTorso` (`0`) · `MountPoint`, `Fret1`, `Fret20`, `StrumTarget` (+ optional `LeftElbowHint`, `RightElbowHint`) | **100% Wired** (`Category: "Bass"`, `InstrumentRole: "Bass"`) | **100% Live Today** — full two-hand `GuitarIKDriver`, automatic `InstrumentReachSolver` scaling, and `UpperChest` -> `Hips` mounting identical to `Guitar`, calibrated against long-scale `DefaultBass.prefab` (`|MountPoint - Fret1| = 0.632 m`). |
| **`Guitar`** | `1` | **100% Supported** (`SELECTABLE_ROLES`) | `GuitarInstrumentAnchors` (`guid: 6be262b6984f44f40ba6afcbc3bd7f8b`) | `HandheldTorso` (`0`) · `MountPoint`, `Fret1`, `Fret20`, `StrumTarget` (+ optional `LeftElbowHint`, `RightElbowHint`) | **100% Wired** (`Category: "Guitar"`, `InstrumentRole: "Guitar"`) | **100% Live Today** — calibrated against `DefaultGuitar.prefab` (`|MountPoint - Fret1| = 0.480 m`). |
| **`Drums`** | `2` | **Rejected** (`ResolveAsync` returns `null` at lines 61–64) | *None* (`TryValidate` fails: `"role Drums has no runtime consumer yet"`) | *Planned `StageFixed` (`2`), not implemented* | Not in `IsInstrumentCategory` | **Not Supported as `.yarginst` in v1** — drum kits are stage-fixed props authored directly inside `.yarground` 3D venue bundles. |
| **`Vocals`** (Microphone) | `3` | **Supported with Character Socket Gate** (`SELECTABLE_ROLES`) | `SingleMountInstrumentAnchors` (`guid: 46affd16259f58f47a3d6f7551db9815`) | `HandheldHand` (`1`) · `MountPoint` (single hand grip transform) | **100% Wired** (`Category: "Vocals"`, `InstrumentRole: "Vocals"`) | **Natively Exportable & Validated Today** — discovers in Settings & equips via `ShopCosmeticApplier`. At venue load, `CustomInstrumentResolver.HasMicAttachPoint()` mounts the custom `.yarginst` mic onto any `.yargchar` character with an enabled `InstrumentAttachSlot.VocalsMic` socket (characters without `VocalsMic` fall back to `Resources/Animations/Vocals/Microphone.prefab`). |
| **`Keys`** | `4` | **Rejected** (`ResolveAsync` returns `null` at lines 61–64) | *None* (`TryValidate` fails: `"role Keys has no runtime consumer yet"`) | *Planned `StageFixed` (`2`), not implemented* | Not in `IsInstrumentCategory` | **Not Supported as `.yarginst` in v1** — keyboard rigs live inside `.yarground` venue scenes (note: a Keytar hybrid could be exported under `Role = Guitar` with `HandheldTorso` IK if desired later). |

---

## 2. Exact Source-Code Citations

1. **Role & Marker Validation Gate (`Assets/Script/Venue/Instruments/InstrumentAnchorValidation.cs`, lines 11–95):**
   - Checks `prefab.GetComponent<InstrumentAnchors>()` and requires `anchors.Role == role`.
   - `Guitar` and `Bass` share the exact `case VenueCharacter.CharacterType.Guitar: case VenueCharacter.CharacterType.Bass:` branch requiring `GuitarInstrumentAnchors`, `MountKind == InstrumentMountKind.HandheldTorso`, and non-null `MountPoint`, `Fret1`, `Fret20`, and `StrumTarget`.
   - `Vocals` uses `case VenueCharacter.CharacterType.Vocals:` requiring `anchors.MountKind == InstrumentMountKind.HandheldHand` and `anchors.MountPoint != null` (instantiated via concrete subclass `SingleMountInstrumentAnchors`).
   - `Drums` and `Keys` hit `default:` (`error = $"role {role} has no runtime consumer yet"`).
2. **Shipped Reference Long-Scale Bass (`Assets/Resources/Instruments/Bass/DefaultBass.prefab`):**
   - `Role: 0` (`VenueCharacter.CharacterType.Bass`), `MountKind: 0` (`HandheldTorso`), root rotation `Quaternion.identity`.
   - `MountPoint = (-0.0010, +0.0110, -0.2180)`, `Fret1 = (-0.0693, -0.0256, -0.8448)`, `Fret20 = (-0.0660, -0.0355, -0.4220)`, `StrumTarget = (+0.0670, +0.0960, -0.1720)`.
   - `|MountPoint - Fret1| = 0.6316 m` (sits cleanly inside `InstrumentExportWindow`'s shipped reference range `[0.470 m, 0.701 m]`, reflecting a true elongated 34" bass scale vs. `DefaultGuitar`'s `0.480 m`).
3. **Vocals Microphone Authoring & Mounting (`AnchorAuthoringWindow.cs` line 408, `AnchorAuthoringBody.cs` line 70, `CharacterAssembler.cs` lines 486–521):**
   - `AnchorAuthoringWindow.ScaffoldAnchors()` adds `SingleMountInstrumentAnchors` with `Role = Vocals`, `MountKind = HandheldHand`, and `MountPoint` at the handle grip (`MIC_MOUNT_POSITION = (0, 0, -0.02)`).
   - `CharacterRigController.AlignInstrumentToTarget()` snaps `MountPoint` 1:1 in position and rotation onto the character's `InstrumentAttachSlot.VocalsMic` socket (`AnchorAuthoringBody` tilts the reference right-hand wrist socket `Euler(-50°, 0°, 0°)` so a microphone oriented along its capsule axis points cleanly toward the singer's mouth).

---

## 3. Pack #2 Non-Guitar Proofs Delivered

Based on this audit, Pack #2 builds and round-trip verifies **both** non-guitar `.yarginst` roles supported by YARG's runtime today:
1. **`neon-stage-bass.yarginst` (`Role = Bass`, `GuitarInstrumentAnchors`, `HandheldTorso`):**
   - True elongated long-scale 4-string custom sculpted Bass silhouette calibrated 1:1 to `DefaultBass.prefab` (`|MountPoint - Fret1| = 0.632 m`), featuring 4 heavy-gauge wound strings, 2+2 oversized clover/paddle tuning keys, split P-coil + bridge J-coil pickups, sandblasted midnight swamp ash with cyan ceruse grain, and dual cyan/gold fret-aligned inlays.
2. **`vintage-chrome-stage-mic.yarginst` (`Role = Vocals`, `SingleMountInstrumentAnchors`, `HandheldHand`):**
   - Classic Art Deco ribbed chrome stage condenser/dynamic vocal microphone with precision horizontal grill fins, glowing electric-cyan & 24K brushed gold acoustic ring collar, tapered satin-obsidian ergonomic grip handle, XLR base barrel, and calibrated `MountPoint` hand-grip anchor passing `InstrumentAnchorValidation.TryValidate(..., Vocals)` on round-trip `AssetBundle.LoadFromFile` reload.
