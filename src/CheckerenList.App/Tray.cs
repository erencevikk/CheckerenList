using CheckerenList.Core;
using System.Drawing;
using Forms = System.Windows.Forms;

namespace CheckerenList.App;

/// <summary>
/// The icon next to the clock. Closing the window hides the app here; the menu brings it back or really quits.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon icon;
    private readonly Forms.ToolStripMenuItem open, mini, quit;
    private bool explained;

    public TrayIcon(Action show, Action toggleMini, Action exit)
    {
        open = new Forms.ToolStripMenuItem("", null, (_, _) => show());
        mini = new Forms.ToolStripMenuItem("", null, (_, _) => toggleMini());
        quit = new Forms.ToolStripMenuItem("", null, (_, _) => exit());
        open.Font = new Font(open.Font, System.Drawing.FontStyle.Bold);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.AddRange([open, mini, new Forms.ToolStripSeparator(), quit]);
        icon = new Forms.NotifyIcon
        {
            Text = "CheckerenList",
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) show(); };
        icon.BalloonTipClicked += (_, _) => show();
        Language("en");
    }

    public void Language(bool turkish) => Language(turkish ? "tr" : "en");

    public void Language(string? language)
    {
        open.Text = I18n.T(language, "CheckerenList'i aç", "Open CheckerenList");
        mini.Text = I18n.T(language, "Mini panel", "Mini panel");
        quit.Text = I18n.T(language, "Çıkış", "Quit");
    }

    /// <summary>Said once per run, the first time the window goes to the tray.</summary>
    public void ExplainOnce(bool turkish) => ExplainOnce(turkish ? "tr" : "en");

    /// <summary>Said once per run, the first time the window goes to the tray.</summary>
    public void ExplainOnce(string? language)
    {
        if (explained) return;
        explained = true;
        icon.ShowBalloonTip(5000, "CheckerenList",
            I18n.T(language,
                "Saatin yanındaki simgede çalışmaya devam ediyor. Kapatmak için simgeye sağ tıkla ▸ Çıkış.",
                "Still running next to the clock. To close it, right-click the icon and choose Quit."),
            Forms.ToolTipIcon.Info);
    }

    public void NotifyUpdate(string version, bool turkish) => NotifyUpdate(version, turkish ? "tr" : "en");

    public void NotifyUpdate(string version, string? language)
    {
        icon.ShowBalloonTip(8000, "CheckerenList",
            I18n.F(language,
                "Yeni sürüm yayınlandı: v{0}. İndirmek için tıkla.",
                "New version available: v{0}. Click to open.",
                version),
            Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        icon.Visible = false; // otherwise a dead icon stays until the mouse passes over it
        icon.ContextMenuStrip?.Dispose();
        icon.Dispose();
    }
}
