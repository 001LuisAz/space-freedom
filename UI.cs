using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

static class Theme
{
    public static Color Bg = Color.FromArgb(244, 246, 251), Card = Color.White, Border = Color.FromArgb(229, 233, 240),
        Text = Color.FromArgb(30, 41, 59), Sub = Color.FromArgb(100, 116, 139), Blue = Color.FromArgb(59, 130, 246),
        Indigo = Color.FromArgb(79, 70, 229), Red = Color.FromArgb(220, 38, 38), RedSoft = Color.FromArgb(254, 226, 226),
        Green = Color.FromArgb(22, 163, 74), Track = Color.FromArgb(234, 238, 245);
    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height)); if (d < 1) d = 1;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    public static void Fill(Graphics g, RectangleF r, float rad, Color c) { using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
    public static void Stroke(Graphics g, RectangleF r, float rad, Color c) { using (var p = Round(r, rad)) using (var pen = new Pen(c)) g.DrawPath(pen, p); }
    static readonly Color[] palette = { Color.FromArgb(59, 130, 246), Color.FromArgb(139, 92, 246), Color.FromArgb(236, 72, 153), Color.FromArgb(249, 115, 22),
        Color.FromArgb(20, 184, 166), Color.FromArgb(234, 179, 8), Color.FromArgb(99, 102, 241), Color.FromArgb(6, 182, 212), Color.FromArgb(244, 63, 94) };
    public static Color Hash(string s) { int h = 0; foreach (var ch in s ?? "") h = h * 31 + char.ToLowerInvariant(ch); return palette[Math.Abs(h % palette.Length)]; }
}

// One card in a list. Do maps an action name ("open" = click on the card) to what it does.
class Row
{
    public string Title = "", Sub = "", Glyph = "", Path;
    public long Size = -1;               // -1 = still measuring, -2 = don't show a size
    public Color Color = Theme.Blue;
    public bool Header, Tall;
    public string[] Actions = new string[0];
    public Dictionary<string, Action> Do = new Dictionary<string, Action>();
    public object Data;
}

