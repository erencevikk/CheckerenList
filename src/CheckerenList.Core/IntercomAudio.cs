namespace CheckerenList.Core;

public enum IntercomEffect
{
    Off = 0,
    Headset = 1,
    Classic = 2
}

/// <summary>
/// Real-time aviation intercom / headset voice processor (band-limited boom-mic EQ, soft mic-pre compression,
/// subtle VOX relay click and filtered intercom carrier floor). Pure float DSP with zero allocations in Process.
/// </summary>
public sealed class IntercomProcessor
{
    private struct Biquad
    {
        private float b0, b1, b2, a1, a2;
        private float z1L, z2L, z1R, z2R;

        public static Biquad HighPass(int sampleRate, float freqHz, float q)
        {
            float fc = Math.Clamp(freqHz, 20f, sampleRate * 0.45f);
            double w0 = 2.0 * Math.PI * fc / sampleRate;
            double cos = Math.Cos(w0), sin = Math.Sin(w0), alpha = sin / (2.0 * q);
            double a0 = 1.0 + alpha;
            return new Biquad
            {
                b0 = (float)((1.0 + cos) * 0.5 / a0),
                b1 = (float)(-(1.0 + cos) / a0),
                b2 = (float)((1.0 + cos) * 0.5 / a0),
                a1 = (float)(-2.0 * cos / a0),
                a2 = (float)((1.0 - alpha) / a0)
            };
        }

        public static Biquad LowPass(int sampleRate, float freqHz, float q)
        {
            float fc = Math.Clamp(freqHz, 80f, sampleRate * 0.45f);
            double w0 = 2.0 * Math.PI * fc / sampleRate;
            double cos = Math.Cos(w0), sin = Math.Sin(w0), alpha = sin / (2.0 * q);
            double a0 = 1.0 + alpha;
            return new Biquad
            {
                b0 = (float)((1.0 - cos) * 0.5 / a0),
                b1 = (float)((1.0 - cos) / a0),
                b2 = (float)((1.0 - cos) * 0.5 / a0),
                a1 = (float)(-2.0 * cos / a0),
                a2 = (float)((1.0 - alpha) / a0)
            };
        }

        public static Biquad Peaking(int sampleRate, float freqHz, float q, float gainDb)
        {
            float fc = Math.Clamp(freqHz, 80f, sampleRate * 0.45f);
            double a = Math.Pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * fc / sampleRate;
            double cos = Math.Cos(w0), sin = Math.Sin(w0), alpha = sin / (2.0 * q);
            double a0 = 1.0 + alpha / a;
            return new Biquad
            {
                b0 = (float)((1.0 + alpha * a) / a0),
                b1 = (float)(-2.0 * cos / a0),
                b2 = (float)((1.0 - alpha * a) / a0),
                a1 = (float)(-2.0 * cos / a0),
                a2 = (float)((1.0 - alpha / a) / a0)
            };
        }

        public float Step(float x, int channel)
        {
            if (channel == 0)
            {
                float y = b0 * x + z1L;
                z1L = b1 * x - a1 * y + z2L;
                z2L = b2 * x - a2 * y;
                return y;
            }
            else
            {
                float y = b0 * x + z1R;
                z1R = b1 * x - a1 * y + z2R;
                z2R = b2 * x - a2 * y;
                return y;
            }
        }
    }

    private readonly IntercomEffect effect;
    private readonly int sampleRate;
    private readonly int channels;
    private readonly int openClickFrames;
    private readonly int tailFrames;
    private readonly float carrierGain;
    private readonly float openClickGain;
    private readonly float closeClickGain;
    private readonly float drive;
    private readonly float normDrive;
    private readonly float makeup;

    private Biquad hp1, hp2, peak, lp1, lp2;
    private long frameIndex;
    private int tailEmitted;
    private bool sourceEnded;
    private uint rng = 0x9E3779B9u;

    public IntercomEffect Effect => effect;
    public int TailFrames => tailFrames;

    public IntercomProcessor(IntercomEffect effect, int sampleRate, int channels)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (channels <= 0) throw new ArgumentOutOfRangeException(nameof(channels));
        this.effect = effect;
        this.sampleRate = sampleRate;
        this.channels = channels;

