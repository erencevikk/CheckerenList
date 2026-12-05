using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using CheckerenList.Core;
using CheckerenList.Sim;
using Microsoft.Win32;
using Condition = CheckerenList.Core.Condition;

namespace CheckerenList.App;

public partial class MainWindow
{
    private Action<RecognizedSpeech>? timingVoicePreview;
    private string timingPreviewPhrase = "";

    private static T CopyTiming<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;

    private Window TimingWindow(string title, FrameworkElement content, double width, double height) => new()
    {
        Owner = this, Title = title, Width = width, Height = height, MinWidth = 480, MinHeight = 360,
        MaxHeight = SystemParameters.WorkArea.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Background = Theme.Brush("Bg"), Foreground = Theme.Brush("Text"),
        Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
    };

    private void OpenTimingEditor()
    {
        if (session.Profiles.Count == 0) return;
        var choices = Settings.Choices;
        var root = new StackPanel { Margin = new Thickness(20) };
        var window = TimingWindow(L("Özel checklist profilleri", "Custom checklist profiles"), root, 710, 690);
        var aircraft = new ComboBox { ItemsSource = session.Profiles, DisplayMemberPath = nameof(AircraftProfile.Name),
            SelectedItem = session.Profile ?? session.Profiles[0] };
        var saved = new ComboBox { DisplayMemberPath = nameof(TimingPreset.Name) };
        var name = new TextBox { MaxLength = 64 };
        var baseline = new ComboBox();
        var lists = new ListBox { MinHeight = 180, MaxHeight = 290 };
        var status = Text("", 13);
        TimingPreset draft = new();
        AircraftProfile Profile() => (AircraftProfile)aircraft.SelectedItem;
        List<TimingPreset> Presets() => choices.TimingPresets.GetValueOrDefault(Profile().Id) ?? [];
        void Field(string label, FrameworkElement control)
        {
            root.Children.Add(Text(label, 13, false, FontWeights.Bold));
            control.Margin = new Thickness(0, 3, 0, 10);
            root.Children.Add(control);
        }
        void ShowRules()
        {
            int selected = Math.Max(0, lists.SelectedIndex);
            lists.ItemsSource = Profile().Checklists.Select(list =>
                list.Title + " · " + (draft.Rules.TryGetValue(list.Id, out var rule) ? TimingRuleSummary(list, rule) :
                    L("Hazır ayar", "Base timing"))).ToArray();
            lists.SelectedIndex = Math.Min(selected, Profile().Checklists.Count - 1);
        }
        void LoadDraft(TimingPreset? current)
        {
            draft = current is null ? new TimingPreset { BaseTiming = Settings.Timing } : CopyTiming(current);
            name.Text = draft.Name;
            bool tandir = Profile().SupportsTiming("tandir");
            baseline.ItemsSource = tandir ? new[] { L("Normal", "Normal"), L("Tandır", "Tandir") } : [L("Normal", "Normal")];
            baseline.SelectedIndex = tandir && draft.BaseTiming == "tandir" ? 1 : 0;
            ShowRules();
            status.Text = choices.ActiveTimingPreset.TryGetValue(Profile().Id, out string? active)
                ? L("Etkin özel profil · ", "Active profile · ") + active : L("Hazır zamanlama etkin.", "Base timing is active.");
        }
        void ReloadPresets(string? selection)
        {
            var items = Presets().Where(p => CustomTiming.Validate(Profile(), p).Count == 0).ToArray();
            saved.ItemsSource = items.ToArray();
            saved.SelectedItem = items.FirstOrDefault(p => p?.Name == selection);
            LoadDraft(saved.SelectedItem as TimingPreset);
        }
        Field(L("Uçak profili", "Aircraft profile"), aircraft);
        Field(L("Kayıtlı profiller", "Saved profiles"), saved);
        Field(L("Profil adı", "Profile name"), name);
        Field(L("Hazır zamanlama", "Base timing"), baseline);
        Field(L("Checklistler", "Checklists"), lists);
        var ruleActions = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var profileActions = new WrapPanel();
        root.Children.Add(ruleActions);
        root.Children.Add(profileActions);
        root.Children.Add(status);
        Button Add(Panel row, string label, Action action)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 8, 7), Padding = new Thickness(8, 4, 8, 4) };
            button.Click += (_, _) => action();
            row.Children.Add(button);
            return button;
        }
        ChecklistDefinition? SelectedList() => lists.SelectedIndex is var index && index >= 0 ? Profile().Checklists[index] : null;
        TimingPreset ReadDraft() => new() { Name = name.Text.Trim(), BaseTiming = baseline.SelectedIndex == 1 ? "tandir" : "", Rules = draft.Rules };
        Add(ruleActions, L("Kuralı düzenle", "Edit rule"), () =>
        {
            if (SelectedList() is not { } list) return;
            var rule = draft.Rules.TryGetValue(list.Id, out var existing) ? CopyTiming(existing) :
                NewTimingRule(Profile(), list, baseline.SelectedIndex == 1 ? "tandir" : "");
            if (EditTimingRule(window, Profile(), list, rule) is { } edited) { draft.Rules[list.Id] = edited; ShowRules(); }
        });
        Add(ruleActions, L("Hazır ayara dön", "Restore base rule"), () =>
        {
            if (SelectedList() is { } list && draft.Rules.Remove(list.Id)) ShowRules();
        });
        Add(ruleActions, L("Uçuş kaydında dene", "Preview replay"), () =>
        {
            if (SelectedList() is not { } list) return;
            var preview = ReadDraft();
            if (preview.Name.Length == 0) preview.Name = "Preview";
            var errors = CustomTiming.Validate(Profile(), preview);
            if (errors.Count > 0) { status.Text = string.Join(Environment.NewLine, errors); return; }
            var dialog = new OpenFileDialog { Filter = L("Uçuş kaydı (*.json)|*.json", "Flight replay (*.json)|*.json"),
                InitialDirectory = AppPaths.Shared("samples") };
            if (dialog.ShowDialog(window) == true)
                PreviewTiming(Profile(), CopyTiming(preview), list, dialog.FileName, status);
        });
        Add(profileActions, L("Yeni profil", "New profile"), () => ReloadPresets(null));
        Add(profileActions, L("Kaydet ve etkinleştir", "Save and activate"), () =>
        {
            var next = ReadDraft();
            var errors = CustomTiming.Validate(Profile(), next);
            if (errors.Count > 0) { status.Text = string.Join(Environment.NewLine, errors); return; }
            var presets = Presets();
            var old = presets.FindIndex(p => p?.Name.Equals(next.Name, StringComparison.OrdinalIgnoreCase) == true);
            if (old >= 0 && !ReferenceEquals(presets[old], saved.SelectedItem) &&
                MessageBox.Show(window, L("Bu adlı profilin üzerine yazılsın mı?", "Replace the profile with this name?"),
                    window.Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (old >= 0) presets[old] = next; else presets.Add(next);
            choices.TimingPresets[Profile().Id] = presets;
            choices.ActiveTimingPreset[Profile().Id] = next.Name;
            if (ReferenceEquals(session.Profile, Profile())) session.RefreshTiming();
            store.Save();
            rendering = true;
            ReloadPresets(next.Name);
        });
        Add(profileActions, L("Hazır profili etkinleştir", "Activate base profile"), () =>
        {
            choices.ActiveTimingPreset.Remove(Profile().Id);
            if (ReferenceEquals(session.Profile, Profile())) session.RefreshTiming();
            store.Save();
            rendering = true;
            LoadDraft(saved.SelectedItem as TimingPreset);
        });
        aircraft.SelectionChanged += (_, _) => ReloadPresets(choices.ActiveTimingPreset.GetValueOrDefault(Profile().Id));
        saved.SelectionChanged += (_, _) => LoadDraft(saved.SelectedItem as TimingPreset);
        ReloadPresets(choices.ActiveTimingPreset.GetValueOrDefault(Profile().Id));
        window.ShowDialog();
    }

    internal static ChecklistTimingRule NewTimingRule(AircraftProfile profile, ChecklistDefinition list, string timing)
    {
        var baseline = CustomTiming.CopyForPreview(profile);
        var baseList = baseline.Checklists.Single(x => x.Id == list.Id);
        baseline.UseTiming(timing);
        var trigger = baseList.Trigger;
        if (trigger is null) return new ChecklistTimingRule { Start = ChecklistStart.Manual };
        return new ChecklistTimingRule
        {
            Start = trigger.Phases.Count == 0 ? ChecklistStart.Manual : trigger.AutoStart ? ChecklistStart.Automatic : ChecklistStart.Offer,
            Phases = [.. trigger.Phases], ExpiresOn = [.. trigger.ExpiresOn], Delay = trigger.HoldSeconds,
            When = trigger.When, Requires = trigger.Requires, OnChange = trigger.OnChange,
            AfterTouchdown = trigger.AfterTouchdownSeconds > 0, AfterTouchdownSeconds = trigger.AfterTouchdownSeconds,
            AfterFlightOnly = trigger.AfterFlightOnly, AfterChecklist = trigger.AfterChecklist,
            AfterCompleted = trigger.AfterCompleted, ReadFirst = [.. trigger.ReadFirst],
            RearmOnGoAround = trigger.RearmOnGoAround
        };
    }

    private string TimingStartName(ChecklistStart start) => start switch
    {
        ChecklistStart.Automatic => L("Otomatik", "Automatic"),
        ChecklistStart.Offer => L("Hazır bildirimi", "Ready notification"),
        ChecklistStart.Manual => L("Elle", "Manual"),
        ChecklistStart.Voice => L("Sesli komutla", "Voice command"),
        _ => L("Sesli komutla veya otomatik", "Voice command or automatic")
    };

    private string TimingRuleSummary(ChecklistDefinition list, ChecklistTimingRule rule)
    {
        var details = new List<string> { TimingStartName(rule.Start) };
        if (rule.HasVoice) details.Add(string.IsNullOrWhiteSpace(rule.VoicePhrase) ? VoiceCommands.NamesFor(list).First() : rule.VoicePhrase);
        if (rule.Phases.Count > 0 && (rule.HasTelemetry || rule.VoiceInPhase)) details.Add(string.Join(", ", rule.Phases.Select(PhaseName)));
        if (rule.HasTelemetry && rule.Delay > 0) details.Add($"{rule.Delay:0.##} {L("sn", "s")}");
        return string.Join(" · ", details);
    }

    private sealed record TimingSignal(string Key, string Label, double? Value = null)
    {
        public override string ToString() => Label;
    }

    private IEnumerable<TimingSignal> TimingSignals(AircraftProfile profile)
    {
        var basic = new[] {
            (Sig.OnGround, L("Yerde", "On ground"), ""), (Sig.GroundSpeed, L("Yer hızı", "Ground speed"), "kt"),
            (Sig.Ias, "IAS", "kt"), (Sig.VerticalSpeed, L("Dikey hız", "Vertical speed"), "ft/min"),
            (Sig.Agl, "AGL", "ft"), (Sig.Altitude, "MSL", "ft"),
            (Sig.Engine1, L("Motor 1 çalışıyor", "Engine 1 running"), ""), (Sig.Engine2, L("Motor 2 çalışıyor", "Engine 2 running"), ""),
            (Sig.ParkBrake, L("Park freni", "Parking brake"), "0–1"), (Sig.FlapsHandle, "Flap", ""),
            (Sig.GearHandle, L("Takım kolu", "Gear lever"), ""), (Sig.Beacon, "Beacon", ""),
            (Sig.GearExtended, L("Takım açıklığı", "Gear extension"), "0–1"),
            (Sig.PushbackState, L("Pushback durumu", "Pushback state"), "3 = idle"), (Sig.Strobe, "Strobe", ""),
            (Sig.OnRunway, L("Pistte", "On runway"), ""), (Sig.ForwardSpeed, L("İleri hız", "Forward speed"), "kt")
        };
        bool active = ReferenceEquals(session.Profile, profile) && latest.Connected;
        bool xplane = active && latest.Sim == SimKind.XPlane12;
        var xpUnavailable = new[] { Sig.GearExtended, Sig.PushbackState, Sig.Strobe, Sig.OnRunway, Sig.ForwardSpeed };
        foreach (var (key, label, unit) in basic)
            if (!xplane || !xpUnavailable.Contains(key) || profile.Signals.GetValueOrDefault(key)?.Xplane is not null)
                yield return new(key, $"{label}{(unit.Length > 0 ? $" ({unit})" : "")}");
        foreach (var (key, signal) in profile.Signals.OrderBy(x => x.Value.Label))
            if (!basic.Any(x => x.Item1 == key) && (!active || (xplane ? signal.Xplane is not null : signal.Msfs is not null)))
                yield return new(key, signal.Label.Length > 0 ? signal.Label : key);
    }

    private ChecklistTimingRule? EditTimingRule(Window owner, AircraftProfile profile, ChecklistDefinition list, ChecklistTimingRule rule)
    {
        var root = new StackPanel { Margin = new Thickness(20) };
        var window = TimingWindow(list.Title, root, 720, 755);
        window.Owner = owner;
        var modes = Enum.GetValues<ChecklistStart>();
        var mode = new ComboBox { ItemsSource = modes.Select(TimingStartName), SelectedIndex = Array.IndexOf(modes, rule.Start) };
        var phases = Enum.GetValues<FlightPhase>().Where(phase => phase != FlightPhase.Unknown).ToArray();
        ListBox Phases(IEnumerable<FlightPhase> selected)
        {
            var box = new ListBox { SelectionMode = SelectionMode.Multiple, MaxHeight = 115 };
            foreach (var phase in phases)
            {
                var item = new ListBoxItem { Content = PhaseName(phase), Tag = phase, IsSelected = selected.Contains(phase) };
                box.Items.Add(item);
            }
            return box;
        }
        List<FlightPhase> ReadPhases(ListBox box) => box.SelectedItems.Cast<ListBoxItem>().Select(i => (FlightPhase)i.Tag).ToList();
        var activePhases = Phases(rule.Phases);
        var expires = Phases(rule.ExpiresOn);
        var delay = new TextBox { Text = rule.Delay.ToString(CultureInfo.CurrentCulture) };
        var fallback = new TextBox { Text = rule.MissingSignalOfferAfter?.ToString(CultureInfo.CurrentCulture) ?? "" };
        var phrase = new TextBox { Text = rule.VoicePhrase, MaxLength = 100 };
        var voiceInPhase = new CheckBox { Content = L("Sesli komut yalnız seçili safhalarda geçerli", "Accept voice command only in selected phases"), IsChecked = rule.VoiceInPhase };
        var onChange = new CheckBox { Content = L("Koşulun yeni gerçekleşmesini bekle", "Wait for the condition to become true"), IsChecked = rule.OnChange };
        var baseTrigger = list.NormalTrigger ?? list.Trigger;
        bool runwayExit = baseTrigger?.WaitForRunwayExit == true;
        var touchdown = new CheckBox { Content = runwayExit
            ? L("Pist çıkışından 60 sn sonra veya pist verisi yoksa temastan 90 sn sonra", "60 s after runway exit, or 90 s after touchdown without runway data")
            : rule.AfterTouchdownSeconds > 0
            ? L($"Piste temastan {rule.AfterTouchdownSeconds:g} sn sonra", $"{rule.AfterTouchdownSeconds:g} s after touchdown")
            : L("Piste temastan sonra", "After touchdown"),
            IsChecked = runwayExit || rule.AfterTouchdown || rule.AfterTouchdownSeconds > 0, IsEnabled = !runwayExit };
        var rearm = new CheckBox { Content = L("Pas geçince veya touch-and-go sonrası yeniden hazırla", "Rearm after go-around or touch-and-go"), IsChecked = rule.RearmOnGoAround };
        var prerequisites = new[] { new { Id = "", Title = L("Yok", "None") } }
            .Concat(profile.Checklists.Where(other => other.Id != list.Id).Select(other => new { other.Id, other.Title })).ToArray();
        var after = new ComboBox { ItemsSource = prerequisites, SelectedValuePath = "Id", DisplayMemberPath = "Title", SelectedValue = rule.AfterChecklist };
        var status = Text("", 13);
        var voiceStatus = Text("", 13);
        var wordStatus = Text("", 13);
        PrepareVoiceGuide();

        void ShowVoiceWords()
        {
            string command = phrase.Text.Trim();
            var words = command.Length > 0 ? voice.MissingWords(command) : [];
            wordStatus.Text = words switch
            {
                null => L("Komut denetlenemedi. Bir ses modeli seç.", "Command could not be checked. Select a speech model."),
                { Count: > 0 } => L("Ses modelinde bulunmayan sözcükler · ", "Words missing from the speech model · ") + string.Join(", ", words),
                _ => ""
            };
        }
        phrase.TextChanged += (_, _) => ShowVoiceWords();
        ShowVoiceWords();
        var voiceFields = new StackPanel();
        var advanced = new StackPanel();
        void Field(Panel container, string label, FrameworkElement control)
        {
            container.Children.Add(Text(label, 13, false, FontWeights.Bold));
            control.Margin = new Thickness(0, 4, 0, 9);
            container.Children.Add(control);
        }
        Button ButtonAt(Panel container, string label, Action action)
        {
            var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 8, 8) };
            button.Click += (_, _) => action();
            container.Children.Add(button);
            return button;
        }

        string Command() => string.IsNullOrWhiteSpace(phrase.Text) ? VoiceCommands.NamesFor(list).First() : phrase.Text.Trim();
        Field(root, L("Başlatma biçimi", "Start mode"), mode);
        Field(root, L("Geçerli uçuş safhaları", "Eligible flight phases"), activePhases);
        Field(root, L("Koşul sağlandıktan sonra bekleme (sn)", "Delay after condition becomes true (s)"), delay);
        Field(voiceFields, L($"Sesli komut (boşsa “{VoiceCommands.NamesFor(list).First()}”)", $"Voice command (default “{VoiceCommands.NamesFor(list).First()}”)"), phrase);
        voiceFields.Children.Add(voiceInPhase);
        voiceFields.Children.Add(wordStatus);
        ButtonAt(voiceFields, L("Mikrofonu dene", "Test microphone"), () =>
        {
            if (!Settings.PushToTalk || !PushToTalkAssigned || !latest.Connected)
            {
                voiceStatus.Text = L("Simülatör bağlantısı ve atanmış bir bas-konuş tuşu gerekiyor.", "Connect to the simulator and assign a push-to-talk key.");
                return;
            }
            if (voice.MissingWords(Command()) is { Count: > 0 } missing)
            {
                voiceStatus.Text = L("Ses modelinde bulunmayan sözcükler · ", "Words missing from the speech model · ") + string.Join(", ", missing);
                return;
            }
            timingPreviewPhrase = VoiceCommands.Normalize(Command());
            voiceStatus.Text = L("Bas-konuş tuşuyla söyle: ", "Hold push-to-talk and say: ") + Command();
            timingVoicePreview = result =>
            {
                voiceStatus.Text = $"{L("Duyulan", "Heard")} · {result.Text} ({result.Confidence:P0}) — " +
                    (result.ClearForFlow && VoiceCommands.Normalize(result.Text) == timingPreviewPhrase
                        ? list.Title : L("Komut eşleşmedi", "Command did not match"));
                timingVoicePreview = null;
                timingPreviewPhrase = "";
            };
        });
        voiceFields.Children.Add(voiceStatus);
        root.Children.Add(voiceFields);
        void RefreshMode()
        {
            var selected = modes[Math.Max(0, mode.SelectedIndex)];
            bool voice = selected is ChecklistStart.Voice or ChecklistStart.VoiceOrAutomatic;
            bool telemetry = selected is ChecklistStart.Automatic or ChecklistStart.Offer or ChecklistStart.VoiceOrAutomatic;
            activePhases.IsEnabled = telemetry || voice || voiceInPhase.IsChecked == true;
            delay.IsEnabled = telemetry;
        }
        mode.SelectionChanged += (_, _) => RefreshMode();
        voiceInPhase.Checked += (_, _) => RefreshMode();
        voiceInPhase.Unchecked += (_, _) => RefreshMode();
        RefreshMode();

        var signals = TimingSignals(profile).ToArray();
        var labels = signals.ToDictionary(signal => signal.Key, signal => signal.Label);
        var signalBox = new ComboBox { ItemsSource = signals, IsTextSearchEnabled = true, SelectedIndex = 0 };
        var opNames = new[] { "=", "≠", ">", "≥", "<", "≤" };
        var ops = new[] { "eq", "ne", "gt", "ge", "lt", "le" };
        var op = new ComboBox { ItemsSource = opNames, SelectedIndex = 0, Width = 64 };
        var threshold = new TextBox { Text = "1", Width = 85 };
        var combine = new ComboBox { ItemsSource = new[] { L("Hepsi", "All"), L("En az biri", "Any") },
            SelectedIndex = rule.When?.Any is { Count: > 0 } ? 1 : 0 };
        var conditions = (rule.When?.All ?? rule.When?.Any ?? (rule.When is { } initial ? [initial] : [])).ToList();
        var conditionList = new ListBox { MinHeight = 55, MaxHeight = 130 };
        string ConditionLabel(Condition c)
        {
            if (c.Signal is { } key)
            {
                int index = Array.IndexOf(ops, c.Op);
                return c.Op == "between" ? $"{labels.GetValueOrDefault(key, key)} · {c.Value}–{c.Value2}" :
                    $"{labels.GetValueOrDefault(key, key)} {(index >= 0 ? opNames[index] : c.Op)} {c.Value}";
            }
            var children = c.All ?? c.Any ?? [];
            return "(" + string.Join(c.All is null ? L(" veya ", " or ") : L(" ve ", " and "), children.Select(ConditionLabel)) + ")";
        }
        void ShowConditions() => conditionList.ItemsSource = conditions.Select(ConditionLabel).ToArray();
        Condition? CurrentCondition() => conditions.Count switch
        {
            0 => null,
            1 => conditions[0],
            _ => combine.SelectedIndex == 0 ? new Condition { All = [.. conditions] } : new Condition { Any = [.. conditions] }
        };
        ShowConditions();
        var trigger = new StackPanel();
        Field(trigger, L("Kokpit veya uçuş verisi", "Cockpit or flight signal"), signalBox);
        var inputRow = new WrapPanel();
        inputRow.Children.Add(op);
        inputRow.Children.Add(threshold);
        ButtonAt(inputRow, L("Koşulu ekle", "Add condition"), () =>
        {
            if (signalBox.SelectedItem is not TimingSignal chosen || !TryTimingNumber(threshold.Text, out double value)) return;
            conditions.Add(Condition.Of(chosen.Key, ops[op.SelectedIndex], value));
            ShowConditions();
            conditionList.SelectedIndex = conditions.Count - 1;
        });
        trigger.Children.Add(inputRow);
        trigger.Children.Add(conditionList);
        ButtonAt(trigger, L("Seçili koşulu kaldır", "Remove selected condition"), () =>
        {
            if (conditionList.SelectedIndex < 0) return;
            conditions.RemoveAt(conditionList.SelectedIndex);
            ShowConditions();
        });
        Field(trigger, L("Birden fazla koşul varsa", "When there are multiple conditions"), combine);
        trigger.Children.Add(onChange);
        var liveStatus = Text("", 13);
        ButtonAt(trigger, L("Şu anki veriyi kontrol et", "Check current data"), () =>
        {
            if (!ReferenceEquals(session.Profile, profile) || !latest.Connected)
            {
                liveStatus.Text = L("Bu uçak için veri akışı bulunamadı.", "No data stream for this aircraft.");
                return;
            }
            if (ReadRule() is not { } draftRule)
            {
                liveStatus.Text = status.Text;
                return;
            }
            var currentPhase = session.Phase.Phase;
            var draftTrigger = draftRule.ToTrigger(baseTrigger);
            var check = session.Scheduler.CheckTrigger(list, draftTrigger, session.Snapshot, currentPhase,
                DateTimeOffset.UtcNow, session.Phase.TouchdownAt);
            string reason = check.Status switch
            {
                ChecklistScheduler.TriggerStatus.Unavailable => L("Güncel sim verisi yok veya sim duraklatıldı.", "Sim data unavailable or simulator paused."),
                ChecklistScheduler.TriggerStatus.Expired => L("Kuralın safhası geçti.", "The rule has expired."),
                ChecklistScheduler.TriggerStatus.WrongPhase => draftRule.HasTelemetry
                    ? L("Seçili safha bekleniyor.", "Waiting for an eligible phase.")
                    : L("Bu kural telemetriyle başlamıyor.", "This rule does not start from telemetry."),
                ChecklistScheduler.TriggerStatus.AfterFlight => L("Uçuşun bitmesi bekleniyor.", "Waiting for the flight to end."),
                ChecklistScheduler.TriggerStatus.Prerequisite => draftTrigger.AfterCompleted
                    ? L("Önceki checklistin tamamlanması bekleniyor.", "Waiting for the prerequisite checklist to finish.")
                    : L("Önceki checklistin tetiklenmesi bekleniyor.", "Waiting for the prerequisite checklist to become due."),
                ChecklistScheduler.TriggerStatus.BeforeTouchdown => L("Piste temas bekleniyor.", "Waiting for touchdown."),
                ChecklistScheduler.TriggerStatus.TouchdownDelay => L("Temas sonrası süre henüz dolmadı.", "Touchdown delay is still running."),
                ChecklistScheduler.TriggerStatus.RunwayExit => L("Pistten çıkış bekleniyor.", "Waiting to vacate the runway."),
                ChecklistScheduler.TriggerStatus.RunwayExitDelay => L("Pist çıkışından sonra 60 saniye bekleniyor.", "Waiting 60 seconds after runway exit."),
                ChecklistScheduler.TriggerStatus.Requirement => L("Ön koşul sağlanmadı.", "A prerequisite condition is unmet."),
                ChecklistScheduler.TriggerStatus.Condition => L("Koşul sağlanmadı veya veri okunamıyor.", "The condition is unmet or unreadable."),
                ChecklistScheduler.TriggerStatus.MissingSignal => L("Veri okunamıyor. Yedek hazır bildirimi kullanılabilir.", "The signal is unreadable. The ready-only fallback may apply."),
                ChecklistScheduler.TriggerStatus.Transition => L("Yeni bir konum değişimi bekleniyor.", "Waiting for a new transition."),
                _ => L("Tetik koşulları uygun. Bekleme ve liste sırası ayrıca uygulanır.", "Trigger conditions are met. Hold time and checklist order still apply.")
            };
            string time = draftTrigger.AfterTouchdownSeconds > 0 && check.TouchdownElapsed is { } elapsed
                ? L($" · Temastan {elapsed:0.#} sn geçti, {check.TouchdownRemaining:0.#} sn kaldı.",
                    $" · {elapsed:0.#} s since touchdown, {check.TouchdownRemaining:0.#} s remaining.") : "";
            liveStatus.Text = $"{PhaseName(currentPhase)} · {reason}{time}" +
                (check.Detail.Length > 0 ? $" ({check.Detail})" : "");
        });
        trigger.Children.Add(liveStatus);

        var changes = new ComboBox();
        var changeStatus = Text("", 13);
        Snapshot? before = null;
        Button capture = null!;
        capture = ButtonAt(trigger, L("Kumandayı oynat ve izle", "Watch for cockpit control changes"), () =>
        {
            var current = latest;
            if (!ReferenceEquals(session.Profile, profile) || !current.Connected)
            {
                changeStatus.Text = L("Seçili uçağın canlı verisi veya örnek uçuşu açık olmalı.", "Open live or replay data for the selected aircraft.");
                return;
            }
            if (before is null)
            {
                before = current;
                changes.ItemsSource = null;
                capture.Content = L("Değişen değerleri göster", "Show changed signals");
                changeStatus.Text = L("Kokpitte bir kumandayı oynat, ardından bu düğmeye tekrar bas.", "Move a cockpit control, then click this button again.");
                return;
            }
            var previous = before;
            before = null;
            capture.Content = L("Kumandayı oynat ve izle", "Watch for cockpit control changes");
            if (previous.Session != current.Session || current.Time <= previous.Time)
            {
                changeStatus.Text = L("Yeni veri aynı oturumdan gelmedi. Tekrar dene.", "No newer sample from the same flight. Try again.");
                return;
            }
            var continuous = new[] { Sig.Agl, Sig.Altitude, Sig.GroundSpeed, Sig.Ias, Sig.VerticalSpeed, Sig.ForwardSpeed };
            changes.ItemsSource = signals.Select(s => (s, a: previous.Read(s.Key), b: current.Read(s.Key)))
                .Where(x => x.a is not null && x.b is not null && Math.Abs(x.b.Value - x.a.Value) > 0.001)
                .OrderBy(x => continuous.Contains(x.s.Key))
                .Select(x => new TimingSignal(x.s.Key, $"{x.s.Label} · {x.a:0.###} → {x.b:0.###}", x.b)).ToArray();
            changes.SelectedIndex = changes.Items.Count > 0 ? 0 : -1;
            changeStatus.Text = changes.Items.Count == 0 ? L("Okunabilir değişim görülmedi.", "No readable change detected.") :
                L("Değişen değeri seçip koşula ekle.", "Select a change to use in a condition.");
        });
        trigger.Children.Add(changeStatus);
        trigger.Children.Add(changes);
        changes.SelectionChanged += (_, _) =>
        {
            if (changes.SelectedItem is not TimingSignal change) return;
            signalBox.SelectedItem = signals.FirstOrDefault(s => s.Key == change.Key);
            threshold.Text = change.Value?.ToString(CultureInfo.CurrentCulture) ?? "";
        };
        root.Children.Add(new Expander { Header = L("Kokpit koşulları ve sinyal bulma", "Cockpit conditions and signal discovery"),
            IsExpanded = conditions.Count > 0, Content = trigger, Margin = new Thickness(0, 8, 0, 6) });
        Field(advanced, L("Önce tamamlanması gereken checklist", "Checklist that must complete first"), after);
        Field(advanced, L("Bu safhalarda teklif düşer", "Expire in these phases"), expires);
        Field(advanced, L("Veri okunamazsa hazır bildirimi için bekle (sn, boşsa kapalı)",
            "Wait before showing a ready notification for missing data (s, blank to disable)"), fallback);
        advanced.Children.Add(touchdown);
        advanced.Children.Add(rearm);
        root.Children.Add(new Expander { Header = L("Sıra, süre sonu ve tekrar", "Order, expiration and rearm"), Content = advanced });
        ChecklistTimingRule? ReadRule()
        {
            if (!TryTimingNumber(delay.Text, out double wait) || wait is < 0 or > 3600)
            { status.Text = L("0 ile 3600 arasında bir süre gir.", "Enter a delay between 0 and 3600 seconds."); return null; }
            double fallbackWait = 0;
            bool hasFallback = !string.IsNullOrWhiteSpace(fallback.Text);
            if (hasFallback && (!TryTimingNumber(fallback.Text, out fallbackWait) || fallbackWait is < 0 or > 3600))
            { status.Text = L("Yedek süreyi boş bırak veya 0–3600 sn gir.", "Leave the fallback blank or enter 0–3600 s."); return null; }
            var draft = CopyTiming(rule);
            draft.Start = modes[mode.SelectedIndex];
            draft.Phases = ReadPhases(activePhases);
            draft.ExpiresOn = ReadPhases(expires);
            draft.Delay = wait;
            draft.MissingSignalOfferAfter = hasFallback ? fallbackWait : null;
            draft.When = CurrentCondition();
            draft.OnChange = onChange.IsChecked == true && draft.When is not null;
            draft.AfterTouchdown = touchdown.IsChecked == true;
            if (!draft.AfterTouchdown) draft.AfterTouchdownSeconds = 0;
            draft.RearmOnGoAround = rearm.IsChecked == true;
            string prerequisite = after.SelectedValue as string ?? "";
            if (prerequisite != draft.AfterChecklist) draft.AfterCompleted = true;
            draft.AfterChecklist = prerequisite;
            draft.VoiceInPhase = voiceInPhase.IsChecked == true;
            draft.VoicePhrase = phrase.Text.Trim();
            var errors = CustomTiming.Validate(profile, new TimingPreset { Name = "Draft", Rules = { [list.Id] = draft } });
            if (errors.Count > 0) { status.Text = string.Join(Environment.NewLine, errors); return null; }
            status.Text = "";
            return draft;
        }

        ChecklistTimingRule? result = null;
        ButtonAt(root, L("Kuralı uygula", "Apply rule"), () =>
        {
            result = ReadRule();
            if (result is null) return;
            if (result.VoicePhrase.Length > 0 && voice.MissingWords(result.VoicePhrase) is { Count: > 0 })
            {
                status.Text = wordStatus.Text;
                result = null;
                return;
            }
            window.DialogResult = true;
        });
        root.Children.Add(status);
        try { window.ShowDialog(); }
        finally { timingVoicePreview = null; timingPreviewPhrase = ""; }
        return result;
    }

    private static bool TryTimingNumber(string text, out double value) =>
        (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
         double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) && double.IsFinite(value);

    private async void PreviewTiming(AircraftProfile profile, TimingPreset preset, ChecklistDefinition list, string file, TextBlock status)
    {
        try
        {
            status.Text = L("Uçuş kaydı değerlendiriliyor…", "Evaluating flight replay…");
            var copy = CustomTiming.CopyForPreview(profile);
            var preview = await Task.Run(() =>
            {
                var script = ReplayScript.Load(file);
                if (script.Initial is null || script.Steps is null || script.Steps.Any(step =>
                        step is null || step.Set is null || step.Ramp is null || !double.IsFinite(step.T) || step.T is < 0 or > 7200))
                    throw new InvalidDataException("Replay signals and times must be valid (0–7200 seconds).");
                var choices = new SessionChoices { TimingPresets = { [copy.Id] = [preset] }, ActiveTimingPreset = { [copy.Id] = preset.Name } };
                var previewSession = new CopilotSession(new TimingPreviewSpeaker(), new MemoryTrustStore(), choices);
                previewSession.SetSingleEngineTaxi(Settings.SingleEngineTaxi);
                previewSession.Choose(copy);
                var start = DateTimeOffset.UnixEpoch;
                var time = start;
                using var source = new ReplaySource(script, () => time);
                (double Time, FlightPhase Phase)? first = null;
                var selected = copy.Checklists.Single(item => item.Id == list.Id);
                previewSession.Offered += item =>
                {
                    if (item.Id == list.Id) first ??= (source.Position, previewSession.Phase.Phase);
                };
                for (double seconds = 0; seconds <= Math.Ceiling(script.Length); seconds++)
                {
                    time = start.AddSeconds(seconds);
                    var snapshot = source.PollAsync(default).GetAwaiter().GetResult() with { Aircraft = AircraftIdentity.None };
                    previewSession.Tick(snapshot, time);
                    if (previewSession.Engine.Checklist?.Id == list.Id && previewSession.Engine.Active)
                        first ??= (source.Position, previewSession.Phase.Phase);
                    if (first is not null) break;
                }
                Condition? condition = selected.Trigger?.When;
                string detail = condition is null ? "" :
                    previewSession.Verifier.Evaluate(copy, condition, previewSession.Snapshot, time).Detail;
                return (First: first, Detail: detail);
            });
            status.Text = preview.First is { } first
                ? L("İlk tetik ", "First trigger ") + TimeSpan.FromSeconds(first.Time).ToString(@"hh\:mm\:ss") + " · " + PhaseName(first.Phase)
                : L("Bu kayıtta tetiklenmedi. Sesli/elle başlatma ve önceki listenin pilot onayı bu önizlemede uygulanmaz.",
                    "No trigger in this replay. This preview does not simulate spoken commands, manual starts or pilot completion of prerequisites.");
            if (preview.Detail.Length > 0) status.Text += $" · {preview.Detail}";
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or JsonException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            status.Text = L("Uçuş kaydı okunamadı. ", "Could not read the replay. ") + ex.Message;
        }
    }

    private sealed class TimingPreviewSpeaker : ISpeaker
    {
        public bool Busy => false;
        public void Say(SpeechLine line) { }
        public Task<SpeechPlayback> SayTracked(SpeechLine line) => Task.FromResult(SpeechPlayback.Simulated);
        public void Stop() { }
    }
}
