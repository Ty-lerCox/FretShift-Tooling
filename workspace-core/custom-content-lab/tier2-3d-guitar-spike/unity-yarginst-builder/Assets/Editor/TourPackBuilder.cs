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
/// Data-driven headless Unity 6000.3.5f2 .yarginst factory for Tour-Exclusive Custom Gear Pack #1.
/// Builds, round-trip verifies, and renders crisp 16:9 showroom hero shots for all 5 Tour guitars
/// strictly inside C:\Dev\YARG-Workspace\custom-content-lab\.
/// </summary>
public static class TourPackBuilder
{
    private const string DEFAULT_GUITAR_PREFAB = "Assets/Resources/Instruments/Guitar/DefaultGuitar.prefab";
    private const string DEFAULT_GUITAR_FBX = "Assets/Resources/Instruments/Guitar/Model/electric_guitar.fbx";
    private const string INSTRUMENT_PREFAB_PATH = "Assets/_Instrument.prefab";

    private static string LabRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

    private static string PackRoot => Path.Combine(LabRoot, "tour-gear-pack-01");
    private static string SpikeRoot => Path.Combine(LabRoot, "tier2-3d-guitar-spike");

    private sealed class GuitarSpec
    {
        public string Id;
        public string DisplayName;
        public string Description;
        public string TexPrefix;

        public float BodyMetallic;
        public float BodySmoothness;
        public float BodyBumpScale;
        public string BindingHexA;
        public string BindingHexB;
        public float BindingEmission;
        public int BindingThicknessPx;
        public bool DarkOuterPurfling;

        public float PickguardMetallic;
        public float PickguardSmoothness;
        public float PickguardBumpScale;
        public float PickguardTiling;

        public string HardwareHex;
        public float HardwareMetallic;
        public float HardwareSmoothness;
        public string PickupHex;
        public string KnobHex;
        public float KnobMetallic;
        public float KnobSmoothness;
        public string TrimHex;
        public string HeadstockHex;
        public bool HeadstockUsesBodyTex;
        public float HeadstockSmoothness;

        public float FretboardSmoothness;
        public float FretboardEmission;
    }