// Smooth, custom-drawn scrolling list of cards.
class RowList : Panel
{
    public List<Row> Rows = new List<Row>();
    List<Tuple<Rectangle, Row, string>> hits = new List<Tuple<Rectangle, Row, string>>();
    Row hover; string hoverAct;
    Font fTitle, fSub, fSize, fPill, fHead;
    public RowList()
    {
        DoubleBuffered = true; AutoScroll = true; BackColor = Theme.Bg; Dock = DockStyle.Fill;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        Scroll += delegate { Invalidate(); };
        MouseWheel += delegate { Invalidate(); };
    }
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        fTitle = new Font(Font.FontFamily, 10.5f, FontStyle.Bold); fSub = new Font(Font.FontFamily, 9f);
        fSize = new Font(Font.FontFamily, 11f, FontStyle.Bold); fPill = new Font(Font.FontFamily, 9f, FontStyle.Bold);
        fHead = new Font(Font.FontFamily, 12f, FontStyle.Bold);
    }
    int H(Row r) { return r.Header ? 44 : r.Tall ? 92 : 68; }
    public void SetRows(List<Row> rows) { Rows = rows; AutoScrollPosition = new Point(0, 0); Relayout(); }
    public void Relayout() { AutoScrollMinSize = new Size(0, Rows.Sum(r => H(r) + 8) + 24); Invalidate(); }
    public void SortBySize()
    {
        Rows = Rows.OrderByDescending(r => r.Size == -1 ? -1 : r.Size).ToList(); Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (fTitle == null) OnFontChanged(EventArgs.Empty);
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor); hits.Clear();
        int y = 12 + AutoScrollPosition.Y, x = 20, w = ClientSize.Width - 40;
        long max = Math.Max(1, Rows.Where(r => !r.Header).Select(r => r.Size).DefaultIfEmpty(1).Max());
        foreach (var r in Rows)
        {
            int h = H(r);
            if (y + h < 0 || y > ClientSize.Height) { y += h + 8; continue; }
            if (r.Header)
            {
                TextRenderer.DrawText(g, r.Title, fHead, new Point(x + 2, y + 16), Theme.Text);
                if (r.Sub != "") { var sz = TextRenderer.MeasureText(r.Sub, fSub); TextRenderer.DrawText(g, r.Sub, fSub, new Point(x + w - sz.Width, y + 20), Theme.Sub); }
                y += h + 8; continue;
            }
            var rect = new Rectangle(x, y, w, h);
            bool hov = r == hover;
            Theme.Fill(g, new RectangleF(rect.X, rect.Y + 2, rect.Width, rect.Height), 12, Color.FromArgb(hov ? 22 : 10, 30, 41, 59)); // soft shadow
            Theme.Fill(g, rect, 12, hov ? Color.FromArgb(250, 251, 255) : Theme.Card);
            Theme.Stroke(g, rect, 12, hov ? Color.FromArgb(191, 210, 250) : Theme.Border);
            if (r.Do.ContainsKey("open")) hits.Add(Tuple.Create(rect, r, "open"));

            // icon tile
            var tile = new RectangleF(x + 14, y + (h - 40) / 2f, 40, 40);
            using (var lg = new LinearGradientBrush(tile, ControlPaint.Light(r.Color, 0.25f), r.Color, 45f)) using (var p = Theme.Round(tile, 10)) g.FillPath(lg, p);
            TextRenderer.DrawText(g, r.Glyph, fTitle, Rectangle.Round(tile), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // action pills, right to left
            int px = x + w - 14;
            for (int i = r.Actions.Length - 1; i >= 0; i--)
            {
                var a = r.Actions[i]; var ts = TextRenderer.MeasureText(a, fPill);
                var pr = new Rectangle(px - ts.Width - 24, y + (h - 30) / 2, ts.Width + 24, 30); px = pr.X - 8;
                bool danger = a.StartsWith("Delete") || a.StartsWith("Empty") || a.StartsWith("Clean") || a == "Uninstall";
                bool ph = hov && hoverAct == a;
                Color bg = danger ? (ph ? Theme.Red : Theme.RedSoft) : i == 0 ? (ph ? Theme.Indigo : Theme.Blue) : (ph ? Color.FromArgb(241, 245, 249) : Theme.Card);
                Color fg = danger ? (ph ? Color.White : Theme.Red) : i == 0 ? Color.White : Theme.Text;
                Theme.Fill(g, pr, 15, bg); if (i != 0 && !danger) Theme.Stroke(g, pr, 15, Theme.Border);
                TextRenderer.DrawText(g, a, fPill, pr, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                hits.Insert(0, Tuple.Create(pr, r, a));
            }

            // size + share bar
            int sizeW = 130, sx = px - sizeW;
            if (r.Size != -2)
            {
                var st = r.Size < 0 ? "measuring..." : App.Fmt(r.Size);
                TextRenderer.DrawText(g, st, r.Size < 0 ? fSub : fSize, new Rectangle(sx, y + h / 2 - 22, sizeW - 10, 22), r.Size < 0 ? Theme.Sub : Theme.Text, TextFormatFlags.Right | TextFormatFlags.Bottom);
                var bar = new RectangleF(sx + 20, y + h / 2 + 5, sizeW - 30, 6);
                Theme.Fill(g, bar, 3, Theme.Track);
                if (r.Size > 0) Theme.Fill(g, new RectangleF(bar.X, bar.Y, Math.Max(6, bar.Width * (float)r.Size / max), bar.Height), 3, r.Color);
            }
            else sx = px;

            // text
            int tx = x + 68, tw = sx - tx - 10;
            if (r.Tall)
            {
                TextRenderer.DrawText(g, r.Title, fTitle, new Rectangle(tx, y + 12, tw, 22), Theme.Text, TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, r.Sub, fSub, new Rectangle(tx, y + 36, tw, h - 42), Theme.Sub, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(g, r.Title, fTitle, new Rectangle(tx, y + 13, tw, 22), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, r.Sub, fSub, new Rectangle(tx, y + 37, tw, 20), Theme.Sub, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            y += h + 8;
        }
        if (Rows.Count == 0) TextRenderer.DrawText(g, "Nothing here.", fSub, new Point(24, 24), Theme.Sub);
    }
    Tuple<Rectangle, Row, string> Hit(Point p) { return hits.FirstOrDefault(t => t.Item1.Contains(p)); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var h = Hit(e.Location); var nr = h == null ? null : h.Item2; var na = h == null ? null : h.Item3;
        if (nr != hover || na != hoverAct) { hover = nr; hoverAct = na; Cursor = h != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = null; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e); Focus();
        var h = Hit(e.Location); Action a;
        if (h != null && h.Item2.Do.TryGetValue(h.Item3, out a)) a();
    }
}

// Rounded button used in the top bar.
class Pill : Control
{
    public Color Fill = Color.FromArgb(40, 255, 255, 255), Fore = Color.White; bool hov;
    public Pill(string t) { Text = t; DoubleBuffered = true; Height = 34; Cursor = Cursors.Hand; SetStyle(ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Fit(); }
    public void Fit() { Width = TextRenderer.MeasureText(Text, new Font(Font, FontStyle.Bold)).Width + 32; Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
    protected override void OnMouseEnter(EventArgs e) { hov = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hov = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.Fill(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f, hov ? Color.FromArgb(Math.Min(255, Fill.A + 50), Fill) : Fill);
        using (var f = new Font(Font, FontStyle.Bold)) TextRenderer.DrawText(e.Graphics, Text, f, ClientRectangle, Fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// Gradient top bar.
class AppBar : Panel
{
    public AppBar() { DoubleBuffered = true; Dock = DockStyle.Top; Height = 60; }
    protected override void OnPaint(PaintEventArgs e)
    {
        using (var b = new LinearGradientBrush(ClientRectangle, Theme.Indigo, Color.FromArgb(14, 165, 233), 0f)) e.Graphics.FillRectangle(b, ClientRectangle);
    }
}

// Stacked usage bar; click a colour to open that group.
class UsageBar : Control
{
    public List<Tuple<Color, long, int>> Parts = new List<Tuple<Color, long, int>>(); public long Total;
    public event Action<int> PartClicked;
    List<Tuple<RectangleF, int>> segs = new List<Tuple<RectangleF, int>>(); int hov = -1;
    ToolTip tip = new ToolTip();
    public Func<int, string> Describe;
    public UsageBar() { DoubleBuffered = true; Height = 40; Dock = DockStyle.Top; BackColor = Theme.Bg; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor); segs.Clear();
        var r = new RectangleF(20, 6, Width - 40, 26);
        using (var path = Theme.Round(r, 13))
        {
            using (var bg = new SolidBrush(Theme.Track)) g.FillPath(bg, path);
            if (Total <= 0) return;
            g.SetClip(path); float x = r.X;
            foreach (var p in Parts)
            {
                float w = (float)((double)p.Item2 / Total * r.Width);
                var seg = new RectangleF(x, r.Y, w, r.Height);
                using (var b = new SolidBrush(p.Item3 == hov ? ControlPaint.Light(p.Item1, 0.4f) : p.Item1)) g.FillRectangle(b, x, r.Y, w + 1, r.Height);
                using (var sep = new Pen(Color.FromArgb(120, 255, 255, 255), 2)) g.DrawLine(sep, x + w, r.Y, x + w, r.Bottom);
                segs.Add(Tuple.Create(seg, p.Item3)); x += w;
            }
            g.ResetClip();
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var s = segs.FirstOrDefault(t => t.Item1.Contains(e.Location)); int n = s == null ? -1 : s.Item2;
        if (n != hov) { hov = n; Cursor = n >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); tip.SetToolTip(this, n >= 0 && Describe != null ? Describe(n) : ""); }
    }
    protected override void OnMouseLeave(EventArgs e) { hov = -1; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e) { if (hov >= 0 && PartClicked != null) PartClicked(hov); }
}

// Pretty progress bar at the bottom of the window.
class Progress : Control
{
    public double Value; public string Title = "", Detail = "", RightText = ""; public bool Finished;
    int phase; Timer anim = new Timer { Interval = 30 };
    public Progress()
    {
        DoubleBuffered = true; Height = 78; Visible = false; Dock = DockStyle.Bottom;
        anim.Tick += delegate { phase = (phase + 1) % 28; Invalidate(); };
    }
    public void Begin(string title) { Title = title; Detail = ""; RightText = ""; Value = 0; Finished = false; Visible = true; anim.Start(); }
    public void End(string title, string detail) { Title = title; Detail = detail; RightText = ""; Value = 1; Finished = true; Invalidate(); anim.Stop(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        using (var top = new Pen(Theme.Border)) g.DrawLine(top, 0, 0, Width, 0);
        using (var tf = new Font(Font.FontFamily, 10.5f, FontStyle.Bold)) using (var df = new Font(Font.FontFamily, 9f))
        {
            TextRenderer.DrawText(g, Title, tf, new Point(20, 10), Theme.Text);
            var pct = Finished ? "100%" : ((int)(Value * 100)) + "%";
            var sz = TextRenderer.MeasureText(pct, tf);
            TextRenderer.DrawText(g, pct, tf, new Point(Width - 20 - sz.Width, 10), Finished ? Theme.Green : Theme.Blue);
            if (RightText != "") { var rs = TextRenderer.MeasureText(RightText, df); TextRenderer.DrawText(g, RightText, df, new Point(Width - 30 - sz.Width - rs.Width, 12), Theme.Sub); }
            TextRenderer.DrawText(g, Detail, df, new Rectangle(20, 54, Width - 40, 18), Theme.Sub, TextFormatFlags.EndEllipsis | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
        }
        var track = new RectangleF(20, 35, Width - 40, 14);
        Theme.Fill(g, track, 7, Theme.Track);
        // while working, always show at least a sliver so the stripes are visible
        float w = (float)(track.Width * Math.Max(Finished ? 1 : 0.03, Math.Min(1, Value)));
        var fill = new RectangleF(track.X, track.Y, w, track.Height);
        using (var fp = Theme.Round(fill, 7))
        {
            var c1 = Finished ? Color.FromArgb(34, 197, 94) : Color.FromArgb(32, 201, 151);
            var c2 = Finished ? Theme.Green : Theme.Indigo;
            using (var fb = new LinearGradientBrush(track, c1, c2, 0f)) g.FillPath(fb, fp);
            if (!Finished)
            {
                g.SetClip(fp);
                using (var sp = new Pen(Color.FromArgb(60, 255, 255, 255), 7))
                    for (float x = track.X - 30 + phase; x < fill.Right + 20; x += 28) g.DrawLine(sp, x, track.Bottom + 2, x + 14, track.Y - 2);
                g.ResetClip();
            }
        }
    }
}
