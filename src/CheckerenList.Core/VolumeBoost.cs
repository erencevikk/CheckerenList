namespace CheckerenList.Core;

/// <summary>
/// Copilot volume up to 200%. Above full scale a peak limiter turns the level down at once and lets it
/// recover slowly, so boosted speech gets louder without clipping.
/// </summary>
public sealed class VolumeBoost(double volume, int sampleRate, int channels)
{
    public const double Maximum = 2.0;
    public const float Ceiling = 0.95f;

    private readonly float gain = (float)Math.Clamp(volume, 0, Maximum);
    private readonly float release = 1f - MathF.Exp(-1f / (0.08f * sampleRate)); // 80 ms
    private float reduction = 1f;

    public void ProcessInPlace(Span<float> buffer)
    {
        for (int i = 0; i + channels <= buffer.Length; i += channels)
        {
            var frame = buffer.Slice(i, channels);
            float peak = 0f;
            foreach (float sample in frame) peak = Math.Max(peak, Math.Abs(sample) * gain);
            float needed = peak > Ceiling ? Ceiling / peak : 1f;
            reduction = Math.Min(needed, reduction + (1f - reduction) * release);
            for (int ch = 0; ch < frame.Length; ch++) frame[ch] *= gain * reduction;
        }
    }
}
