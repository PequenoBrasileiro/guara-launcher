using System.Globalization;

namespace Guara;

sealed class HistoryGraph(string color, double? scale = null) : FrameworkElement
{
    IReadOnlyCollection<double> points = Array.Empty<double>();

    public void Update(IReadOnlyCollection<double> values)
    {
        points = values;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        double width = ActualWidth, height = ActualHeight;
        if (width <= 1 || height <= 1) return;
        var guide = new Pen(Paint("Border"), 1);
        for (int i = 1; i <= 3; i++)
        {
            double y = height * i / 4;
            drawing.DrawLine(guide, new Point(0, y), new Point(width, y));
        }
        if (points.Count < 2)
        {
            var label = new FormattedText(points.Count == 0 ? "Aguardando amostras" : "Coletando amostras",
                CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11,
                Paint("Muted"), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            drawing.DrawRectangle(Paint("Surface"), null, new Rect(new Point(6, height / 2 - 9), new Size(label.Width + 10, 18)));
            drawing.DrawText(label, new Point(11, height / 2 - 8));
            return;
        }
        double top = Math.Max(1, scale ?? points.Max() * 1.1);
        var line = new StreamGeometry();
        using (var geometry = line.Open())
        {
            int index = 0;
            foreach (double value in points)
            {
                var point = new Point(index * width / (points.Count - 1), height - Math.Clamp(value / top, 0, 1) * (height - 4) - 2);
                if (index++ == 0) geometry.BeginFigure(point, false, false);
                else geometry.LineTo(point, true, false);
            }
        }
        drawing.DrawGeometry(null, new Pen(Paint(color), 1.8), line);
    }
}