        if (effect == IntercomEffect.Headset)
        {
            hp1 = Biquad.HighPass(sampleRate, 270f, 0.707f);
            hp2 = Biquad.HighPass(sampleRate, 180f, 0.65f);
            peak = Biquad.Peaking(sampleRate, 2150f, 1.15f, 4.2f);
            lp1 = Biquad.LowPass(sampleRate, 3850f, 0.78f);
            lp2 = Biquad.LowPass(sampleRate, 4200f, 0.65f);
            openClickFrames = Math.Max(1, sampleRate * 5 / 1000);   // 5 ms subtle VOX open
            tailFrames = Math.Max(1, sampleRate * 10 / 1000);       // 10 ms subtle VOX close
            carrierGain = 0.0020f;
            openClickGain = 0.026f;
            closeClickGain = 0.022f;
            drive = 1.45f;
            makeup = 1.08f;
        }
        else if (effect == IntercomEffect.Classic)
        {
            hp1 = Biquad.HighPass(sampleRate, 360f, 0.75f);
            hp2 = Biquad.HighPass(sampleRate, 340f, 0.75f);
            peak = Biquad.Peaking(sampleRate, 1900f, 1.35f, 6.0f);
            lp1 = Biquad.LowPass(sampleRate, 2850f, 0.80f);
            lp2 = Biquad.LowPass(sampleRate, 3050f, 0.75f);
            openClickFrames = Math.Max(1, sampleRate * 7 / 1000);   // 7 ms PTT/VOX open
            tailFrames = Math.Max(1, sampleRate * 18 / 1000);       // 18 ms squelch tail
            carrierGain = 0.0048f;
            openClickGain = 0.052f;
            closeClickGain = 0.045f;
            drive = 2.15f;
            makeup = 1.16f;
        }
        else
        {
            drive = 1f;
            makeup = 1f;
        }
        normDrive = MathF.Tanh(drive);
    }

    private float NextNoise()
    {
        // Xorshift32: fast, deterministic, zero-allocation.
        uint x = rng;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        rng = x;
        return (x / (float)uint.MaxValue) * 2f - 1f;
    }

    /// <summary>Processes <paramref name="samplesRead"/> float samples in-place.</summary>
    public void ProcessInPlace(Span<float> buffer, int samplesRead)
    {
        if (effect == IntercomEffect.Off || samplesRead <= 0) return;
        int frames = samplesRead / channels;
        for (int f = 0; f < frames; f++)
        {
            float noise = NextNoise();
            float transient = 0f;
            if (frameIndex < openClickFrames)
            {
                float t = 1f - (float)frameIndex / openClickFrames;
                float ping = MathF.Sin(2f * MathF.PI * 1550f * frameIndex / sampleRate);
                transient = openClickGain * t * t * (0.55f * ping + 0.45f * noise);
            }
            float bed = noise * carrierGain + transient;

            int baseIdx = f * channels;
            for (int ch = 0; ch < channels; ch++)
            {
                float x = buffer[baseIdx + ch] + bed;
                int slot = ch == 0 ? 0 : 1;
                float y = hp1.Step(x, slot);
                y = hp2.Step(y, slot);
                y = peak.Step(y, slot);
                y = lp1.Step(y, slot);
                y = lp2.Step(y, slot);
                y = MathF.Tanh(y * drive) / normDrive * makeup;
                if (!float.IsFinite(y)) y = 0f;
                buffer[baseIdx + ch] = Math.Clamp(y, -0.98f, 0.98f);
            }
            frameIndex++;
        }
    }

    /// <summary>Appends the brief VOX/squelch close tail after the source stream finishes.</summary>
    public int ReadTail(Span<float> buffer)
    {
        if (effect == IntercomEffect.Off) return 0;
        sourceEnded = true;
        if (tailEmitted >= tailFrames) return 0;
        int maxFrames = buffer.Length / channels;
        int toEmit = Math.Min(maxFrames, tailFrames - tailEmitted);
        for (int f = 0; f < toEmit; f++)
        {
            int pos = tailEmitted + f;
            float progress = (float)pos / tailFrames;
            float noise = NextNoise();
            // Brief squelch carrier followed by a damped relay drop at the end of the tail.
            float burst = progress < 0.65f ? noise * carrierGain * 1.8f : 0f;
            float dropEnv = progress >= 0.45f ? (1f - (progress - 0.45f) / 0.55f) : 0f;
            float ping = MathF.Sin(2f * MathF.PI * 1250f * pos / sampleRate);
            float click = closeClickGain * dropEnv * dropEnv * (0.5f * ping + 0.5f * noise);
            float x = burst + click;

            int baseIdx = f * channels;
            for (int ch = 0; ch < channels; ch++)
            {
                int slot = ch == 0 ? 0 : 1;
                float y = hp1.Step(x, slot);
                y = hp2.Step(y, slot);
                y = peak.Step(y, slot);
                y = lp1.Step(y, slot);
                y = lp2.Step(y, slot);
                y = MathF.Tanh(y * drive) / normDrive * makeup;
                if (!float.IsFinite(y)) y = 0f;
                buffer[baseIdx + ch] = Math.Clamp(y, -0.98f, 0.98f);
            }
            frameIndex++;
        }
        tailEmitted += toEmit;
        return toEmit * channels;
    }

    public bool TailFinished => effect == IntercomEffect.Off || (sourceEnded && tailEmitted >= tailFrames);
}
