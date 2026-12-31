using System.Text;

namespace EssaiAudio;

/// <summary>
/// Sons de synthèse, pour que l'essai marche sans aucun fichier audio.
/// </summary>
internal static class TestSounds
{
    private const int SampleRate = 48000;

    /// <summary>Accord tenu. Les fréquences entières rendent la boucle de 6 s parfaitement raccordée.</summary>
    public static byte[] Chord(params int[] frequencies) => Wav(6, t =>
        frequencies.Sum(f => Math.Sin(2 * Math.PI * f * t)) / frequencies.Length * 0.5);

    /// <summary>Cloche : une note qui s'éteint.</summary>
    public static byte[] Bell() => Wav(2.5, t =>
        (Math.Sin(2 * Math.PI * 880 * t) + 0.5 * Math.Sin(2 * Math.PI * 2217 * t)) * Math.Exp(-2.5 * t) * 0.4);

    /// <summary>Tonnerre : un bruit grave qui s'éteint.</summary>
    public static byte[] Thunder()
    {
        Random random = new(42);
        double low = 0;
        return Wav(3, t =>
        {
            low += 0.03 * (random.NextDouble() * 2 - 1 - low);
            return low * 5 * Math.Min(1, t * 40) * Math.Exp(-1.2 * t);
        });
    }

    private static byte[] Wav(double seconds, Func<double, double> sampleAt)
    {
        int count = (int)(seconds * SampleRate);
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + count * 4);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(count * 4);
        for (int i = 0; i < count; i++)
        {
            short value = (short)(Math.Clamp(sampleAt((double)i / SampleRate), -1, 1) * short.MaxValue);
            writer.Write(value);
            writer.Write(value);
        }
        writer.Flush();
        return stream.ToArray();
    }
}
