using System.Runtime.InteropServices;

namespace PokemonNative;

public partial class MainForm
{
    static readonly string[] Order = { "Home", "Party", "Battle", "Gyms", "Frontier", "Bag", "Shop", "Pokedex", "Online", "Settings", "Daycare", "Rewards", "Explore", "Garden", "Camp", "Story", "Trainer" };

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F1) { ShortcutHelp(); return true; }
        if (GS != null && Form.ActiveForm == this && pagesReady)
        {
            if ((keyData & Keys.Control) != 0)
            {
                var k = keyData & Keys.KeyCode;
                int i = k == Keys.D0 ? 9 : k >= Keys.D1 && k <= Keys.D9 ? k - Keys.D1 : -1;
                if (i >= 0 && i < Order.Length) { Go(Order[i]); return true; }
            }
            else if (Current is BattlePage bp && bp.Hotkey(keyData)) return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    bool pagesReady => Current != null;

    public void ShortcutHelp() => Dlg.Info(this, "Keyboard and controller",
        "Ctrl+1 ... Ctrl+0   Home, Party, Battle, Gyms, Frontier, Bag, Shop, Pokedex, Online, Settings\n" +
        "In battle: 1-4 moves, B ball, I bag, S switch, R run, M mega evolve, W wild battle\n" +
        "F5 wild battle   F11 full screen   F1 this help\n\n" +
        "Controller (Xbox type): D-pad / left stick move, A select, B back or Home,\nLB / RB change page. In battle A B X Y are moves 1-4, RT ball, LT switch, Back run.");

    // ---------- controller ----------
    [StructLayout(LayoutKind.Sequential)] struct XState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
    [DllImport("xinput1_4.dll")] static extern int XInputGetState(int index, out XState state);
    readonly System.Windows.Forms.Timer padTimer = new() { Interval = 50 };
    int padPrev; DateTime padHeld = DateTime.MinValue; int padRepeat;
    bool padOk = true;

    void StartPad()
    {
        padTimer.Tick += (_, _) => PollPad();
        padTimer.Start();
    }

    void PollPad()
    {
        if (!padOk || Form.ActiveForm == null) return;
        XState s;
        try { if (XInputGetState(0, out s) != 0) return; } catch { padOk = false; return; }
        int b = s.Buttons;
        if (s.LY > 16000) b |= 0x1; if (s.LY < -16000) b |= 0x2; if (s.LX < -16000) b |= 0x4; if (s.LX > 16000) b |= 0x8;
        if (s.RT > 120) b |= 0x10000; if (s.LT > 120) b |= 0x20000;
        int pressed = b & ~padPrev;
        // d-pad repeat while held
        int dirs = b & 0xF;
        if (dirs != 0 && (padPrev & 0xF) == dirs) { if ((DateTime.Now - padHeld).TotalMilliseconds > 380 && ++padRepeat % 2 == 0) pressed |= dirs; }
        else if (dirs != 0) { padHeld = DateTime.Now; padRepeat = 0; }
        padPrev = b;
        if (pressed != 0) Pad(pressed);
    }

    void Pad(int p)
    {
        bool dialog = Form.ActiveForm != this;
        if ((p & 0x1) != 0) SendKeys.Send("{UP}");
        if ((p & 0x2) != 0) SendKeys.Send("{DOWN}");
        if ((p & 0x4) != 0) SendKeys.Send("+{TAB}");
        if ((p & 0x8) != 0) SendKeys.Send("{TAB}");
        if (dialog)
        {
            if ((p & 0x1000) != 0) SendKeys.Send("{ENTER}");
            if ((p & 0x2000) != 0) SendKeys.Send("{ESC}");
            return;
        }
        if (GS == null)
        {
            if ((p & 0x1000) != 0 && ActiveControl is Control ac) { var t = FindFocused(this); if (t is Btn tb) tb.PerformClick(); }
            return;
        }
        if ((p & 0x100) != 0) PageStep(-1);
        if ((p & 0x200) != 0) PageStep(1);
        var bp = Current as BattlePage;
        bool fight = bp != null && bp.InBattle;
        if (fight)
        {
            if ((p & 0x1000) != 0) bp.Hotkey(Keys.D1); if ((p & 0x2000) != 0) bp.Hotkey(Keys.D2); if ((p & 0x4000) != 0) bp.Hotkey(Keys.D3); if ((p & 0x8000) != 0) bp.Hotkey(Keys.D4);
            if ((p & 0x10000) != 0) bp.Hotkey(Keys.B); if ((p & 0x20000) != 0) bp.Hotkey(Keys.S); if ((p & 0x20) != 0) bp.Hotkey(Keys.R);
            return;
        }
        if ((p & 0x1000) != 0) { var f = FindFocused(this); if (f is Btn b) b.PerformClick(); }
        if ((p & 0x2000) != 0 && Current != pages["Home"]) Go("Home");
        if ((p & 0x4000) != 0) { Go("Battle"); bp = (BattlePage)pages["Battle"]; bp.Hotkey(Keys.W); }
        if ((p & 0x8000) != 0) Go("Party");
        if ((p & 0x10) != 0) Go("Battle");
    }

    static Control FindFocused(Control c)
    {
        while (c is ContainerControl cc && cc.ActiveControl != null && cc.ActiveControl != c) c = cc.ActiveControl;
        return c;
    }

    void PageStep(int d)
    {
        int i = Array.IndexOf(Order, navs.FirstOrDefault(n => n.Value.Selected).Key);
        if (i < 0) i = 0; i = (i + d + Order.Length) % Order.Length; Go(Order[i]);
    }
}