    private static readonly GuitarSpec[] NewSpecs =
    {
        new()
        {
            Id = "classic-sunburst-tribute",
            DisplayName = "Classic Sunburst Tribute",
            Description = "Rock Band Classic Rock World Tour exclusive: vintage 3-tone tobacco/amber bookmatched flamed-maple sunburst body with cream binding, aged cream pearloid pickguard, rosewood trapezoid fretboard, and aged chrome hardware.",
            TexPrefix = "sunburst",
            BodyMetallic = 0.08f, BodySmoothness = 0.90f, BodyBumpScale = 0.12f,
            BindingHexA = "#F3EAD3", BindingHexB = "#F3EAD3", BindingEmission = 0f, BindingThicknessPx = 6, DarkOuterPurfling = true,
            PickguardMetallic = 0.14f, PickguardSmoothness = 0.84f, PickguardBumpScale = 0.18f, PickguardTiling = 1.6f,
            HardwareHex = "#CBD5E1", HardwareMetallic = 0.92f, HardwareSmoothness = 0.80f,
            PickupHex = "#D6DCE5", KnobHex = "#EFE5CC", KnobMetallic = 0.08f, KnobSmoothness = 0.72f,
            TrimHex = "#1A1412", HeadstockHex = "#C68B46", HeadstockUsesBodyTex = false, HeadstockSmoothness = 0.76f,
            FretboardSmoothness = 0.38f, FretboardEmission = 0f,
        },
        new()
        {
            Id = "seattle-grunge-worn",
            DisplayName = "Seattle Grunge Relic",
            Description = "90s Alternative & Grunge Circuit exclusive: road-worn matte Olympic white / distressed charcoal-burst nitro finish, vintage red-amber tortoiseshell pickguard, weathered rosewood clay-dot neck, and brushed satin nickel hardware.",
            TexPrefix = "grunge",
            BodyMetallic = 0.04f, BodySmoothness = 0.34f, BodyBumpScale = 0.22f,
            BindingHexA = "#363D4A", BindingHexB = "#232833", BindingEmission = 0f, BindingThicknessPx = 7, DarkOuterPurfling = false,
            PickguardMetallic = 0.08f, PickguardSmoothness = 0.72f, PickguardBumpScale = 0.14f, PickguardTiling = 1.5f,
            HardwareHex = "#A8B0BA", HardwareMetallic = 0.84f, HardwareSmoothness = 0.56f,
            PickupHex = "#9EA6B0", KnobHex = "#DDD6C5", KnobMetallic = 0.05f, KnobSmoothness = 0.42f,
            TrimHex = "#1E222A", HeadstockHex = "#C8B99B", HeadstockUsesBodyTex = false, HeadstockSmoothness = 0.44f,
            FretboardSmoothness = 0.28f, FretboardEmission = 0f,
        },
        new()
        {
            Id = "neon-pop-synth",
            DisplayName = "Neon Pop Synth Custom",
            Description = "Modern Pop / Cover Band Tour exclusive: iridescent pearl-magenta & electric-cyan metallic flake body with glowing dual-color contour binding, satin pearl-white pickguard, mirror chrome hardware, and glowing split-chevron inlays.",
            TexPrefix = "neonpop",
            BodyMetallic = 0.62f, BodySmoothness = 0.92f, BodyBumpScale = 0.15f,
            BindingHexA = "#00D3FF", BindingHexB = "#EC4899", BindingEmission = 1.10f, BindingThicknessPx = 7, DarkOuterPurfling = true,
            PickguardMetallic = 0.25f, PickguardSmoothness = 0.88f, PickguardBumpScale = 0f, PickguardTiling = 1.0f,
            HardwareHex = "#F1F5F9", HardwareMetallic = 0.98f, HardwareSmoothness = 0.94f,
            PickupHex = "#E2E8F0", KnobHex = "#F8FAFC", KnobMetallic = 0.65f, KnobSmoothness = 0.92f,
            TrimHex = "#0F172A", HeadstockHex = "#FFFFFF", HeadstockUsesBodyTex = true, HeadstockSmoothness = 0.90f,
            FretboardSmoothness = 0.52f, FretboardEmission = 1.15f,
        },
        new()
        {
            Id = "gold-prestige-headliner",
            DisplayName = "24K Gold Prestige Headliner",
            Description = "Stadium Legends Prestige exclusive: mirror piano-black obsidian lacquer body framed by bold 24K brushed solid-gold contour trim, hand-hammered 24K gold pickguard, jet ebony gold-crown fretboard, and solid 24K gold hardware.",
            TexPrefix = "goldprestige",
            BodyMetallic = 0.22f, BodySmoothness = 0.96f, BodyBumpScale = 0f,
            BindingHexA = "#FACC15", BindingHexB = "#FEF08A", BindingEmission = 0.45f, BindingThicknessPx = 10, DarkOuterPurfling = true,
            PickguardMetallic = 0.95f, PickguardSmoothness = 0.82f, PickguardBumpScale = 0.65f, PickguardTiling = 2.0f,
            HardwareHex = "#FACC15", HardwareMetallic = 0.96f, HardwareSmoothness = 0.88f,
            PickupHex = "#FDE047", KnobHex = "#FACC15", KnobMetallic = 0.96f, KnobSmoothness = 0.88f,
            TrimHex = "#090B10", HeadstockHex = "#07090E", HeadstockUsesBodyTex = false, HeadstockSmoothness = 0.96f,
            FretboardSmoothness = 0.55f, FretboardEmission = 0.65f,
        },
    };

