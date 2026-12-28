using System;
using System.IO;
using System.Runtime.InteropServices;

string pluginsDir = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
    ? args[0]
    : (Directory.Exists(@"C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom-Staging\YARG_Data\Plugins\x86_64")
        ? @"C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom-Staging\YARG_Data\Plugins\x86_64"
        : @"C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom\YARG_Data\Plugins\x86_64");
string bassPath = Path.Combine(pluginsDir, "bass.dll");
string yargAudioPath = Path.Combine(pluginsDir, "yarg_audio.dll");

if (!File.Exists(bassPath)) throw new FileNotFoundException(bassPath);
if (!File.Exists(yargAudioPath)) throw new FileNotFoundException(yargAudioPath);

// Ensure DLL search path finds pluginsDir for bass.dll
SetDllDirectory(pluginsDir);

IntPtr hBass = NativeLibrary.Load(bassPath);
IntPtr hYarg = NativeLibrary.Load(yargAudioPath);

var bassInit = Marshal.GetDelegateForFunctionPointer<BassInitDelegate>(NativeLibrary.GetExport(hBass, "BASS_Init"));
var bassFree = Marshal.GetDelegateForFunctionPointer<BassFreeDelegate>(NativeLibrary.GetExport(hBass, "BASS_Free"));
var bassCreateStream = Marshal.GetDelegateForFunctionPointer<BassCreateStreamDelegate>(NativeLibrary.GetExport(hBass, "BASS_StreamCreate"));
var bassStreamFree = Marshal.GetDelegateForFunctionPointer<BassStreamFreeDelegate>(NativeLibrary.GetExport(hBass, "BASS_StreamFree"));
var bassStreamPutData = Marshal.GetDelegateForFunctionPointer<BassStreamPutDataDelegate>(NativeLibrary.GetExport(hBass, "BASS_StreamPutData"));
var bassChannelGetData = Marshal.GetDelegateForFunctionPointer<BassChannelGetDataDelegate>(NativeLibrary.GetExport(hBass, "BASS_ChannelGetData"));

var abiVer = Marshal.GetDelegateForFunctionPointer<GetAbiDelegate>(NativeLibrary.GetExport(hYarg, "yarg_audio_get_abi_version"))();
var dspAttach = Marshal.GetDelegateForFunctionPointer<PitchShiftAttachDelegate>(NativeLibrary.GetExport(hYarg, "yarg_pitch_shift_dsp_attach"));
var dspSetRatio = Marshal.GetDelegateForFunctionPointer<PitchShiftSetRatioDelegate>(NativeLibrary.GetExport(hYarg, "yarg_pitch_shift_dsp_set_ratio"));
var dspGetLatency = Marshal.GetDelegateForFunctionPointer<PitchShiftGetLatencyDelegate>(NativeLibrary.GetExport(hYarg, "yarg_pitch_shift_dsp_get_latency"));
var dspDestroy = Marshal.GetDelegateForFunctionPointer<PitchShiftDestroyDelegate>(NativeLibrary.GetExport(hYarg, "yarg_pitch_shift_dsp_destroy"));

Console.WriteLine($"Loaded built bass.dll + yarg_audio.dll (ABI v{abiVer}) from {pluginsDir}");

// Device 0 = No Sound (decode-only), identical to headless DSP processing!
if (!bassInit(0, 48000, 0, IntPtr.Zero, IntPtr.Zero))
    throw new Exception("BASS_Init(0) failed");

