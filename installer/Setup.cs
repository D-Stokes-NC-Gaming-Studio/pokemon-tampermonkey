using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Pokemon Battle Setup")]
[assembly: AssemblyVersion("2.20.0.0")]

static class Setup
{
    const string AppName = "Pokemon Battle";
    const string Version = "2.20.0";
    const string UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PokemonBattleNative";
    static string InstallDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\PokemonBattle"); } }
    static string StartMenu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"); } }
    static string Desktop { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"); } }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool silent = Array.IndexOf(args, "/S") >= 0;
        if (Array.IndexOf(args, "/uninstall") >= 0) { Uninstall(silent); return; }
        if (silent) { try { Install(true); if (Array.IndexOf(args, "/run") >= 0) Process.Start("explorer.exe", "\"" + Path.Combine(InstallDir, "PokemonBattleNative.exe") + "\""); } catch (Exception ex) { Environment.ExitCode = 1; File.WriteAllText(Path.Combine(Path.GetTempPath(), "pkm-setup-error.txt"), ex.ToString()); } return; }
        Application.Run(new SetupForm());
    }

    static void Link(string path, string target, string workDir)
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        object sh = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { path });
        Type lt = lnk.GetType();
        lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
        lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
        lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
        lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { AppName });
        lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
    }

    public static void CloseRunning()
    {
        foreach (Process p in Process.GetProcessesByName("PokemonBattleNative"))
        { try { p.CloseMainWindow(); if (!p.WaitForExit(4000)) p.Kill(); } catch { } }
    }

    public static void Install(bool desktop)
    {
        CloseRunning();
        string dir = InstallDir; Directory.CreateDirectory(dir);
        string exe = Path.Combine(dir, "PokemonBattleNative.exe");
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.exe"))
        using (FileStream f = File.Create(exe)) s.CopyTo(f);
        string un = Path.Combine(dir, "Uninstall.exe");
        File.Copy(Application.ExecutablePath, un, true);
        Link(StartMenu, exe, dir);
        if (desktop) Link(Desktop, exe, dir);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstKey))
        {
            k.SetValue("DisplayName", AppName); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "D Stokes NC Gaming Studio");
            k.SetValue("InstallLocation", dir); k.SetValue("DisplayIcon", exe);
            k.SetValue("UninstallString", "\"" + un + "\" /uninstall"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
    }

    static void Uninstall(bool silent)
    {
        if (!silent && MessageBox.Show("Remove " + AppName + "?", AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        CloseRunning();
        try { File.Delete(StartMenu); } catch { }
        try { File.Delete(Desktop); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstKey, false); } catch { }
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PokemonBattleNative");
        if (!silent && Directory.Exists(data) && MessageBox.Show("Also delete your saves and cached pictures?\n(Choose No to keep your game.)", AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
        { try { Directory.Delete(data, true); } catch { } }
        // the running uninstaller cannot delete itself: schedule removal of the folder
        string dir = InstallDir;
        try { Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + dir + "\"") { CreateNoWindow = true, UseShellExecute = false }); } catch { }
        if (!silent) MessageBox.Show(AppName + " was removed.", AppName);
    }
}

class SetupForm : Form
{
    CheckBox desk = new CheckBox();
    Button go = new Button();
    Label msg = new Label();
    public SetupForm()
    {
        Text = "Pokemon Battle Setup"; Width = 520; Height = 360; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(14, 20, 36); ForeColor = Color.FromArgb(230, 236, 255); Font = new Font("Segoe UI", 10f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Panel head = new Panel(); head.Dock = DockStyle.Top; head.Height = 84; head.BackColor = Color.FromArgb(22, 34, 64); head.Paint += Head;
        Controls.Add(head);
        Label l = new Label(); l.Text = "Install Pokemon Battle?\n\nIt installs for your Windows user only. No admin needed.\nA Start menu entry is added, and you can remove it from Settings > Apps."; l.Left = 24; l.Top = 100; l.Width = 460; l.Height = 90; Controls.Add(l);
        desk.Text = "Add a desktop shortcut"; desk.Left = 28; desk.Top = 200; desk.Width = 300; desk.Checked = true; Controls.Add(desk);
        msg.Left = 28; msg.Top = 236; msg.Width = 460; msg.Height = 24; msg.ForeColor = Color.FromArgb(143, 160, 200); Controls.Add(msg);
        go.Text = "Install"; go.Left = 340; go.Top = 270; go.Width = 150; go.Height = 38; go.FlatStyle = FlatStyle.Flat; go.BackColor = Color.FromArgb(255, 153, 0); go.ForeColor = Color.Black; go.FlatAppearance.BorderSize = 0; go.Click += Go; Controls.Add(go);
        HandleCreated += delegate { try { int v = 1; DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { } };
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    void Head(object s, PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.FillRectangle(new SolidBrush(Color.FromArgb(255, 153, 0)), 0, 80, Width, 4);
        Rectangle r = new Rectangle(22, 18, 46, 46);
        g.FillPie(new SolidBrush(Color.FromArgb(235, 60, 60)), r, 180, 180); g.FillPie(new SolidBrush(Color.FromArgb(245, 245, 250)), r, 0, 180);
        Pen p = new Pen(Color.FromArgb(25, 25, 35), 4); g.DrawEllipse(p, r); g.DrawLine(p, r.X, r.Y + 23, r.Right, r.Y + 23);
        g.FillEllipse(Brushes.White, 37, 33, 16, 16); g.DrawEllipse(p, 37, 33, 16, 16);
        g.DrawString("POKEMON BATTLE", new Font("Segoe UI", 16f, FontStyle.Bold), Brushes.White, 82, 16);
        g.DrawString("Setup  v2.20.0", new Font("Segoe UI", 9f), new SolidBrush(Color.FromArgb(255, 153, 0)), 84, 48);
    }
    void Go(object s, EventArgs e)
    {
        go.Enabled = false; msg.Text = "Installing..."; Application.DoEvents();
        try
        {
            Setup.Install(desk.Checked);
            msg.Text = "Done.";
            if (MessageBox.Show("Pokemon Battle is installed. Open it now?", "Setup", MessageBoxButtons.YesNo) == DialogResult.Yes)
                Process.Start("explorer.exe", "\"" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\PokemonBattle\PokemonBattleNative.exe") + "\"");
            Close();
        }
        catch (Exception ex) { msg.Text = "Failed: " + ex.Message; go.Enabled = true; }
    }
}









