using System;
using System.Collections.Generic;
using System.IO;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Parsing;

static void Assert(bool cond, string msg)
{
    if (!cond) throw new Exception("ASSERT FAILED: " + msg);
}

Console.WriteLine("=== 1. Unit Assertions on Freshly Compiled YARG.Core.dll ===");

// Smart Capo Subtraction (Wonderwall Capo 2)
var wM4 = RealGuitarTranspose.Compute(2, 0, -4, keepStandardTuning: true);
Assert(wM4.CapoDrop == 2 && wM4.EffectiveCapo == 0 && wM4.GuitarMonitorShift == -2 && wM4.DetectorTuningDelta == 0,
    $"Wonderwall -4 mismatch: drop={wM4.CapoDrop} eff={wM4.EffectiveCapo} mon={wM4.GuitarMonitorShift}");

var wM2 = RealGuitarTranspose.Compute(2, 0, -2, keepStandardTuning: true);
Assert(wM2.CapoDrop == 2 && wM2.EffectiveCapo == 0 && wM2.GuitarMonitorShift == 0, "Wonderwall -2 mismatch");

var wM1 = RealGuitarTranspose.Compute(2, 0, -1, keepStandardTuning: true);
Assert(wM1.CapoDrop == 1 && wM1.EffectiveCapo == 1 && wM1.GuitarMonitorShift == 0, "Wonderwall -1 mismatch");

var w0 = RealGuitarTranspose.Compute(2, 0, 0, keepStandardTuning: true);
Assert(w0.CapoDrop == 0 && w0.EffectiveCapo == 2 && w0.GuitarMonitorShift == 0, "Wonderwall 0 mismatch");

var wP2 = RealGuitarTranspose.Compute(2, 0, 2, keepStandardTuning: true);
Assert(wP2.CapoDrop == 0 && wP2.EffectiveCapo == 2 && wP2.GuitarMonitorShift == 2, "Wonderwall +2 mismatch");

// Virtual Standard E Tuning (Yesterday D-Standard vs Drop D)
Assert(RealGuitarTranspose.GetUniformTuningOffset(new[] { -2, -2, -2, -2, -2, -2 }, 6) == -2, "D-Standard offset mismatch");
Assert(RealGuitarTranspose.GetUniformTuningOffset(new[] { -2, 0, 0, 0, 0, 0 }, 6) == 0, "Drop D must not virtualize");

var yM3 = RealGuitarTranspose.Compute(0, -2, -3, keepStandardTuning: true);
Assert(yM3.VirtualStandardTuning && yM3.DetectorTuningDelta == 2 && yM3.GuitarMonitorShift == -5, "Yesterday -3 KeepStd mismatch");

var y0 = RealGuitarTranspose.Compute(0, -2, 0, keepStandardTuning: true);
Assert(y0.VirtualStandardTuning && y0.DetectorTuningDelta == 2 && y0.GuitarMonitorShift == -2, "Yesterday 0 KeepStd mismatch");

var yNoStd = RealGuitarTranspose.Compute(0, -2, -3, keepStandardTuning: false);
Assert(!yNoStd.VirtualStandardTuning && yNoStd.DetectorTuningDelta == 0 && yNoStd.GuitarMonitorShift == -3, "Yesterday -3 NoStd mismatch");

// ProGuitarNote.ApplyCapoDrop
var lowE = new ProGuitarNote(0, 0, ProGuitarNoteType.Strum, ProGuitarNoteFlags.None, NoteFlags.None, 1.0, 0.5, 480, 240) { AnchorFret = 3 };
var aStr = new ProGuitarNote(1, 4, ProGuitarNoteType.Strum, ProGuitarNoteFlags.None, NoteFlags.None, 1.0, 0.5, 480, 240) { SlideToFret = 6, AnchorFret = 3 };
lowE.AddChildNote(aStr);
lowE.ApplyCapoDrop(2);
Assert(lowE.Fret == 0 && lowE.AnchorFret == 1 && aStr.Fret == 2 && aStr.SlideToFret == 4 && aStr.AnchorFret == 1, "ApplyCapoDrop mismatch");

// AudioHelpers.IsPitchedStem
Assert(AudioHelpers.IsPitchedStem(SongStem.Song) && AudioHelpers.IsPitchedStem(SongStem.Guitar) && AudioHelpers.IsPitchedStem(SongStem.Vocals), "Pitched stems failed");
Assert(!AudioHelpers.IsPitchedStem(SongStem.Drums1) && !AudioHelpers.IsPitchedStem(SongStem.Drums4) && !AudioHelpers.IsPitchedStem(SongStem.Crowd) && !AudioHelpers.IsPitchedStem(SongStem.Sfx), "Unpitched stems failed");

Console.WriteLine("[PASS] All Smart Capo, Virtual Tuning, ApplyCapoDrop, and IsPitchedStem unit assertions passed!");

