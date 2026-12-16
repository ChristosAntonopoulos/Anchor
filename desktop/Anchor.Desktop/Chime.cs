using System.Media;
using System.Reflection;

namespace Anchor.Desktop;

internal static class Chime
{
    public static void Play()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            var name = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("chime.wav", StringComparison.OrdinalIgnoreCase));
            if (name != null)
            {
                using var stream = asm.GetManifestResourceStream(name);
                if (stream != null)
                {
                    using var player = new SoundPlayer(stream);
                    player.Play();
                    return;
                }
            }

            // Fallback: generate a short in-memory beep WAV (no TTS).
            using var ms = new MemoryStream(BuildBeepWav());
            using var fallback = new SoundPlayer(ms);
            fallback.Play();
        }
        catch
        {
            try { SystemSounds.Asterisk.Play(); } catch { /* ignore */ }
        }
    }

    private static byte[] BuildBeepWav()
    {
        const int sampleRate = 22050;
        const double seconds = 0.18;
        const double freq = 880;
        var samples = (int)(sampleRate * seconds);
        var dataSize = samples * 2;
        using var ms = new MemoryStream(44 + dataSize);
        using var bw = new BinaryWriter(ms);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataSize);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);
        for (var i = 0; i < samples; i++)
        {
            var t = (double)i / sampleRate;
            var envelope = Math.Min(1.0, Math.Min(t / 0.02, (seconds - t) / 0.04));
            var sample = (short)(Math.Sin(2 * Math.PI * freq * t) * 20000 * envelope);
            bw.Write(sample);
        }

        return ms.ToArray();
    }
}
