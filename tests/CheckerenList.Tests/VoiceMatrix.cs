using System.Diagnostics;
using System.Text.Json;
using CheckerenList.App;
using CheckerenList.Core;
using Vosk;

internal static class VoiceMatrix
{
    private sealed record Result(string Text, double Confidence, double FinalMilliseconds)
    {
        public string AcceptedText => Confidence >= 0.6 && !Text.Contains("[unk]") ? Text : "";
    }

    internal static void Run(string root, string ffmpeg, IEnumerable<string> modelFolders)
    {
        var profiles = ProfileLibrary.Load(Path.Combine(root, "profiles")).Profiles
            .Where(profile => profile.Id is "fenix-a320" or "pmdg-737").ToArray();
        var audio = new Dictionary<string, byte[]>();
        Vosk.Vosk.SetLogLevel(-1);
        byte[] Clip(string key)
        {
            if (audio.TryGetValue(key, out var data)) return data;
            var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            foreach (var arg in new[] { "-loglevel", "error", "-i", Path.Combine(root, "recordings", key + ".wav"), "-f", "s16le", "-ar", "16000", "-ac", "1", "pipe:1" })
                info.ArgumentList.Add(arg);
            using var process = Process.Start(info)!;
            using var pcm = new MemoryStream();
            process.StandardOutput.BaseStream.CopyTo(pcm);
            process.WaitForExit();
            if (process.ExitCode != 0) throw new IOException($"Could not read {key}");
            return audio[key] = pcm.ToArray();
        }

        foreach (string folder in modelFolders)
        {
            using var model = new Model(Path.GetFullPath(folder));
            bool Knows(string word) => model.FindWord(word) >= 0;
            Console.WriteLine("MODEL " + Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)));
            Console.WriteLine("WORDS " + string.Join(", ", new[] { "config", "detent", "rto", "chocks", "on", "off", "nav", "now" }
                .Select(word => $"{word}={Knows(word)}")));
            foreach (bool contextual in new[] { false, true })
                RunModel(profiles, model, Knows, Clip, contextual);
        }
    }

    internal static void InspectClips(string root, string ffmpeg, string modelFolder, IEnumerable<string> wavPaths)
    {
        var allProfiles = ProfileLibrary.Load(Path.Combine(root, "profiles")).Profiles;
        var fenix = allProfiles.Single(p => p.Id == "fenix-a320");
        var ifly = allProfiles.Single(p => p.Id == "ifly-737max");
        var adirs = fenix.Checklists.Single(c => c.Id == "cockpit_preparation").Items.Single(i => i.Id == "adirs");
        var gearUp = ifly.Checklists.Single(c => c.Id == "after_takeoff").Items.Single(i => i.Id == "gear_up");

        Vosk.Vosk.SetLogLevel(-1);
        using var model = new Model(Path.GetFullPath(modelFolder));
        bool Knows(string w) => model.FindWord(w) >= 0;
        using var navRec = new VoskRecognizer(model, 16000f, JsonSerializer.Serialize(VoiceInput.SayablePhrases(VoiceCommands.Vocabulary(adirs, fenix, null, false), Knows).Append("[unk]")));
        using var upRec = new VoskRecognizer(model, 16000f, JsonSerializer.Serialize(VoiceInput.SayablePhrases(VoiceCommands.Vocabulary(gearUp, ifly, null, false), Knows).Append("[unk]")));
        navRec.SetWords(true);
        upRec.SetWords(true);

        foreach (string wav in wavPaths)
        {
            var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            foreach (var arg in new[] { "-loglevel", "error", "-i", wav, "-f", "s16le", "-ar", "16000", "-ac", "1", "pipe:1" })
                info.ArgumentList.Add(arg);
            using var proc = Process.Start(info)!;
            using var pcm = new MemoryStream();
            proc.StandardOutput.BaseStream.CopyTo(pcm);
            proc.WaitForExit();
            var bytes = pcm.ToArray();

            var isUp = Path.GetFileName(wav).Contains("up", StringComparison.OrdinalIgnoreCase);
            var rec = isUp ? upRec : navRec;
            var item = isUp ? gearUp : adirs;
            rec.Reset();
            rec.AcceptWaveform(bytes, bytes.Length);
            var speech = VoiceInput.Decode(rec.FinalResult(), "");
            bool ok = speech.Confidence >= 0.6 && !speech.Text.Contains("[unk]") && VoiceCommands.Parse(speech.Text, item) == VoiceCommandKind.Confirm;
            Console.WriteLine(FormattableString.Invariant($"{Path.GetFileName(wav),-22} -> '{speech.Text}' conf={speech.Confidence:F2} accepted={ok}"));
        }
    }

    private static void RunModel(AircraftProfile[] profiles, Model model, Func<string, bool> knows, Func<string, byte[]> clip, bool contextual)
    {
        int titles = 0, titlesCorrect = 0, positives = 0, positivesCorrect = 0, negatives = 0, wrongAnswers = 0, wrongLists = 0;
        List<double> latency = [];
        VoskRecognizer Create(AircraftProfile profile, ChecklistItem? item)
        {
            var grammar = VoiceInput.SayablePhrases(VoiceCommands.Vocabulary(item, profile, null, contextual), knows).Append("[unk]");
            var recognizer = new VoskRecognizer(model, 16000f, JsonSerializer.Serialize(grammar));
            recognizer.SetWords(true);
            return recognizer;
        }
        Result Recognize(VoskRecognizer recognizer, string key)
        {
            recognizer.Reset();
            var data = clip(key);
            recognizer.AcceptWaveform(data, data.Length);
            long start = Stopwatch.GetTimestamp();
            var speech = VoiceInput.Decode(recognizer.FinalResult(), "");
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            latency.Add(elapsed);
            return new(speech.Text, speech.Confidence, elapsed);
        }
        const string target = "a_nav a_armed a_on a_off a_idle_detent a_r_t_o a_config_one_plus_f a_config_two a_config_three";
        string strategy = contextual ? "contextual" : "baseline";
        foreach (var profile in profiles)
        {
            using var titleRecognizer = Create(profile, null);
            foreach (var list in profile.Checklists)
            {
                titles++;
                if (VoiceCommands.ParseChecklist(Recognize(titleRecognizer, list.AudioId).AcceptedText, profile) == list) titlesCorrect++;
                foreach (var item in list.Items)
                {
                    using var recognizer = Create(profile, item);
                    var clips = item.Options.Count == 0 ? [item.ResponseAudio] : item.Options.Select(option => option.ResponseAudio).Distinct().ToArray();
                    foreach (string key in clips.Where(key => key.Length > 0))
                    {
                        positives++;
                        var result = Recognize(recognizer, key);
                        bool accepted = VoiceCommands.Parse(result.AcceptedText, item) == VoiceCommandKind.Confirm;
                        if (accepted) positivesCorrect++;
                        if (target.Split(' ').Contains(key))
                            Console.WriteLine($"TARGET {strategy} {profile.Id}/{list.Id}/{item.Id} {key} -> {result.Text} {result.Confidence:F2} {accepted}");
                    }
                    var acceptedWords = VoiceCommands.AcceptedFor(item).Select(VoiceCommands.Normalize).ToHashSet();
                    foreach (string wrong in new[] { "on", "off", "nav", "armed" }.Where(word => !acceptedWords.Contains(word)))
                    {
                        negatives++;
                        var result = Recognize(recognizer, "a_" + wrong);
                        if (VoiceCommands.Parse(result.AcceptedText, item) == VoiceCommandKind.Confirm)
                        {
                            wrongAnswers++;
                            Console.WriteLine($"WRONG {strategy} {profile.Id}/{list.Id}/{item.Id} {wrong} -> {result.AcceptedText}");
                        }
                        if (VoiceCommands.ParseChecklist(result.AcceptedText, profile) is not null) wrongLists++;
                    }
                }
            }
        }
        latency.Sort();
        Console.WriteLine(FormattableString.Invariant($"TOTAL {strategy}: titles={titlesCorrect}/{titles}; answers={positivesCorrect}/{positives}; wrongAnswers={wrongAnswers}/{negatives}; wrongLists={wrongLists}; FinalResult p95={latency[(int)(latency.Count * 0.95)]:F1} ms"));
    }
}
