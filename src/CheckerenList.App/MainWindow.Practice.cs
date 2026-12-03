using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CheckerenList.Core;

namespace CheckerenList.App;

public partial class MainWindow
{
    private sealed class PracticeDrill
    {
        public string Context { get; } = "practice/" + Guid.NewGuid().ToString("N");
        public required TextBlock VoiceInput { get; init; }
        public required TextBlock ConfirmInput { get; init; }
        public volatile bool MouseHeld;
    }

    private volatile PracticeDrill? practice;

    private void StartFirstFlightPractice()
    {
        if (latest.Connected || session.Engine.Active || studioOpen || timingVoicePreview is not null)
        {
            MessageBox.Show(this, L("İlk uçuş provasını simülatör bağlantısı ve ses araçları kapalıyken açabilirsin.",
                "Open first-flight practice while disconnected from the simulator and with the voice tools closed."),
                L("İlk uçuş provası", "First-flight practice"));
            return;
        }

        var body = new StackPanel { Margin = new Thickness(20) };
        var window = new Window
        {
            Owner = this, Title = L("İlk uçuş provası", "First-flight practice"), Width = 490,
            SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Content = body
        };
        window.SetResourceReference(BackgroundProperty, "Surface");
        window.SetResourceReference(ForegroundProperty, "Text");
        FrameworkElement Add(FrameworkElement element)
        {
            element.Margin = new Thickness(0, 0, 0, 10);
            body.Children.Add(element);
            return element;
        }

        Add(Text("Parking brake?", 21, false, FontWeights.Bold));
        Add(Text(L("Soruyu dinle. Bas-konuşu tutarak “checked” de ve bırak. Ardından atadığın Onayla tuşuna veya joystick düğmesine bas.",
            "Listen to the question. Hold push-to-talk, say “checked”, and release. Then press your assigned Confirm key or joystick button."), 13));
        var sound = Text(L("Ses çıkışı bekleniyor", "Waiting for audio output"), 13);
        var mic = Text(L("Mikrofon yanıtı bekleniyor", "Waiting for a microphone response"), 13);
        var key = Text(L("Onay tuşu bekleniyor", "Waiting for Confirm input"), 13);
        var drill = new PracticeDrill { VoiceInput = mic, ConfirmInput = key };
        if (!Settings.Bindings.ContainsKey("confirm") && JoystickButton.Parse(Settings.JoystickConfirm) is null)
            key.Text = L("Onay tuşu atanmamış. Ayarlar'dan klavye veya joystick tuşu ata.",
                "Confirm is unassigned. Assign a key or joystick button in Settings.");
        Add(sound);
        Add(mic);
        Add(key);
        var hold = new Button { Content = L("Konuşmak için basılı tut", "Hold to talk") };
        hold.PreviewMouseLeftButtonDown += (_, e) => { drill.MouseHeld = hold.CaptureMouse(); e.Handled = true; };
        hold.PreviewMouseLeftButtonUp += (_, e) => { drill.MouseHeld = false; hold.ReleaseMouseCapture(); e.Handled = true; };
        hold.LostMouseCapture += (_, _) => drill.MouseHeld = false;
        window.Deactivated += (_, _) => { drill.MouseHeld = false; if (hold.IsMouseCaptured) hold.ReleaseMouseCapture(); };
        Add(hold);

        var repeat = new Button { Content = L("Soruyu tekrar dinle", "Play the question again") };
        async Task PlayQuestion()
        {
            repeat.IsEnabled = false;
            var playback = await speech.SayTracked(new SpeechLine("q_parking_brake", "Parking brake?"));
            if (!ReferenceEquals(practice, drill)) return;
            sound.Text = playback switch
            {
                SpeechPlayback.Played => L("Soru oynatıldı ✓", "Question played ✓"),
                SpeechPlayback.Simulated => L("Ses çıkışı sessiz modda", "Audio output is muted"),
                SpeechPlayback.Interrupted => L("Oynatma kesildi. Tekrar dinle.", "Playback interrupted. Play it again."),
                _ => L("Ses oynatılamadı. Ayarlar'dan çıkışı kontrol et.", "Playback failed. Check the output in Settings.")
            };
            repeat.IsEnabled = true;
        }
        repeat.Click += async (_, _) => await PlayQuestion();
        Add(repeat);
        var close = new Button { Content = L("Kapat", "Close"), IsCancel = true };
        Add(close);
        voice.Stop();
        speech.Stop();
        voice.Context = drill.Context;
        practice = drill;
        window.ContentRendered += async (_, _) => await PlayQuestion();
        try { window.ShowDialog(); }
        finally
        {
            drill.MouseHeld = false;
            practice = null;
            voice.Stop();
            voice.Context = VoiceContext();
            if (!closed) speech.Stop();
            rendering = true;
        }
    }

    private void TickFirstFlightPractice()
    {
        if (practice is not { } drill || RadioDown() || drill.VoiceInput.Tag is true) return;
        voice.Start();
        voice.SetVocabulary(VoiceCommands.Vocabulary(new ChecklistItem { Response = "checked" }, null));
        if (voice.Error.Length > 0)
        {
            drill.VoiceInput.Text = voice.Error == "model"
                ? L("Ses tanıma modeli kurulu değil.", "The speech model is missing.")
                : L("Mikrofon: ", "Microphone: ") + voice.Error;
        }
    }

    private bool RoutePracticeVoice(RecognizedSpeech result, bool accepted)
    {
        if (practice is not { } drill) return result.Context.StartsWith("practice/", StringComparison.Ordinal);
        if (result.Context != drill.Context || drill.VoiceInput.Tag is true) return true;
        if (accepted && VoiceCommands.Normalize(result.Text) == "checked")
        {
            drill.VoiceInput.Text = L("“Checked” algılandı ✓", "“Checked” recognised ✓");
            drill.VoiceInput.Tag = true;
            voice.Stop();
        }
        else drill.VoiceInput.Text = L("“Checked” algılanmadı. Bas-konuşu tutarak tekrar dene.",
            "“Checked” was not recognised. Hold push-to-talk and try again.");
        return true;
    }
}
