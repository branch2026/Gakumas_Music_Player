using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace SCSPMusicPlayer;

// The scroll bar changes a logical offset, never the position of child cards.
// Only one owner-drawn, double-buffered canvas is painted.
internal sealed class SongGrid : UserControl
{
    readonly Canvas canvas;
    readonly GridScrollBar bar;
    readonly System.Windows.Forms.Timer scrollTimer = new() { Interval = 15 };
    IReadOnlyList<Song> items = Array.Empty<Song>();
    SongGridLayout layout;
    int offset, selected = -1;
    double position, target;
    long lastTick;
    bool arranging, syncingBar, shuttingDown;
    Size lastSize = new(-1, -1);
    IReadOnlyList<Song>? library;
    CancellationTokenSource? preload;
    readonly Dictionary<string, Bitmap?> images = new(StringComparer.OrdinalIgnoreCase);
    const int ThumbnailSize = 154, BatchSize = 8;
    public event Action<Song>? SongSelected;
    public event Action<Song>? SongClicked;
    public event Action<Song>? SongActivated;

    public SongGrid()
    {
        AutoScroll = false;
        TabStop = false;
        BackColor = Color.FromArgb(235,237,240);
        canvas = new Canvas(this) { BackColor = BackColor, TabStop = true };
        bar = new GridScrollBar(this) { TabStop = false, Visible = false };
        Controls.Add(canvas);
        Controls.Add(bar);
        bar.Scroll += (_, e) => NativeScroll(e.NewValue);
        bar.ValueChanged += (_,_) => NativeScroll(bar.Value);
        scrollTimer.Tick += (_,_) => AnimateScroll();
        Arrange(false);
    }
    // Search changes only the visible list; thumbnails belong to the full imported library.
    public void SetSongs(IReadOnlyList<Song> allSongs, IReadOnlyList<Song> songs)
    {
        CancelAnimation();
        items = songs.ToArray();
        selected = -1;
        offset = 0;
        position = target = 0;
        bool newLibrary = !ReferenceEquals(library, allSongs);
        library = allSongs;
        Arrange(false);
        if (newLibrary) StartPreload(allSongs);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (canvas is not null && bar is not null) Arrange(true);
    }
    void Arrange(bool preserveAnchor)
    {
        if (arranging || IsDisposed || shuttingDown) return;
        if (preserveAnchor && lastSize == ClientSize && layout.Count == items.Count) return;
        lastSize = ClientSize;
        CancelAnimation();
        arranging = true;
        try
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            var next = SongGridLayout.Create(w, h, items.Count);
            bool scroll = next.MaxOffset > 0;
            int barWidth = scroll ? SystemInformation.VerticalScrollBarWidth : 0;
            int cw = Math.Max(0, w - barWidth);
            next = SongGridLayout.Create(cw, h, items.Count);
            if (preserveAnchor && layout.MaxOffset > 0 && offset == layout.MaxOffset)
                offset = next.MaxOffset;
            else if (preserveAnchor && layout.Columns > 0 && layout.Columns != next.Columns)
            {
                int oldRow = offset / SongGridLayout.CellHeight;
                int anchor = oldRow * layout.Columns;
                offset = anchor / next.Columns * SongGridLayout.CellHeight + offset % SongGridLayout.CellHeight;
            }
            layout = next;
            offset = Math.Clamp(offset, 0, layout.MaxOffset);
            position = target = offset;
            canvas.SetBounds(0, 0, cw, h);
            bar.SetBounds(cw, 0, barWidth, h);
            bar.Minimum = 0;
            bar.Maximum = layout.MaxOffset + Math.Max(1, h) - 1;
            bar.LargeChange = Math.Max(1, h);
            bar.SmallChange = Math.Min(SongGridLayout.CellHeight / 3, bar.LargeChange);
            bar.Value = offset;
            bar.Visible = scroll;
        }
        finally { arranging = false; }
        canvas.Invalidate();
    }
    // Native scrollbar input is immediate; only mouse-wheel input is animated.
    void NativeScroll(int value)
    {
        if (arranging || syncingBar || shuttingDown) return;
        CancelAnimation();
        position = target = Math.Clamp(value, 0, layout.MaxOffset);
        ApplyOffset((int)position, false);
    }
    void CancelAnimation()
    {
        if (shuttingDown) return;
        scrollTimer.Stop();
        position = target = offset;
    }
    void ApplyOffset(int value, bool updateBar = true)
    {
        int next = Math.Clamp(value, 0, layout.MaxOffset);
        if (updateBar && bar.Value != next)
        {
            syncingBar = true;
            try { bar.Value = next; }
            finally { syncingBar = false; }
        }
        if (offset == next) return;
        offset = next;
        canvas.Invalidate();
    }
    void ScrollTo(int value)
    {
        CancelAnimation();
        position = target = Math.Clamp(value, 0, layout.MaxOffset);
        ApplyOffset((int)position);
    }
    void Wheel(int delta)
    {
        if (shuttingDown || !Enabled || layout.MaxOffset == 0) return;
        double distance = SmoothScroll.WheelDistance(delta, SystemInformation.MouseWheelScrollLines, layout.Viewport);
        if (distance == 0) return;
        target = SmoothScroll.WheelTarget(position, target, distance, layout.MaxOffset);
        if (!scrollTimer.Enabled)
        {
            lastTick = Stopwatch.GetTimestamp();
            scrollTimer.Start();
        }
    }
    void AnimateScroll()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = Stopwatch.GetElapsedTime(lastTick, now).TotalMilliseconds;
        lastTick = now;
        position = SmoothScroll.Advance(position, target, elapsed);
        ApplyOffset((int)Math.Round(position));
        if (position == target) scrollTimer.Stop();
    }
    void Choose(int index, bool activate, bool reveal = false, bool mouseClick = false)
    {
        if (!Enabled || index < 0 || index >= items.Count) return;
        selected = index;
        if (reveal) ScrollTo(layout.OffsetFor(index, offset));
        canvas.Invalidate();
        var song = items[index];
        // A single mouse click can switch an active playback; keyboard navigation stays selection-only.
        if (mouseClick) SongClicked?.Invoke(song);
        else SongSelected?.Invoke(song);
        if (activate) SongActivated?.Invoke(song);
    }
    // Worker creates detached, exact-size images. Only the UI thread owns the cache.
    static Bitmap? DecodeThumbnail(string path)
    {
        Bitmap? bitmap = null;
        try
        {
            using var source = Image.FromFile(path);
            bitmap = new Bitmap(ThumbnailSize, ThumbnailSize, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(bitmap);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(source, new Rectangle(0, 0, ThumbnailSize, ThumbnailSize), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
            return bitmap;
        }
        catch { bitmap?.Dispose(); return null; }
    }
    async void StartPreload(IReadOnlyList<Song> songs)
    {
        preload?.Cancel();
        ClearImages();
        var run = new CancellationTokenSource();
        preload = run;
        try
        {
            var paths = songs.Select(s => s.Cover).OfType<string>()
                .Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            for (int start = 0; start < paths.Length && !run.IsCancellationRequested; start += BatchSize)
            {
                int first = start, end = Math.Min(start + BatchSize, paths.Length);
                var batch = await Task.Run(() =>
                {
                    var result = new List<(string Path, Bitmap? Image)>(end - first);
                    for (int i = first; i < end && !run.IsCancellationRequested; i++)
                        result.Add((paths[i], DecodeThumbnail(paths[i])));
                    return result;
                });
                if (shuttingDown || run.IsCancellationRequested || !ReferenceEquals(preload, run))
                {
                    foreach (var entry in batch) entry.Image?.Dispose();
                    break;
                }
                foreach (var entry in batch) images.Add(entry.Path, entry.Image);
                // Do not request a redraw for off-screen thumbnails.
                var (visibleFirst, visibleEnd) = layout.Visible(offset, 0, canvas.ClientSize.Height);
                for (int i = visibleFirst; i < visibleEnd; i++)
                {
                    if (batch.Any(b => string.Equals(b.Path, items[i].Cover, StringComparison.OrdinalIgnoreCase)))
                    { canvas.Invalidate(); break; }
                }
            }
        }
        catch (Exception ex) { Debug.WriteLine("Thumbnail preload: " + ex.Message); }
        finally
        {
            if (ReferenceEquals(preload, run))
            {
                preload = null;
                if (!shuttingDown) canvas.Invalidate();
            }
            run.Dispose();
        }
    }
    void ClearImages()
    {
        foreach (var image in images.Values) image?.Dispose();
        images.Clear();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && !shuttingDown)
        {
            shuttingDown = true;
            preload?.Cancel();
            scrollTimer.Stop();
            scrollTimer.Dispose();
            ClearImages();
        }
        base.Dispose(disposing);
    }
    void Draw(Graphics g, Rectangle clip)
    {
        var (first, end) = layout.Visible(offset, clip.Top, clip.Bottom);
        using var tileBrush = new SolidBrush(Color.White);
        using var missingBrush = new SolidBrush(Color.FromArgb(214,221,230));
        using var selectedPen = new Pen(SystemColors.Highlight, 2);
        for (int i = first; i < end; i++)
        {
            int x = SongGridLayout.Padding + i % layout.Columns * SongGridLayout.CellWidth + SongGridLayout.Margin;
            int y = SongGridLayout.Padding + i / layout.Columns * SongGridLayout.CellHeight + SongGridLayout.Margin - offset;
            var tile = new Rectangle(x,y,SongGridLayout.TileWidth,SongGridLayout.TileHeight);
            if (!clip.IntersectsWith(tile)) continue;
            g.FillRectangle(tileBrush,tile);
            var art = new Rectangle(x+4,y+4,ThumbnailSize,ThumbnailSize);
            Bitmap? im = null;
            var path = items[i].Cover;
            bool loading = !string.IsNullOrEmpty(path) && !images.TryGetValue(path, out im) && preload is not null;
            if (im is not null) g.DrawImageUnscaled(im,art.X,art.Y);
            else
            {
                g.FillRectangle(missingBrush,art);
                TextRenderer.DrawText(g,loading ? "封面加载中…" : "♫\n暂无封面",canvas.Font,art,Color.DimGray,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);
            }
            TextRenderer.DrawText(g,items[i].Title,canvas.Font,new Rectangle(x+5,y+161,152,20),Color.Black,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);
            if (i == selected) g.DrawRectangle(selectedPen,x+1,y+1,tile.Width-3,tile.Height-3);
        }
    }
    sealed class GridScrollBar : VScrollBar
    {
        readonly SongGrid owner;
        public GridScrollBar(SongGrid owner) => this.owner = owner;
        protected override void WndProc(ref Message m)
        {
            // Cancel wheel inertia as soon as the native thumb/track is pressed.
            if (m.Msg == 0x0201) owner?.CancelAnimation(); // WM_LBUTTONDOWN
            base.WndProc(ref m);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            owner.Wheel(e.Delta);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
        }
    }
    sealed class Canvas : Control
    {
        readonly SongGrid owner;
        public Canvas(SongGrid owner)
        {
            this.owner = owner;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Opaque|ControlStyles.Selectable|ControlStyles.StandardClick|ControlStyles.StandardDoubleClick,true);
            Cursor = Cursors.Default;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            // Opaque canvas: clear every dirty pixel before drawing, including gaps.
            using var background = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(background,e.ClipRectangle);
            owner.Draw(e.Graphics,e.ClipRectangle);
            base.OnPaint(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = owner.layout.Hit(e.X,e.Y,owner.offset)>=0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { owner.CancelAnimation(); Focus(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) owner.Choose(owner.layout.Hit(e.X,e.Y,owner.offset),false,mouseClick:true);
            base.OnMouseClick(e);
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) owner.Choose(owner.layout.Hit(e.X,e.Y,owner.offset),true);
            base.OnMouseDoubleClick(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            owner.Wheel(e.Delta);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
        }
        protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter || base.IsInputKey(keyData);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (owner.items.Count == 0) { base.OnKeyDown(e); return; }
            int i = owner.selected < 0 ? 0 : owner.selected;
            switch(e.KeyCode)
            {
                case Keys.Left: i--; break;
                case Keys.Right: i++; break;
                case Keys.Up: i-=owner.layout.Columns; break;
                case Keys.Down: i+=owner.layout.Columns; break;
                case Keys.Home: i=0; break;
                case Keys.End: i=owner.items.Count-1; break;
                case Keys.PageUp: owner.ScrollTo(owner.offset-owner.layout.Viewport); e.Handled=true; return;
                case Keys.PageDown: owner.ScrollTo(owner.offset+owner.layout.Viewport); e.Handled=true; return;
                case Keys.Enter: owner.Choose(i,true,true); e.Handled=true; return;
                default: base.OnKeyDown(e); return;
            }
            owner.Choose(Math.Clamp(i,0,owner.items.Count-1),false,true); e.Handled=true;
        }
    }
}
