namespace SCSPMusicPlayer;

// Pure layout calculations, shared with the non-Windows self-test project.
internal readonly record struct SongGridLayout(int Columns, int Rows, int Height, int Viewport, int Count)
{
    public const int Padding = 8, CellWidth = 172, CellHeight = 193, Margin = 5;
    public const int TileWidth = 162, TileHeight = 183;
    public int MaxOffset => Math.Max(0, Height - Viewport);
    public static SongGridLayout Create(int width, int height, int count)
    {
        int columns = Math.Max(1, (width - 2 * Padding) / CellWidth);
        int rows = count == 0 ? 0 : 1 + (count - 1) / columns;
        return new(columns, rows, rows == 0 ? 0 : 2 * Padding + rows * CellHeight, Math.Max(0, height), count);
    }
    public (int First, int End) Visible(int offset, int clipTop, int clipBottom)
    {
        if (Count == 0 || clipBottom <= clipTop) return (0, 0);
        int firstRow = Math.Clamp((offset + clipTop - Padding) / CellHeight, 0, Rows);
        int lastRow = Math.Clamp((offset + clipBottom - 1 - Padding) / CellHeight + 1, 0, Rows);
        return (Math.Min(Count, firstRow * Columns), Math.Min(Count, lastRow * Columns));
    }
    public int Hit(int x, int y, int offset)
    {
        int xx = x - Padding, yy = y + offset - Padding;
        if (xx < 0 || yy < 0) return -1;
        int col = xx / CellWidth, row = yy / CellHeight;
        if (col >= Columns || row >= Rows || xx % CellWidth < Margin || xx % CellWidth >= Margin + TileWidth || yy % CellHeight < Margin || yy % CellHeight >= Margin + TileHeight) return -1;
        int index = row * Columns + col;
        return index < Count ? index : -1;
    }
    public int OffsetFor(int index, int current)
    {
        if (index < 0 || index >= Count) return Math.Clamp(current, 0, MaxOffset);
        int top = Padding + index / Columns * CellHeight + Margin;
        int bottom = top + TileHeight;
        if (top < current) current = top;
        else if (bottom > current + Viewport) current = Viewport < TileHeight ? top : bottom - Viewport;
        return Math.Clamp(current, 0, MaxOffset);
    }
}