try
{
    const int sr = 48000;
    const uint BASS_SAMPLE_FLOAT = 0x100;
    const uint BASS_STREAM_DECODE = 0x200000;
    IntPtr STREAMPROC_PUSH = new IntPtr(-1);

    foreach (int semitones in new[] { -2, -4, -5, +2 })
    {
        uint stream = bassCreateStream(sr, 1, BASS_SAMPLE_FLOAT | BASS_STREAM_DECODE, STREAMPROC_PUSH, IntPtr.Zero);
        if (stream == 0) throw new Exception("BASS_StreamCreate(Push|Float|Decode) failed");

        int rc = dspAttach(stream, 0, out IntPtr dsp, out int bassErr);
        if (rc != 0 || dsp == IntPtr.Zero)
            throw new Exception($"yarg_pitch_shift_dsp_attach failed: rc={rc}, bassErr={bassErr}");

        if (dspGetLatency(dsp, out uint latFrames) != 0)
            throw new Exception("yarg_pitch_shift_dsp_get_latency failed");

        float ratio = MathF.Pow(2f, semitones / 12f);
        if (dspSetRatio(dsp, ratio) != 0)
            throw new Exception("yarg_pitch_shift_dsp_set_ratio failed");

        // Feed 1.0 second of 440.0 Hz sine wave in 240-sample (5 ms) real-time blocks!
        const int blockFrames = 240;
        const int totalBlocks = 200; // 1.0s
        float[] inBuf = new float[blockFrames];
        float[] outBuf = new float[blockFrames];
        float[] steadyOut = new float[blockFrames * 120]; // last 0.6s after settling
        int steadyPos = 0;
        int phaseIdx = 0;

        for (int b = 0; b < totalBlocks; b++)
        {
            for (int i = 0; i < blockFrames; i++)
            {
                inBuf[i] = 0.5f * MathF.Sin(2f * MathF.PI * 440.0f * (phaseIdx++) / sr);
            }
            int byteLen = blockFrames * sizeof(float);
            int put = bassStreamPutData(stream, inBuf, byteLen);
            if (put < 0) throw new Exception($"BASS_StreamPutData failed: {put}");
            int got = bassChannelGetData(stream, outBuf, (uint)byteLen);
            if (got != byteLen) throw new Exception($"BASS_ChannelGetData returned {got} != {byteLen}");
            if (b >= 80)
            {
                Array.Copy(outBuf, 0, steadyOut, steadyPos, blockFrames);
                steadyPos += blockFrames;
            }
        }

        // Estimate dominant frequency via rising zero-crossings on steady-state output
        int crossings = 0;
        int firstCross = -1, lastCross = -1;
        for (int i = 1; i < steadyPos; i++)
        {
            if (steadyOut[i - 1] <= 0f && steadyOut[i] > 0f)
            {
                if (firstCross < 0) firstCross = i;
                lastCross = i;
                crossings++;
            }
        }
        double measuredHz = (crossings - 1) * (double)sr / (lastCross - firstCross);
        double expectedHz = 440.0 * Math.Pow(2.0, semitones / 12.0);
        double centsErr = 1200.0 * Math.Log2(measuredHz / expectedHz);
        Console.WriteLine($"[DSP PASS] {semitones:+0;-0} st (ratio {ratio:0.0000}) | latency={latFrames} fr ({latFrames * 1000.0 / sr:0.1} ms) | 440.0 Hz -> {measuredHz:0.1} Hz (expected {expectedHz:0.1} Hz, err {centsErr:+0.0;-0.0} cents)");

        if (Math.Abs(centsErr) > 15.0)
            throw new Exception($"Pitch shift error too large: {centsErr:0.1} cents");

        dspDestroy(dsp);
        bassStreamFree(stream);
    }

    Console.WriteLine("ALL NATIVE BassPitchShiftDsp RUNTIME VERIFICATIONS PASSED!");
}
finally
{
    bassFree();
}

[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
static extern bool SetDllDirectory(string lpPathName);

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate bool BassInitDelegate(int device, int freq, uint flags, IntPtr win, IntPtr clsid);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate bool BassFreeDelegate();
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate uint BassCreateStreamDelegate(int freq, int chans, uint flags, IntPtr proc, IntPtr user);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate bool BassStreamFreeDelegate(uint handle);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate int BassStreamPutDataDelegate(uint handle, [In] float[] buffer, int length);
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate int BassChannelGetDataDelegate(uint handle, [Out] float[] buffer, uint length);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate uint GetAbiDelegate();
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate int PitchShiftAttachDelegate(uint channel, int priority, out IntPtr dsp, out int bassError);
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate int PitchShiftSetRatioDelegate(IntPtr dsp, float ratio);
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate int PitchShiftGetLatencyDelegate(IntPtr dsp, out uint frames);
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
delegate void PitchShiftDestroyDelegate(IntPtr dsp);
