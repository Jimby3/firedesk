using System.Drawing;
using System.Windows.Forms;

namespace FireDesk.Companion;

/// Tray icon and a small window that shows the current pair code.
/// Starts hidden. Closing the window hides it. Exit stops the companion.
public sealed class TrayContext : ApplicationContext
{
    readonly Pairing pairing;
    readonly ManualResetEventSlim exitSignal;
    readonly NotifyIcon icon;
    readonly Form window = new();
    readonly Label label = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };

    public TrayContext(Pairing pairing, ManualResetEventSlim exitSignal)
    {
        this.pairing = pairing;
        this.exitSignal = exitSignal;

        label.Dock = DockStyle.Fill;
        label.TextAlign = ContentAlignment.MiddleCenter;
        label.Font = new Font("Segoe UI", 28f, FontStyle.Bold);
        window.Text = "FireDesk pair code";
        window.ClientSize = new Size(300, 110);
        window.FormBorderStyle = FormBorderStyle.FixedDialog;
        window.MaximizeBox = false;
        window.MinimizeBox = false;
        window.StartPosition = FormStartPosition.CenterScreen;
        window.Controls.Add(label);
        window.FormClosing += (_, e) =>
        {
            if (e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            window.Hide();
        };

        timer.Tick += (_, _) => { if (window.Visible) label.Text = pairing.Code; };
        timer.Start();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => Open());
        menu.Items.Add("Exit", null, (_, _) => Exit());
        icon = new NotifyIcon { Icon = SystemIcons.Application, Text = "FireDesk", ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Open(); };
        // Force the handle so Hide/Show work from the first call.
        _ = window.Handle;
    }

    void Open()
    {
        label.Text = pairing.Code;
        window.Show();
        window.Activate();
    }

    void Exit()
    {
        timer.Stop();
        icon.Visible = false;
        icon.Dispose();
        ExitThread();
        exitSignal.Set();
    }
}