    public static void ReRenderAllHeroes()
    {
        string instOutDir = Path.Combine(PackRoot, "instruments");
        string heroOutDir = Path.Combine(PackRoot, "showroom");
        Directory.CreateDirectory(heroOutDir);
        try
        {
            EnsureLinearAndUrp();
            var ids = new[]
            {
                "obsidian-pulse-custom",
                "classic-sunburst-tribute",
                "seattle-grunge-worn",
                "neon-pop-synth",
                "gold-prestige-headliner",
            };
            foreach (var id in ids)
            {
                VerifyAndRenderExistingYargInst(Path.Combine(instOutDir, $"{id}.yarginst"), id, heroOutDir);
            }
            Debug.Log("TourPackBuilder.ReRenderAllHeroes SUCCEEDED for all 5 guitars!");
        }
        catch (Exception ex)
        {
            Debug.LogError("TourPackBuilder.ReRenderAllHeroes FAILED: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static void BuildAll()
    {
        string instOutDir = Path.Combine(PackRoot, "instruments");
        string heroOutDir = Path.Combine(PackRoot, "showroom");
        Directory.CreateDirectory(instOutDir);
        Directory.CreateDirectory(heroOutDir);

        try
        {
            EnsureLinearAndUrp();
            var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DEFAULT_GUITAR_PREFAB);
            if (sourcePrefab == null) throw new Exception("Missing " + DEFAULT_GUITAR_PREFAB);

            // 1. Copy & round-trip render already-verified obsidian-pulse-custom.yarginst
            string srcObsidian = Path.Combine(SpikeRoot, "obsidian-pulse-custom.yarginst");
            string dstObsidian = Path.Combine(instOutDir, "obsidian-pulse-custom.yarginst");
            if (!File.Exists(srcObsidian)) throw new FileNotFoundException("Missing verified Obsidian Pulse .yarginst: " + srcObsidian);
            File.Copy(srcObsidian, dstObsidian, overwrite: true);
            VerifyAndRenderExistingYargInst(dstObsidian, "obsidian-pulse-custom", heroOutDir);

            // 2. Build, verify & render all 4 new Tour-Exclusive .yarginst guitars
            foreach (var spec in NewSpecs)
            {
                BuildVerifyAndRenderSpec(sourcePrefab, spec, instOutDir, heroOutDir);
            }

            SetFbxReadable(DEFAULT_GUITAR_FBX, false);
            Debug.Log("TourPackBuilder.BuildAll SUCCEEDED for all 5 Tour-Exclusive .yarginst guitars!");
        }
        catch (Exception ex)
        {
            Debug.LogError("TourPackBuilder.BuildAll FAILED: " + ex);
            EditorApplication.Exit(1);
        }
    }

    private static void VerifyAndRenderExistingYargInst(string yargInstPath, string id, string heroOutDir)
    {
        ulong bundleOffset = ReadBundleOffsetFromYargPackage(yargInstPath);
        AssetBundle bundle = null;
        GameObject inst = null;
        try
        {
            bundle = AssetBundle.LoadFromFile(yargInstPath, 0, bundleOffset);
            if (bundle == null) throw new Exception($"Failed to load existing bundle '{yargInstPath}' at offset {bundleOffset}");
            var prefab = bundle.LoadAsset<GameObject>(INSTRUMENT_PREFAB_PATH.ToLowerInvariant());
            if (prefab == null) throw new Exception($"Missing assets/_instrument.prefab inside '{yargInstPath}'");
            ValidateGuitarAnchors(prefab, id);

            inst = UnityEngine.Object.Instantiate(prefab);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            VerifyNoPinkMaterials(inst, id);

            string heroPath = Path.Combine(heroOutDir, $"hero_{id}.png");
            RenderHeroShowroomShot(inst, heroPath, 1600, 900);
            Debug.Log($"VERIFIED EXISTING {id}.yarginst (offset={bundleOffset}) -> {heroPath}");
        }
        finally
        {
            if (inst != null) UnityEngine.Object.DestroyImmediate(inst);
            if (bundle != null) bundle.Unload(true);
        }
    }

    private static void BuildVerifyAndRenderSpec(GameObject sourcePrefab, GuitarSpec spec, string instOutDir, string heroOutDir)
    {
        GameObject workInstance = null;
        AssetBundle verifyBundle = null;
        GameObject verifyInstance = null;
        string tempBundleDir = null;

        try
        {
            SetFbxReadable(DEFAULT_GUITAR_FBX, true);

            string baseAssetDir = $"Assets/TourPack01/{spec.Id}";
            string matDir = baseAssetDir + "/Materials";
            string texDir = "Assets/TourPack01/Textures";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "TourPack01", spec.Id, "Materials"));
            AssetDatabase.Refresh();

            string bodySrcPath = $"{texDir}/{spec.TexPrefix}_body_albedo.png";
            string bodyNormPath = $"{texDir}/{spec.TexPrefix}_body_normal.png";
            string pgAlbPath = $"{texDir}/{spec.TexPrefix}_pickguard_albedo.png";
            string pgNormPath = $"{texDir}/{spec.TexPrefix}_pickguard_normal.png";
            string fbAlbPath = $"{texDir}/{spec.TexPrefix}_fretboard_albedo.png";
            string fbEmisPath = $"{texDir}/{spec.TexPrefix}_fretboard_emission.png";

            ConfigureTextureImport(bodySrcPath, sRgb: true, isNormal: false, repeat: true, readable: true);
            if (File.Exists(ToDisk(bodyNormPath))) ConfigureTextureImport(bodyNormPath, sRgb: false, isNormal: true, repeat: true, readable: false);
            ConfigureTextureImport(pgAlbPath, sRgb: true, isNormal: false, repeat: true, readable: false);
            if (File.Exists(ToDisk(pgNormPath))) ConfigureTextureImport(pgNormPath, sRgb: false, isNormal: true, repeat: true, readable: false);
            ConfigureTextureImport(fbAlbPath, sRgb: true, isNormal: false, repeat: false, readable: false);
            ConfigureTextureImport(fbEmisPath, sRgb: true, isNormal: false, repeat: false, readable: false);
            AssetDatabase.Refresh();

            workInstance = (GameObject) PrefabUtility.InstantiatePrefab(sourcePrefab);
            PrefabUtility.UnpackPrefabInstance(workInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            workInstance.name = spec.Id;

            var rootMf = workInstance.GetComponent<MeshFilter>();
            var rootMr = workInstance.GetComponent<MeshRenderer>();

            var clonedMesh = UnityEngine.Object.Instantiate(rootMf.sharedMesh);
            clonedMesh.name = $"Mesh_{spec.Id}";

            var bodySrcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(bodySrcPath);
            string bakedAlbAsset = $"{baseAssetDir}/{spec.Id}_body_baked_albedo.png";
            string bakedEmisAsset = $"{baseAssetDir}/{spec.Id}_body_baked_emission.png";

            RebuildPlanarUVsAndBakeBinding(
                clonedMesh,
                rootMr.sharedMaterials,
                bodySrcTex,
                spec,
                ToDisk(bakedAlbAsset),
                ToDisk(bakedEmisAsset));

            string meshAssetPath = $"{baseAssetDir}/{spec.Id}_Mesh.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath) != null) AssetDatabase.DeleteAsset(meshAssetPath);
            AssetDatabase.CreateAsset(clonedMesh, meshAssetPath);
            rootMf.sharedMesh = clonedMesh;

            ConfigureTextureImport(bodySrcPath, sRgb: true, isNormal: false, repeat: true, readable: false);
            AssetDatabase.Refresh();
            ConfigureTextureImport(bakedAlbAsset, sRgb: true, isNormal: false, repeat: false, readable: false);
            ConfigureTextureImport(bakedEmisAsset, sRgb: true, isNormal: false, repeat: false, readable: false);
            AssetDatabase.Refresh();

            var bodyBakedAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(bakedAlbAsset);
            var bodyBakedEmis = AssetDatabase.LoadAssetAtPath<Texture2D>(bakedEmisAsset);
            var bodyNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(bodyNormPath);
            var pgAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(pgAlbPath);
            var pgNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(pgNormPath);
            var fbAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(fbAlbPath);
            var fbEmis = AssetDatabase.LoadAssetAtPath<Texture2D>(fbEmisPath);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

            var matBody = CreateLit(
                $"{matDir}/Body.mat", urpLit, Color.white, bodyBakedAlb,
                spec.BodyBumpScale > 0f ? bodyNormal : null, spec.BodyBumpScale,
                spec.BodyMetallic, spec.BodySmoothness, Vector2.one,
                spec.BindingEmission > 0f ? bodyBakedEmis : null,
                spec.BindingEmission > 0f ? Color.white * spec.BindingEmission : (Color?) null);

            var matHeadstock = CreateLit(
                $"{matDir}/Headstock.mat", urpLit, Hex(spec.HeadstockHex),
                spec.HeadstockUsesBodyTex ? AssetDatabase.LoadAssetAtPath<Texture2D>(bodySrcPath) : null,
                null, 0f, spec.HeadstockUsesBodyTex ? spec.BodyMetallic : 0.08f,
                spec.HeadstockSmoothness, new Vector2(0.8f, 0.8f), null, null);

            var matFretboard = CreateLit(
                $"{matDir}/Fretboard.mat", urpLit, Color.white, fbAlb, null, 0f,
                0.08f, spec.FretboardSmoothness, Vector2.one,
                spec.FretboardEmission > 0f ? fbEmis : null,
                spec.FretboardEmission > 0f ? Color.white * spec.FretboardEmission : (Color?) null);

            var matPickguard = CreateLit(
                $"{matDir}/Pickguard.mat", urpLit, Color.white, pgAlb,
                spec.PickguardBumpScale > 0f ? pgNorm : null, spec.PickguardBumpScale,
                spec.PickguardMetallic, spec.PickguardSmoothness,
                new Vector2(spec.PickguardTiling, spec.PickguardTiling), null, null);

            var matHardware = CreateLit(
                $"{matDir}/Hardware.mat", urpLit, Hex(spec.HardwareHex), null, null, 0f,
                spec.HardwareMetallic, spec.HardwareSmoothness, Vector2.one, null, null);

            var matPickups = CreateLit(
                $"{matDir}/Pickups.mat", urpLit, Hex(spec.PickupHex), null, null, 0f,
                spec.HardwareMetallic, Mathf.Min(0.96f, spec.HardwareSmoothness + 0.04f), Vector2.one, null, null);

            var matKnobs = CreateLit(
                $"{matDir}/Knobs.mat", urpLit, Hex(spec.KnobHex), null, null, 0f,
                spec.KnobMetallic, spec.KnobSmoothness, Vector2.one, null, null);

            var matTrim = CreateLit(
                $"{matDir}/Trim.mat", urpLit, Hex(spec.TrimHex), null, null, 0f,
                0.45f, 0.62f, Vector2.one, null, null);

            var matStrings = CreateLit(
                $"{matDir}/Strings.mat", urpLit, Hex("#E2E8F0"), null, null, 0f,
                0.96f, 0.92f, Vector2.one, null, null);

            AssetDatabase.SaveAssets();

            foreach (var mr in workInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var orig = mr.sharedMaterials;
                var remapped = new Material[orig.Length];
                bool isStrings = mr.name.IndexOf("String", StringComparison.OrdinalIgnoreCase) >= 0;
                for (int i = 0; i < orig.Length; i++)
                {
                    string n = orig[i] != null ? orig[i].name : "";
                    if (isStrings) remapped[i] = matStrings;
                    else if (n.StartsWith("Red", StringComparison.OrdinalIgnoreCase)) remapped[i] = matBody;
                    else if (n.StartsWith("White_Glossy", StringComparison.OrdinalIgnoreCase)) remapped[i] = matKnobs;
                    else if (n.StartsWith("White", StringComparison.OrdinalIgnoreCase)) remapped[i] = matPickguard;
                    else if (n.IndexOf("Wood Dark", StringComparison.OrdinalIgnoreCase) >= 0) remapped[i] = matFretboard;
                    else if (n.IndexOf("Wood light", StringComparison.OrdinalIgnoreCase) >= 0) remapped[i] = matHeadstock;
                    else if (n.StartsWith("Silver 2", StringComparison.OrdinalIgnoreCase)) remapped[i] = matPickups;
                    else if (n.StartsWith("Silver", StringComparison.OrdinalIgnoreCase)) remapped[i] = matHardware;
                    else remapped[i] = matTrim;
                }
                mr.sharedMaterials = remapped;
            }

            SetFbxReadable(DEFAULT_GUITAR_FBX, false);
            ValidateGuitarAnchors(workInstance, spec.Id);

            PrefabUtility.SaveAsPrefabAsset(workInstance, $"{baseAssetDir}/{spec.Id}.prefab");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(INSTRUMENT_PREFAB_PATH) != null)
            {
                AssetDatabase.DeleteAsset(INSTRUMENT_PREFAB_PATH);
            }
            PrefabUtility.SaveAsPrefabAsset(workInstance, INSTRUMENT_PREFAB_PATH);
            AssetDatabase.SaveAssets();

            string bundleName = spec.Id.Replace('-', '_') + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            tempBundleDir = Path.Combine(PackRoot, "temp_bundle_" + spec.Id);
            if (Directory.Exists(tempBundleDir)) Directory.Delete(tempBundleDir, true);
            Directory.CreateDirectory(tempBundleDir);

            var manifest = BuildPipeline.BuildAssetBundles(
                tempBundleDir,
                new[] { new AssetBundleBuild { assetBundleName = bundleName, assetNames = new[] { INSTRUMENT_PREFAB_PATH } } },
                BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.StandaloneWindows);

            if (manifest == null) throw new Exception($"BuildAssetBundles failed for {spec.Id}");
            string builtPath = Path.Combine(tempBundleDir, bundleName.ToLowerInvariant());
            byte[] bundleBytes = File.ReadAllBytes(builtPath);
            AssetDatabase.DeleteAsset(INSTRUMENT_PREFAB_PATH);

            string jsonMeta = JsonConvert.SerializeObject(new
            {
                format = 1,
                name = spec.DisplayName,
                author = "FretShift Custom Shop",
                description = spec.Description,
                role = "Guitar",
            });
            byte[] jsonBytes = new UTF8Encoding(false).GetBytes(jsonMeta);

            string outYargInst = Path.Combine(instOutDir, $"{spec.Id}.yarginst");
            ulong bundleOffset = WriteYargPackage(outYargInst, new List<KeyValuePair<string, byte[]>>
            {
                new("JSON", jsonBytes),
                new("BUND", bundleBytes),
            });

            UnityEngine.Object.DestroyImmediate(workInstance);
            workInstance = null;

            // Round-trip reload directly out of the exported .yarginst container!
            verifyBundle = AssetBundle.LoadFromFile(outYargInst, 0, bundleOffset);
            if (verifyBundle == null) throw new Exception($"Round-trip AssetBundle.LoadFromFile failed for {spec.Id}");
            var reloadedPrefab = verifyBundle.LoadAsset<GameObject>(INSTRUMENT_PREFAB_PATH.ToLowerInvariant());
            if (reloadedPrefab == null) throw new Exception($"Round-trip missing assets/_instrument.prefab for {spec.Id}");

            ValidateGuitarAnchors(reloadedPrefab, spec.Id);

            verifyInstance = UnityEngine.Object.Instantiate(reloadedPrefab);
            verifyInstance.transform.position = Vector3.zero;
            verifyInstance.transform.rotation = Quaternion.identity;
            VerifyNoPinkMaterials(verifyInstance, spec.Id);

            string heroPath = Path.Combine(heroOutDir, $"hero_{spec.Id}.png");
            RenderHeroShowroomShot(verifyInstance, heroPath, 1600, 900);

            Debug.Log($"BUILT & VERIFIED {spec.Id}.yarginst ({new FileInfo(outYargInst).Length:N0} bytes, offset={bundleOffset}) -> {heroPath}");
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

    private static void RebuildPlanarUVsAndBakeBinding(
        Mesh mesh,
        Material[] mats,
        Texture2D bodySourceAlbedo,
        GuitarSpec spec,
        string outAlbedoDiskPath,
        string outEmisDiskPath)
    {
        var verts = mesh.vertices;
        var normals = mesh.normals;
        var uvs = new Vector2[verts.Length];
        if (mesh.uv != null && mesh.uv.Length == verts.Length) Array.Copy(mesh.uv, uvs, verts.Length);

        int bodySubmesh = -1, fretSubmesh = -1, guardSubmesh = -1, headSubmesh = -1;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            string n = (s < mats.Length && mats[s] != null) ? mats[s].name : "";
            if (n.StartsWith("Red", StringComparison.OrdinalIgnoreCase)) bodySubmesh = s;
            else if (n.IndexOf("Wood Dark", StringComparison.OrdinalIgnoreCase) >= 0) fretSubmesh = s;
            else if (n.StartsWith("White", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("White_Glossy", StringComparison.OrdinalIgnoreCase)) guardSubmesh = s;
            else if (n.IndexOf("Wood light", StringComparison.OrdinalIgnoreCase) >= 0) headSubmesh = s;
        }

        static bool IsNeckShaftVertex(Vector3 v) => v.z < -0.155f && v.x > -0.085f && v.x < 0.008f;

        float bMinX = float.MaxValue, bMaxX = float.MinValue;
        float bMinZ = float.MaxValue, bMaxZ = float.MinValue;
        if (bodySubmesh >= 0)
        {
            foreach (int idx in mesh.GetTriangles(bodySubmesh))
            {
                var v = verts[idx];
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
        bMinX -= pad; bMaxX += pad; bMinZ -= pad; bMaxZ += pad;
        float span = Mathf.Max(bMaxX - bMinX, bMaxZ - bMinZ);
        float uvOriginX = 0.5f * (bMinX + bMaxX) - span * 0.5f;
        float uvOriginZ = 0.5f * (bMinZ + bMaxZ) - span * 0.5f;

        var bodyTris = new List<(Vector2 a, Vector2 b, Vector2 c)>();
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
                        float nu = 0.5f + Mathf.Clamp((v.x + 0.038f) * 1.1f, -0.12f, 0.12f);
                        float nv = 0.36f + Mathf.Clamp01((v.z + 0.53f) / 0.38f) * 0.32f;
                        uvs[idx] = new Vector2(nu, nv);
                    }
                    else
                    {
                        uvs[idx] = new Vector2(Mathf.Clamp01((v.x - uvOriginX) / span), Mathf.Clamp01((v.z - uvOriginZ) / span));
                    }
                }
                bool allBody = !IsNeckShaftVertex(verts[i0]) && !IsNeckShaftVertex(verts[i1]) && !IsNeckShaftVertex(verts[i2]);
                Vector3 avgNorm = (normals[i0] + normals[i1] + normals[i2]).normalized;
                if (allBody && Mathf.Abs(avgNorm.y) > 0.25f) bodyTris.Add((uvs[i0], uvs[i1], uvs[i2]));
            }
        }

        if (fretSubmesh >= 0)
        {
            var tris = mesh.GetTriangles(fretSubmesh);
            float fMinX = float.MaxValue, fMaxX = float.MinValue, fMinZ = float.MaxValue, fMaxZ = float.MinValue;
            foreach (int idx in tris)
            {
                var v = verts[idx];
                if (v.x < fMinX) fMinX = v.x; if (v.x > fMaxX) fMaxX = v.x;
                if (v.z < fMinZ) fMinZ = v.z; if (v.z > fMaxZ) fMaxZ = v.z;
            }
            float dx = Mathf.Max(fMaxX - fMinX, 1e-4f), dz = Mathf.Max(fMaxZ - fMinZ, 1e-4f);
            foreach (int idx in tris)
            {
                var v = verts[idx];
                uvs[idx] = new Vector2(Mathf.Clamp01((v.x - fMinX) / dx), 1f - Mathf.Clamp01((v.z - fMinZ) / dz));
            }
        }

        if (guardSubmesh >= 0)
        {
            var tris = mesh.GetTriangles(guardSubmesh);
            float gMinX = float.MaxValue, gMaxX = float.MinValue, gMinZ = float.MaxValue, gMaxZ = float.MinValue;
            foreach (int idx in tris)
            {
                var v = verts[idx];
                if (v.x < gMinX) gMinX = v.x; if (v.x > gMaxX) gMaxX = v.x;
                if (v.z < gMinZ) gMinZ = v.z; if (v.z > gMaxZ) gMaxZ = v.z;
            }
            float gSpan = Mathf.Max(gMaxX - gMinX, gMaxZ - gMinZ, 1e-4f);
            foreach (int idx in tris)
            {
                var v = verts[idx];
                uvs[idx] = new Vector2((v.x - gMinX) / gSpan, (v.z - gMinZ) / gSpan);
            }
        }

        if (headSubmesh >= 0)
        {
            var tris = mesh.GetTriangles(headSubmesh);
            float hMinX = float.MaxValue, hMaxX = float.MinValue, hMinZ = float.MaxValue, hMaxZ = float.MinValue;
            foreach (int idx in tris)
            {
                var v = verts[idx];
                if (v.x < hMinX) hMinX = v.x; if (v.x > hMaxX) hMaxX = v.x;
                if (v.z < hMinZ) hMinZ = v.z; if (v.z > hMaxZ) hMaxZ = v.z;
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

        const int sz = 1024;
        var mask = new bool[sz * sz];
        foreach (var (a, b, c) in bodyTris) RasterizeTriangle(mask, sz, a, b, c);

        // Exterior-only flood fill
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
        int[] dx4 = { -1, 1, 0, 0 }, dy4 = { 0, 0, -1, 1 };
        while (extQueue.Count > 0)
        {
            int cur = extQueue.Dequeue();
            int cx = cur % sz, cy = cur / sz;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + dx4[k], ny = cy + dy4[k];
                if (nx < 0 || nx >= sz || ny < 0 || ny >= sz) continue;
                int ni = ny * sz + nx;
                if (!mask[ni] && !exterior[ni]) { exterior[ni] = true; extQueue.Enqueue(ni); }
            }
        }

        var dist = new int[sz * sz];
        var queue = new Queue<int>();
        for (int i = 0; i < sz * sz; i++)
        {
            if (exterior[i]) { dist[i] = 0; queue.Enqueue(i); }
            else dist[i] = 9999;
        }
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            int cd = dist[cur];
            if (cd >= 26) continue;
            int cx = cur % sz, cy = cur / sz;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + dx4[k], ny = cy + dy4[k];
                if (nx < 0 || nx >= sz || ny < 0 || ny >= sz) continue;
                int ni = ny * sz + nx;
                if (dist[ni] > cd + 1) { dist[ni] = cd + 1; queue.Enqueue(ni); }
            }
        }

