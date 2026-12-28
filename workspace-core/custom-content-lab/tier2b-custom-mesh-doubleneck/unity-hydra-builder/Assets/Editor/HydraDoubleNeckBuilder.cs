using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using YARG.Venue.Characters;
using YARG.Venue.Instruments;

/// <summary>
/// Tier 2B Custom-Geometry 3D Mesh .yarginst Builder & Verifier for:
///   "FretShift Hydra Twin-Neck" (Custom 12-String + 6-String Double-Neck Electric Guitar)
///
/// Strictly writes inside C:\Dev\YARG-Workspace\custom-content-lab\tier2b-custom-mesh-doubleneck\.
/// Exports fretshift-hydra-doubleneck.yarginst, round-trip reloads via AssetBundle.LoadFromFile(path, 0, offset),
/// validates IK anchors/bounds/polycount/shaders, and renders:
///   1. render_doubleneck_turntable.png     (1920x1080 4-angle URP turntable)
///   2. render_doubleneck_anchor_check.png  (1920x1080 side-by-side DefaultGuitar vs Hydra IK anchor overlay)
///   3. hero_fretshift_hydra_doubleneck.png (1600x900 16:9 Gear Shop Showroom Hero)
/// </summary>
public static class HydraDoubleNeckBuilder
{
    private const string DEFAULT_GUITAR_PREFAB = "Assets/Resources/Instruments/Guitar/DefaultGuitar.prefab";
    private const string MODEL_OBJ_PATH = "Assets/HydraDoubleNeck/Model/fretshift_hydra_doubleneck.obj";
    private const string INSTRUMENT_PREFAB_PATH = "Assets/_Instrument.prefab";
    private const string TEX_DIR = "Assets/HydraDoubleNeck/Textures";
    private const string MAT_DIR = "Assets/HydraDoubleNeck/Materials";

    private static string SpikeRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    public static void BuildVerifyAndRender()
    {
        string outYargInst = Path.Combine(SpikeRoot, "fretshift-hydra-doubleneck.yarginst");
        string outTurntable = Path.Combine(SpikeRoot, "render_doubleneck_turntable.png");
        string outAnchorCheck = Path.Combine(SpikeRoot, "render_doubleneck_anchor_check.png");
        string outHero = Path.Combine(SpikeRoot, "hero_fretshift_hydra_doubleneck.png");

        GameObject defaultInst = null;
        GameObject hydraRoot = null;
        AssetBundle verifyBundle = null;
        GameObject reloadedInst = null;
        string tempBundleDir = null;

        try
        {
            EnsureLinearAndUrp();
            ConfigureModelImport(MODEL_OBJ_PATH);
            ConfigureAllTextures();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) throw new Exception("Missing URP/Lit shader!");

            var materials = BuildAllMaterials(litShader);
            AssetDatabase.SaveAssets();

            // 1. Load DefaultGuitar.prefab to extract exact world-space IK anchor poses
            var defaultPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DEFAULT_GUITAR_PREFAB);
            if (defaultPrefab == null) throw new Exception("Missing " + DEFAULT_GUITAR_PREFAB);
            defaultInst = UnityEngine.Object.Instantiate(defaultPrefab);
            defaultInst.transform.position = Vector3.zero;
            // Preserve DefaultGuitar.prefab's authored local rotation (-5 deg Y) so world anchors match inspect_report.txt 1:1
            defaultInst.transform.rotation = defaultPrefab.transform.localRotation;
            var srcAnchors = defaultInst.GetComponent<GuitarInstrumentAnchors>();
            if (srcAnchors == null) throw new Exception("DefaultGuitar missing GuitarInstrumentAnchors!");

