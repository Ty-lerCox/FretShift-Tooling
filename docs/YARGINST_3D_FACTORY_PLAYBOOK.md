# 3D `.yarginst` Guitar & Procedural Double-Neck Factory Playbook

This playbook documents how to rebuild FretShift's custom 3D `.yarginst` venue guitars and showroom hero renders from the backed-up C# Editor and Python scripts under [`workspace-core/custom-content-lab/`](../workspace-core/custom-content-lab/).

> [!IMPORTANT]
> Binary `.yarginst` AssetBundles, `2048x2048` PBR PNG textures, `.fbx`/`.obj` 3D meshes, and showroom `.png` renders are intentionally excluded from `Ty-lerCox/FretShift-Private-Tooling` (shipped public guitars already live in `Ty-lerCox/FretShift` under `Assets/StreamingAssets/shop_art/`). This vault preserves 100% of the proprietary build, planar-UV, contour-pinstripe, procedural CAD mesh, and `YARGPKG` CRC32 verification code.

---

## 1. Backed-Up Factory Components

| Relative Path (`workspace-core/custom-content-lab/`) | Purpose |
| :--- | :--- |
| `CONTENT_PIPELINE_AUDIT.md` | Full 3-tier technical audit of YARG's `HighwayPreset`, `.yarginst`, `.yargchar` (`UniVRM v0.131.0`), and `GuitarIKDriver` runtime contracts |
| `tier2-3d-guitar-spike/inspect/inspect_report.txt` | Reference metric IK anchor world coordinates (`|MountPoint - Fret1| = 0.480 m`) and 8-submesh UV layout extracted from `DefaultGuitar.prefab` |
| `tier2-3d-guitar-spike/unity-yarginst-builder/Assets/Editor/YargInstBuilder.cs` | Single-guitar headless Unity `6000.3.5f2` `.yarginst` exporter, semantic planar UV re-projector, UV-contour cyan binding baker, round-trip `AssetBundle.LoadFromFile` verifier, and 4-angle URP turntable renderer |
| `tier2-3d-guitar-spike/unity-yarginst-builder/Assets/Editor/TourPackBuilder.cs` | Data-driven 5-guitar Tour Gear Pack #1 `.yarginst` factory (`Obsidian Pulse Custom`, `Classic Sunburst Tribute`, `Seattle Grunge Relic`, `Neon Pop Synth Custom`, `24K Gold Prestige Headliner`) + 16:9 Gear Shop Showroom Hero renderer |
| `tier2-3d-guitar-spike/unity-yarginst-builder/Assets/Script/Venue/...` | Minimal serialized MonoBehaviour shims (`InstrumentAnchors.cs`, `GuitarInstrumentAnchors.cs`, `VenueCharacter.cs`) matching YARG's exact assembly/GUID expectations in an isolated URP builder project |
| `tour-gear-pack-01/build_manifest_and_gallery.py` | Python `YARGPKG\0` binary header, CRC32, and embedded `UnityFS` AssetBundle validator + deterministic SHA-256 manifest and gallery composer |
| `tour-gear-pack-01/tour_gear_pack_01_manifest.json` | Canonical metadata, pricing, tour-unlock tags, IK anchor verification, and SHA-256 / CRC32 records for all 5 Tour Gear Pack #1 3D guitars, highways, and badges |
| `tier2b-custom-mesh-doubleneck/build_hydra_doubleneck_mesh.py` | Procedural Python CAD mesh generator (`numpy` + `Pillow`) producing the ~20k-triangle watertight `fretshift_hydra_doubleneck.obj` (12-string upper + 6-string playable lower neck aligned to `< 2 mm` of `DefaultGuitar` IK anchors) + logarithmic fret-aligned albedo/emission maps |
| `tier2b-custom-mesh-doubleneck/unity-hydra-builder/Assets/Editor/HydraDoubleNeckBuilder.cs` | Tier 2B custom-mesh `.yarginst` builder, IK anchor copier/validator, `DefaultGuitar` vs. Hydra side-by-side anchor overlay renderer, and 16:9 showroom hero renderer |

