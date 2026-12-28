using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using YARG.Venue.Instruments;

public static class InspectReferenceInstruments
{
    public static void Run()
    {
        var sb = new StringBuilder();
        InspectGuitarLike(sb, "Assets/Resources/Instruments/Guitar/DefaultGuitar.prefab");
        InspectGuitarLike(sb, "Assets/Resources/Instruments/Bass/DefaultBass.prefab");
        InspectMic(sb, "Assets/Resources/Animations/Vocals/Microphone.prefab");

        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "renders", "reference_instruments_inspect.txt"));
        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        Debug.Log(sb.ToString());
    }

    private static void InspectGuitarLike(StringBuilder sb, string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { sb.AppendLine($"MISSING: {prefabPath}"); return; }
        var inst = UnityEngine.Object.Instantiate(prefab);
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = prefab.transform.localRotation;
        inst.transform.localScale = prefab.transform.localScale;

        var a = inst.GetComponent<GuitarInstrumentAnchors>();
        var b = ComputeBounds(inst);
        sb.AppendLine($"=== {prefabPath} ===");
        sb.AppendLine($"Root rot={prefab.transform.localRotation.eulerAngles}, scale={prefab.transform.localScale}");
        sb.AppendLine($"World Bounds: min={V(b.min)} max={V(b.max)} size={V(b.size)} center={V(b.center)}");
        if (a != null)
        {
            float palm = a.ReferencePalmLength > 0f ? a.ReferencePalmLength : GuitarInstrumentAnchors.DefaultReferencePalmLength;
            Vector3 k1 = a.Fret1.position + a.Fret1.forward * palm;
            Vector3 k20 = a.Fret20.position + a.Fret20.forward * palm;
            Vector3 pick = a.StrumTarget.position + a.StrumTarget.forward * palm;
            float dist = Vector3.Distance(a.MountPoint.position, a.Fret1.position);
            sb.AppendLine($"Role={a.Role}, MountKind={a.MountKind}, RefTorso={a.ReferenceTorsoHeight}, RefPalm={a.ReferencePalmLength}");
            sb.AppendLine($"MountPoint  = {V(a.MountPoint.position)} rot={Q(a.MountPoint.rotation)}");
            sb.AppendLine($"Fret1       = {V(a.Fret1.position)} -> Knuckle1  = {V(k1)} (fwd={V(a.Fret1.forward)}, -up={V(-a.Fret1.up)})");
            sb.AppendLine($"Fret20      = {V(a.Fret20.position)} -> Knuckle20 = {V(k20)}");
            sb.AppendLine($"StrumTarget = {V(a.StrumTarget.position)} -> Pick      = {V(pick)} (right={V(a.StrumTarget.right)})");
            sb.AppendLine($"LeftElbow   = {V(a.LeftElbowHint.position)} | RightElbow = {V(a.RightElbowHint.position)}");
            sb.AppendLine($"|MountPoint - Fret1| = {dist:0.0000} m");
        }
        foreach (var mr in inst.GetComponentsInChildren<Renderer>(true))
        {
            sb.AppendLine($"  Renderer '{mr.name}': min={V(mr.bounds.min)} max={V(mr.bounds.max)} size={V(mr.bounds.size)}");
        }
        sb.AppendLine();
        UnityEngine.Object.DestroyImmediate(inst);
    }

    private static void InspectMic(StringBuilder sb, string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { sb.AppendLine($"MISSING: {prefabPath}"); return; }
        var inst = UnityEngine.Object.Instantiate(prefab);
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        var b = ComputeBounds(inst);
        sb.AppendLine($"=== {prefabPath} (at Identity) ===");
        sb.AppendLine($"Prefab authored localRot={prefab.transform.localRotation.eulerAngles}");
        sb.AppendLine($"World Bounds: min={V(b.min)} max={V(b.max)} size={V(b.size)} center={V(b.center)}");
        foreach (var mr in inst.GetComponentsInChildren<Renderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            int verts = mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : 0;
            sb.AppendLine($"  Renderer '{mr.name}' (verts={verts}, localScale={mr.transform.lossyScale}): min={V(mr.bounds.min)} max={V(mr.bounds.max)} size={V(mr.bounds.size)}");
        }
        sb.AppendLine();
        UnityEngine.Object.DestroyImmediate(inst);
    }

    private static Bounds ComputeBounds(GameObject root)
    {
        var r = root.GetComponentsInChildren<Renderer>(true);
        if (r.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
        var b = r[0].bounds;
        for (int i = 1; i < r.Length; i++) b.Encapsulate(r[i].bounds);
        return b;
    }

    private static string V(Vector3 v) => $"({v.x:+0.0000}, {v.y:+0.0000}, {v.z:+0.0000})";
    private static string Q(Quaternion q) => $"({q.x:+0.0000}, {q.y:+0.0000}, {q.z:+0.0000}, {q.w:+0.0000})";
}
