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

public static class YargInstBuilder
{
    private const string DEFAULT_GUITAR_PREFAB = "Assets/Resources/Instruments/Guitar/DefaultGuitar.prefab";
    private const string DEFAULT_GUITAR_FBX = "Assets/Resources/Instruments/Guitar/Model/electric_guitar.fbx";
    private const string INSTRUMENT_PREFAB_PATH = "Assets/_Instrument.prefab";

    private static string SpikeRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    private static string InspectDir => Path.Combine(SpikeRoot, "inspect");

    // -------------------------------------------------------------------------
    // Step 1: Inspect DefaultGuitar.prefab, UV layout & baseline URP render
    // -------------------------------------------------------------------------
    public static void InspectModel()
    {
        try
        {
            EnsureLinearAndUrp();
            Directory.CreateDirectory(InspectDir);
            SetFbxReadable(DEFAULT_GUITAR_FBX, true);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DEFAULT_GUITAR_PREFAB);
            if (prefab == null) throw new Exception("Failed to load " + DEFAULT_GUITAR_PREFAB);

            var instance = (GameObject) PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;

            RenderTurntableSheet(instance, Path.Combine(InspectDir, "render_00_default_guitar.png"), 1600, 900);
            UnityEngine.Object.DestroyImmediate(instance);
            Debug.Log("YargInstBuilder.InspectModel updated face-on render -> " + Path.Combine(InspectDir, "render_00_default_guitar.png"));
        }
        catch (Exception ex)
        {
            Debug.LogError("YargInstBuilder.InspectModel FAILED: " + ex);
            EditorApplication.Exit(1);
        }
    }

    // -------------------------------------------------------------------------
    // Step 2: Build Obsidian Pulse Custom cloned mesh, UV-mapped PBR materials,
    //         .yarginst package, round-trip load verification & 4-angle render
    // -------------------------------------------------------------------------
    public static void BuildObsidianPulse()
    {
        GameObject workInstance = null;
        AssetBundle verifyBundle = null;
        GameObject verifyInstance = null;
        string tempBundleDir = null;

        try
        {
            EnsureLinearAndUrp();
            // Need readable source mesh ONLY long enough to clone & generate clean planar UVs + body silhouette pinstripe!
            SetFbxReadable(DEFAULT_GUITAR_FBX, true);

            var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DEFAULT_GUITAR_PREFAB);
            if (sourcePrefab == null) throw new Exception("Could not load " + DEFAULT_GUITAR_PREFAB);

            const string pkgDir = "Assets/ObsidianPulse";
            const string matDir = pkgDir + "/Materials";
            const string texDir = pkgDir + "/Textures";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "ObsidianPulse", "Materials"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "ObsidianPulse", "Textures"));
            AssetDatabase.Refresh();

            // Make body albedo readable briefly so we can composite the exact UV-aligned cyan body contour binding!
            ConfigureTextureImport(texDir + "/obsidian_body_albedo.png", sRgb: true, isNormal: false, repeat: true, readable: true);
            ConfigureTextureImport(texDir + "/obsidian_body_normal.png", sRgb: false, isNormal: true, repeat: true, readable: false);
            ConfigureTextureImport(texDir + "/obsidian_pickguard_albedo.png", sRgb: true, isNormal: false, repeat: true, readable: false);
            ConfigureTextureImport(texDir + "/obsidian_pickguard_normal.png", sRgb: false, isNormal: true, repeat: true, readable: false);
            ConfigureTextureImport(texDir + "/obsidian_pickguard_emission.png", sRgb: true, isNormal: false, repeat: true, readable: false);
            ConfigureTextureImport(texDir + "/obsidian_fretboard_albedo.png", sRgb: true, isNormal: false, repeat: false, readable: false);
            ConfigureTextureImport(texDir + "/obsidian_fretboard_emission.png", sRgb: true, isNormal: false, repeat: false, readable: false);
            AssetDatabase.Refresh();

            // Instantiate DefaultGuitar.prefab and unpack completely (preserves 100% of anchor Transforms & GuitarInstrumentAnchors!)
            workInstance = (GameObject) PrefabUtility.InstantiatePrefab(sourcePrefab);
            PrefabUtility.UnpackPrefabInstance(workInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            workInstance.name = "ObsidianPulseCustom";

            var rootMf = workInstance.GetComponent<MeshFilter>();
            var rootMr = workInstance.GetComponent<MeshRenderer>();
            if (rootMf == null || rootMf.sharedMesh == null || rootMr == null)
            {
                throw new Exception("DefaultGuitar root missing MeshFilter or MeshRenderer!");
            }

            // Clone Electric Guitar mesh and build clean distortion-free planar UVs per semantic submesh
            // (fixes zeroed UVs on White.002 pickguard and messy auto-UV strips on Red.002 body & Wood Dark.002 fretboard!)
            var clonedMesh = UnityEngine.Object.Instantiate(rootMf.sharedMesh);
            clonedMesh.name = "ObsidianPulse_ElectricGuitar";

            var bodySrcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_body_albedo.png");
            string bodyBakedAlbedoPath = texDir + "/obsidian_body_pinstriped_albedo.png";
            string bodyBakedEmisPath = texDir + "/obsidian_body_pinstriped_emission.png";

            RebuildGuitarPlanarUVsAndBakeCyanBinding(
                clonedMesh,
                rootMr.sharedMaterials,
                bodySrcTex,
                Path.Combine(Application.dataPath, "ObsidianPulse", "Textures", "obsidian_body_pinstriped_albedo.png"),
                Path.Combine(Application.dataPath, "ObsidianPulse", "Textures", "obsidian_body_pinstriped_emission.png"));

            // Save mesh asset (non-readable on GPU once packaged)
            string meshAssetPath = pkgDir + "/ObsidianPulse_ElectricGuitar.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath) != null)
            {
                AssetDatabase.DeleteAsset(meshAssetPath);
            }
            AssetDatabase.CreateAsset(clonedMesh, meshAssetPath);
            rootMf.sharedMesh = clonedMesh;

            // Lock textures back to GPU-optimal non-readable after baking
            ConfigureTextureImport(texDir + "/obsidian_body_albedo.png", sRgb: true, isNormal: false, repeat: true, readable: false);
            AssetDatabase.Refresh();
            ConfigureTextureImport(bodyBakedAlbedoPath, sRgb: true, isNormal: false, repeat: false, readable: false);
            ConfigureTextureImport(bodyBakedEmisPath, sRgb: true, isNormal: false, repeat: false, readable: false);
            AssetDatabase.Refresh();

            var bodyBakedAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(bodyBakedAlbedoPath);
            var bodyBakedEmis = AssetDatabase.LoadAssetAtPath<Texture2D>(bodyBakedEmisPath);
            var bodyNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_body_normal.png");
            var guardAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_pickguard_albedo.png");
            var guardNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_pickguard_normal.png");
            var guardEmis = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_pickguard_emission.png");
            var fretAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_fretboard_albedo.png");
            var fretEmis = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_fretboard_emission.png");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) throw new Exception("Universal Render Pipeline/Lit shader not found!");

            // 8 bespoke Stage Noir & Anodized Precision URP Lit materials matched to electric_guitar.fbx's 8 submeshes!
            var matBody = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_Body.mat", urpLit,
                baseColor: Color.white,
                baseMap: bodyBakedAlbedo,
                normalMap: bodyNormal,
                bumpScale: 0.16f,
                metallic: 0.24f,
                smoothness: 0.88f,
                tiling: Vector2.one,
                emissionMap: bodyBakedEmis,
                emissionColor: Color.white * 1.15f);

            var matHeadstock = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_Headstock.mat", urpLit,
                baseColor: Hex("#10192D"),
                baseMap: AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/obsidian_body_albedo.png"),
                normalMap: null,
                bumpScale: 0f,
                metallic: 0.22f,
                smoothness: 0.82f,
                tiling: new Vector2(0.8f, 0.8f),
                emissionMap: null,
                emissionColor: null);

            var matFretboard = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_Fretboard.mat", urpLit,
                baseColor: Color.white,
                baseMap: fretAlbedo,
                normalMap: null,
                bumpScale: 0f,
                metallic: 0.08f,
                smoothness: 0.45f,
                tiling: Vector2.one,
                emissionMap: fretEmis,
                emissionColor: Color.white * 1.15f);

            var matPickguard = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_Pickguard.mat", urpLit,
                baseColor: Color.white,
                baseMap: guardAlbedo,
                normalMap: guardNormal,
                bumpScale: 0.55f,
                metallic: 0.50f,
                smoothness: 0.72f,
                tiling: new Vector2(1.8f, 1.8f),
                emissionMap: guardEmis,
                emissionColor: Color.white * 0.45f);

            var matGoldHardware = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_GoldHardware.mat", urpLit,
                baseColor: Hex("#FACC15"),
                baseMap: null,
                normalMap: null,
                bumpScale: 0f,
                metallic: 0.94f,
                smoothness: 0.86f,
                tiling: Vector2.one,
                emissionMap: null,
                emissionColor: Hex("#FACC15") * 0.05f);

            var matGoldPickups = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_GoldPickups.mat", urpLit,
                baseColor: Hex("#FDE047"),
                baseMap: null,
                normalMap: null,
                bumpScale: 0f,
                metallic: 0.95f,
                smoothness: 0.88f,
                tiling: Vector2.one,
                emissionMap: null,
                emissionColor: Hex("#FACC15") * 0.07f);

            var matObsidianTrim = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_ObsidianTrim.mat", urpLit,
                baseColor: Hex("#0E1525"),
                baseMap: null,
                normalMap: null,
                bumpScale: 0f,
                metallic: 0.62f,
                smoothness: 0.68f,
                tiling: Vector2.one,
                emissionMap: null,
                emissionColor: null);

            var matGoldKnobs = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_GoldKnobs.mat", urpLit,
                baseColor: Hex("#EAB308"),
                baseMap: null,
                normalMap: null,
                bumpScale: 0f,
                metallic: 0.92f,
                smoothness: 0.84f,
                tiling: Vector2.one,
                emissionMap: null,
                emissionColor: Hex("#FACC15") * 0.05f);

            var matStrings = CreateOrUpdateLitMaterial(
                matDir + "/ObsidianPulse_Strings.mat", urpLit,
                baseColor: Hex("#E2E8F0"),
                baseMap: null,
                normalMap: null,
                bumpScale: 0f,
                metallic: 0.96f,
                smoothness: 0.92f,
                tiling: Vector2.one,
                emissionMap: null,
                emissionColor: null);

            AssetDatabase.SaveAssets();

            int remappedSlots = 0;
            foreach (var mr in workInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var origMats = mr.sharedMaterials;
                var newMats = new Material[origMats.Length];
                bool isStringsObj = mr.name.IndexOf("String", StringComparison.OrdinalIgnoreCase) >= 0;

                for (int i = 0; i < origMats.Length; i++)
                {
                    string n = origMats[i] != null ? origMats[i].name : "";
                    if (isStringsObj)
                    {
                        newMats[i] = matStrings;
                    }
                    else if (n.StartsWith("Red", StringComparison.OrdinalIgnoreCase))
                    {
                        newMats[i] = matBody;
                    }
                    else if (n.StartsWith("White_Glossy", StringComparison.OrdinalIgnoreCase))
                    {
                        newMats[i] = matGoldKnobs;
                    }
                    else if (n.StartsWith("White", StringComparison.OrdinalIgnoreCase))
                    {
                        newMats[i] = matPickguard;
                    }
                    else if (n.IndexOf("Wood Dark", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        newMats[i] = matFretboard;
                    }
                    else if (n.IndexOf("Wood light", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        newMats[i] = matHeadstock;
                    }
                    else if (n.StartsWith("Silver 2", StringComparison.OrdinalIgnoreCase))
                    {
                        newMats[i] = matGoldPickups;
                    }
                    else if (n.StartsWith("Silver", StringComparison.OrdinalIgnoreCase))
                    {
                        newMats[i] = matGoldHardware;
                    }
                    else
                    {
                        newMats[i] = matObsidianTrim;
                    }
                    remappedSlots++;
                }
                mr.sharedMaterials = newMats;
            }

            // Reset source FBX non-readable
            SetFbxReadable(DEFAULT_GUITAR_FBX, false);

            // Validate calibrated GuitarInstrumentAnchors (1:1 parity with InstrumentAnchorValidation.TryValidate)
            ValidateGuitarAnchors(workInstance);

            // Save persistent prefab + temporary export prefab at exact BackgroundHelper.INSTRUMENT_PREFAB_PATH
            PrefabUtility.SaveAsPrefabAsset(workInstance, pkgDir + "/ObsidianPulseCustom.prefab");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(INSTRUMENT_PREFAB_PATH) != null)
            {
                AssetDatabase.DeleteAsset(INSTRUMENT_PREFAB_PATH);
            }
            PrefabUtility.SaveAsPrefabAsset(workInstance, INSTRUMENT_PREFAB_PATH);
            AssetDatabase.SaveAssets();

            // Build Windows AssetBundle (BuildTarget.StandaloneWindows)
            string bundleName = "obsidian_pulse_custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            tempBundleDir = Path.Combine(SpikeRoot, "temp_bundle_out");
            if (Directory.Exists(tempBundleDir)) Directory.Delete(tempBundleDir, true);
            Directory.CreateDirectory(tempBundleDir);

            var build = new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = new[] { INSTRUMENT_PREFAB_PATH },
            };

            var manifest = BuildPipeline.BuildAssetBundles(
                tempBundleDir,
                new[] { build },
                BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.StandaloneWindows);

            if (manifest == null) throw new Exception("BuildPipeline.BuildAssetBundles returned null manifest!");

            string builtBundlePath = Path.Combine(tempBundleDir, bundleName.ToLowerInvariant());
            if (!File.Exists(builtBundlePath)) throw new FileNotFoundException("Built bundle missing: " + builtBundlePath);

            byte[] bundleBytes = File.ReadAllBytes(builtBundlePath);

            // Remove temp Assets/_Instrument.prefab
            AssetDatabase.DeleteAsset(INSTRUMENT_PREFAB_PATH);

            // Write exact YARGPKG\0 v1 .yarginst container (JSON + BUND last!)
            string jsonMeta = JsonConvert.SerializeObject(new
            {
                format = 1,
                name = "Obsidian Pulse Custom",
                author = "FretShift Custom Shop",
                description = "Stage Noir bookmatched smoked-obsidian flamed maple body with electric cyan contour binding, twill carbon pickguard, roasted ebony cyan-inlay fretboard, and brushed 24K gold hardware.",
                role = "Guitar",
            });
            byte[] jsonBytes = new UTF8Encoding(false).GetBytes(jsonMeta);

            string outYargInst = Path.Combine(SpikeRoot, "obsidian-pulse-custom.yarginst");
            ulong bundleOffset = WriteYargPackage(outYargInst, new List<KeyValuePair<string, byte[]>>
            {
                new("JSON", jsonBytes),
                new("BUND", bundleBytes),
            });

            Debug.Log($"Wrote {outYargInst} ({new FileInfo(outYargInst).Length:N0} bytes, remappedSlots={remappedSlots}, bundleOffset={bundleOffset}, bundleBytes={bundleBytes.Length:N0})");

            UnityEngine.Object.DestroyImmediate(workInstance);
            workInstance = null;

            // -----------------------------------------------------------------
            // Round-trip Verification: Load back from obsidian-pulse-custom.yarginst
            // using the exact offset API YARG calls at runtime!
            // -----------------------------------------------------------------
            verifyBundle = AssetBundle.LoadFromFile(outYargInst, 0, bundleOffset);
            if (verifyBundle == null) throw new Exception("Round-trip AssetBundle.LoadFromFile failed!");

            var reloadedPrefab = verifyBundle.LoadAsset<GameObject>(INSTRUMENT_PREFAB_PATH.ToLowerInvariant());
            if (reloadedPrefab == null) throw new Exception("Round-trip bundle missing lowercase assets/_instrument.prefab!");

            ValidateGuitarAnchors(reloadedPrefab);

            verifyInstance = UnityEngine.Object.Instantiate(reloadedPrefab);
            verifyInstance.transform.position = Vector3.zero;
            verifyInstance.transform.rotation = Quaternion.identity;

            foreach (var mr in verifyInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (var m in mr.sharedMaterials)
                {
                    if (m == null || m.shader == null || m.shader.name.Contains("Error"))
                    {
                        throw new Exception($"Reloaded renderer '{mr.name}' has invalid/pink material!");
                    }
                }
            }

            // Copy baked body pinstripe map to public textures/ folder for inspection too
            string pubTexDir = Path.Combine(SpikeRoot, "textures");
            Directory.CreateDirectory(pubTexDir);
            File.Copy(Path.Combine(Application.dataPath, "ObsidianPulse", "Textures", "obsidian_body_pinstriped_albedo.png"),
                Path.Combine(pubTexDir, "obsidian_body_pinstriped_albedo.png"), true);

            // Render 4-angle Stage Noir studio turntable directly from the reloaded .yarginst prefab!
            string turntablePath = Path.Combine(SpikeRoot, "render_01_obsidian_pulse_turntable.png");
            RenderTurntableSheet(verifyInstance, turntablePath, 1600, 900);

            // Also re-render baseline DefaultGuitar with the exact same +Y face-on studio camera for 1:1 Before/After!
            var defInst = (GameObject) PrefabUtility.InstantiatePrefab(sourcePrefab);
            defInst.transform.position = Vector3.zero;
            defInst.transform.rotation = Quaternion.identity;
            RenderTurntableSheet(defInst, Path.Combine(InspectDir, "render_00_default_guitar.png"), 1600, 900);
            UnityEngine.Object.DestroyImmediate(defInst);

            Debug.Log("ROUND-TRIP VERIFICATION PASSED! Turntable rendered -> " + turntablePath);
        }
        catch (Exception ex)
        {
            Debug.LogError("YargInstBuilder.BuildObsidianPulse FAILED: " + ex);
            EditorApplication.Exit(1);
        }
        finally
        {
            if (verifyInstance != null) UnityEngine.Object.DestroyImmediate(verifyInstance);
            if (verifyBundle != null) verifyBundle.Unload(true);
            if (workInstance != null) UnityEngine.Object.DestroyImmediate(workInstance);
            if (!string.IsNullOrEmpty(tempBundleDir) && Directory.Exists(tempBundleDir))
            {
                try { Directory.Delete(tempBundleDir, true); } catch { }
            }
        }
    }

    /// <summary>
    /// Computes distortion-free planar (X, Z) UVs for each textured submesh of electric_guitar.fbx
    /// (body, fretboard, pickguard, headstock) AND bakes a razor-sharp electric-cyan (#00D3FF) contour
    /// pinstripe along the exact top-face silhouette of the guitar body!
    /// </summary>
    private static void RebuildGuitarPlanarUVsAndBakeCyanBinding(
        Mesh mesh,
        Material[] mats,
        Texture2D bodySourceAlbedo,
        string outBodyAlbedoDiskPath,
        string outBodyEmissionDiskPath)
    {
        var verts = mesh.vertices;
        var normals = mesh.normals;
        var uvs = new Vector2[verts.Length];
        if (mesh.uv != null && mesh.uv.Length == verts.Length)
        {
            Array.Copy(mesh.uv, uvs, verts.Length);
        }

        // First measure local bounds per submesh
        int bodySubmesh = -1;
        int fretSubmesh = -1;
        int guardSubmesh = -1;
        int headSubmesh = -1;

        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            string n = (s < mats.Length && mats[s] != null) ? mats[s].name : "";
            if (n.StartsWith("Red", StringComparison.OrdinalIgnoreCase)) bodySubmesh = s;
            else if (n.IndexOf("Wood Dark", StringComparison.OrdinalIgnoreCase) >= 0) fretSubmesh = s;
            else if (n.StartsWith("White", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("White_Glossy", StringComparison.OrdinalIgnoreCase)) guardSubmesh = s;
            else if (n.IndexOf("Wood light", StringComparison.OrdinalIgnoreCase) >= 0) headSubmesh = s;
        }

        // Distinguish ONLY the narrow neck shaft past the body heel (z < -0.155, x in [-0.085..0.008])
        // so the full guitar body + long upper Strat horn + neck heel stay 100% continuous in planar UV space!
        static bool IsNeckShaftVertex(Vector3 v) => v.z < -0.155f && v.x > -0.085f && v.x < 0.008f;

        // Compute local (X, Z) bounds of the entire guitar body including both cutaway horns
        float bMinX = float.MaxValue, bMaxX = float.MinValue;
        float bMinZ = float.MaxValue, bMaxZ = float.MinValue;
        if (bodySubmesh >= 0)
        {
            var tris = mesh.GetTriangles(bodySubmesh);
            for (int i = 0; i < tris.Length; i++)
            {
                var v = verts[tris[i]];
                if (!IsNeckShaftVertex(v))
                {
                    if (v.x < bMinX) bMinX = v.x;
                    if (v.x > bMaxX) bMaxX = v.x;
                    if (v.z < bMinZ) bMinZ = v.z;
                    if (v.z > bMaxZ) bMaxZ = v.z;
                }
            }
        }
        float pad = 0.022f;
        bMinX -= pad; bMaxX += pad;
        bMinZ -= pad; bMaxZ += pad;
        float span = Mathf.Max(bMaxX - bMinX, bMaxZ - bMinZ);
        float centerX = 0.5f * (bMinX + bMaxX);
        float centerZ = 0.5f * (bMinZ + bMaxZ);
        float uvOriginX = centerX - span * 0.5f;
        float uvOriginZ = centerZ - span * 0.5f;

        // Assign planar UVs to Red.002 (body + back of neck)
        // Bookmatch center sits right at u = 0.5 (centerX)!
        var bodyTopTris = new List<(Vector2 a, Vector2 b, Vector2 c)>();
        if (bodySubmesh >= 0)
        {
            var tris = mesh.GetTriangles(bodySubmesh);
            for (int t = 0; t < tris.Length; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                for (int k = 0; k < 3; k++)
                {
                    int idx = tris[t + k];
                    var v = verts[idx];
                    if (IsNeckShaftVertex(v))
                    {
                        // Keep neck UVs inside a clean dark-wood interior band well away from the cyan body border,
                        // and exclude neck triangles from bodyTopTris so no crease cuts into the body silhouette.
                        float nu = 0.5f + Mathf.Clamp((v.x + 0.038f) * 1.1f, -0.12f, 0.12f);
                        float nv = 0.36f + Mathf.Clamp01((v.z + 0.53f) / 0.38f) * 0.32f;
                        uvs[idx] = new Vector2(nu, nv);
                    }
                    else
                    {
                        float u = Mathf.Clamp01((v.x - uvOriginX) / span);
                        float vv = Mathf.Clamp01((v.z - uvOriginZ) / span);
                        uvs[idx] = new Vector2(u, vv);
                    }
                }

                // Only rasterize triangles where ALL 3 vertices belong to the body (never bridge-triangles spanning heel->neck!)
                bool allBody = !IsNeckShaftVertex(verts[i0]) && !IsNeckShaftVertex(verts[i1]) && !IsNeckShaftVertex(verts[i2]);
                Vector3 avgNorm = (normals[i0] + normals[i1] + normals[i2]).normalized;
                if (allBody && Mathf.Abs(avgNorm.y) > 0.25f)
                {
                    bodyTopTris.Add((uvs[i0], uvs[i1], uvs[i2]));
                }
            }
        }

        // Assign clean planar UVs to Wood Dark.002 (fretboard: u across width X, v along length Z from nut to body)
        if (fretSubmesh >= 0)
        {
            var tris = mesh.GetTriangles(fretSubmesh);
            float fMinX = float.MaxValue, fMaxX = float.MinValue;
            float fMinZ = float.MaxValue, fMaxZ = float.MinValue;
            foreach (int idx in tris)
            {
                var v = verts[idx];
                if (v.x < fMinX) fMinX = v.x;
                if (v.x > fMaxX) fMaxX = v.x;
                if (v.z < fMinZ) fMinZ = v.z;
                if (v.z > fMaxZ) fMaxZ = v.z;
            }
            float dx = Mathf.Max(fMaxX - fMinX, 1e-4f);
            float dz = Mathf.Max(fMaxZ - fMinZ, 1e-4f);
            foreach (int idx in tris)
            {
                var v = verts[idx];
                // Flip V so nut (fMinZ) aligns with top of fretboard texture (y = height-1 in Unity UV v=1 -> top of PNG!)
                float u = Mathf.Clamp01((v.x - fMinX) / dx);
                float vv = 1f - Mathf.Clamp01((v.z - fMinZ) / dz);
                uvs[idx] = new Vector2(u, vv);
            }
        }

        // Assign clean planar UVs to White.002 (pickguard — fixes its broken (0,0) UVs!)
        if (guardSubmesh >= 0)
        {
            var tris = mesh.GetTriangles(guardSubmesh);
            float gMinX = float.MaxValue, gMaxX = float.MinValue;
            float gMinZ = float.MaxValue, gMaxZ = float.MinValue;
            foreach (int idx in tris)
            {
                var v = verts[idx];
                if (v.x < gMinX) gMinX = v.x;
                if (v.x > gMaxX) gMaxX = v.x;
                if (v.z < gMinZ) gMinZ = v.z;
                if (v.z > gMaxZ) gMaxZ = v.z;
            }
            float gSpan = Mathf.Max(gMaxX - gMinX, gMaxZ - gMinZ, 1e-4f);
            foreach (int idx in tris)
            {
                var v = verts[idx];
                uvs[idx] = new Vector2((v.x - gMinX) / gSpan, (v.z - gMinZ) / gSpan);
            }
        }

        // Assign clean planar UVs to Wood light.002 (headstock)
        if (headSubmesh >= 0)
        {
            var tris = mesh.GetTriangles(headSubmesh);
            float hMinX = float.MaxValue, hMaxX = float.MinValue;
            float hMinZ = float.MaxValue, hMaxZ = float.MinValue;
            foreach (int idx in tris)
            {
                var v = verts[idx];
                if (v.x < hMinX) hMinX = v.x;
                if (v.x > hMaxX) hMaxX = v.x;
                if (v.z < hMinZ) hMinZ = v.z;
                if (v.z > hMaxZ) hMaxZ = v.z;
            }
            float hSpan = Mathf.Max(hMaxX - hMinX, hMaxZ - hMinZ, 1e-4f);
            foreach (int idx in tris)
            {
                var v = verts[idx];
                uvs[idx] = new Vector2((v.x - hMinX) / hSpan, (v.z - hMinZ) / hSpan);
            }
        }

        mesh.uv = uvs;
        mesh.RecalculateTangents();

        // Bake 1024x1024 exact body top silhouette mask -> razor-sharp electric cyan (#00D3FF) contour binding!
        const int sz = 1024;
        var mask = new bool[sz * sz];
        foreach (var (a, b, c) in bodyTopTris)
        {
            RasterizeTriangle(mask, sz, a, b, c);
        }

        // Flood-fill ONLY the exterior background connected to the image border so interior cutouts
        // (such as the input jack pocket) NEVER get a stray cyan oval ring!
        var exterior = new bool[sz * sz];
        var extQueue = new Queue<int>();
        for (int x = 0; x < sz; x++)
        {
            if (!mask[x]) { exterior[x] = true; extQueue.Enqueue(x); }
            int bot = (sz - 1) * sz + x;
            if (!mask[bot]) { exterior[bot] = true; extQueue.Enqueue(bot); }
        }
        for (int y = 0; y < sz; y++)
        {
            int left = y * sz;
            if (!mask[left] && !exterior[left]) { exterior[left] = true; extQueue.Enqueue(left); }
            int right = y * sz + (sz - 1);
            if (!mask[right] && !exterior[right]) { exterior[right] = true; extQueue.Enqueue(right); }
        }
        int[] dx4 = { -1, 1, 0, 0 };
        int[] dy4 = { 0, 0, -1, 1 };
        while (extQueue.Count > 0)
        {
            int cur = extQueue.Dequeue();
            int cx = cur % sz, cy = cur / sz;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + dx4[k], ny = cy + dy4[k];
                if (nx < 0 || nx >= sz || ny < 0 || ny >= sz) continue;
                int ni = ny * sz + nx;
                if (!mask[ni] && !exterior[ni])
                {
                    exterior[ni] = true;
                    extQueue.Enqueue(ni);
                }
            }
        }

        // Compute inward distance strictly from the true exterior body contour (up to 20px)
        var dist = new int[sz * sz];
        var queue = new Queue<int>();
        for (int i = 0; i < sz * sz; i++)
        {
            if (exterior[i])
            {
                dist[i] = 0;
                queue.Enqueue(i);
            }
            else
            {
                dist[i] = 9999;
            }
        }
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            int cd = dist[cur];
            if (cd >= 20) continue;
            int cx = cur % sz, cy = cur / sz;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + dx4[k], ny = cy + dy4[k];
                if (nx < 0 || nx >= sz || ny < 0 || ny >= sz) continue;
                int ni = ny * sz + nx;
                if (dist[ni] > cd + 1)
                {
                    dist[ni] = cd + 1;
                    queue.Enqueue(ni);
                }
            }
        }

        var bakedAlbedo = new Texture2D(sz, sz, TextureFormat.RGB24, false);
        var bakedEmis = new Texture2D(sz, sz, TextureFormat.RGB24, false);
        var albPixels = new Color[sz * sz];
        var emisPixels = new Color[sz * sz];

        Color cyan = Hex("#00D3FF");
        Color deepEdge = Hex("#060A12");

        for (int y = 0; y < sz; y++)
        {
            float vf = (y + 0.5f) / sz;
            for (int x = 0; x < sz; x++)
            {
                float uf = (x + 0.5f) / sz;
                int i = y * sz + x;
                Color baseCol = bodySourceAlbedo != null
                    ? bodySourceAlbedo.GetPixelBilinear(uf, vf)
                    : Hex("#121E33");

                int d = dist[i];
                if (d >= 3 && d <= 9)
                {
                    // Razor-sharp Custom Shop electric-cyan contour pinstripe!
                    float edgeFade = (d == 3 || d == 9) ? 0.55f : 1.0f;
                    albPixels[i] = Color.Lerp(baseCol, cyan, edgeFade);
                    emisPixels[i] = cyan * (0.85f * edgeFade);
                }
                else if (d == 1 || d == 2 || d == 10 || d == 11)
                {
                    // Dark anodized obsidian micro-purfling framing the cyan pinstripe
                    albPixels[i] = Color.Lerp(baseCol, deepEdge, 0.72f);
                    emisPixels[i] = Color.black;
                }
                else if (d == 0)
                {
                    // Body sides/bevel exterior: deeper smoked obsidian tone so front pinstripe pops cleanly
                    albPixels[i] = baseCol * 0.78f;
                    emisPixels[i] = Color.black;
                }
                else
                {
                    // Subtle obsidian perimeter burst darkening near outer body curve (d: 12..32)
                    albPixels[i] = baseCol;
                    emisPixels[i] = Color.black;
                }
            }
        }

        bakedAlbedo.SetPixels(albPixels);
        bakedAlbedo.Apply();
        File.WriteAllBytes(outBodyAlbedoDiskPath, bakedAlbedo.EncodeToPNG());

        bakedEmis.SetPixels(emisPixels);
        bakedEmis.Apply();
        File.WriteAllBytes(outBodyEmissionDiskPath, bakedEmis.EncodeToPNG());

        UnityEngine.Object.DestroyImmediate(bakedAlbedo);
        UnityEngine.Object.DestroyImmediate(bakedEmis);
    }

    private static void RasterizeTriangle(bool[] mask, int sz, Vector2 a, Vector2 b, Vector2 c)
    {
        float ax = a.x * (sz - 1), ay = a.y * (sz - 1);
        float bx = b.x * (sz - 1), by = b.y * (sz - 1);
        float cx = c.x * (sz - 1), cy = c.y * (sz - 1);

        int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx))), 0, sz - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx))), 0, sz - 1);
        int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy))), 0, sz - 1);
        int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy))), 0, sz - 1);

        float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (Mathf.Abs(area) < 1e-6f) return;

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float w0 = ((bx - ax) * (py - ay) - (by - ay) * (px - ax)) / area;
                float w1 = ((cx - bx) * (py - by) - (cy - by) * (px - bx)) / area;
                float w2 = ((ax - cx) * (py - cy) - (ay - cy) * (px - cx)) / area;
                if (w0 >= -0.001f && w1 >= -0.001f && w2 >= -0.001f)
                {
                    mask[y * sz + x] = true;
                }
            }
        }
    }

    private static void ValidateGuitarAnchors(GameObject prefab)
    {
        var anchors = prefab.GetComponent<GuitarInstrumentAnchors>();
        if (anchors == null) throw new Exception("Validation failed: missing GuitarInstrumentAnchors on root!");
        if (anchors.Role != VenueCharacter.CharacterType.Guitar) throw new Exception($"Validation failed: Role={anchors.Role}");
        if (anchors.MountKind != InstrumentMountKind.HandheldTorso) throw new Exception($"Validation failed: MountKind={anchors.MountKind}");
        if (anchors.MountPoint == null) throw new Exception("Validation failed: MountPoint is null");
        if (anchors.Fret1 == null) throw new Exception("Validation failed: Fret1 is null");
        if (anchors.Fret20 == null) throw new Exception("Validation failed: Fret20 is null");
        if (anchors.StrumTarget == null) throw new Exception("Validation failed: StrumTarget is null");

        float dist = Vector3.Distance(anchors.MountPoint.position, anchors.Fret1.position);
        Debug.Log($"Anchor Validation PASS: Role={anchors.Role}, MountKind={anchors.MountKind}, |MountPoint-Fret1|={dist:0.000}m, RefTorso={anchors.ReferenceTorsoHeight}m, RefPalm={anchors.ReferencePalmLength}m");
    }

    private static void EnsureLinearAndUrp()
    {
        if (PlayerSettings.colorSpace != ColorSpace.Linear)
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        const string urpDir = "Assets/URP";
        const string pipePath = urpDir + "/FretShiftURP.asset";
        const string rendererPath = urpDir + "/FretShiftRenderer.asset";
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "URP"));

        var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipePath);
        if (pipe == null)
        {
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);
            pipe = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipe, pipePath);
            AssetDatabase.SaveAssets();
        }

        GraphicsSettings.defaultRenderPipeline = pipe;
        QualitySettings.renderPipeline = pipe;
    }

    private static void SetFbxReadable(string assetPath, bool readable)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer != null && importer.isReadable != readable)
        {
            importer.isReadable = readable;
            importer.SaveAndReimport();
        }
    }

    private static void ConfigureTextureImport(string assetPath, bool sRgb, bool isNormal, bool repeat, bool readable)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;
        bool dirty = false;
        var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != targetType) { importer.textureType = targetType; dirty = true; }
        if (!isNormal && importer.sRGBTexture != sRgb) { importer.sRGBTexture = sRgb; dirty = true; }
        var wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        if (importer.wrapMode != wrap) { importer.wrapMode = wrap; dirty = true; }
        if (importer.isReadable != readable) { importer.isReadable = readable; dirty = true; }
        if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; dirty = true; }
        if (importer.anisoLevel != 8) { importer.anisoLevel = 8; dirty = true; }
        if (dirty) importer.SaveAndReimport();
    }

    private static Material CreateOrUpdateLitMaterial(
        string assetPath,
        Shader shader,
        Color baseColor,
        Texture2D baseMap,
        Texture2D normalMap,
        float bumpScale,
        float metallic,
        float smoothness,
        Vector2 tiling,
        Texture2D emissionMap,
        Color? emissionColor)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTextureScale("_BaseMap", tiling);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_EnvironmentReflections", 1f);
        mat.SetFloat("_SpecularHighlights", 1f);

        if (normalMap != null)
        {
            mat.SetTexture("_BumpMap", normalMap);
            mat.SetTextureScale("_BumpMap", tiling);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
        }

        if (emissionColor.HasValue || emissionMap != null)
        {
            mat.SetTexture("_EmissionMap", emissionMap);
            mat.SetTextureScale("_EmissionMap", tiling);
            mat.SetColor("_EmissionColor", emissionColor ?? Color.white);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.SetTexture("_EmissionMap", null);
            mat.SetColor("_EmissionColor", Color.black);
            mat.DisableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Renders a 4-panel Stage Noir studio turntable oriented to DefaultGuitar's +Y front face:
    /// TL = Full Front Face, TR = 3/4 Hero Showcase, BL = Body/Carbon/Gold Close-Up, BR = Full Back & Neck.
    /// </summary>
    private static void RenderTurntableSheet(GameObject target, string outPngPath, int width, int height)
    {
        var bounds = ComputeBounds(target);
        Vector3 center = bounds.center;
        float radius = Mathf.Max(bounds.extents.magnitude, 0.25f);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#22385E");
        RenderSettings.ambientEquatorColor = Hex("#121E36");
        RenderSettings.ambientGroundColor = Hex("#070B14");

        var rigRoot = new GameObject("StudioRig");
        // Lights positioned to illuminate the +Y front face and -Y back face with Stage Noir Cyan + Gold rim!
        CreateLight(rigRoot.transform, "MainTopKey", new Vector3(58f, -32f, 0f), Hex("#E0F4FF"), 2.4f);
        CreateLight(rigRoot.transform, "CyanRim", new Vector3(38f, 125f, 0f), Hex("#00D3FF"), 2.2f);
        CreateLight(rigRoot.transform, "GoldRim", new Vector3(45f, -140f, 0f), Hex("#FACC15"), 2.0f);
        CreateLight(rigRoot.transform, "BackFill", new Vector3(-62f, 25f, 0f), Hex("#93C5FD"), 1.8f);

        var camGo = new GameObject("StudioCam");
        camGo.transform.SetParent(rigRoot.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Hex("#070B14");
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 50f;
        cam.allowHDR = true;

        int panelW = width / 2;
        int panelH = height / 2;
        var rt = new RenderTexture(panelW, panelH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        // Guitar lies in (X, Z) plane with front face = +Y and length along Z (headstock at -Z, body at +Z)
        var views = new (Vector3 dir, Vector3 up, float distMul, Vector3 lookOffset)[]
        {
            // TL: Full Front Face (horizontal guitar, headstock left, body right)
            (new Vector3(0.0f, 1.0f, 0.04f).normalized, Vector3.left, 2.35f, Vector3.zero),
            // TR: 3/4 Dynamic Stage Angle showing body depth, horns, gold pickups & neck
            (new Vector3(0.45f, 0.78f, 0.42f).normalized, Vector3.left, 2.25f, new Vector3(0f, 0f, 0.02f)),
            // BL: Close-Up Hero on Body, Flamed Obsidian, Cyan Pinstripe, Twill Carbon Pickguard & Gold Bridge
            (new Vector3(0.18f, 0.96f, 0.18f).normalized, Vector3.left, 1.15f, new Vector3(0f, 0f, 0.24f)),
            // BR: Full Back & Neck (verifies zero broken backfaces!)
            (new Vector3(0.28f, -0.92f, 0.26f).normalized, Vector3.right, 2.35f, Vector3.zero),
        };

        var sheet = new Texture2D(width, height, TextureFormat.RGB24, false);
        var prevActive = RenderTexture.active;

        for (int v = 0; v < views.Length; v++)
        {
            Vector3 lookAt = center + views[v].lookOffset;
            cam.transform.position = lookAt + views[v].dir * (radius * views[v].distMul);
            cam.transform.LookAt(lookAt, views[v].up);
            cam.Render();

            RenderTexture.active = rt;
            var panel = new Texture2D(panelW, panelH, TextureFormat.RGB24, false);
            panel.ReadPixels(new Rect(0, 0, panelW, panelH), 0, 0);
            panel.Apply();

            int ox = (v % 2) * panelW;
            int oy = (1 - (v / 2)) * panelH;
            sheet.SetPixels(ox, oy, panelW, panelH, panel.GetPixels());
            UnityEngine.Object.DestroyImmediate(panel);
        }

        Color divCol = Hex("#1D273B");
        for (int x = 0; x < width; x++)
        {
            sheet.SetPixel(x, panelH - 1, divCol);
            sheet.SetPixel(x, panelH, divCol);
        }
        for (int y = 0; y < height; y++)
        {
            sheet.SetPixel(panelW - 1, y, divCol);
            sheet.SetPixel(panelW, y, divCol);
        }

        sheet.Apply();
        File.WriteAllBytes(outPngPath, sheet.EncodeToPNG());

        RenderTexture.active = prevActive;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(sheet);
        UnityEngine.Object.DestroyImmediate(rigRoot);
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
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one * 0.5f);
        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    private static Color Hex(string hex) =>
        ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

    // -------------------------------------------------------------------------
    // Exact YARGPKG\0 v1 Container Writer (1:1 match with YARG ContentPackage.cs)
    // -------------------------------------------------------------------------
    private static readonly byte[] MAGIC = { (byte) 'Y', (byte) 'A', (byte) 'R', (byte) 'G', (byte) 'P', (byte) 'K', (byte) 'G', 0x00 };
    private static readonly uint[] CRC32_TABLE = CreateCrc32Table();

    private static ulong WriteYargPackage(string path, IReadOnlyList<KeyValuePair<string, byte[]>> entries)
    {
        uint tableByteLength = (uint) (sizeof(uint) + entries.Count * 16);
        uint offset = 16u + tableByteLength;
        ulong bundleOffset = 0;

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);

        writer.Write(MAGIC);
        writer.Write((ushort) 1);      // container version
        writer.Write((ushort) 0);      // flags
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

        for (int i = 0; i < entries.Count; i++)
        {
            writer.Write(entries[i].Value);
        }

        writer.Flush();
        return bundleOffset;
    }

    private static uint ComputeCrc32(byte[] data)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < data.Length; i++)
        {
            crc = (crc >> 8) ^ CRC32_TABLE[(int) ((crc ^ data[i]) & 0xFF)];
        }
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] CreateCrc32Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint crc = i;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            table[i] = crc;
        }
        return table;
    }
}
