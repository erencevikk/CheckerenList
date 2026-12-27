using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>
/// Startup offer for CheckerenList's MSFS 2024 EFB app package (modelled on PilotPing's in-game package offer):
/// shows the detected Community folder, lets the user pick another Community folder, and installs or updates
/// only checkerenlist-efb. "Don't ask again" turns the startup offer off; "Not now" asks again next start.
/// </summary>
public sealed class EfbOfferWindow : Window
{
    private readonly string language;
    private readonly string bundledVersion;
    private readonly Func<string, (bool Ok, string Error, string ServerError)> install;
    private readonly Action<string> saveCommunity;
    private readonly Action disablePrompts;

    private string? installedVersion;
    private string? communityDir;
    private string? manualOverride;

    private readonly TextBlock versionLine;
    private readonly TextBlock pathText;
    private readonly TextBlock folderError;
    private readonly WrapPanel folderButtons;
    private readonly Button changeBtn;
    private readonly Button autoBtn;
    private readonly CheckBox installCheck;
    private readonly TextBlock resultText;
    private readonly Button installBtn;
    private readonly Button neverBtn;
    private readonly Button laterBtn;
    private readonly Button closeBtn;

    private string L(string tr, string en) => I18n.T(language, tr, en);
    private string LF(string trFormat, string enFormat, params object?[] args) => I18n.F(language, trFormat, enFormat, args);

    public EfbOfferWindow(
        Window owner,
        string? language,
        string bundledVersion,
        string? installedVersion,
        string communityDir,
        string? manualOverride,
        Func<string, (bool Ok, string Error, string ServerError)> install,
        Action<string> saveCommunity,
        Action disablePrompts)
    {
        this.language = I18n.Normalize(language);
        this.bundledVersion = bundledVersion;
        this.installedVersion = installedVersion;
        this.communityDir = communityDir;
        this.manualOverride = manualOverride;
        this.install = install;
        this.saveCommunity = saveCommunity;
        this.disablePrompts = disablePrompts;

        Owner = owner;
        Title = "CheckerenList • " + L("MSFS 2024 EFB tablet uygulaması", "MSFS 2024 EFB tablet app");
        Width = 620;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Segoe UI");
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(ForegroundProperty, "Text");

        var root = new StackPanel { Margin = new Thickness(24) };

        var heading = new TextBlock
        {
            Text = L("MSFS 2024 EFB tablet uygulaması", "MSFS 2024 EFB tablet app"),
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            TextWrapping = TextWrapping.Wrap
        };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        root.Children.Add(heading);

        var description = new TextBlock
        {
            Text = L(
                "CheckerenList'i MSFS 2024'ün uçak içi EFB tabletine uygulama olarak ekler; VR'da kokpitteki EFB'den açılır. Mobil Checklist sunucusunu da açar. Kurduktan sonra MSFS'i yeniden başlat.",
                "Adds CheckerenList as an app on the MSFS 2024 in-cockpit EFB tablet; open it from the cockpit EFB in VR. Also starts the Mobile Checklist server. Restart MSFS after installing."),
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 8)
        };
        description.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
        root.Children.Add(description);

        versionLine = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
        root.Children.Add(versionLine);

