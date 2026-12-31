using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Remote;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class AudioMathTests
{
    [Fact]
    public void Gain_glides_without_steps_and_lands_on_target()
    {
        GainModifier gain = new(1000, 0f);
        float[] buffer = [.. Enumerable.Repeat(1f, 400)];

        gain.GlideTo(0.5f, TimeSpan.FromMilliseconds(100));
        gain.Process(buffer, 2);

        Assert.Equal(0.25f, buffer[98], 2);
        Assert.Equal(buffer[98], buffer[99]);
        Assert.Equal(0.5f, buffer[399], 4);
        Assert.All(buffer.Zip(buffer.Skip(1)), p => Assert.InRange(p.Second - p.First, 0f, 0.006f));
    }

    [Theory]
    [InlineData(0.5f, 0.5f)]
    [InlineData(-0.8f, -0.8f)]
    public void Limiter_leaves_normal_levels_alone(float input, float expected) =>
        Assert.Equal(expected, SoftLimiter.Limit(input));

    [Fact]
    public void Limiter_never_exceeds_full_scale()
    {
        Assert.InRange(SoftLimiter.Limit(6f), 0.95f, 1f);
        Assert.InRange(SoftLimiter.Limit(-6f), -1f, -0.95f);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("http://pi.local:5080", true)]
    [InlineData("http://pi.local", false)]
    [InlineData("https://site-malveillant.example", false)]
    [InlineData("null", false)]
    public void Only_our_own_pages_may_send_commands(string? origin, bool allowed)
    {
        DefaultHttpContext context = new();
        context.Request.Host = new HostString("pi.local:5080");
        if (origin is not null)
            context.Request.Headers.Origin = origin;

        Assert.Equal(allowed, SameOrigin.IsAllowed(context.Request));
    }
}
