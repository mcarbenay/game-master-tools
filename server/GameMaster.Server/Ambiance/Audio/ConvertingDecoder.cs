using SoundFlow.Enums;
using SoundFlow.Interfaces;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>
/// Gives a decoder's sound at the sample rate and in the stereo layout of the mix.
/// SoundFlow plays FFmpeg's output as it comes: without this, a 44.1 kHz file runs too fast.
/// </summary>
public sealed class ConvertingDecoder : ISoundDecoder
{
    private const int OutputChannels = 2;
    private const int BlockFrames = 2048;

    private readonly Func<ISoundDecoder> _open;
    private ISoundDecoder _source;
    private readonly double _step; // Source frames read per frame produced.
    private readonly float[] _raw;
    private readonly float[] _block = new float[BlockFrames * OutputChannels];

    // Four neighbouring frames, for a cubic interpolation between the second and the third.
    private readonly float[] _window = new float[4 * OutputChannels];
    private int _blockFrames;
    private int _blockPosition;
    private int _framesAfterEnd;
    private double _fraction;
    private bool _primed;

    /// <param name="open">Opens the sound at its start. Called again each time it loops.</param>
    public ConvertingDecoder(Func<ISoundDecoder> open, AudioFormat output)
    {
        if (output.Channels != OutputChannels)
            throw new NotSupportedException("The mix is stereo.");
        _open = open;
        ISoundDecoder source = _source = open();
        _raw = new float[BlockFrames * source.Channels];
        SampleRate = output.SampleRate;
        _step = (double)source.SampleRate / output.SampleRate;
        Length = (int)Math.Min(int.MaxValue - 1, source.Length / source.Channels / _step) * OutputChannels;
    }

    public event EventHandler<EventArgs>? EndOfStreamReached;

    public bool IsDisposed => _source.IsDisposed;
    public int Length { get; }
    public SampleFormat SampleFormat => SampleFormat.F32;
    public int Channels => OutputChannels;
    public int SampleRate { get; }

    public int Decode(Span<float> samples)
    {
        if (!_primed)
            Prime();

        int written = 0;
        while (written + OutputChannels <= samples.Length)
        {
            while (_fraction >= 1)
            {
                Advance();
                _fraction--;
            }
            // The second frame of the window is the current one. Past the end, it is padding.
            if (_framesAfterEnd >= 3)
                break;
            for (int channel = 0; channel < OutputChannels; channel++)
                samples[written++] = Interpolate(channel, (float)_fraction);
            _fraction += _step;
        }

        if (written == 0)
            EndOfStreamReached?.Invoke(this, EventArgs.Empty);
        return written;
    }

    public bool Seek(int offset)
    {
        int frame = (int)(offset / OutputChannels * _step);
        if (frame == 0)
        {
            // FFmpeg's seek drops the first packet, about 50 ms, which would be heard in a loop.
            ISoundDecoder previous = _source;
            _source = _open();
            previous.Dispose();
        }
        else if (!_source.Seek(frame * _source.Channels))
        {
            return false;
        }
        _primed = false;
        return true;
    }

    public void Dispose() => _source.Dispose();

    private void Prime()
    {
        _blockFrames = _blockPosition = _framesAfterEnd = 0;
        _fraction = 0;
        Array.Clear(_window);
        for (int i = 0; i < 3; i++)
            Advance();
        _primed = true;
    }

    private void Advance()
    {
        _window.AsSpan(OutputChannels).CopyTo(_window);
        Span<float> newest = _window.AsSpan(3 * OutputChannels);
        if (_blockPosition >= _blockFrames && !ReadBlock())
        {
            newest.Clear();
            _framesAfterEnd++;
            return;
        }
        _block.AsSpan(_blockPosition++ * OutputChannels, OutputChannels).CopyTo(newest);
    }

    private bool ReadBlock()
    {
        int channels = _source.Channels;
        _blockPosition = 0;
        _blockFrames = _source.Decode(_raw) / channels;
        for (int i = 0; i < _blockFrames; i++)
            (_block[i * 2], _block[i * 2 + 1]) = ToStereo(_raw.AsSpan(i * channels, channels));
        return _blockFrames > 0;
    }

    private static (float Left, float Right) ToStereo(ReadOnlySpan<float> frame)
    {
        if (frame.Length == 1)
            return (frame[0], frame[0]);
        // Centre in both sides. The remaining channels of a surround file are left out.
        float centre = frame.Length >= 3 ? frame[2] * 0.7f : 0f;
        return (frame[0] + centre, frame[1] + centre);
    }

    private float Interpolate(int channel, float t)
    {
        float before = _window[channel];
        float from = _window[OutputChannels + channel];
        float to = _window[2 * OutputChannels + channel];
        float after = _window[3 * OutputChannels + channel];
        float a = 0.5f * (3 * (from - to) + after - before);
        float b = before - 2.5f * from + 2 * to - 0.5f * after;
        float c = 0.5f * (to - before);
        return ((a * t + b) * t + c) * t + from;
    }
}