---

## 2. Rebuilding Tour Gear Pack #1 (`.yarginst` Variants) on a Fresh PC

1. Restore `workspace-core\custom-content-lab\` to `C:\Dev\YARG-Workspace\custom-content-lab\`.
2. Copy `DefaultGuitar.prefab` and `Model\electric_guitar.fbx` (plus `.meta` files so script GUIDs match) from `C:\Dev\YARG-RealGuitar\Assets\Resources\Instruments\Guitar\` into `unity-yarginst-builder\Assets\Resources\Instruments\Guitar\`.
3. Place `2048x2048` PBR source textures (`<prefix>_body_albedo.png`, `<prefix>_pickguard_albedo.png`, etc.) under `tier2-3d-guitar-spike\textures\` or `unity-yarginst-builder\Assets\TourPack01\SourceTextures\`.
4. Run headless Unity `6000.3.5f2` via `Start-Process -Wait -PassThru`:
   ```powershell
   $unity = "C:\Dev\UnityEditors\6000.3.5f2\6000.3.5f2\Editor\Unity.exe"
   $proj  = "C:\Dev\YARG-Workspace\custom-content-lab\tier2-3d-guitar-spike\unity-yarginst-builder"
   $log   = "C:\Dev\YARG-Workspace\custom-content-lab\tour-gear-pack-01\unity_tour_pack_build.log"
   $p = Start-Process -FilePath $unity -ArgumentList @(
     "-batchmode", "-quit",
     "-projectPath", "`"$proj`"",
     "-executeMethod", "TourPackBuilder.BuildAll",
     "-logFile", "`"$log`""
   ) -Wait -PassThru
   if ($p.ExitCode -ne 0) { throw "TourPackBuilder failed ($($p.ExitCode))" }
   ```
5. Verify binary `YARGPKG` CRC32 headers and regenerate `tour_gear_pack_01_manifest.json`:
   ```powershell
   python "C:\Dev\YARG-Workspace\custom-content-lab\tour-gear-pack-01\build_manifest_and_gallery.py"
   ```

---

## 3. Rebuilding the Procedural Double-Neck (`FretShift Hydra Twin-Neck`)

1. Generate the watertight multi-material `.obj` mesh and fret-aligned textures directly from Python:
   ```powershell
   python -m pip install numpy pillow
   python "C:\Dev\YARG-Workspace\custom-content-lab\tier2b-custom-mesh-doubleneck\build_hydra_doubleneck_mesh.py"
   ```
2. Copy the generated `mesh\fretshift_hydra_doubleneck.obj` into `unity-hydra-builder\Assets\HydraDoubleNeck\Model\` and `textures\*.png` into `unity-hydra-builder\Assets\HydraDoubleNeck\Textures\` (with `DefaultGuitar.prefab` under `Assets\Resources\Instruments\Guitar\` for anchor reference).
3. Build, round-trip reload, and render verification sheets via headless Unity `6000.3.5f2`:
   ```powershell
   $unity = "C:\Dev\UnityEditors\6000.3.5f2\6000.3.5f2\Editor\Unity.exe"
   $proj  = "C:\Dev\YARG-Workspace\custom-content-lab\tier2b-custom-mesh-doubleneck\unity-hydra-builder"
   $log   = "C:\Dev\YARG-Workspace\custom-content-lab\tier2b-custom-mesh-doubleneck\unity_hydra_build.log"
   $p = Start-Process -FilePath $unity -ArgumentList @(
     "-batchmode", "-quit",
     "-projectPath", "`"$proj`"",
     "-executeMethod", "HydraDoubleNeckBuilder.BuildVerifyAndRender",
     "-logFile", "`"$log`""
   ) -Wait -PassThru
   if ($p.ExitCode -ne 0) { throw "HydraDoubleNeckBuilder failed ($($p.ExitCode))" }
   ```
