namespace WardlineAI.Maui.Controls.Charts;

// Draws a mood trend as one or more connected runs of points — see
// ProgressCalculations.MoodSegments for why it is more than one list. A run
// with a single point draws as a dot; a run with more draws as a line through
// dots. Nothing connects across a break between runs, which is the whole
// point of splitting them in the first place: a gap in the diary must read as
// a gap on the chart, not as a smoothed-over line.
//
// Points are spaced evenly by their position in the flattened list rather than
// by true calendar distance — a deliberate simplification for a first custom
// chart. A ten-day gap and a one-day gap both read as "one step" here, which
// is honest about there being a break without pretending to a time axis this
// chart does not draw.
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
