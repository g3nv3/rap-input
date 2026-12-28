using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public class Overlay : Form
{
    private const int NoActivate = 0x08000000;
    private const int ToolWindow = 0x00000080;
    private const int MouseActivateMessage = 0x0021;
    private const int MouseActivateWithoutFocus = 3;
    private const int PanelWidth = 346;
    private const int BarHeight = 58;

    private static readonly Color CanvasColor = Color.FromArgb(29, 33, 42);
    private static readonly Color BorderColor = Color.FromArgb(67, 76, 96);
    private static readonly Color Accent = Color.FromArgb(182, 230, 215);
    private static readonly Color TextColor = Color.FromArgb(241, 245, 251);
    private static readonly Color Muted = Color.FromArgb(171, 183, 199);
    private static readonly Color ButtonColor = Color.FromArgb(43, 50, 64);
    private static readonly Color HoverColor = Color.FromArgb(55, 66, 84);

    private readonly float[] waveform = new float[31];
    private readonly Font timerFont = new Font("Consolas", 14, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font labelFont = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font transcriptFont = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly ToolTip tip = new ToolTip { ShowAlways = true };
    private Rectangle workArea;
    private float scale = 1;
    private string transcript = String.Empty;
    private string duration = "00:00";
    private bool expanded;
    private bool isFinishing;
    private int hover;
    private int pressed;
    private float scrollAboveEnd;

    public event Action Cancelled;
    public event Action Confirmed;

    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        // HWND_TOPMOST is applied only with SWP_NOACTIVATE when showing.
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = CanvasColor;
        Text = "Echo Dictation";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= NoActivate | ToolWindow;
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == MouseActivateMessage)
        {
            message.Result = (IntPtr)MouseActivateWithoutFocus;
            return;
        }
        base.WndProc(ref message);
    }

    public void OpenAt(Rectangle workingArea)
    {
        workArea = workingArea;
        scale = ReadScale(workingArea);
        expanded = true;
        isFinishing = false;
        hover = pressed = 0;
        transcript = String.Empty;
        duration = "00:00";
        scrollAboveEnd = 0;
        Array.Clear(waveform, 0, waveform.Length);
        PositionPanel();
        SetWindowPos(Handle,new IntPtr(-1),Left,Top,Width,Height,0x0010 | 0x0040);
        Invalidate();
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    public void Dismiss()
    {
        if(IsHandleCreated) SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x0097);
    }

    public void UpdateState(string text, int seconds, float level, bool finishing)
    {
        transcript = text ?? String.Empty;
        seconds = Math.Max(0, seconds);
        duration = String.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
        isFinishing = finishing;
        Array.Copy(waveform, 1, waveform, 0, waveform.Length - 1);
        waveform[waveform.Length - 1] = Math.Max(0, Math.Min(1, level));
        Invalidate();
    }

    private int PreviewHeight
    {
        get { return expanded ? 154 : 0; }
    }

    private void PositionPanel()
    {
        Size size = new Size((int)Math.Round(PanelWidth * scale),
            (int)Math.Round((BarHeight + PreviewHeight) * scale));
        int left = workArea.Left + (workArea.Width - size.Width) / 2;
        int top = workArea.Bottom - size.Height - (int)Math.Round(36 * scale);
        Bounds = new Rectangle(left, top, size.Width, size.Height);
        using (GraphicsPath path = Rounded(new RectangleF(0, 0, size.Width, size.Height), 21 * scale))
        {
            Region previous = Region;
            Region = new Region(path);
            if (previous != null) previous.Dispose();
        }
    }

    private int ActionAt(Point point)
    {
        float x = point.X / scale;
        float y = point.Y / scale - PreviewHeight;
        if (y < 8 || y > BarHeight - 8) return 0;
        if (x >= 9 && x <= 52) return 1;
        if (x >= 56 && x <= 291) return 2;
        if (x >= 296 && x <= 338 && !isFinishing) return 3;
        return 0;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hit = ActionAt(e.Location);
        if (hover == hit) return;
        hover = hit;
        Cursor = hit == 0 ? Cursors.Default : Cursors.Hand;
        tip.SetToolTip(this, hit == 1 ? "Отменить диктовку" : hit == 2 ? "Показать или скрыть расшифровку" :
            hit == 3 ? "Вставить текст" : null);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = 0;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            pressed = ActionAt(e.Location);
            if (pressed != 0) Capture = true;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int action = ActionAt(e.Location);
        int original = pressed;
        pressed = 0;
        Capture = false;
        if (original != action) return;
        if (action == 1)
        {
            if (Cancelled != null) Cancelled();
        }
        else if (action == 2)
        {
            expanded = !expanded;
            scrollAboveEnd = 0;
            PositionPanel();
            Invalidate();
        }
        else if (action == 3 && Confirmed != null) Confirmed();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!expanded || e.Y / scale > PreviewHeight) return;
        scrollAboveEnd = Math.Max(0, scrollAboveEnd + 38 * e.Delta / 120f);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale, scale);
        float height = BarHeight + PreviewHeight;
        using (GraphicsPath outline = Rounded(new RectangleF(0.75f, 0.75f, PanelWidth - 1.5f, height - 1.5f), 21))
        using (Pen border = new Pen(BorderColor, 1.5f))
        {
            g.DrawPath(border, outline);
        }
        if (expanded) DrawPreview(g);
        DrawControls(g, PreviewHeight);
    }

    private void DrawPreview(Graphics g)
    {
        RectangleF viewport = new RectangleF(18, 38, PanelWidth - 36, PreviewHeight - 51);
        string text = transcript.Length == 0
            ? (isFinishing ? "Уточняю текст…" : "Слушаю…")
            : transcript;
        SizeF textSize = g.MeasureString(text, transcriptFont, (int)viewport.Width);
        float overflow = Math.Max(0, textSize.Height - viewport.Height);
        scrollAboveEnd = Math.Min(overflow, scrollAboveEnd);
        GraphicsState saved = g.Save();
        g.SetClip(viewport);
        using (Brush ink = new SolidBrush(transcript.Length == 0 ? Muted : TextColor))
            g.DrawString(text, transcriptFont, ink, new RectangleF(viewport.X,
                viewport.Y - overflow + scrollAboveEnd, viewport.Width, textSize.Height + 4));
        g.Restore(saved);
        using (Brush muted = new SolidBrush(Muted))
            g.DrawString("Расшифровка", labelFont, muted, 18, 15);
        using (Pen divider = new Pen(BorderColor))
            g.DrawLine(divider, 14, PreviewHeight, PanelWidth - 14, PreviewHeight);
    }

    private void DrawControls(Graphics g, float top)
    {
        float center = top + BarHeight / 2f;
        using (Brush cancel = new SolidBrush(hover == 1 ? HoverColor : ButtonColor))
        using (Brush confirm = new SolidBrush(isFinishing ? ButtonColor : hover == 3 ? Color.White : Accent))
        using (Brush tone = new SolidBrush(isFinishing ? Muted : TextColor))
        using (Brush live = new SolidBrush(Color.FromArgb(255, 131, 135)))
        using (Brush signal = new SolidBrush(expanded ? Accent : Muted))
        using (Brush highlight = new SolidBrush(HoverColor))
        using (Pen close = new Pen(TextColor, 1.8f))
        using (Pen check = new Pen(isFinishing ? Muted : CanvasColor, 1.9f))
        {
            close.StartCap = close.EndCap = LineCap.Round;
            check.StartCap = check.EndCap = LineCap.Round;
            check.LineJoin = LineJoin.Round;
            g.FillEllipse(cancel, 12, center - 17, 34, 34);
            g.DrawLine(close, 24, center - 5, 34, center + 5);
            g.DrawLine(close, 34, center - 5, 24, center + 5);
            g.FillEllipse(confirm, 300, center - 17, 34, 34);
            if (isFinishing)
                g.DrawArc(check, 311, center - 6, 12, 12, 20, 270);
            else
                g.DrawLines(check, new[] { new PointF(309, center), new PointF(315, center + 5), new PointF(325, center - 6) });
            if (hover == 2)
                using (GraphicsPath path = Rounded(new RectangleF(55, center - 16, 236, 32), 11))
                    g.FillPath(highlight, path);
            if (!isFinishing) g.FillEllipse(live, 65, center - 3, 6, 6);
            g.DrawString(isFinishing ? "Уточняю…" : duration, timerFont, tone, 78, center - 9);
            float waveStart = isFinishing ? 166 : 146;
            float barSpacing = isFinishing ? 3.7f : 4.35f;
            for (int i = 0; i < waveform.Length; i++)
            {
                float height = 3 + 25 * waveform[i];
                using (GraphicsPath bar = Rounded(new RectangleF(waveStart + i * barSpacing, center - height / 2, 2.4f, height), 1.2f))
                    g.FillPath(signal, bar);
            }
        }
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = radius * 2;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Icon MakeIcon()
    {
        using (Bitmap bitmap = new Bitmap(32, 32))
        using (Graphics g = Graphics.FromImage(bitmap))
        using (GraphicsPath plate = Rounded(new RectangleF(1, 1, 30, 30), 8))
        using (Brush background = new SolidBrush(CanvasColor))
        using (Pen mark = new Pen(Accent, 2.3f))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillPath(background, plate);
            mark.StartCap = mark.EndCap = LineCap.Round;
            float[] heights = { 6, 12, 19, 12, 6 };
            for (int i = 0; i < heights.Length; i++)
                g.DrawLine(mark, 8 + 4 * i, 16 - heights[i] / 2, 8 + 4 * i, 16 + heights[i] / 2);
            IntPtr handle = bitmap.GetHicon();
            try
            {
                using (Icon icon = Icon.FromHandle(handle)) return (Icon)icon.Clone();
            }
            finally { DestroyIcon(handle); }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timerFont.Dispose();
            labelFont.Dispose();
            transcriptFont.Dispose();
            tip.Dispose();
        }
        base.Dispose(disposing);
    }

    private static float ReadScale(Rectangle area)
    {
        NativeRect rect = new NativeRect { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom };
        try
        {
            uint x, y;
            if (GetDpiForMonitor(MonitorFromRect(ref rect, 2), 0, out x, out y) == 0 && x > 0) return x / 96f;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero)) return graphics.DpiX / 96f;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref NativeRect rect, int flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}