        var bakedAlb = new Texture2D(sz, sz, TextureFormat.RGB24, false);
        var bakedEmis = new Texture2D(sz, sz, TextureFormat.RGB24, false);
        var albPx = new Color[sz * sz];
        var emisPx = new Color[sz * sz];

        Color bindA = Hex(spec.BindingHexA);
        Color bindB = Hex(spec.BindingHexB);
        Color darkPurf = Hex("#080A0F");
        int innerStart = 3;
        int innerEnd = 3 + spec.BindingThicknessPx;

        for (int y = 0; y < sz; y++)
        {
            float vf = (y + 0.5f) / sz;
            for (int x = 0; x < sz; x++)
            {
                float uf = (x + 0.5f) / sz;
                int i = y * sz + x;
                Color baseCol = bodySourceAlbedo != null ? bodySourceAlbedo.GetPixelBilinear(uf, vf) : Hex("#0B101B");
                Color bindCol = Color.Lerp(bindA, bindB, Mathf.Clamp01(0.5f * (uf + vf)));

                int d = dist[i];
                if (d >= innerStart && d <= innerEnd)
                {
                    float edge = (d == innerStart || d == innerEnd) ? 0.60f : 1.0f;
                    albPx[i] = Color.Lerp(baseCol, bindCol, edge);
                    emisPx[i] = spec.BindingEmission > 0f ? bindCol * edge : Color.black;
                }
                else if (spec.Id == "gold-prestige-headliner" && d >= innerEnd + 4 && d <= innerEnd + 7)
                {
                    // Second fine 24K pinstripe accent line on Gold Prestige Headliner
                    albPx[i] = Color.Lerp(baseCol, bindB, 0.85f);
                    emisPx[i] = bindB * 0.4f;
                }
                else if (spec.DarkOuterPurfling && (d == 1 || d == 2 || d == innerEnd + 1 || d == innerEnd + 2))
                {
                    albPx[i] = Color.Lerp(baseCol, darkPurf, 0.72f);
                    emisPx[i] = Color.black;
                }
                else if (d == 0)
                {
                    albPx[i] = baseCol * 0.78f;
                    emisPx[i] = Color.black;
                }
                else
                {
                    albPx[i] = baseCol;
                    emisPx[i] = Color.black;
                }
            }
        }

