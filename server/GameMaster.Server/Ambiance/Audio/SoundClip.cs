using System.Buffers.Binary;
using System.Text;
using SoundFlow.Abstracts;
using SoundFlow.Providers;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>Turns a recording of a phone into a short WAV file, which plays at once everywhere.</summary>
public static class SoundClip
{
    private const float Peak = 0.9f;

    /// <summary>Beyond, the noise of the room would be all one hears.</summary>
    private const float MaxGain = 8f;

    private const int HeaderLength = 44;

    /// <summary>The first seconds of a sound. A cut one fades out.</summary>
    /// <exception cref="InvalidDataException">There is no sound in the file.</exception>
    public static (byte[] Wav, float Seconds) Read(AudioEngine engine, AudioFormat format, string file, int maxSeconds)
    {
        using FileStream stream = File.OpenRead(file);
        using StreamDataProvider source = new(engine, format, stream);
        float[] mixed = new float[maxSeconds * format.SampleRate];
        float[] buffer = new float[4096 * format.Channels];
        int length = 0;
        bool cut = false;
        for (int read; !cut && (read = source.ReadBytes(buffer)) > 0;)
        {
            for (int i = 0; i + format.Channels <= read; i += format.Channels)
            {
                if (length == mixed.Length)
                {
                    cut = true;
                    break;
                }
                float sum = 0;
                for (int channel = 0; channel < format.Channels; channel++)
                    sum += buffer[i + channel];
                mixed[length++] = sum / format.Channels;
            }
        }
        Span<float> sound = mixed.AsSpan(0, length);
        float peak = 0;
        foreach (float sample in sound)
            peak = Math.Max(peak, Math.Abs(sample));
        if (!(peak > 0))
            throw new InvalidDataException("This file holds no sound.");

        // Nobody records at the same distance, and there is no volume for each sound.
        float gain = Math.Min(MaxGain, Peak / peak);
        int fade = cut ? format.SampleRate / 5 : 0;
        byte[] wav = new byte[HeaderLength + length * 2];
        WriteHeader(wav, length * 2, format.SampleRate);
        for (int i = 0; i < length; i++)
        {
            float level = length - i <= fade ? (float)(length - i) / fade : 1f;
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(HeaderLength + i * 2), (short)(sound[i] * gain * level * short.MaxValue));
        }
        return (wav, (float)length / format.SampleRate);
    }

    /// <summary>One channel, 16 bits.</summary>
    private static void WriteHeader(Span<byte> wav, int dataLength, int sampleRate)
    {
        Encoding.ASCII.GetBytes("RIFF", wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav[4..], HeaderLength - 8 + dataLength);
        Encoding.ASCII.GetBytes("WAVEfmt ", wav[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(wav[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav[22..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav[24..], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav[28..], sampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav[32..], 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav[34..], 16);
        Encoding.ASCII.GetBytes("data", wav[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(wav[40..], dataLength);
    }
}
