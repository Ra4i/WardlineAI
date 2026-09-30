namespace WardlineAI.Maui.Controls.Charts;

public sealed class BarChartDrawable(IReadOnlyList<(DateOnly Date, double Value)> points, double max) : IDrawable
{
    private const float Spacing = 4f;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (points.Count == 0)
        {
            return;
        }

        canvas.FillColor = ChartTheme.Accent;

        var width = Math.Max(2f, (dirtyRect.Width - Spacing * (points.Count - 1)) / points.Count);

        for (var i = 0; i < points.Count; i++)
        {
            var t = max > 0 ? Math.Clamp((float)(points[i].Value / max), 0f, 1f) : 0f;
            var height = Math.Max(t * dirtyRect.Height, 2f);

            var x = dirtyRect.Left + i * (width + Spacing);
            var y = dirtyRect.Bottom - height;

            canvas.FillRoundedRectangle(x, y, width, height, Math.Min(3f, width / 2));
        }
    }
}