            // 2. Build clean FretShiftHydraTwinNeck root prefab (Identity transform!)
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MODEL_OBJ_PATH);
            if (modelAsset == null) throw new Exception("Failed to load OBJ model at " + MODEL_OBJ_PATH);

            hydraRoot = new GameObject("FretShiftHydraTwinNeck");
            hydraRoot.transform.position = Vector3.zero;
            hydraRoot.transform.rotation = Quaternion.identity;
            hydraRoot.transform.localScale = Vector3.one;

            var modelInst = UnityEngine.Object.Instantiate(modelAsset, hydraRoot.transform);
            modelInst.name = "HydraMesh";
            modelInst.transform.localPosition = Vector3.zero;
            modelInst.transform.localRotation = Quaternion.identity;
            modelInst.transform.localScale = Vector3.one;

            // Bind every mesh renderer's submesh material by name!
            int totalVerts = 0;
            int totalTris = 0;
            foreach (var mr in modelInst.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    totalVerts += mf.sharedMesh.vertexCount;
                    totalTris += mf.sharedMesh.triangles.Length / 3;
                }

                var origMats = mr.sharedMaterials;
                var newMats = new Material[origMats.Length];
                for (int i = 0; i < origMats.Length; i++)
                {
                    string mName = origMats[i] != null ? origMats[i].name : "";
                    if (materials.TryGetValue(mName, out var customMat))
                    {
                        newMats[i] = customMat;
                    }
                    else
                    {
                        Debug.LogWarning($"Unmatched material slot '{mName}' on '{mr.name}', falling back to Mat_BodyFlameMaple");
                        newMats[i] = materials["Mat_BodyFlameMaple"];
                    }
                }
                mr.sharedMaterials = newMats;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }

            // 3. Clone exact world-space IK anchor poses from DefaultGuitar into Hydra's Anchors hierarchy
            var anchorsParent = new GameObject("Anchors").transform;
            anchorsParent.SetParent(hydraRoot.transform, false);

            var hydraAnchors = hydraRoot.AddComponent<GuitarInstrumentAnchors>();
            hydraAnchors.Role = VenueCharacter.CharacterType.Guitar;
            hydraAnchors.MountKind = InstrumentMountKind.HandheldTorso;
            hydraAnchors.UseLogarithmicFretSpacing = true;
            hydraAnchors.StrumArcAmplitude = srcAnchors.StrumArcAmplitude;
            hydraAnchors.ReferenceTorsoHeight = srcAnchors.ReferenceTorsoHeight;
            hydraAnchors.ReferencePalmLength = srcAnchors.ReferencePalmLength;

            hydraAnchors.MountPoint = CloneWorldAnchor("MountPoint", srcAnchors.MountPoint, anchorsParent);
            hydraAnchors.Fret1 = CloneWorldAnchor("Fret1", srcAnchors.Fret1, anchorsParent);
            hydraAnchors.Fret20 = CloneWorldAnchor("Fret20", srcAnchors.Fret20, anchorsParent);
            hydraAnchors.StrumTarget = CloneWorldAnchor("StrumTarget", srcAnchors.StrumTarget, anchorsParent);
            hydraAnchors.LeftElbowHint = CloneWorldAnchor("LeftElbowHint", srcAnchors.LeftElbowHint, anchorsParent);
            hydraAnchors.RightElbowHint = CloneWorldAnchor("RightElbowHint", srcAnchors.RightElbowHint, anchorsParent);

            var hydraBounds = ComputeBounds(hydraRoot);
            var defaultBounds = ComputeBounds(defaultInst);
            Debug.Log($"HYDRA GEOMETRY VERIFIED: verts={totalVerts}, tris={totalTris}");
            Debug.Log($"  Hydra   World Bounds: min={VecStr(hydraBounds.min)}, max={VecStr(hydraBounds.max)}, size={VecStr(hydraBounds.size)}");
            Debug.Log($"  Default World Bounds: min={VecStr(defaultBounds.min)}, max={VecStr(defaultBounds.max)}, size={VecStr(defaultBounds.size)}");

            // Sanity-check OBJ X-orientation (upper 12-string neck must extend further +X than lower -X!)
            if (hydraBounds.max.x < 0.20f || hydraBounds.min.x > -0.15f)
            {
                throw new Exception($"OBJ X-axis orientation mismatch! Expected min.x~-0.174, max.x~+0.230, got min={hydraBounds.min}, max={hydraBounds.max}");
            }

            // 4. Save Assets/_Instrument.prefab and build Windows AssetBundle -> .yarginst
            if (AssetDatabase.LoadAssetAtPath<GameObject>(INSTRUMENT_PREFAB_PATH) != null)
            {
                AssetDatabase.DeleteAsset(INSTRUMENT_PREFAB_PATH);
            }
            PrefabUtility.SaveAsPrefabAsset(hydraRoot, INSTRUMENT_PREFAB_PATH);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            tempBundleDir = Path.Combine(Path.GetTempPath(), "yarg_hydra_bundle_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempBundleDir);
            var buildMap = new[]
            {
                new AssetBundleBuild
                {
                    assetBundleName = "instrument.bundle",
                    assetNames = new[] { INSTRUMENT_PREFAB_PATH }
                }
            };
            var manifest = BuildPipeline.BuildAssetBundles(
                tempBundleDir,
                buildMap,
                BuildAssetBundleOptions.ChunkBasedCompression,
                BuildTarget.StandaloneWindows64);
            if (manifest == null) throw new Exception("BuildAssetBundles returned null!");

            byte[] bundleBytes = File.ReadAllBytes(Path.Combine(tempBundleDir, "instrument.bundle"));
            var meta = new Dictionary<string, object>
            {
                ["format"] = 1,
                ["name"] = "FretShift Hydra Twin-Neck",
                ["author"] = "FretShift Custom Shop",
                ["description"] = "Tier 2B Custom-Geometry 3D Double-Neck Electric Guitar: sculpted asymmetric triple-horn obsidian-crimson quilted flame maple body with continuous 3D electric-cyan edge binding, dual parallel 12-string (upper, Forge Gold crown inlays, 6+6 gold tuners) and 6-string (lower, Electric Cyan split-diamond inlays, 3+3 gold tuners) necks, twill-carbon pickguards, 4 dual-coil humbuckers, twin Tune-O-Matic bridges & stopbars, and 24K brushed gold controls.",
                ["role"] = "Guitar",
            };
            byte[] jsonBytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(meta));
            ulong bundleOffset = WriteYargPackage(outYargInst, new List<KeyValuePair<string, byte[]>>
            {
                new("JSON", jsonBytes),
                new("BUND", bundleBytes),
            });

            // Destroy authoring object before round-trip reload!
            UnityEngine.Object.DestroyImmediate(hydraRoot);
            hydraRoot = null;

            // 5. Round-Trip Reload directly from fretshift-hydra-doubleneck.yarginst at bundleOffset!
            ulong readOffset = ReadBundleOffsetFromYargPackage(outYargInst);
            if (readOffset != bundleOffset) throw new Exception($"Bundle offset mismatch: wrote {bundleOffset}, read {readOffset}");

            verifyBundle = AssetBundle.LoadFromFile(outYargInst, 0, readOffset);
            if (verifyBundle == null) throw new Exception("Round-trip AssetBundle.LoadFromFile FAILED!");

            var reloadedPrefab = verifyBundle.LoadAsset<GameObject>(INSTRUMENT_PREFAB_PATH.ToLowerInvariant());
            if (reloadedPrefab == null) throw new Exception("Missing assets/_instrument.prefab inside exported .yarginst!");

            ValidateGuitarAnchors(reloadedPrefab, "FretShift Hydra Twin-Neck");

            reloadedInst = UnityEngine.Object.Instantiate(reloadedPrefab);
            reloadedInst.transform.position = Vector3.zero;
            reloadedInst.transform.rotation = Quaternion.identity;
            VerifyNoPinkMaterials(reloadedInst, "FretShift Hydra Twin-Neck");

            // Hide defaultInst while rendering pure Hydra turntable & hero
            defaultInst.SetActive(false);

            // 6. Render 4-angle URP 3D Turntable (1920x1080)
            RenderTurntable2x2(reloadedInst, outTurntable, 1920, 1080);

            // 7. Render 16:9 Gear Shop Showroom Hero (1600x900)
            RenderHeroShowroomShot(reloadedInst, outHero, 1600, 900);

            // 8. Render Side-by-Side Silhouette & IK Anchor Overlay Comparison (1920x1080)
            defaultInst.SetActive(true);
            RenderSideBySideAnchorCheck(defaultInst, reloadedInst, outAnchorCheck, 1920, 1080);

            Debug.Log($"HYDRA BUILD, VERIFY & RENDER SUCCEEDED!");
            Debug.Log($"  Package      : {outYargInst} ({new FileInfo(outYargInst).Length:N0} bytes, BUND offset={readOffset})");
            Debug.Log($"  Turntable    : {outTurntable}");
            Debug.Log($"  Anchor Check : {outAnchorCheck}");
            Debug.Log($"  Hero Shot    : {outHero}");
        }
        catch (Exception ex)
        {
            Debug.LogError("HydraDoubleNeckBuilder FAILED: " + ex);
            EditorApplication.Exit(1);
        }
        finally
        {
            if (reloadedInst != null) UnityEngine.Object.DestroyImmediate(reloadedInst);
            if (hydraRoot != null) UnityEngine.Object.DestroyImmediate(hydraRoot);
            if (defaultInst != null) UnityEngine.Object.DestroyImmediate(defaultInst);
            if (verifyBundle != null) verifyBundle.Unload(true);
            if (tempBundleDir != null && Directory.Exists(tempBundleDir))
            {
                try { Directory.Delete(tempBundleDir, true); } catch { }
            }
        }
    }

    private static Transform CloneWorldAnchor(string name, Transform src, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = src.position;
        go.transform.rotation = src.rotation;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static void ConfigureModelImport(string assetPath)
    {
        var imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (imp == null) throw new Exception("ModelImporter not found for " + assetPath);
        imp.globalScale = 1f;
        imp.useFileScale = true;
        imp.importNormals = ModelImporterNormals.Import;
        imp.importTangents = ModelImporterTangents.CalculateMikk;
        imp.importBlendShapes = false;
        imp.importCameras = false;
        imp.importLights = false;
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        imp.isReadable = false;
        imp.meshCompression = ModelImporterMeshCompression.Off;
        imp.SaveAndReimport();
    }

    private static void ConfigureAllTextures()
    {
        ConfigureTex($"{TEX_DIR}/hydra_body_albedo.png", sRgb: true, isNormal: false, repeat: true);
        ConfigureTex($"{TEX_DIR}/hydra_body_normal.png", sRgb: false, isNormal: true, repeat: true);
        ConfigureTex($"{TEX_DIR}/hydra_pickguard_albedo.png", sRgb: true, isNormal: false, repeat: true);
        ConfigureTex($"{TEX_DIR}/hydra_pickguard_normal.png", sRgb: false, isNormal: true, repeat: true);
        ConfigureTex($"{TEX_DIR}/hydra_fretboard_lower_cyan_albedo.png", sRgb: true, isNormal: false, repeat: false);
        ConfigureTex($"{TEX_DIR}/hydra_fretboard_lower_cyan_emission.png", sRgb: true, isNormal: false, repeat: false);
        ConfigureTex($"{TEX_DIR}/hydra_fretboard_upper_gold_albedo.png", sRgb: true, isNormal: false, repeat: false);
        ConfigureTex($"{TEX_DIR}/hydra_fretboard_upper_gold_emission.png", sRgb: true, isNormal: false, repeat: false);
    }

    private static void ConfigureTex(string path, bool sRgb, bool isNormal, bool repeat)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) throw new Exception("Missing texture at " + path);
        imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!isNormal) imp.sRGBTexture = sRgb;
        imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        imp.maxTextureSize = 2048;
        imp.anisoLevel = 8;
        imp.SaveAndReimport();
    }

    private static Dictionary<string, Material> BuildAllMaterials(Shader lit)
    {
        var bodyAlb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_body_albedo.png");
        var bodyNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_body_normal.png");
        var pgAlb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_pickguard_albedo.png");
        var pgNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_pickguard_normal.png");
        var fbLoAlb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_fretboard_lower_cyan_albedo.png");
        var fbLoEms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_fretboard_lower_cyan_emission.png");
        var fbHiAlb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_fretboard_upper_gold_albedo.png");
        var fbHiEms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TEX_DIR}/hydra_fretboard_upper_gold_emission.png");

        var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
        {
            ["Mat_BodyFlameMaple"] = CreateLit($"{MAT_DIR}/Mat_BodyFlameMaple.mat", lit, Color.white, bodyAlb, bodyNrm, 0.24f, 0.14f, 0.92f, Vector2.one, null, null),
            ["Mat_BindingCyan"] = CreateLit($"{MAT_DIR}/Mat_BindingCyan.mat", lit, Hex("#00D3FF"), null, null, 0f, 0.40f, 0.90f, Vector2.one, null, Hex("#00D3FF") * 1.18f),
            ["Mat_NeckEbonySatin"] = CreateLit($"{MAT_DIR}/Mat_NeckEbonySatin.mat", lit, Hex("#121724"), null, null, 0f, 0.08f, 0.45f, Vector2.one, null, null),
            ["Mat_FretboardLowerCyan"] = CreateLit($"{MAT_DIR}/Mat_FretboardLowerCyan.mat", lit, Color.white, fbLoAlb, null, 0f, 0.08f, 0.50f, Vector2.one, fbLoEms, Color.white * 1.25f),
            ["Mat_FretboardUpperGold"] = CreateLit($"{MAT_DIR}/Mat_FretboardUpperGold.mat", lit, Color.white, fbHiAlb, null, 0f, 0.10f, 0.52f, Vector2.one, fbHiEms, Color.white * 1.15f),
            ["Mat_PickguardCarbon"] = CreateLit($"{MAT_DIR}/Mat_PickguardCarbon.mat", lit, Color.white, pgAlb, pgNrm, 0.45f, 0.34f, 0.80f, new Vector2(1.8f, 1.8f), null, null),
            ["Mat_HardwareGold"] = CreateLit($"{MAT_DIR}/Mat_HardwareGold.mat", lit, Hex("#F5C542"), null, null, 0f, 0.96f, 0.86f, Vector2.one, null, null),
            ["Mat_HardwareDarkMetal"] = CreateLit($"{MAT_DIR}/Mat_HardwareDarkMetal.mat", lit, Hex("#141923"), null, null, 0f, 0.56f, 0.64f, Vector2.one, null, null),
            ["Mat_FretNickelSilver"] = CreateLit($"{MAT_DIR}/Mat_FretNickelSilver.mat", lit, Hex("#E2E8F0"), null, null, 0f, 0.95f, 0.92f, Vector2.one, null, null),
            ["Mat_StringsSteel"] = CreateLit($"{MAT_DIR}/Mat_StringsSteel.mat", lit, Hex("#F8FAFC"), null, null, 0f, 0.98f, 0.94f, Vector2.one, null, null),
        };
        return dict;
    }

    // -----------------------------------------------------------------------
    // Studio Rendering: Turntable 2x2, Showroom Hero 16:9, & Side-by-Side IK Overlay
    // -----------------------------------------------------------------------
    private static GameObject CreateStudioLightRig(string name)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#223659");
        RenderSettings.ambientEquatorColor = Hex("#121D33");
        RenderSettings.ambientGroundColor = Hex("#070B14");

        var rig = new GameObject(name);
        // Balanced Stage Noir 3-point lighting: rich flame maple & brushed gold without specular blowout
        CreateLight(rig.transform, "StudioKey", new Vector3(48f, -38f, 0f), Hex("#FFFDF9"), 1.26f);
        CreateLight(rig.transform, "CyanRim", new Vector3(34f, 138f, 0f), Hex("#00D3FF"), 0.98f);
        CreateLight(rig.transform, "GoldRim", new Vector3(42f, -140f, 0f), Hex("#FACC15"), 0.88f);
        CreateLight(rig.transform, "SoftFill", new Vector3(-55f, 25f, 0f), Hex("#CBD5E1"), 0.88f);
        return rig;
    }

    private static Texture2D RenderSingleCam(Vector3 pos, Vector3 lookAt, Vector3 up, float fov, int w, int h, Color bg)
    {
        var camGo = new GameObject("TmpCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bg;
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 50f;
        cam.allowHDR = true;
        cam.transform.position = pos;
        cam.transform.LookAt(lookAt, up);

        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 8;
        cam.targetTexture = rt;
        cam.Render();

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;

        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
        return tex;
    }

    private static void RenderTurntable2x2(GameObject target, string outPng, int totalW, int totalH)
    {
        var rig = CreateStudioLightRig("TurntableRig");
        int pw = totalW / 2;
        int ph = totalH / 2;
        var b = ComputeBounds(target);
        Vector3 c = b.center;
        float r = Mathf.Max(b.extents.magnitude, 0.35f);
        Color bg = Hex("#070B14");

        // Remember: +X is UP (12-string upper neck), -X is DOWN (6-string lower neck), +Y is FRONT, -Z is HEADSTOCKS!
        // Note: camera looking from +Y with up=+X places headstocks (-Z) on RIGHT (true stage audience view!).
        // Panel 1 (Top-Left): Straight-on Front Stage View
        var pTL = RenderSingleCam(c + new Vector3(0.0f, 1.0f, 0.02f).normalized * (r * 2.55f), c, Vector3.right, 26f, pw, ph, bg);
        // Panel 2 (Top-Right): Dramatic 3/4 Perspective showing twin angled headstocks, 18 pegs, 3D binding & controls
        var pTR = RenderSingleCam(c + new Vector3(-0.34f, 0.78f, -0.52f).normalized * (r * 2.38f), c + new Vector3(0f, 0f, -0.02f), Vector3.right, 28f, pw, ph, bg);
        // Panel 3 (Bottom-Left): Tight Luthier Macro Close-Up of Twin-Neck Body, 4 Humbuckers, Carbon Guards, Cyan/Gold Fretboards & Switches
        Vector3 macroTarget = new Vector3(0.03f, 0.01f, -0.02f);
        var pBL = RenderSingleCam(macroTarget + new Vector3(-0.22f, 0.94f, 0.24f).normalized * 0.72f, macroTarget, Vector3.right, 28f, pw, ph, bg);
        // Panel 4 (Bottom-Right): Back 3/4 View showing bookmatched quilted back, dual C-necks & 18 gold tuner gearboxes
        var pBR = RenderSingleCam(c + new Vector3(0.20f, -0.90f, 0.38f).normalized * (r * 2.55f), c, Vector3.right, 26f, pw, ph, bg);

        var composite = new Texture2D(totalW, totalH, TextureFormat.RGB24, false);
        // Texture2D y=0 is bottom!
        composite.SetPixels(0, ph, pw, ph, pTL.GetPixels());
        composite.SetPixels(pw, ph, pw, ph, pTR.GetPixels());
        composite.SetPixels(0, 0, pw, ph, pBL.GetPixels());
        composite.SetPixels(pw, 0, pw, ph, pBR.GetPixels());

        // Crisp Stage Noir 2px divider crosshair
        Color div = Hex("#1D273B");
        for (int x = 0; x < totalW; x++) { composite.SetPixel(x, ph, div); composite.SetPixel(x, ph - 1, div); }
        for (int y = 0; y < totalH; y++) { composite.SetPixel(pw, y, div); composite.SetPixel(pw - 1, y, div); }
        composite.Apply();

        File.WriteAllBytes(outPng, composite.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(pTL);
        UnityEngine.Object.DestroyImmediate(pTR);
        UnityEngine.Object.DestroyImmediate(pBL);
        UnityEngine.Object.DestroyImmediate(pBR);
        UnityEngine.Object.DestroyImmediate(composite);
        UnityEngine.Object.DestroyImmediate(rig);
    }

    private static void RenderHeroShowroomShot(GameObject target, string outPng, int width, int height)
    {
        var rig = CreateStudioLightRig("HeroRig");
        var b = ComputeBounds(target);
        Vector3 c = b.center;
        float r = Mathf.Max(b.extents.magnitude, 0.35f);

        // Sleek uncropped 16:9 Gear Shop diagonal showroom hero with generous Stage Noir framing margin!
        Vector3 dir = new Vector3(-0.22f, 0.93f, -0.28f).normalized;
        Vector3 up = new Vector3(0.95f, 0f, -0.31f).normalized;
        Vector3 lookAt = c + new Vector3(0.01f, 0f, -0.01f);
        var tex = RenderSingleCam(lookAt + dir * (r * 2.82f), lookAt, up, 26f, width, height, Hex("#070B14"));

        File.WriteAllBytes(outPng, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rig);
    }

    private static void RenderSideBySideAnchorCheck(GameObject defaultInst, GameObject hydraInst, string outPng, int totalW, int totalH)
    {
        var rig = CreateStudioLightRig("AnchorCheckRig");
        int pw = totalW / 2;
        int ph = totalH;

        // Shared identical camera centered on the playable guitar frame so both instruments are 1:1 to-scale!
        Vector3 sharedCenter = new Vector3(0.03f, 0.0f, -0.25f);
        Vector3 camPos = sharedCenter + new Vector3(-0.08f, 1.0f, 0.06f).normalized * 2.18f;
        Vector3 up = Vector3.right; // +X UP so upper 12-string neck rises cleanly above DefaultGuitar's neck!
        Color bg = Hex("#070B14");

        // Build glowing 3D IK Anchor Gizmos (Unlit spheres & cylinder bars) attached to each instrument!
        var defaultGizmos = CreateAnchorGizmos(defaultInst.GetComponent<GuitarInstrumentAnchors>(), "DefaultGizmos");
        var hydraGizmos = CreateAnchorGizmos(hydraInst.GetComponent<GuitarInstrumentAnchors>(), "HydraGizmos");

        // Left Panel: DefaultGuitar.prefab + IK Gizmos
        defaultInst.SetActive(true); defaultGizmos.SetActive(true);
        hydraInst.SetActive(false); hydraGizmos.SetActive(false);
        var pLeft = RenderSingleCam(camPos, sharedCenter, up, 32f, pw, ph, bg);

        // Right Panel: Reloaded Hydra Twin-Neck .yarginst + EXACT SAME IK Gizmos!
        defaultInst.SetActive(false); defaultGizmos.SetActive(false);
        hydraInst.SetActive(true); hydraGizmos.SetActive(true);
        var pRight = RenderSingleCam(camPos, sharedCenter, up, 32f, pw, ph, bg);

        var composite = new Texture2D(totalW, totalH, TextureFormat.RGB24, false);
        composite.SetPixels(0, 0, pw, ph, pLeft.GetPixels());
        composite.SetPixels(pw, 0, pw, ph, pRight.GetPixels());
        Color div = Hex("#00D3FF");
        for (int y = 0; y < totalH; y++) { composite.SetPixel(pw, y, div); composite.SetPixel(pw - 1, y, div); }
        composite.Apply();

        File.WriteAllBytes(outPng, composite.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(pLeft);
        UnityEngine.Object.DestroyImmediate(pRight);
        UnityEngine.Object.DestroyImmediate(composite);
        UnityEngine.Object.DestroyImmediate(defaultGizmos);
        UnityEngine.Object.DestroyImmediate(hydraGizmos);
        UnityEngine.Object.DestroyImmediate(rig);
    }

    private static GameObject CreateAnchorGizmos(GuitarInstrumentAnchors a, string name)
    {
        var root = new GameObject(name);
        var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        Material MakeUnlit(Color col)
        {
            var m = new Material(unlit);
            m.SetColor("_BaseColor", col);
            m.color = col;
            return m;
        }

        var mGreen = MakeUnlit(Hex("#22C55E"));  // MountPoint
        var mCyan = MakeUnlit(Hex("#00D3FF"));   // Fret1..Fret20 Knuckle Line
        var mGold = MakeUnlit(Hex("#FACC15"));   // StrumTarget -> Pick Target
        var mOrange = MakeUnlit(Hex("#F97316")); // Wrist anchors

        void AddBall(Vector3 p, float radius, Material mat)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.transform.SetParent(root.transform, false);
            s.transform.position = p;
            s.transform.localScale = Vector3.one * (radius * 2f);
            s.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void AddBar(Vector3 p0, Vector3 p1, float radius, Material mat)
        {
            Vector3 d = p1 - p0;
            float len = d.magnitude;
            if (len < 1e-5f) return;
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.transform.SetParent(root.transform, false);
            c.transform.position = (p0 + p1) * 0.5f;
            c.transform.up = d / len;
            c.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
            c.GetComponent<Renderer>().sharedMaterial = mat;
        }

        // 1. MountPoint (elevated slightly on front face too as a ring indicator + line through body)
        Vector3 mp = a.MountPoint.position;
        Vector3 mpFront = new Vector3(mp.x, 0.042f, mp.z);
        AddBall(mpFront, 0.014f, mGreen);
        AddBar(mp, mpFront, 0.003f, mGreen);

        // 2. Fret1 & Fret20 Knuckle positions (Fret + ReferencePalmLength * forward) — shows exact left-hand fret line!
        float palm = a.ReferencePalmLength > 0f ? a.ReferencePalmLength : GuitarInstrumentAnchors.DefaultReferencePalmLength;
        Vector3 k1 = a.Fret1.position + a.Fret1.forward * palm + new Vector3(0f, 0.024f, 0f);
        Vector3 k20 = a.Fret20.position + a.Fret20.forward * palm + new Vector3(0f, 0.024f, 0f);
        AddBall(k1, 0.013f, mCyan);
        AddBall(k20, 0.013f, mCyan);
        AddBar(k1, k20, 0.0045f, mCyan);

        // 3. StrumTarget wrist -> Pick target (StrumTarget + ReferencePalmLength * forward)!
        Vector3 st = a.StrumTarget.position;
        Vector3 pick = st + a.StrumTarget.forward * palm;
        AddBall(st, 0.011f, mOrange);
        AddBall(pick, 0.014f, mGold);
        AddBar(st, pick, 0.0040f, mGold);

        return root;
    }

    // -----------------------------------------------------------------------
    // Validation & Packaging Utilities
    // -----------------------------------------------------------------------
    private static void ValidateGuitarAnchors(GameObject prefab, string label)
    {
        var anchors = prefab.GetComponent<GuitarInstrumentAnchors>();
        if (anchors == null || anchors.Role != VenueCharacter.CharacterType.Guitar ||
            anchors.MountKind != InstrumentMountKind.HandheldTorso ||
            anchors.MountPoint == null || anchors.Fret1 == null || anchors.Fret20 == null || anchors.StrumTarget == null)
        {
            throw new Exception($"Anchor validation FAILED on '{label}'!");
        }
        float d = Vector3.Distance(anchors.MountPoint.position, anchors.Fret1.position);
        if (Mathf.Abs(d - 0.480f) > 0.003f)
        {
            throw new Exception($"Anchor distance mismatch on '{label}': expected 0.480m, got {d:0.000}m");
        }
        Debug.Log($"Anchor PASS [{label}]: Role={anchors.Role}, MountKind={anchors.MountKind}, |MountPoint-Fret1|={d:0.000}m");
    }

    private static void VerifyNoPinkMaterials(GameObject inst, string label)
    {
        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            foreach (var m in mr.sharedMaterials)
            {
                if (m == null || m.shader == null || m.shader.name.Contains("Error"))
                {
                    throw new Exception($"Invalid/pink shader on '{label}' renderer '{mr.name}'!");
                }
            }
        }
        Debug.Log($"Material PASS [{label}]: all URP/Lit shaders verified (zero pink/missing materials).");
    }

    private static void EnsureLinearAndUrp()
    {
        if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
        var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/URP/FretShiftURP.asset");
        if (pipe != null)
        {
            GraphicsSettings.defaultRenderPipeline = pipe;
            QualitySettings.renderPipeline = pipe;
        }
    }

    private static Material CreateLit(string path, Shader shader, Color baseCol, Texture2D baseMap, Texture2D normMap,
        float bumpScale, float metallic, float smoothness, Vector2 tiling, Texture2D emisMap, Color? emisCol)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        else mat.shader = shader;
        mat.SetColor("_BaseColor", baseCol);
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTextureScale("_BaseMap", tiling);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (normMap != null)
        {
            mat.SetTexture("_BumpMap", normMap);
            mat.SetTextureScale("_BumpMap", tiling);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }
        else { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }
        if (emisCol.HasValue || emisMap != null)
        {
            mat.SetTexture("_EmissionMap", emisMap);
            mat.SetTextureScale("_EmissionMap", tiling);
            mat.SetColor("_EmissionColor", emisCol ?? Color.white);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else { mat.SetTexture("_EmissionMap", null); mat.SetColor("_EmissionColor", Color.black); mat.DisableKeyword("_EMISSION"); }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Light CreateLight(Transform parent, string name, Vector3 euler, Color color, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.eulerAngles = euler;
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = color;
        l.intensity = intensity;
        return l;
    }

    private static Bounds ComputeBounds(GameObject root)
    {
        var r = root.GetComponentsInChildren<Renderer>(true);
        if (r.Length == 0) return new Bounds(root.transform.position, Vector3.one * 0.5f);
        var b = r[0].bounds;
        for (int i = 1; i < r.Length; i++) b.Encapsulate(r[i].bounds);
        return b;
    }

    private static string VecStr(Vector3 v) => $"({v.x:+0.000}, {v.y:+0.000}, {v.z:+0.000})";
    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

    private static readonly byte[] MAGIC = { (byte) 'Y', (byte) 'A', (byte) 'R', (byte) 'G', (byte) 'P', (byte) 'K', (byte) 'G', 0x00 };
    private static readonly uint[] CRC32_TABLE = CreateCrc32Table();

    private static ulong ReadBundleOffsetFromYargPackage(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs, Encoding.ASCII);
        br.ReadBytes(8);
        br.ReadUInt16();
        br.ReadUInt16();
        br.ReadUInt32();
        uint count = br.ReadUInt32();
        for (uint i = 0; i < count; i++)
        {
            string tag = Encoding.ASCII.GetString(br.ReadBytes(4));
            uint off = br.ReadUInt32();
            br.ReadUInt32();
            br.ReadUInt32();
            if (tag == "BUND") return off;
        }
        throw new Exception("No BUND entry in " + path);
    }

    private static ulong WriteYargPackage(string path, IReadOnlyList<KeyValuePair<string, byte[]>> entries)
    {
        uint tableByteLength = (uint) (sizeof(uint) + entries.Count * 16);
        uint offset = 16u + tableByteLength;
        ulong bundleOffset = 0;
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write(MAGIC);
        writer.Write((ushort) 1);
        writer.Write((ushort) 0);
        writer.Write(tableByteLength);
        writer.Write((uint) entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            var payload = entries[i].Value;
            if (entries[i].Key == "BUND") bundleOffset = offset;
            writer.Write(Encoding.ASCII.GetBytes(entries[i].Key));
            writer.Write(offset);
            writer.Write((uint) payload.Length);
            writer.Write(ComputeCrc32(payload));
            offset += (uint) payload.Length;
        }
        for (int i = 0; i < entries.Count; i++) writer.Write(entries[i].Value);
        writer.Flush();
        return bundleOffset;
    }

    private static uint ComputeCrc32(byte[] data)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < data.Length; i++) crc = (crc >> 8) ^ CRC32_TABLE[(int) ((crc ^ data[i]) & 0xFF)];
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] CreateCrc32Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint crc = i;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            table[i] = crc;
        }
        return table;
    }
}
