using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static System.Math;

namespace DescentLab;

public sealed class Surface : FrameworkElement
{
    const int N = SurfaceSlice.N;
    const double HeightScale = .5;
    readonly Point[,] vertices = new Point[N + 1, N + 1];
    IReadOnlyList<PathPoint> path = Array.Empty<PathPoint>();
    SurfaceSlice? slice;
    public double CurrentZ => slice?.Z ?? double.NaN;
    readonly Brush[] shades = Enumerable.Range(0, 101).Select(Shade).ToArray();
    double angle = .35, tilt = .65, zoom = 1;
    Point last;
    DrawingGroup? layer;
    Size layerSize;
    readonly List<double> durations = new();
    public int Index { get; private set; }
    public double Elapsed { get; private set; }
    public double Duration(int step) => durations[step];

    public void Seek(int step)
    {
        Index = step;
        Advance(0);
    }

    public void Advance(double millisecondsIntoStep)
    {
        Elapsed = millisecondsIntoStep;
        if (slice == null) return;
        double z = path[Index].Z;
        if (Elapsed > 0 && Index + 1 < path.Count)
            z += (path[Index + 1].Z - z) * Elapsed / Duration(Index + 1);
        if (slice.Z != z)
        {
            slice.Update(z);
            layer = null;
        }
        InvalidateVisual();
    }
    Vector offset;

    public void SetData(Func<double, double, double, double> f, Result result)
    {
        Clear();
        path = result.Path;
        slice = new SurfaceSlice(f, result);
        durations.Add(0);
        for (int k = 1; k < path.Count; k++)
            durations.Add(Clamp(3200 * Abs(path[k].Delta) / slice.Span, 1, 350));
        Reset();
    }

    public void Clear()
    {
        path = Array.Empty<PathPoint>();
        slice = null;
        durations.Clear();
        Index = 0;
        Elapsed = 0;
        Refresh();
    }

