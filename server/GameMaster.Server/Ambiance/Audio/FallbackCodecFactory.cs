using SoundFlow.Codecs.FFMpeg;
using SoundFlow.Interfaces;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>FFmpeg for what SoundFlow cannot read by itself (OGG, Opus, M4A…), converted for the mix.</summary>
public sealed class FallbackCodecFactory : ICodecFactory
{
    private readonly FFmpegCodecFactory _ffmpeg = new();

    public string FactoryId => "GameMaster.Fallback";
    public IReadOnlyCollection<string> SupportedFormatIds => _ffmpeg.SupportedFormatIds;

    /// <summary>After SoundFlow's own decoder, which converts WAV, MP3 and FLAC correctly.</summary>
    public int Priority => int.MinValue;

    public ISoundDecoder? CreateDecoder(Stream stream, string formatId, AudioFormat format) =>
        Open(stream, format, () => _ffmpeg.CreateDecoder(stream, formatId, format));

    public ISoundDecoder? TryCreateDecoder(Stream stream, out AudioFormat detectedFormat, AudioFormat? hintFormat = null)
    {
        AudioFormat format = hintFormat ?? AudioFormat.DvdHq;
        detectedFormat = format;
        return Open(stream, format, () => _ffmpeg.TryCreateDecoder(stream, out _, format));
    }

    public ISoundEncoder? CreateEncoder(Stream stream, string formatId, AudioFormat format) => null;

    private static ConvertingDecoder? Open(Stream stream, AudioFormat format, Func<ISoundDecoder?> create)
    {
        try
        {
            return new ConvertingDecoder(
                () =>
                {
                    stream.Position = 0;
                    return create() ?? throw new InvalidDataException("This file is not a sound FFmpeg can read.");
                },
                format);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
