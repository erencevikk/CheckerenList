using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CheckerenList.Core;
using NAudio.Wave;

namespace CheckerenList.App;

/// <summary>
/// Manages named custom voice packs under AppPaths.VoiceProfiles (leaving the bundled Eren Çevik recordings untouched),
/// ZIP pack import/export, studio silence-trimming/leveling DSP, and the in-app microphone recording dialog.
/// </summary>
public static class VoiceProfileManager
{
    public const string BuiltInId = "";
    private const int ProfileNameLimit = 48;
    private const long MaxClipBytes = 25_000_000;
    private const long MaxPackBytes = 100_000_000;

    public static string SanitizeName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw.Trim())
        {
            if (invalid.Contains(ch) || char.IsControl(ch)) continue;
            sb.Append(ch);
        }
        string cleaned = sb.ToString().Trim(' ', '.');
        if (cleaned.Length > ProfileNameLimit) cleaned = cleaned[..ProfileNameLimit].Trim(' ', '.');
        string upper = cleaned.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
        if (upper is "CON" or "PRN" or "AUX" or "NUL" ||
            (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)) && char.IsAsciiDigit(upper[3])))
            return "";
        return cleaned;
    }

    public static List<string> ListCustomProfiles()
    {
        if (!Directory.Exists(AppPaths.VoiceProfiles)) return [];
        try
        {
            return Directory.GetDirectories(AppPaths.VoiceProfiles)
                .Select(Path.GetFileName)
                .Where(ValidProfileFolderName)
                .Cast<string>()
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public static string? TryGetCustomFolder(string? profileId)
    {
        if (!ValidProfileFolderName(profileId)) return null;
        string folder = Path.Combine(AppPaths.VoiceProfiles, profileId!);
        return Directory.Exists(folder) ? folder : null;
    }

    private static bool ValidProfileFolderName(string? name)
    {
        if (name is not { Length: > 0 }) return false;
        if (name == SanitizeName(name)) return true;
        // Version 0.6.7 could append " (2)" after already reaching the name limit.
        int suffix = name.LastIndexOf(" (", StringComparison.Ordinal);
        return name.Length > ProfileNameLimit && suffix is > 0 and <= ProfileNameLimit && name.EndsWith(')') &&
            int.TryParse(name.AsSpan(suffix + 2, name.Length - suffix - 3),
                System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number) &&
            number >= 2 && SanitizeName(name[..suffix]) == name[..suffix];
    }

    public static string CreateProfile(string rawName, string? language = null)
    {
        string clean = SanitizeName(rawName);
        if (clean.Length == 0)
            throw new InvalidDataException(I18n.T(language, "Geçerli bir profil adı girin.", "Enter a valid profile name."));
        string folder = Path.Combine(AppPaths.VoiceProfiles, clean);
        Directory.CreateDirectory(folder);
        return clean;
    }

    public static bool DeleteProfile(string? profileId)
    {
        if (TryGetCustomFolder(profileId) is not { } folder) return false;
        Directory.Delete(folder, recursive: true);
        return true;
    }

    public static int ExportZip(string? profileId, string destinationZip, string? language = null)
    {
        string folder = string.IsNullOrEmpty(profileId) ? AppPaths.DefaultRecordings()
            : TryGetCustomFolder(profileId) ?? throw new InvalidDataException(I18n.T(language, "Ses profili bulunamadı.", "Voice profile not found."));
        string displayName = string.IsNullOrWhiteSpace(profileId) ? "Eren Çevik" : profileId!;
        if (!Directory.Exists(folder))
            throw new InvalidDataException(I18n.T(language, "Ses klasörü bulunamadı.", "Recordings folder not found."));

        var wavs = Directory.GetFiles(folder, "*.wav").Where(f => new FileInfo(f).Length > 1000).OrderBy(Path.GetFileName).ToList();
        if (wavs.Count == 0)
            throw new InvalidDataException(I18n.T(language, "Dışa aktarılacak kayıtlı .wav dosyası yok.", "No recorded .wav files to export."));

        string temp = destinationZip + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                var manifestEntry = zip.CreateEntry("voice-profile.json", CompressionLevel.Optimal);
                using (var writer = new StreamWriter(manifestEntry.Open(), Encoding.UTF8))
                    writer.Write(JsonSerializer.Serialize(new
                    {
                        name = displayName,
                        exportedUtc = DateTimeOffset.UtcNow,
                        wavCount = wavs.Count
                    }, new JsonSerializerOptions { WriteIndented = true }));
                foreach (var wav in wavs)
                    zip.CreateEntryFromFile(wav, Path.GetFileName(wav), CompressionLevel.Optimal);
            }
            File.Move(temp, destinationZip, overwrite: true);
            return wavs.Count;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static (string ProfileId, int ImportedCount) ImportZip(string sourceZip, ISet<string> allowedAudioIds, string? preferredName = null, string? language = null)
    {
        if (!File.Exists(sourceZip))
            throw new InvalidDataException(I18n.T(language, "ZIP dosyası bulunamadı.", "ZIP file not found."));

        using var zip = ZipFile.OpenRead(sourceZip);
        string? manifestName = null;
        if (zip.Entries.FirstOrDefault(e => Path.GetFileName(e.FullName).Equals("voice-profile.json", StringComparison.OrdinalIgnoreCase)) is { Length: < 32_768 } manifest)
        {
            try
            {
                using var stream = manifest.Open();
                using var doc = JsonDocument.Parse(stream);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                    manifestName = n.GetString();
            }
            catch (JsonException) { }
        }

        string baseName = SanitizeName(preferredName ?? manifestName ?? Path.GetFileNameWithoutExtension(sourceZip));
        if (baseName.Length == 0 || baseName.Equals("Eren Çevik", StringComparison.OrdinalIgnoreCase))
            baseName = I18n.T(language, "İçe Aktarılan Ses", "Imported Voice");

        Directory.CreateDirectory(AppPaths.VoiceProfiles);
        string staging = Path.Combine(AppPaths.VoiceProfiles, ".import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var imported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalBytes = 0;
            foreach (var entry in zip.Entries)
            {
                if (entry.Length is < 1000 or > MaxClipBytes ||
                    !entry.Name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) continue;
                string audioId = Path.GetFileNameWithoutExtension(entry.Name);
                if (!allowedAudioIds.Contains(audioId) || imported.Contains(audioId)) continue;
                totalBytes += entry.Length;
                if (totalBytes > MaxPackBytes)
                    throw new InvalidDataException(I18n.T(language, "Ses paketi izin verilen boyutu aşıyor.", "Voice pack exceeds the size limit."));

                string dst = Path.Combine(staging, audioId + ".wav");
                entry.ExtractToFile(dst);
                if (!PlayableWave(dst))
                {
                    File.Delete(dst);
                    continue;
                }
                imported.Add(audioId);
            }

            if (imported.Count == 0)
                throw new InvalidDataException(I18n.T(language, "ZIP içinde çalınabilir CheckerenList WAV kaydı bulunamadı.", "No playable CheckerenList WAV in the ZIP."));

            for (int suffix = 1; ; suffix++)
            {
                string targetName = suffix == 1 ? baseName : WithSuffix(baseName, suffix);
                string targetFolder = Path.Combine(AppPaths.VoiceProfiles, targetName);
                if (Directory.Exists(targetFolder) || File.Exists(targetFolder)) continue;
                try
                {
                    Directory.Move(staging, targetFolder);
                    return (targetName, imported.Count);
                }
                catch (IOException) when (Directory.Exists(targetFolder) || File.Exists(targetFolder)) { }
            }
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
    }

    private static string WithSuffix(string name, int number)
    {
        string suffix = $" ({number})";
        return name[..Math.Min(name.Length, ProfileNameLimit - suffix.Length)].TrimEnd(' ', '.') + suffix;
    }

    private static bool PlayableWave(string path)
    {
        try
        {
            using var reader = new AudioFileReader(path);
            var buffer = new float[4096];
            long expectedSamples = reader.Length / sizeof(float);
            long readSamples = 0;
            int read;
            while (readSamples < expectedSamples && (read = reader.Read(buffer, 0, buffer.Length)) > 0)
                readSamples += read;
            return expectedSamples > 0 && readSamples == expectedSamples;
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or IOException or ArgumentException or
                                  InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException)
        {
            return false;
        }
    }
}

public static class VoiceClipMastering
{
    public const int TargetSampleRate = 48000;

    /// <summary>
    /// Trims leading/trailing silence, removes DC offset, normalizes RMS/peak to match bundled CheckerenList recordings,
    /// applies smooth cosine fade-in/out, and outputs 48 kHz mono samples.
    /// </summary>
    public static bool TryMaster(ReadOnlySpan<float> rawSamples, int inputSampleRate, out float[] mastered, out string errorTr, out string errorEn)
    {
        mastered = [];
        errorTr = "";
        errorEn = "";
        if (rawSamples.Length == 0 || inputSampleRate <= 0)
        {
            errorTr = "Ses verisi alınamadı.";
            errorEn = "No audio samples captured.";
            return false;
        }

        float[] working = inputSampleRate == TargetSampleRate
            ? rawSamples.ToArray()
            : ResampleLinear(rawSamples, inputSampleRate, TargetSampleRate);

        // 1. Remove DC offset
        double sum = 0;
        for (int i = 0; i < working.Length; i++) sum += working[i];
        float dc = (float)(sum / working.Length);
        float rawPeak = 0f;
        for (int i = 0; i < working.Length; i++)
        {
            working[i] -= dc;
            float a = Math.Abs(working[i]);
            if (a > rawPeak) rawPeak = a;
        }

        if (rawPeak < 0.006f)
        {
            errorTr = "Ses çok kısık veya sessiz — mikrofona biraz daha yakın konuşup tekrar dene.";
            errorEn = "Recording is silent or too quiet — speak closer to the microphone.";
            return false;
        }

        // 2. Envelope-based leading/trailing silence trim (20 ms windows, 65 ms pre-roll, 120 ms post-roll)
        int win = TargetSampleRate / 50; // 20 ms = 960 samples
        float thresh = Math.Max(0.008f, rawPeak * 0.065f);
        int firstSpeech = -1, lastSpeech = -1;
        for (int i = 0; i + win <= working.Length; i += win / 2)
        {
            double e = 0;
            for (int j = 0; j < win; j++) e += working[i + j] * working[i + j];
            float rms = (float)Math.Sqrt(e / win);
            if (rms >= thresh)
            {
                if (firstSpeech < 0) firstSpeech = i;
                lastSpeech = i + win;
            }
        }

        if (firstSpeech < 0 || lastSpeech <= firstSpeech)
        {
            errorTr = "Net konuşma algılanamadı — tekrar kaydet.";
            errorEn = "No clear speech detected — please record again.";
            return false;
        }

        int preRoll = (int)(TargetSampleRate * 0.065);
        int postRoll = (int)(TargetSampleRate * 0.120);
        int start = Math.Max(0, firstSpeech - preRoll);
        int end = Math.Min(working.Length, lastSpeech + postRoll);
        int len = end - start;

        if (len < (int)(TargetSampleRate * 0.14))
        {
            errorTr = "Kayıt çok kısa oldu — tuşa bastıktan sonra cümleyi tam söyleyip durdur.";
            errorEn = "Recording is too short — speak the full phrase before stopping.";
            return false;
        }

        mastered = new float[len];
        Array.Copy(working, start, mastered, 0, len);

        // 3. Leveling to match bundled recordings (target RMS ~0.075, peak ceiling 0.62, max gain +18 dB)
        double activeSq = 0;
        float trimmedPeak = 0f;
        for (int i = 0; i < len; i++)
        {
            float v = mastered[i];
            activeSq += v * v;
            float a = Math.Abs(v);
            if (a > trimmedPeak) trimmedPeak = a;
        }
        float activeRms = (float)Math.Sqrt(activeSq / len);
        float gain = activeRms > 1e-5f ? Math.Min(8.0f, 0.075f / activeRms) : 1.0f;
        if (trimmedPeak * gain > 0.62f)
            gain = 0.62f / trimmedPeak;

        int fadeIn = Math.Min((int)(TargetSampleRate * 0.015), len / 4);
        int fadeOut = Math.Min((int)(TargetSampleRate * 0.035), len / 4);
        for (int i = 0; i < len; i++)
        {
            float env = 1.0f;
            if (i < fadeIn && fadeIn > 0)
                env = 0.5f * (1.0f - MathF.Cos(MathF.PI * i / fadeIn));
            else if (i >= len - fadeOut && fadeOut > 0)
                env = 0.5f * (1.0f - MathF.Cos(MathF.PI * (len - 1 - i) / fadeOut));
            mastered[i] = Math.Clamp(mastered[i] * gain * env, -0.98f, 0.98f);
        }

        return true;
    }

    public static void WritePcm16Wav(string filePath, ReadOnlySpan<float> samples, int sampleRate = TargetSampleRate)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = filePath + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var bw = new BinaryWriter(fs, Encoding.ASCII))
        {
            int dataBytes = samples.Length * 2;
            bw.Write("RIFF"u8);
            bw.Write(36 + dataBytes);
            bw.Write("WAVE"u8);
            bw.Write("fmt "u8);
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write("data"u8);
            bw.Write(dataBytes);
            for (int i = 0; i < samples.Length; i++)
            {
                int pcm = (int)MathF.Round(Math.Clamp(samples[i], -1f, 1f) * 32767f);
                bw.Write((short)Math.Clamp(pcm, short.MinValue, short.MaxValue));
            }
        }
        File.Move(tmp, filePath, overwrite: true);
    }

    private static float[] ResampleLinear(ReadOnlySpan<float> src, int srcRate, int dstRate)
    {
        int outLen = Math.Max(1, (int)((long)src.Length * dstRate / srcRate));
        var dst = new float[outLen];
        double step = (double)srcRate / dstRate;
        for (int i = 0; i < outLen; i++)
        {
            double pos = i * step;
            int idx = (int)pos;
            double frac = pos - idx;
            float a = src[Math.Min(idx, src.Length - 1)];
            float b = src[Math.Min(idx + 1, src.Length - 1)];
            dst[i] = (float)(a + (b - a) * frac);
        }
        return dst;
    }
}