        bakedAlb.SetPixels(albPx); bakedAlb.Apply();
        File.WriteAllBytes(outAlbedoDiskPath, bakedAlb.EncodeToPNG());
        bakedEmis.SetPixels(emisPx); bakedEmis.Apply();
        File.WriteAllBytes(outEmisDiskPath, bakedEmis.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(bakedAlb);
        UnityEngine.Object.DestroyImmediate(bakedEmis);
    }

    private static void RenderHeroShowroomShot(GameObject target, string outPngPath, int width, int height)
    {
        var bounds = ComputeBounds(target);
        Vector3 center = bounds.center;
        float radius = Mathf.Max(bounds.extents.magnitude, 0.25f);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#1B2D4B");
        RenderSettings.ambientEquatorColor = Hex("#0E182B");
        RenderSettings.ambientGroundColor = Hex("#070B14");

        var rigRoot = new GameObject("HeroRig");
        // Balanced Stage Noir 3-point studio exposure: preserves Olympic white relic checking & pearloid swirls while keeping obsidian & gold lush!
        CreateLight(rigRoot.transform, "StudioKey", new Vector3(52f, -35f, 0f), Hex("#F8FAFC"), 1.32f);
        CreateLight(rigRoot.transform, "CyanRim", new Vector3(36f, 132f, 0f), Hex("#00D3FF"), 1.15f);
        CreateLight(rigRoot.transform, "GoldRim", new Vector3(44f, -142f, 0f), Hex("#FACC15"), 1.15f);
        CreateLight(rigRoot.transform, "SoftFill", new Vector3(68f, 38f, 0f), Hex("#CBD5E1"), 0.48f);

        var camGo = new GameObject("HeroCam");
        camGo.transform.SetParent(rigRoot.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Hex("#070B14");
        cam.fieldOfView = 26f;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 50f;
        cam.allowHDR = true;

        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 8;
        cam.targetTexture = rt;

        // Clean full-length uncropped 16:9 Gear Shop 3/4 diagonal showroom hero framing (headstock tip to rear strap button!)
        Vector3 dir = new Vector3(0.26f, 0.91f, 0.30f).normalized;
        Vector3 up = new Vector3(-0.94f, 0f, -0.34f).normalized;
        Vector3 lookAt = center + new Vector3(-0.01f, 0f, 0.01f);
        cam.transform.position = lookAt + dir * (radius * 2.58f);
        cam.transform.LookAt(lookAt, up);
        cam.Render();

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(outPngPath, tex.EncodeToPNG());

        RenderTexture.active = prev;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(rigRoot);
    }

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
        Debug.Log($"Anchor PASS [{label}]: |MountPoint-Fret1|={d:0.000}m");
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

    private static void SetFbxReadable(string path, bool readable)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp != null && imp.isReadable != readable) { imp.isReadable = readable; imp.SaveAndReimport(); }
    }

    private static void ConfigureTextureImport(string assetPath, bool sRgb, bool isNormal, bool repeat, bool readable)
    {
        var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (imp == null) return;
        bool dirty = false;
        var tt = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (imp.textureType != tt) { imp.textureType = tt; dirty = true; }
        if (!isNormal && imp.sRGBTexture != sRgb) { imp.sRGBTexture = sRgb; dirty = true; }
        var wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        if (imp.wrapMode != wrap) { imp.wrapMode = wrap; dirty = true; }
        if (imp.isReadable != readable) { imp.isReadable = readable; dirty = true; }
        if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
        if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
        if (dirty) imp.SaveAndReimport();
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
                if (w0 >= -0.001f && w1 >= -0.001f && w2 >= -0.001f) mask[y * sz + x] = true;
            }
        }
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

    private static string ToDisk(string assetPath) =>
        Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length).Replace('/', Path.DirectorySeparatorChar));

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

    private static readonly byte[] MAGIC = { (byte) 'Y', (byte) 'A', (byte) 'R', (byte) 'G', (byte) 'P', (byte) 'K', (byte) 'G', 0x00 };
    private static readonly uint[] CRC32_TABLE = CreateCrc32Table();

    private static ulong ReadBundleOffsetFromYargPackage(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs, Encoding.ASCII);
        br.ReadBytes(8); // magic
        br.ReadUInt16(); // ver
        br.ReadUInt16(); // flags
        br.ReadUInt32(); // table len
        uint count = br.ReadUInt32();
        for (uint i = 0; i < count; i++)
        {
            string tag = Encoding.ASCII.GetString(br.ReadBytes(4));
            uint off = br.ReadUInt32();
            br.ReadUInt32(); // len
            br.ReadUInt32(); // crc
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
