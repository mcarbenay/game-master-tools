using GameMaster.Server.Ambiance.Audio;
using SoundFlow.Enums;
using SoundFlow.Interfaces;
using SoundFlow.Structs;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class DecodingTests
{
    [Theory]
    [InlineData(44100, 1)]
    [InlineData(44100, 2)]
    [InlineData(48000, 2)]
    [InlineData(22050, 1)]
    [InlineData(96000, 6)]
    public void A_sound_keeps_its_pitch_and_length(int sampleRate, int channels)
    {
        using ConvertingDecoder decoder = new(() => new Tone(sampleRate, channels, 440), AudioFormat.DvdHq);

        float[] sound = ReadAll(decoder);

        Assert.InRange(sound.Length, 95_996, 96_004);
        Assert.InRange(decoder.Length, 95_996, 96_004);
        Assert.InRange(CountRisingEdges(sound), 439, 441);
    }

    [Fact]
    public void Going_back_to_the_start_gives_the_same_sound()
    {
        using ConvertingDecoder decoder = new(() => new Tone(44100, 1, 440), AudioFormat.DvdHq);
        float[] first = ReadAll(decoder);

        Assert.True(decoder.Seek(0));

        Assert.Equal(first, ReadAll(decoder));
    }

    private static float[] ReadAll(ISoundDecoder decoder)
    {
        List<float> all = [];
        float[] buffer = new float[1000];
        for (int read; (read = decoder.Decode(buffer)) > 0;)
            all.AddRange(buffer[..read]);
        return [.. all];
    }

    private static int CountRisingEdges(float[] stereo)
    {
        int count = 0;
        for (int i = 2; i < stereo.Length; i += 2)
        {
            if (stereo[i - 2] < 0 && stereo[i] >= 0)
                count++;
        }
        return count;
    }

    /// <summary>One second of a sine wave.</summary>
    private sealed class Tone(int sampleRate, int channels, double frequency) : ISoundDecoder
    {
        private int _frame;

        public event EventHandler<EventArgs>? EndOfStreamReached;

        public bool IsDisposed => false;
        public int Length => sampleRate * channels;
        public SampleFormat SampleFormat => SampleFormat.F32;
        public int Channels => channels;
        public int SampleRate => sampleRate;

        public int Decode(Span<float> samples)
        {
            int frames = Math.Min(samples.Length / channels, sampleRate - _frame);
            for (int i = 0; i < frames; i++, _frame++)
                samples.Slice(i * channels, channels).Fill((float)Math.Sin(2 * Math.PI * frequency * _frame / sampleRate) * 0.5f);
            if (frames == 0)
                EndOfStreamReached?.Invoke(this, EventArgs.Empty);
            return frames * channels;
        }

        public bool Seek(int offset)
        {
            _frame = offset / channels;
            return true;
        }

        public void Dispose()
        {
        }
    }
}
