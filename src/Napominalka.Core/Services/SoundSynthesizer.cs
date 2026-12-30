using Napominalka.Core.Models;

namespace Napominalka.Core.Services;

public static class SoundSynthesizer
{
    private const int SampleRate = 44100;

    public static string EnsureBuiltInSounds(string soundsDirectory)
    {
        if (!Directory.Exists(soundsDirectory))
            Directory.CreateDirectory(soundsDirectory);

        EnsureWaveFile(Path.Combine(soundsDirectory, "Chime.wav"), GenerateChime());
        EnsureWaveFile(Path.Combine(soundsDirectory, "Bell.wav"), GenerateBell());
        EnsureWaveFile(Path.Combine(soundsDirectory, "SoftPulse.wav"), GenerateSoftPulse());
        EnsureWaveFile(Path.Combine(soundsDirectory, "DigitalAlarm.wav"), GenerateDigitalAlarm());

        return soundsDirectory;
    }

    public static string? GetSoundFilePath(string soundsDirectory, BuiltInSound sound, string? customPath = null)
    {
        return sound switch
        {
            BuiltInSound.Chime => Path.Combine(soundsDirectory, "Chime.wav"),
            BuiltInSound.Bell => Path.Combine(soundsDirectory, "Bell.wav"),
            BuiltInSound.SoftPulse => Path.Combine(soundsDirectory, "SoftPulse.wav"),
            BuiltInSound.DigitalAlarm => Path.Combine(soundsDirectory, "DigitalAlarm.wav"),
            BuiltInSound.CustomFile => string.IsNullOrWhiteSpace(customPath) ? null : customPath,
            BuiltInSound.None => null,
            _ => null
        };
    }

    private static void EnsureWaveFile(string path, short[] samples)
    {
        if (File.Exists(path) && new FileInfo(path).Length > 44)
            return;

        WriteWaveFile(path, samples);
    }

    private static void WriteWaveFile(string path, short[] samples)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        using var bw = new BinaryWriter(fs);

        int byteRate = SampleRate * 2;
        int dataSize = samples.Length * 2;

        // RIFF header
        bw.Write("RIFF"u8);
        bw.Write(36 + dataSize);
        bw.Write("WAVE"u8);

        // fmt chunk
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // mono
        bw.Write(SampleRate);
        bw.Write(byteRate);
        bw.Write((short)2); // block align
        bw.Write((short)16); // bits per sample

        // data chunk
        bw.Write("data"u8);
        bw.Write(dataSize);
        foreach (short s in samples)
        {
            bw.Write(s);
        }
    }

    private static short[] GenerateChime()
    {
        // Warm ascending triad C5 -> E5 -> G5
        int totalSamples = (int)(SampleRate * 1.15);
        var buf = new double[totalSamples];
        AddTone(buf, 523.25, 0.00, 0.70, 0.42, 4.2);
        AddTone(buf, 1046.5, 0.00, 0.45, 0.14, 6.0);
        AddTone(buf, 659.25, 0.14, 0.75, 0.38, 4.0);
        AddTone(buf, 783.99, 0.28, 0.85, 0.40, 3.6);
        return ToPcm16(buf);
    }

    private static short[] GenerateBell()
    {
        // Clear harmonic bell resonance
        int totalSamples = (int)(SampleRate * 1.25);
        var buf = new double[totalSamples];
        AddTone(buf, 880.0, 0.00, 1.20, 0.42, 3.2);
        AddTone(buf, 1760.0, 0.00, 0.85, 0.18, 4.8);
        AddTone(buf, 2637.0, 0.00, 0.55, 0.10, 6.5);
        AddTone(buf, 880.0, 0.42, 0.80, 0.30, 3.8);
        return ToPcm16(buf);
    }

    private static short[] GenerateSoftPulse()
    {
        // Gentle two-note calm notification
        int totalSamples = (int)(SampleRate * 0.90);
        var buf = new double[totalSamples];
        AddSoftTone(buf, 440.0, 0.00, 0.34, 0.38);
        AddSoftTone(buf, 554.37, 0.26, 0.52, 0.36);
        return ToPcm16(buf);
    }

    private static short[] GenerateDigitalAlarm()
    {
        // Crisp 3-beep reminder pulse
        int totalSamples = (int)(SampleRate * 0.95);
        var buf = new double[totalSamples];
        for (int i = 0; i < 3; i++)
        {
            double start = i * 0.28;
            AddTone(buf, 987.77, start, 0.14, 0.35, 1.5);
            AddTone(buf, 1318.5, start + 0.07, 0.10, 0.22, 2.0);
        }
        return ToPcm16(buf);
    }

    private static void AddTone(double[] buf, double freq, double startSec, double durationSec, double amplitude, double decay)
    {
        int start = (int)(startSec * SampleRate);
        int length = (int)(durationSec * SampleRate);
        int end = Math.Min(buf.Length, start + length);
        int attackSamples = Math.Max(1, (int)(0.008 * SampleRate));

        for (int i = start; i < end; i++)
        {
            int rel = i - start;
            double t = (double)rel / SampleRate;
            double env = rel < attackSamples
                ? (double)rel / attackSamples
                : Math.Exp(-decay * t);
            buf[i] += Math.Sin(2.0 * Math.PI * freq * t) * amplitude * env;
        }
    }

    private static void AddSoftTone(double[] buf, double freq, double startSec, double durationSec, double amplitude)
    {
        int start = (int)(startSec * SampleRate);
        int length = (int)(durationSec * SampleRate);
        int end = Math.Min(buf.Length, start + length);

        for (int i = start; i < end; i++)
        {
            int rel = i - start;
            double phase = (double)rel / Math.Max(1, length);
            double env = Math.Sin(Math.PI * phase);
            double t = (double)rel / SampleRate;
            buf[i] += Math.Sin(2.0 * Math.PI * freq * t) * amplitude * env;
        }
    }

    private static short[] ToPcm16(double[] buf)
    {
        var pcm = new short[buf.Length];
        for (int i = 0; i < buf.Length; i++)
        {
            double clamped = Math.Clamp(buf[i], -0.98, 0.98);
            pcm[i] = (short)(clamped * short.MaxValue);
        }
        return pcm;
    }
}
