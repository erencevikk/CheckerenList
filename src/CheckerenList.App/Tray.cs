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
        Language(true);
    }

    public void Language(bool turkish)
    {
        open.Text = turkish ? "CheckerenList'i aç" : "Open CheckerenList";
        mini.Text = turkish ? "Mini panel" : "Mini panel";
        quit.Text = turkish ? "Çıkış" : "Quit";
    }

    /// <summary>Said once per run, the first time the window goes to the tray.</summary>
    public void ExplainOnce(bool turkish)
    {
        if (explained) return;
        explained = true;
        icon.ShowBalloonTip(5000, "CheckerenList",
            turkish ? "Saatin yanındaki simgede çalışmaya devam ediyor. Kapatmak için simgeye sağ tıkla ▸ Çıkış."
                    : "Still running next to the clock. To close it, right-click the icon and choose Quit.",
            Forms.ToolTipIcon.Info);
    }

    public void NotifyUpdate(string version, bool turkish)
    {
        icon.ShowBalloonTip(8000, "CheckerenList",
            turkish ? $"Yeni sürüm yayınlandı: v{version}. İndirmek için tıkla."
                    : $"New version available: v{version}. Click to open.",
            Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        icon.Visible = false; // otherwise a dead icon stays until the mouse passes over it
        icon.ContextMenuStrip?.Dispose();
        icon.Dispose();
    }
}
