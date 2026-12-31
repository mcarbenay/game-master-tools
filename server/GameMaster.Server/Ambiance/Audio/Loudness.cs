namespace GameMaster.Server.Ambiance.Audio;

public static class Loudness
{
    /// <summary>Slider position (0 to 1) to gain. The square matches how we hear loudness.</summary>
    public static float ToGain(float slider)
    {
        float value = float.IsFinite(slider) ? Math.Clamp(slider, 0f, 1f) : 0f;
        return value * value;
    }
}