internal sealed class StudioRecorderDialog : Window
{
    private const int MaxSamples = VoiceClipMastering.TargetSampleRate * 30;
    private readonly AppSettings settings;
    private readonly SpeechService speech;
    private readonly IReadOnlyList<RecordingLine> lines;
    private readonly Action onSaved;
    private readonly string lang;
    private int index;

    private string L(string trText, string enText) => I18n.T(lang, trText, enText);
    private string LF(string trFmt, string enFmt, params object?[] args) => I18n.F(lang, trFmt, enFmt, args);

    private WaveInEvent? capture;
    private readonly List<float> captured = new(48000 * 8);
    private readonly object bufGate = new();
    private volatile float livePeak;
    private readonly DispatcherTimer meterTimer;

    private readonly TextBlock progressText = new() { FontSize = 12.5, Opacity = 0.8 };
    private readonly TextBlock phraseText = new() { FontSize = 26, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 4) };
    private readonly TextBlock metaText = new() { FontSize = 12.5, Opacity = 0.8, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock statusText = new() { FontSize = 13, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly ProgressBar levelBar = new() { Minimum = 0, Maximum = 1, Height = 10, Margin = new Thickness(0, 10, 0, 10) };
    private readonly ComboBox micBox = new() { Width = 280 };
    private readonly Button recordBtn = new() { Padding = new Thickness(16, 6, 16, 6), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button playOwnBtn = new() { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button playRefBtn = new() { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button prevBtn = new() { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button nextBtn = new() { Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 12, 0) };
    private readonly CheckBox autoNextCheck = new() { IsChecked = true, VerticalAlignment = VerticalAlignment.Center };

    public StudioRecorderDialog(Window owner, AppSettings settings, SpeechService speech, IReadOnlyList<RecordingLine> lines, int startIndex, Action onSaved)
    {
        this.settings = settings;
        this.speech = speech;
        this.lines = lines;
        this.onSaved = onSaved;
        lang = settings.Language;
        index = Math.Clamp(startIndex, 0, Math.Max(0, lines.Count - 1));

        Owner = owner;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = 650;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Title = LF("Ses Stüdyosu — {0}", "Voice Studio — {0}", settings.VoiceProfile);
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(ForegroundProperty, "Text");

        var root = new StackPanel { Margin = new Thickness(20) };

        // Microphone row
        var micRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10), VerticalAlignment = VerticalAlignment.Center };
        micRow.Children.Add(new TextBlock
        {
            Text = L("Mikrofon: ", "Microphone: "),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });
        micBox.Items.Add(new ComboBoxItem { Content = L("Varsayılan mikrofon", "Default microphone"), Tag = "" });
        foreach (var (_, devName) in VoiceInput.Devices())
        {
            var item = new ComboBoxItem { Content = devName, Tag = devName };
            micBox.Items.Add(item);
            if (devName == settings.InputDevice) micBox.SelectedItem = item;
        }
        if (micBox.SelectedIndex < 0 && settings.InputDevice.Length > 0)
        {
            var missing = new ComboBoxItem
            {
                Content = settings.InputDevice + L(" · Bağlı değil", " · Disconnected"),
                Tag = settings.InputDevice
            };
            micBox.Items.Add(missing);
            micBox.SelectedItem = missing;
        }
        if (micBox.SelectedIndex < 0) micBox.SelectedIndex = 0;
        micRow.Children.Add(micBox);
        root.Children.Add(micRow);

        // Card
        var card = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16, 14, 16, 14),
            BorderThickness = new Thickness(1)
        };
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Border");
        var cardStack = new StackPanel();
        cardStack.Children.Add(progressText);
        cardStack.Children.Add(phraseText);
        cardStack.Children.Add(metaText);
        cardStack.Children.Add(levelBar);
        cardStack.Children.Add(statusText);
        card.Child = cardStack;
        root.Children.Add(card);

        // Controls
        autoNextCheck.Content = L("Kaydedince sonrakine geç", "Auto-advance on save");
        var actions = new WrapPanel { Margin = new Thickness(0, 14, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        recordBtn.Click += (_, _) => ToggleRecording();
        playOwnBtn.Click += (_, _) => PlayCurrent(ownOnly: true);
        playRefBtn.Content = L("Örnek okunuşu dinle", "Play reference");
        playRefBtn.Click += (_, _) => PlayReference();
        prevBtn.Content = L("← Önceki", "← Prev");
        prevBtn.Click += (_, _) => { StopCapture(discard: true); if (index > 0) { index--; RefreshView(); } };
        nextBtn.Content = L("Sonraki →", "Next →");
        nextBtn.Click += (_, _) => { StopCapture(discard: true); if (index + 1 < lines.Count) { index++; RefreshView(); } };

        actions.Children.Add(recordBtn);
        actions.Children.Add(playOwnBtn);
        actions.Children.Add(playRefBtn);
        actions.Children.Add(prevBtn);
        actions.Children.Add(nextBtn);
        actions.Children.Add(autoNextCheck);
        root.Children.Add(actions);

        var hint = new TextBlock
        {
            Text = L(
                "İpucu: Boşluk (Space) tuşuyla kaydı başlatıp durdurabilirsin. Baş ve sondaki sessizlik otomatik kırpılır, ses seviyesi dengelenir.",
                "Tip: Press Space to start/stop recording. Silence is trimmed and volume is normalized automatically."),
            FontSize = 11.5,
            Opacity = 0.72,
            Margin = new Thickness(0, 10, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        root.Children.Add(hint);

        Content = root;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Space && Keyboard.FocusedElement is not ComboBox)
            {
                e.Handled = true;
                if (!e.IsRepeat) ToggleRecording();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (capture is not null) StopCapture(discard: true);
                else Close();
            }
        };

        meterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        meterTimer.Tick += (_, _) =>
        {
            levelBar.Value = Math.Clamp(livePeak * 1.6, 0, 1);
            bool limitReached;
            lock (bufGate) limitReached = captured.Count >= MaxSamples;
            if (limitReached) StopCapture(discard: false);
        };
        Closed += (_, _) => { meterTimer.Stop(); StopCapture(discard: true); };

        RefreshView();
    }

    private RecordingLine CurrentLine => lines[index];

    private void RefreshView()
    {
        var line = CurrentLine;
        bool hasOwn = speech.OwnRecording(line.AudioId) is not null;
        int recordedTotal = lines.Count(l => speech.OwnRecording(l.AudioId) is not null);
        string recStatus = hasOwn ? L("✓ Kaydedildi", "✓ Recorded") : L("Eksik", "Missing");
        progressText.Text = LF(
            "Cümle {0} / {1}  •  Bu listede kayıtlı: {2}/{1}  •  Durum: {3}",
            "Line {0} / {1}  •  Recorded: {2}/{1}  •  Status: {3}",
            index + 1, lines.Count, recordedTotal, recStatus);
        phraseText.Text = $"“{line.Text}”";
        metaText.Text = $"{line.FileName}  •  {line.Kind}" + (line.Note.Length > 0 ? $"  —  {line.Note}" : "");
        recordBtn.Content = capture is not null
            ? L("■ Durdur ve Kaydet", "■ Stop & Save")
            : L("● Kaydet", "● Record");
        playOwnBtn.Content = L("▶ Kaydımı Dinle", "▶ Play Mine");
        playOwnBtn.IsEnabled = capture is null && hasOwn;
        playRefBtn.IsEnabled = capture is null;
        prevBtn.IsEnabled = index > 0;
        nextBtn.IsEnabled = index + 1 < lines.Count;
    }

    private void ToggleRecording()
    {
        if (capture is null) StartCapture();
        else StopCapture(discard: false);
    }

    private void StartCapture()
    {
        speech.Stop();
        string wantedMic = micBox.SelectedItem is ComboBoxItem { Tag: string m } ? m : "";

        lock (bufGate) captured.Clear();
        livePeak = 0;

        try
        {
            capture = new WaveInEvent
            {
                DeviceNumber = VoiceInput.CaptureDevice(VoiceInput.Devices(), wantedMic, lang),
                WaveFormat = new WaveFormat(VoiceClipMastering.TargetSampleRate, 16, 1),
                BufferMilliseconds = 50
            };
            capture.DataAvailable += (_, e) =>
            {
                float peak = 0;
                lock (bufGate)
                {
                    for (int i = 0; i + 1 < e.BytesRecorded && captured.Count < MaxSamples; i += 2)
                    {
                        short s = (short)(e.Buffer[i] | (e.Buffer[i + 1] << 8));
                        float f = s / 32768f;
                        captured.Add(f);
                        float a = Math.Abs(f);
                        if (a > peak) peak = a;
                    }
                }
                livePeak = peak;
            };
            capture.RecordingStopped += (sender, e) =>
            {
                if (e.Exception is not { } error) return;
                Dispatcher.BeginInvoke(() =>
                {
                    if (!ReferenceEquals(sender, capture)) return;
                    StopCapture(discard: true);
                    statusText.Text = L("⚠ Kayıt durdu: ", "⚠ Recording stopped: ") + error.Message;
                });
            };
            capture.StartRecording();
            meterTimer.Start();
            statusText.Text = L("🔴 Kaydediyor… Cümleyi net bir şekilde oku ve tekrar Boşluk / Durdur'a bas.", "🔴 Recording… Speak the phrase clearly, then press Space / Stop.");
            RefreshView();
        }
        catch (Exception ex)
        {
            capture?.Dispose();
            capture = null;
            statusText.Text = L("⚠ Mikrofon açılamadı: ", "⚠ Microphone error: ") + ex.Message;
        }
    }

    private void StopCapture(bool discard)
    {
        if (capture is null) return;
        meterTimer.Stop();
        try { capture.StopRecording(); } catch { }
        capture.Dispose();
        capture = null;
        livePeak = 0;
        levelBar.Value = 0;

        if (discard)
        {
            RefreshView();
            return;
        }

        float[] raw;
        lock (bufGate) raw = [.. captured];
        if (!VoiceClipMastering.TryMaster(raw, VoiceClipMastering.TargetSampleRate, out var mastered, out var errTr, out var errEn))
        {
            statusText.Text = "⚠ " + L(errTr, errEn);
            RefreshView();
            return;
        }

        try
        {
            string outFile = Path.Combine(speech.RecordingsFolder, CurrentLine.FileName);
            VoiceClipMastering.WritePcm16Wav(outFile, mastered, VoiceClipMastering.TargetSampleRate);
            double sec = mastered.Length / (double)VoiceClipMastering.TargetSampleRate;
            statusText.Text = LF(
                "✓ {0} kaydedildi ({1:0.00} sn, 48 kHz dengelendi).",
                "✓ Saved {0} ({1:0.00} s, 48 kHz normalized).",
                CurrentLine.FileName, sec);
            onSaved();
            if (autoNextCheck.IsChecked == true && index + 1 < lines.Count)
                index++;
            RefreshView();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            statusText.Text = L("⚠ Dosya yazılamadı: ", "⚠ Could not save file: ") + ex.Message;
            RefreshView();
        }
    }

    private void PlayCurrent(bool ownOnly)
    {
        speech.Stop();
        if (ownOnly && speech.OwnRecording(CurrentLine.AudioId) is null) return;
        speech.Say(new SpeechLine(CurrentLine.AudioId, CurrentLine.Text));
    }

    private void PlayReference()
    {
        speech.Stop();
        string builtIn = Path.Combine(AppPaths.DefaultRecordings(), CurrentLine.FileName);
        if (File.Exists(builtIn) && new FileInfo(builtIn).Length > 1000)
        {
            string prevProfile = settings.VoiceProfile;
            try
            {
                // Play via SpeechLine when fallback is enabled, or temporarily synthesize if missing
                if (settings.CustomProfileFallbackToDefault && speech.OwnRecording(CurrentLine.AudioId) is null)
                    speech.Say(new SpeechLine(CurrentLine.AudioId, CurrentLine.Text));
                else
                    PlayFilePreview(builtIn);
            }
            catch
            {
                settings.VoiceProfile = prevProfile;
            }
        }
        else
        {
            speech.Say(new SpeechLine("", CurrentLine.Text, SystemVoice: true));
        }
    }

    private static void PlayFilePreview(string path)
    {
        _ = Task.Run(() =>
        {
            try
            {
                using var reader = new AudioFileReader(path);
                using var output = new WaveOutEvent { DesiredLatency = 150 };
                var done = new ManualResetEventSlim(false);
                output.PlaybackStopped += (_, _) => done.Set();
                output.Init(reader);
                output.Play();
                done.Wait(reader.TotalTime + TimeSpan.FromSeconds(2));
            }
            catch { }
        });
    }
}