    public void Refresh() { layer = null; InvalidateVisual(); }
    public void Reset(bool top = false)
    {
        angle = top ? 0 : .35;
        tilt = top ? PI / 2 : .65;
        offset = default;
        zoom = 1;
        Refresh();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        last = e.GetPosition(this);
        CaptureMouse();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured) return;
        var p = e.GetPosition(this);
        angle += (p.X - last.X) * .009;
        tilt = Clamp(tilt + (p.Y - last.Y) * .009, .12, PI / 2);
        last = p;
        Refresh();
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        SetZoom(zoom * Pow(1.12, e.Delta / 120.0), e.GetPosition(this));
        e.Handled = true;
    }

    void SetZoom(double value, Point anchor)
    {
        double next = Clamp(value, .5, 6);
        if (next == zoom) return;
        // При прокрутке оставляем под курсором ту же точку поверхности.
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var focus = anchor - center;
        offset = focus + (offset - focus) * (next / zoom);
        zoom = next;
        Refresh();
    }

    static Brush Shade(int i)
    {
        Color[] stops = [Color.FromRgb(54,116,209), Color.FromRgb(77,184,212),
            Color.FromRgb(96,203,175),Color.FromRgb(206,228,147),Color.FromRgb(255,209,111)];
        int k = Min(i / 25, 3);
        double t = i / 25.0 - k;
        byte Mix(byte a, byte b) => (byte)(a + (b - a) * t);
        var a = stops[k];
        var b = stops[k + 1];
        var brush = new SolidColorBrush(Color.FromRgb(Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B)));
        brush.Freeze();
        return brush;
    }

    void RenderSurface(DrawingContext dc, SurfaceSlice surface)
    {
        double low = surface.Low, range = surface.Range;
        var values = surface.Heights;
        double cos = Cos(angle), sin = Sin(angle);
        double width = Abs(cos) + Abs(sin);
        double scale = zoom * Min((ActualWidth - 116) / width,
            (ActualHeight - 64) / (width * Sin(tilt) + HeightScale * Cos(tilt)));
        Point Project(double x, double y, double height)
        {
            double u = (x - surface.X(N / 2)) / surface.Span;
            double v = (y - surface.Y(N / 2)) / surface.Span;
            double depth = -sin * u + cos * v;
            double elevation = ((height - low) / range - .5) * HeightScale;
            return new Point(ActualWidth / 2 + scale * (cos * u + sin * v),
                ActualHeight / 2 - scale * (depth * Sin(tilt) + elevation * Cos(tilt))) + offset;
        }
        project = Project;
        var grid = new Pen(new SolidColorBrush(Color.FromArgb(82, 27, 73, 109)), .65);
        var axis = new Pen(Brushes.SlateGray, 1);
        Point P(int i, int j, double height) => Project(surface.X(i), surface.Y(j), height);
        var labels = new List<Rect>();
        void Label(string s, Point p)
        {
            var text = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 12, Brushes.DarkSlateGray, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var bounds = new Rect(p.X-text.Width/2, p.Y-8, text.Width, text.Height);
            if (!new Rect(RenderSize).Contains(bounds) || labels.Any(r => r.IntersectsWith(bounds))) return;
            dc.DrawText(text, bounds.TopLeft);
            bounds.Inflate(3, 1);
            labels.Add(bounds);
        }
        int frontY = Cos(angle) >= 0 ? 0 : N;
        int frontX = Sin(angle) >= 0 ? N : 0;
        int backX = N - frontX, backY = N - frontY;
        for (int i = 0; i <= N; i += N / 4)
        {
            dc.DrawLine(grid, P(i, 0, low), P(i, N, low));
            dc.DrawLine(grid, P(0, i, low), P(N, i, low));
        }
        if (tilt < 1.38)
        {
            dc.DrawLine(axis, P(backX, backY, low), P(backX, backY, low + range));
            for (int i = 0; i <= 4; i++)
            {
                double z = low + range * (i / 4.0);
                dc.DrawLine(grid, P(backX, backY, z), P(frontX, backY, z));
                dc.DrawLine(grid, P(backX, backY, z), P(backX, frontY, z));
            }
        }
        for (int i = 0; i <= N; i++)
            for (int j = 0; j <= N; j++)
                vertices[i, j] = P(i, j, values[i, j]);

        // Обходим ячейки от дальних к ближним с учётом поворота камеры.
        for (int column = 0; column < N; column++)
            for (int row = 0; row < N; row++)
            {
                int i = backX == 0 ? column : N - 1 - column;
                int j = backY == 0 ? row : N - 1 - row;
                double a = values[i, j], b = values[i + 1, j], c = values[i + 1, j + 1], d = values[i, j + 1];
                double t = ((a - low) / range + (b - low) / range +
                            (c - low) / range + (d - low) / range) / 4;
                if (!double.IsFinite(t)) continue;
                var polygon = new StreamGeometry();
                using (var g = polygon.Open())
                {
                    g.BeginFigure(vertices[i, j], true, true);
                    g.LineTo(vertices[i + 1, j], true, false);
                    g.LineTo(vertices[i + 1, j + 1], true, false);
                    g.LineTo(vertices[i, j + 1], true, false);
                }
                dc.DrawGeometry(shades[Clamp((int)(t * 100), 0, 100)], grid, polygon);
            }
        // Названия осей имеют приоритет на небольшом графике.
        foreach (int i in new[] { N/2, 0, N, N/4, 3*N/4 })
        {
            Label((i == N / 2 ? "X = " : "") + $"{surface.X(i):G4}", P(i, frontY == 0 ? -3 : N + 3, low));
            if (i != frontY) Label((i == N / 2 ? "Y = " : "") + $"{surface.Y(i):G4}", P(frontX == 0 ? -5 : N + 5, i, low));
        }
        if (tilt < 1.38)
        {
            int sideX = Sin(angle) * Cos(angle) >= 0 ? backX : frontX;
            int sideY = sideX == backX ? frontY : backY;
            dc.DrawLine(axis, P(sideX, sideY, low), P(sideX, sideY, low + range));
            for (int i = 1; i <= 4; i++)
            {
                double z = low + range * (i / 4.0);
                Label($"{z:G4}", P(sideX, sideY, z) + new Vector(-24, 0));
            }
            Label("f", P(sideX, sideY, low + range) + new Vector(0, -14));
        }
    }

    Func<double, double, double, Point>? project;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (slice == null || ActualHeight < 80 || ActualWidth < 130 || !double.IsFinite(slice.Range)) return;
        if (layer == null || layerSize != RenderSize)
        {
            layer = new DrawingGroup();
            using (var context = layer.Open()) RenderSurface(context, slice);
            layer.Freeze();
            layerSize = RenderSize;
        }
        dc.DrawDrawing(layer);
        var route = new StreamGeometry();
        Point? start = null, current = null;
        var nodes = new List<Point>();
        using (var line = route.Open())
        {
            void Visit(double x, double y)
            {
                double height = slice.HeightAt(x, y);
                if (!double.IsFinite(height)) { current = null; return; }
                var point = project!(x, y, height);
                if (current == null) line.BeginFigure(point, false, false);
                else line.LineTo(point, true, false);
                current = point;
            }

            Visit(path[0].X, path[0].Y);
            start = current;
            int lastStep = Elapsed > 0 ? Min(Index + 1, path.Count - 1) : Index;
            for (int i = 1; i <= lastStep; i++)
            {
                var a = path[i - 1];
                var b = path[i];
                double fraction = i > Index ? Elapsed / Duration(i) : 1;
                double dx = (b.X - a.X) * fraction, dy = (b.Y - a.Y) * fraction;
                if (dx == 0 && dy == 0) continue;
                // Промежуточные точки повторяют рельеф даже при крупном шаге.
                int count = Max(1, (int)Ceiling(2 * N * (Abs(dx) + Abs(dy)) / slice.Span));
                for (int k = 1; k <= count; k++)
                    Visit(a.X + dx * k / count, a.Y + dy * k / count);
                if (current is Point node && (node - (nodes.Count == 0 ? start ?? node : nodes[^1])).Length >= 12)
                    nodes.Add(node);
            }
        }
        dc.DrawGeometry(null, new Pen(Brushes.White, 5) { LineJoin = PenLineJoin.Round }, route);
        dc.DrawGeometry(null, new Pen(Brushes.DarkOrange, 3) { LineJoin = PenLineJoin.Round }, route);
        var outline = new Pen(Brushes.White, 1.3);
        foreach (var node in nodes)
            if (current == null || (node - current.Value).Length >= 11)
                dc.DrawEllipse(Brushes.DarkOrange, outline, node, 3.2, 3.2);
        var rim = new Pen(Brushes.White, 2);
        if (start.HasValue) dc.DrawEllipse(Brushes.RoyalBlue, rim, start.Value, 7, 7);
        if (current.HasValue) dc.DrawEllipse(Brushes.SeaGreen, rim, current.Value, 5.5, 5.5);
    }
}
