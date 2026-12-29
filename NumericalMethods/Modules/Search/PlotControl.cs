using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;


namespace NumericalMethods.Newton;

public sealed class PlotControl : FrameworkElement {
  private static readonly Brush gray = new SolidColorBrush(Color.FromRgb(107, 114, 128));
  private static readonly Brush blue = new SolidColorBrush(Color.FromRgb(9, 105, 218));
  private static readonly Brush red = new SolidColorBrush(Color.FromRgb(220, 38, 38));
  private static readonly Brush teal = new SolidColorBrush(Color.FromRgb(13, 148, 136));
  private static readonly Pen gridPen = pen(new SolidColorBrush(Color.FromRgb(229, 231, 235)), 1);
  private static readonly Pen axisPen = pen(gray, 1);
  private static readonly Pen tangentPen = pen(Brushes.DarkOrange, 2);
  private static readonly Pen projectionPen = pen(teal, 1.5, true);
  private static readonly Pen boundaryPen = pen(Brushes.Orange, 1, true);
  private Point? dragStart;
  private PlotViewport? dragView;
  private PlotViewport? initial;
  private bool solved;
  private IReadOnlyList<SearchStep> steps = [];
  private int selected = -1;
  public SearchSession? input {
    get;
    private set;
  }
  public PlotViewport? view {
    get;
    private set;
  }

  public bool isDragging => dragStart.HasValue;
  public Rect plotArea => new(86, 38, Math.Max(1, ActualWidth - 108),
      Math.Max(1, ActualHeight - 108));

  public PlotControl() {
    Focusable = true;
    ClipToBounds = true;
    Cursor = Cursors.Hand;

    SizeChanged += (_, _) => InvalidateVisual();
  }

  public void Display(SearchSession search, bool success) {
    clear();
    input = search;
    solved = success;
    steps = search.Steps;
    initial = PlotViewport.fit(search, steps);
    Reset();
  }

  public void Reset() {
    view = initial;
    InvalidateVisual();
  }

  public void showStep(int index) {
    selected = index;
    InvalidateVisual();
  }

  public void clear() {
    ReleaseMouseCapture();
    dragStart = null;
    dragView = null;
    Cursor = Cursors.Hand;
    input = null;
    view = null;
    initial = null;

    steps = [];
    selected = -1;
    InvalidateVisual();
  }

  public void zoom(double factor, double horizontal = 0.5, double vertical = 0.5) {
    if (view is not null) {
      changeView(view.zoom(factor, horizontal, vertical));
    }
  }

  private void changeView(PlotViewport next) {
    if (next == view) {
      return;
    }
    view = next;
    InvalidateVisual();

  }

  protected override void OnMouseWheel(MouseWheelEventArgs e) {
    base.OnMouseWheel(e);
    Point p = e.GetPosition(this);
    Rect area = plotArea;
    if (view is null || !area.Contains(p)) {
      return;
    }
    zoom(Math.Pow(1.25, -e.Delta / 120d), (p.X - area.Left) / area.Width,
            (p.Y - area.Top) / area.Height);
    e.Handled = true;
  }

  protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) {
    base.OnMouseLeftButtonDown(e);
    Focus();
    Point p = e.GetPosition(this);
    if (view is null || !plotArea.Contains(p)) {
      return;
    }
    dragStart = p;
    dragView = view;
    CaptureMouse();
    Cursor = Cursors.ScrollAll;
    e.Handled = true;
  }

  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (dragStart is not Point start || dragView is null) {
      return;
    }
    if (e.LeftButton != MouseButtonState.Pressed) {
      ReleaseMouseCapture();
      return;
    }
    Point p = e.GetPosition(this);
    changeView(dragView.pan((start.X - p.X) / plotArea.Width,
        (p.Y - start.Y) / plotArea.Height));
    e.Handled = true;
  }

  protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) {
    base.OnMouseLeftButtonUp(e);
    if (!isDragging) {
      return;
    }
    ReleaseMouseCapture();
    e.Handled = true;
  }

  protected override void OnLostMouseCapture(MouseEventArgs e) {
    base.OnLostMouseCapture(e);
    dragStart = null;
    dragView = null;
    Cursor = Cursors.Hand;

  }

  protected override void OnRender(DrawingContext dc) {
    base.OnRender(dc);
    dc.DrawRectangle(Brushes.White, null, new Rect(RenderSize));
    if (view is null || input is null) {
      return;
    }
    Rect area = plotArea;
    var labels = new List<Rect>();
    dc.PushClip(new RectangleGeometry(area));
    double a = Math.Max(input.A, view.left), b = Math.Min(input.B, view.right);
    if (a < b) {
      dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(246, 249, 252)),
        null, new Rect(point(a, view.top), point(b, view.bottom)));
    }
    drawGrid(dc, labels, false);
    drawCurves(dc);
    line(dc, axisPen, view.left, 0, view.right, 0);
    line(dc, axisPen, 0, view.bottom, 0, view.top);
    foreach (double boundary in new[] { input.A, input.B }) {
      line(dc, boundaryPen, boundary, view.bottom, boundary, view.top);
    }
    if (selected >= 0 && selected < steps.Count) {
      var current = steps[selected];
      if (current.Left is double l && current.Right is double r) {
        foreach (var x in new[] {l,r}) line(dc, tangentPen, x, view.bottom, x, view.top);
        if (current.Second is double second) dot(dc, second, input.Evaluate(second), teal, 5);
      }
      if (input.Tangents) {
        double slope = input.Bounds!.derivatives(current.X).first;
        if (double.IsFinite(slope))
          line(dc,tangentPen,view.left,current.Y+slope*(view.left-current.X),
              view.right,current.Y+slope*(view.right-current.X));
        if (selected+1 < steps.Count) {
          var next = steps[selected+1];
          line(dc,projectionPen,next.X,0,next.X,next.Y);
          dot(dc,next.X,0,teal,4);
        }
      }
      dot(dc,current.X,current.Y,solved && selected == steps.Count-1 ? Brushes.ForestGreen : red,5);
    }
    dc.Pop();
    // Отдельная шкала текущего отрезка остаётся читаемой даже у конца поиска.
    if (selected >= 0 && selected < steps.Count && steps[selected] is { Left: double left, Right: double right } step && left < right) {
      double y = area.Bottom + 43;
      dc.DrawLine(axisPen,new Point(area.Left,y),new Point(area.Right,y));
      foreach (double x in new[] {left,right,step.X,step.Second ?? step.X}) {
        double offset = (x-left)/(right-left);
        if (offset >= 0 && offset <= 1)
          dc.DrawEllipse(x == left || x == right ? Brushes.DarkOrange : x == step.X ? red : teal,
              null,new Point(area.Left+offset*area.Width,y),4,4);
      }
    }
    dc.DrawRectangle(null, gridPen, area);
    drawGrid(dc, labels, true);
    drawText(dc, "x", new Point(area.Right + 8, area.Bottom - 8), gray);
    drawText(dc, "y", new Point(area.Left - 16, area.Top - 23), gray);
  }

  private static readonly Pen curvePen = pen(blue, 2);

  private void drawCurves(DrawingContext dc) {
    if (view is null || input is null) return;
    int count = Math.Clamp((int)plotArea.Width, 256, 4096);
    double x = view.left, y = input.Evaluate(x);
    double tolerance = (view.top-view.bottom)/plotArea.Height;
    for (int i=1; i<=count; i++) {
      double next = view.left + (view.right-view.left)*(i/(double)count);
      double value = input.Evaluate(next);
      if (double.IsFinite(y) && double.IsFinite(value)
          && (input.Bounds is null || input.Bounds.enclose(x,next).valid)) {
        // Не соединяем быстрые скачки, если середина отклоняется от хорды.
        double middle = input.Evaluate(x+(next-x)/2);
        if (Math.Abs(middle-(y/2+value/2)) <= 1.5*tolerance)
          line(dc,curvePen,x,y,next,value);
      }
      x = next;
      y = value;
    }
  }

  private void drawGrid(DrawingContext dc, List<Rect> labels, bool text) {
    if (view is null) {
      return;
    }
    Rect area = plotArea;
    double rawStep = (view.right - view.left) / Math.Max(1, area.Width / 75);
    foreach (double x in ticks(view.left, view.right, rawStep)) {
      Point p = point(x, view.bottom);
      if (text) {
        addLabel(dc, labels, number(x, view.right - view.left), p.X, area.Bottom + 5, gray);
      } else {
        line(dc, gridPen, x, view.bottom, x, view.top);
      }
    }
    double yStep = (view.top-view.bottom)/Math.Max(1, area.Height/37);
    foreach (double y in ticks(view.bottom, view.top, yStep)) {
      Point p = point(view.left, y);
      if (text) {
        var label = formatted(number(y, view.top - view.bottom), gray);
        var box = new Rect(area.Left - label.Width - 9, p.Y - label.Height / 2,
            label.Width, label.Height);
        if (box.Left >= 0 && !labels.Any(r => r.IntersectsWith(box))) {
          dc.DrawText(label, box.TopLeft);
          labels.Add(box);
        }
      } else {
        line(dc, gridPen, view.left, y, view.right, y);
      }
    }
  }

  private void addLabel(DrawingContext dc, List<Rect> labels, string value,
      double x, double y, Brush color) {
    if (!double.IsFinite(x) || x < plotArea.Left - 1 || x > plotArea.Right + 1) {
      return;
    }
    var text = formatted(value, color);
    double left = Math.Clamp(x - text.Width / 2, plotArea.Left, Math.Max(plotArea.Left,
        plotArea.Right - text.Width));
    var rect = new Rect(left - 3, y, text.Width + 6, text.Height + 3);
    if (labels.Any(r => r.IntersectsWith(rect))) {
      return;
    }
    dc.DrawText(text, new Point(left, y));
    labels.Add(rect);
  }

  private Point point(double x, double y) => new(
      plotArea.Left + (x - view!.left) / (view.right - view.left) * plotArea.Width,
      plotArea.Top + (view.top - y) / (view.top - view.bottom) * plotArea.Height);

  private void dot(DrawingContext dc, double x, double y, Brush color, double size) {
    Point p = point(x, y);
    if (double.IsFinite(p.X) && double.IsFinite(p.Y) && plotArea.Contains(p)) {
      dc.DrawEllipse(color, null, p, size, size);
    }
  }

  private void line(DrawingContext dc, Pen style, double x1, double y1,
      double x2, double y2) {
    Point a = point(x1, y1), b = point(x2, y2);
    if (!double.IsFinite(a.X) || !double.IsFinite(a.Y)
        || !double.IsFinite(b.X) || !double.IsFinite(b.Y)) {
      return;
    }
    // Clip before sending coordinates to WPF, including lines far outside the viewport.
    double dx = b.X - a.X, dy = b.Y - a.Y, lo = 0, hi = 1;
    if (!double.IsFinite(dx) || !double.IsFinite(dy)) {
      return;
    }
    bool clip(double p, double q) {
      if (p == 0) {
        return q >= 0;
      }
      double t = q / p;
      if (p < 0) {
        lo = Math.Max(lo, t);
      } else {
        hi = Math.Min(hi, t);
      }
      return lo <= hi;
    }
    Rect area = plotArea;
    if (clip(-dx, a.X - area.Left) && clip(dx, area.Right - a.X)
        && clip(-dy, a.Y - area.Top) && clip(dy, area.Bottom - a.Y)) {
      dc.DrawLine(style, new Point(a.X + lo * dx, a.Y + lo * dy),
        new Point(a.X + hi * dx, a.Y + hi * dy));
    }
  }

  private FormattedText formatted(string text, Brush color) => new(text,
      CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"),
      12, color, VisualTreeHelper.GetDpi(this).PixelsPerDip);

  private void drawText(DrawingContext dc, string text, Point p, Brush color) =>
      dc.DrawText(formatted(text, color), p);

  private static string number(double x, double span) {
    int digits = (int)Math.Clamp(Math.Ceiling(Math.Log10(Math.Max(Math.Abs(x), span))
        - Math.Log10(span)) + 3, 4, 17);
    return (x == 0 ? 0d : x).ToString("G" + digits, CultureInfo.CurrentCulture);
  }

  private static IEnumerable<double> ticks(double min, double max, double rawStep) {
    double power = Math.Pow(10, Math.Floor(Math.Log10(rawStep)));
    if (!double.IsFinite(power) || power == 0) {
      yield break;
    }
    double step = new[] { 1d, 2d, 5d, 10d }.Select(n => n * power).FirstOrDefault(n => n >= rawStep);
    if (!double.IsFinite(step) || step <= 0) {
      yield break;
    }
    double start = Math.Ceiling(min / step) * step;
    for (int i = 0; i < 1000; i++) {
      double value = start + i * step;
      if (!double.IsFinite(value) || value > max) {
        yield break;
      }
      if (value >= min) {
        yield return value;
      }
    }
  }

  private static Pen pen(Brush color, double width, bool dash = false) {
    var result = new Pen(color, width);
    if (dash) {
      result.DashStyle = DashStyles.Dash;
    }
    result.Freeze();
    return result;
  }
}
