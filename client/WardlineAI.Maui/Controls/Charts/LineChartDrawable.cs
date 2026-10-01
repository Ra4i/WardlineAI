namespace WardlineAI.Maui.Controls.Charts;

public sealed class LineChartDrawable(
    IReadOnlyList<IReadOnlyList<(DateOnly Date, int Value)>> segments,
    int min,
    int max) : IDrawable
{
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        var total = segments.Sum(segment => segment.Count);

        if (total == 0)
        {
            return;
        }

        // Keep the stroke and end dots inside the view instead of clipped at its edge.
        const float Inset = 4f;
        dirtyRect = new RectF(
            dirtyRect.Left + Inset, dirtyRect.Top + Inset, dirtyRect.Width - 2 * Inset, dirtyRect.Height - 2 * Inset);

        var span = Math.Max(1, total - 1);
        var index = 0;

        canvas.StrokeColor = ChartTheme.Accent;
        canvas.StrokeSize = 3;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.FillColor = ChartTheme.Accent;

        foreach (var segment in segments)
        {
            if (segment.Count == 1)
            {
                var point = Locate(segment[0].Value, index, span, dirtyRect);

                canvas.FillCircle(point.X, point.Y, 4);
                index++;

                continue;
            }

            var path = new PathF();

            for (var i = 0; i < segment.Count; i++)
            {
                var point = Locate(segment[i].Value, index, span, dirtyRect);

                if (i == 0)
                {
                    path.MoveTo(point.X, point.Y);
                }
                else
                {
                    path.LineTo(point.X, point.Y);
                }

                index++;
            }

            canvas.DrawPath(path);
        }
    }

    private PointF Locate(int value, int index, int span, RectF rect)
    {
        var x = rect.Left + rect.Width * index / span;

        var t = max > min ? (float)(value - min) / (max - min) : 0.5f;
        var y = rect.Bottom - Math.Clamp(t, 0f, 1f) * rect.Height;

        return new PointF(x, y);
    }
}