        var folderLabel = new TextBlock
        {
            Text = L("Community klasörü", "Community folder"),
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 2, 0, 5)
        };
        root.Children.Add(folderLabel);

        var pathBox = new Border
        {
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 8)
        };
        pathBox.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        pathBox.SetResourceReference(Border.BorderBrushProperty, "Border");
        pathText = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
        pathBox.Child = pathText;
        root.Children.Add(pathBox);

        folderButtons = new WrapPanel { Margin = new Thickness(0, 0, 0, 2) };
        changeBtn = new Button { Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 8, 4) };
        changeBtn.Click += (_, _) => ChangeFolder();
        folderButtons.Children.Add(changeBtn);
        autoBtn = new Button
        {
            Content = L("Otomatik bul", "Detect automatically"),
            Padding = new Thickness(10, 3, 10, 3),
            Margin = new Thickness(0, 0, 8, 4)
        };
        autoBtn.Click += (_, _) => UseAutoDetect();
        folderButtons.Children.Add(autoBtn);
        root.Children.Add(folderButtons);

        folderError = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
        folderError.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
        root.Children.Add(folderError);

        installCheck = new CheckBox { IsChecked = true, Margin = new Thickness(0, 6, 0, 6) };
        installCheck.Click += (_, _) => UpdateInstallEnabled();
        root.Children.Add(installCheck);

        resultText = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4), Visibility = Visibility.Collapsed };
        root.Children.Add(resultText);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        neverBtn = new Button { Content = L("Bir daha sorma", "Don't ask again"), MinHeight = 38, FontSize = 13, Margin = new Thickness(0, 0, 8, 0) };
        neverBtn.Click += (_, _) => { disablePrompts(); Close(); };
        laterBtn = new Button { Content = L("Şimdi değil", "Not now"), MinHeight = 38, FontSize = 13, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        laterBtn.Click += (_, _) => Close();
        installBtn = new Button { MinHeight = 38, FontSize = 13.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0), IsDefault = true };
        installBtn.SetResourceReference(Button.BackgroundProperty, "Accent");
        installBtn.Foreground = new SolidColorBrush(Color.FromRgb(10, 16, 28));
        installBtn.Click += (_, _) => InstallClicked();
        closeBtn = new Button { Content = L("Kapat", "Close"), MinHeight = 38, FontSize = 13, FontWeight = FontWeights.Bold, Margin = new Thickness(0), Visibility = Visibility.Collapsed };
        closeBtn.SetResourceReference(Button.BackgroundProperty, "Accent");
        closeBtn.Foreground = new SolidColorBrush(Color.FromRgb(10, 16, 28));
        closeBtn.Click += (_, _) => Close();
        buttons.Children.Add(neverBtn);
        buttons.Children.Add(laterBtn);
        buttons.Children.Add(installBtn);
        buttons.Children.Add(closeBtn);
        root.Children.Add(buttons);

        Content = root;
        RefreshOffer();
    }

    private void RefreshOffer()
    {
        bool update = installedVersion is not null;
        versionLine.Text = update
            ? LF("Kurulu sürüm {0} → yeni sürüm {1}", "Installed version {0} → new version {1}", installedVersion, bundledVersion)
            : "";
        versionLine.Visibility = update ? Visibility.Visible : Visibility.Collapsed;

        pathText.Text = communityDir ?? L(
            "MSFS 2024 Community klasörü bulunamadı. MSFS 2024'ü bir kez açıp kapatınca burada görünür.",
            "MSFS 2024 Community folder not found. Open MSFS 2024 once and it will show up here.");
        changeBtn.Content = communityDir is null
            ? L("Community klasörünü seç", "Choose Community folder")
            : L("Klasör değiştir...", "Change folder...");
        autoBtn.Visibility = !string.IsNullOrWhiteSpace(manualOverride) ? Visibility.Visible : Visibility.Collapsed;

        installCheck.Content = (update
            ? L("CheckerenList EFB uygulamasını güncelle", "Update the CheckerenList EFB app")
            : L("CheckerenList EFB uygulamasını kur", "Install the CheckerenList EFB app")) + " · v" + bundledVersion;
        installBtn.Content = update
            ? L("EFB uygulamasını güncelle", "Update EFB app")
            : L("EFB uygulamasını kur", "Install EFB app");
        UpdateInstallEnabled();
    }

    private bool TargetIsUpToDate =>
        communityDir is not null && installedVersion is not null &&
        MsfsEfb.IsPackageComplete(communityDir) &&
        MsfsEfb.CompareVersions(bundledVersion, installedVersion) <= 0;

    private void UpdateInstallEnabled() =>
        installBtn.IsEnabled = communityDir is not null && !TargetIsUpToDate && installCheck.IsChecked == true;

    private void RefreshInstalledFromTarget()
    {
        installedVersion = communityDir is not null && MsfsEfb.IsPackageComplete(communityDir)
            ? MsfsEfb.InstalledVersion(communityDir)
            : null;
    }

    private void ChangeFolder()
    {
        folderError.Visibility = Visibility.Collapsed;
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = L("Community klasörünü seç", "Choose Community folder")
        };
        if (communityDir is not null && Directory.Exists(communityDir)) dialog.InitialDirectory = communityDir;
        if (dialog.ShowDialog(this) != true) return;
        if (!MsfsEfb.IsUsableCommunityFolder(dialog.FolderName))
        {
            folderError.Text = L("Seçilen klasörün adı Community olmalı.", "The selected folder must be named Community.");
            folderError.Visibility = Visibility.Visible;
            return;
        }
        communityDir = Path.GetFullPath(dialog.FolderName);
        manualOverride = communityDir;
        saveCommunity(communityDir);
        RefreshInstalledFromTarget();
        RefreshOffer();
    }

    private void UseAutoDetect()
    {
        folderError.Visibility = Visibility.Collapsed;
        string? detected = MsfsEfb.FindCommunityFolder(overridePath: null);
        if (detected is null)
        {
            folderError.Text = L("MSFS 2024 Community klasörü bulunamadı. MSFS 2024'ü bir kez açıp kapatınca burada görünür.",
                "MSFS 2024 Community folder not found. Open MSFS 2024 once and it will show up here.");
            folderError.Visibility = Visibility.Visible;
            return;
        }
        communityDir = detected;
        manualOverride = "";
        saveCommunity("");
        RefreshInstalledFromTarget();
        RefreshOffer();
    }

    private void InstallClicked()
    {
        if (communityDir is null || installCheck.IsChecked != true) return;
        SetBusy(true);
        resultText.Visibility = Visibility.Collapsed;
        folderError.Visibility = Visibility.Collapsed;
        var result = install(communityDir);
        SetBusy(false);
        if (!result.Ok)
        {
            resultText.Foreground = Theme.Brush("Danger");
            resultText.Text = LF("EFB uygulaması kurulamadı: {0}", "Could not install the EFB app: {0}", result.Error);
            resultText.Visibility = Visibility.Visible;
            return;
        }
        installedVersion = bundledVersion;
        string success = L(
            "✓ EFB uygulaması kuruldu. MSFS açıksa yeniden başlat; uçak içi EFB'de CheckerenList'i seç.",
            "✓ EFB app installed. Restart MSFS if it is running, then pick CheckerenList in the in-cockpit EFB.");
        if (result.ServerError.Length > 0)
        {
            resultText.Foreground = Theme.Brush("Warn");
            resultText.Text = success + "\n" + L("Mobil Checklist sunucusu başlatılamadı: ", "Could not start Mobile Checklist server: ") + result.ServerError;
        }
        else
        {
            resultText.Foreground = Theme.Brush("Ok");
            resultText.Text = success;
        }
        resultText.Visibility = Visibility.Visible;
        installCheck.IsEnabled = false;
        changeBtn.IsEnabled = false;
        autoBtn.IsEnabled = false;
        installBtn.Visibility = Visibility.Collapsed;
        neverBtn.Visibility = Visibility.Collapsed;
        laterBtn.Visibility = Visibility.Collapsed;
        closeBtn.Visibility = Visibility.Visible;
        closeBtn.Focus();
    }

    private void SetBusy(bool value)
    {
        installCheck.IsEnabled = !value;
        changeBtn.IsEnabled = !value;
        autoBtn.IsEnabled = !value && !string.IsNullOrWhiteSpace(manualOverride);
        installBtn.IsEnabled = !value && communityDir is not null && installCheck.IsChecked == true;
        neverBtn.IsEnabled = laterBtn.IsEnabled = !value;
    }

    public bool SaveScreenshot(string path)
    {
        if (!IsVisible) return false;
        UpdateLayout();
        var root = (FrameworkElement)Content;
        double width = Math.Max(1, root.ActualWidth), height = Math.Max(1, root.ActualHeight);
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            d.DrawRectangle(Theme.Brush("Bg"), null, new Rect(0, 0, width, height));
            d.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, width, height));
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return true;
    }
}
