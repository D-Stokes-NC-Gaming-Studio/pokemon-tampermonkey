namespace PokemonNative;

/// <summary>A small light in Settings: green = server online, orange = the Node server is down but PHP (the backup) answers, red = nothing answers.</summary>
public class StatusLight : Control
{
    Color dot = Color.Gray; string l1 = "Server: not checked", l2 = ""; bool busy;
    public StatusLight() { Width = 300; Height = 96; DoubleBuffered = true; BackColor = T.Card; Cursor = Cursors.Hand; Click += async (_, _) => await Check(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(T.Card); T.Smooth(g);
        using (var pen = new Pen(T.Border, 2)) g.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
        using (var br = new SolidBrush(dot)) g.FillEllipse(br, 14, 16, 22, 22);
        using (var br = new SolidBrush(T.Text)) g.DrawString(l1, T.Bold, br, 46, 12);
        using (var br = new SolidBrush(T.Muted)) { g.DrawString(l2, T.Small, br, new RectangleF(14, 48, Width - 24, 44)); }
    }
    public async Task Check()
    {
        if (busy) return; busy = true; dot = Color.Gray; l1 = "Checking..."; l2 = ""; Invalidate();
        try
        {
            string main = Api.BaseUrl, php = Api.ServerBase; bool same = main == php;
            var m = await Api.Ping(main); (bool ok, int ms, string who) b = same ? m : await Api.Ping(php);
            if (m.ok) { dot = T.Green; l1 = $"{m.who} server online ({m.ms} ms)"; l2 = same ? "This is the PHP server." : $"PHP backup: {(b.ok ? $"online ({b.ms} ms)" : "not answering")}"; }
            else if (!same && b.ok) { dot = T.Accent; l1 = "Node server is down"; l2 = $"Using the PHP backup ({b.ms} ms). Nothing is lost."; }
            else { dot = T.Red; l1 = "No server answers"; l2 = "Online features are off. Check your internet. Click to try again."; }
        }
        catch (Exception ex) { dot = T.Red; l1 = "Check failed"; l2 = ex.Message; }
        busy = false; Invalidate();
    }
}