Console.WriteLine("\n=== 2. End-to-End Validation of All 3 Songs (Real Guitar + Vocal Transpose) ===");
string root = @"G:\My Drive\Rockband\Charted Songs AI";
var expectedDefaults = new Dictionary<string, int>
{
    ["Cover - Wonderwall"] = -4,
    ["Brett Dennen - Ain't No Reason"] = 0,
    ["The Beatles - Yesterday"] = -3,
};
Difficulty[] diffs = { Difficulty.Beginner, Difficulty.Easy, Difficulty.Medium, Difficulty.Hard, Difficulty.Expert };

foreach (var (song, expectedDef) in expectedDefaults)
{
    string dir = Path.Combine(root, song);
    var link = RealGuitarLink.TryLoad(dir) ?? throw new Exception($"Null link: {song}");
    Assert(link.DefaultTranspose == expectedDef, $"{song}: expected DefaultTranspose={expectedDef}, got {link.DefaultTranspose}");

    var chart = SongChart.FromFile(ParseSettings.Default_Midi, Path.Combine(dir, "notes.mid"));
    Assert(RealGuitarLinker.Apply(chart, link), $"{song}: RealGuitarLinker.Apply returned false");

    // Capture original vocal pitch min/max
    float origMin = float.MaxValue, origMax = float.MinValue;
    int vocCount = 0;
    foreach (var part in chart.Vocals.Parts)
    {
        foreach (var phrase in part.NotePhrases)
        {
            foreach (var n in phrase.PhraseParentNote.ChildNotes)
            {
                Assert(!n.IsPercussion, $"{song}: percussion note found!");
                if (!n.IsNonPitched)
                {
                    origMin = Math.Min(origMin, n.Pitch);
                    origMax = Math.Max(origMax, n.Pitch);
                    vocCount++;
                }
            }
        }
    }

    // Apply runtime vocal transpose at DefaultTranspose
    chart.ApplyVocalTranspose(expectedDef);
    float trMin = float.MaxValue, trMax = float.MinValue;
    foreach (var part in chart.Vocals.Parts)
    {
        foreach (var phrase in part.NotePhrases)
        {
            foreach (var n in phrase.PhraseParentNote.ChildNotes)
            {
                if (!n.IsNonPitched)
                {
                    Assert(n.Pitch >= 36f && n.Pitch <= 84f, $"{song}: transposed pitch out of range: {n.Pitch}");
                    trMin = Math.Min(trMin, n.Pitch);
                    trMax = Math.Max(trMax, n.Pitch);
                }
            }
        }
    }
    Assert(Math.Abs((trMin - origMin) - expectedDef) < 0.01f, $"{song}: vocal transpose delta mismatch (origMin={origMin}, trMin={trMin}, exp={expectedDef})");

    Console.WriteLine($"[PASS] {song} | defaultTranspose={link.DefaultTranspose:+0;-0;0} | Vocals({vocCount}): {origMin:0}..{origMax:0} -> {trMin:0}..{trMax:0}");

    var arrs = RealGuitarArrangementFile.Load(link.SourcePath);
    foreach (var a in arrs)
    {
        var inst = a.Type == RealGuitarArrangementType.Rhythm ? Instrument.ProGuitar_17Fret : Instrument.ProGuitar_22Fret;
        var track = chart.GetProGuitarTrack(inst);
        var plan = RealGuitarTranspose.ComputeForArrangement(a, expectedDef, keepStandardTuning: true);

        var parts = new string[diffs.Length];
        int prevCount = -1;
        for (int i = 0; i < diffs.Length; i++)
        {
            var d = track.GetDifficulty(diffs[i]).Clone();
            if (plan.CapoDrop > 0)
            {
                foreach (var ch in d.Notes) ch.ApplyCapoDrop(plan.CapoDrop);
            }
            int chords = 0;
            foreach (var n in d.Notes)
            {
                foreach (var sub in n.AllNotes)
                {
                    Assert(sub.Fret >= 0 && sub.Fret <= 22, $"{song} {a.Name}: invalid fret {sub.Fret} after CapoDrop");
                }
                if (n.ChildNotes.Count > 0) chords++;
            }
            Assert(d.Notes.Count >= prevCount && d.Notes.Count > 0, $"{song} {a.Name}: non-monotonic difficulty count");
            prevCount = d.Notes.Count;
            parts[i] = $"{diffs[i].ToString()[..3]}={d.Notes.Count}({chords}ch)";
        }
        Console.WriteLine($"    {a.Name,-6} origCapo={a.Capo} tun0={a.TuningOffsets[0],+2} | Plan: {plan.FormatHint(),-20} (effCapo={plan.EffectiveCapo}, mon={plan.GuitarMonitorShift:+0;-0;0}) | {string.Join("  ", parts)}");
    }
}

Console.WriteLine("\nALL YARG.CORE RUNTIME TRANSPOSE & SONG VALIDATION CHECKS PASSED!");
