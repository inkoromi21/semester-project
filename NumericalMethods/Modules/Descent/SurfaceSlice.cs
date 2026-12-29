using static System.Math;

namespace DescentLab;

// График двух переменных при фиксированном значении третьей.
internal sealed class SurfaceSlice
{
    internal const int N = 64;
    private readonly Func<double, double, double, double> function;
    private readonly double cx, cy;
    public double Span { get; }
    public double Z { get; private set; } = double.NaN;
    public double Low { get; private set; }
    public double Range { get; private set; }
    public double[,] Heights { get; } = new double[N + 1, N + 1];

    public SurfaceSlice(Func<double, double, double, double> f, Result result)
    {
        function = f;
        var path = result.Path;
        double xmin = path.Min(p => p.X), xmax = path.Max(p => p.X);
        double ymin = path.Min(p => p.Y), ymax = path.Max(p => p.Y);
        cx = (xmin + xmax) / 2;
        cy = (ymin + ymax) / 2;
        Span = Max(result.H * 12, 1.45 * Max(xmax - xmin, ymax - ymin));
    }

    public double X(int i) => cx + Span * ((double)i / N - .5);
    public double Y(int j) => cy + Span * ((double)j / N - .5);

    public void Update(double z)
    {
        Z = z;
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int i = 0; i <= N; i++)
            for (int j = 0; j <= N; j++)
            {
                double height = Heights[i, j] = function(X(i), Y(j), z);
                if (!double.IsFinite(height)) continue;
                low = Min(low, height);
                high = Max(high, height);
            }
        Low = low;
        Range = high - low;
        if (Range == 0)
        {
            Range = Max(1, Abs(low) * .1);
            Low -= Range / 2;
        }
    }

    // Переносим проекцию пути на ту же сетку, которую видит пользователь.
    public double HeightAt(double x, double y)
    {
        double u = ((x - cx) / Span + .5) * N;
        double v = ((y - cy) / Span + .5) * N;
        int i = Clamp((int)u, 0, N - 1), j = Clamp((int)v, 0, N - 1);
        double dx = u - i, dy = v - j;
        double a = Heights[i, j], b = Heights[i + 1, j];
        double c = Heights[i, j + 1], d = Heights[i + 1, j + 1];
        return (a * (1 - dx) + b * dx) * (1 - dy) + (c * (1 - dx) + d * dx) * dy;
    }
}
