using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DescentLab;

public partial class DescentView : UserControl
{
    bool playing;
    TimeSpan? previousFrame;

    Result? result;

    public DescentView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Pause(); };
        foreach (var box in new[] { Expression, StartX, StartY, StartZ, FixedStep, Tolerance, Limit })
            box.TextChanged += (_, _) => InvalidateResult();
        LoadWaves(this, new RoutedEventArgs());
    }

    void LoadWaves(object sender, RoutedEventArgs e) =>
        SetExample("sin(2*x)*cos(2*y)+sin(2*z)+0.05*(x^2+y^2+z^2)", "-5", "5", "4", "0,5");

    void LoadExample(object sender, RoutedEventArgs e) =>
        SetExample("(x-1)^2+(y+1)^2+(z-2)^2", "-3", "3", "6", "1");

    void SetExample(string formula, string x, string y, string z, string step)
    {
        Expression.Text = formula;
        StartX.Text = x;
        StartY.Text = y;
        StartZ.Text = z;
        FixedStep.Text = step;
        Tolerance.Text = "0,00001";
        Limit.Text = "10000";
        Calculate(this, new RoutedEventArgs());
    }

    static decimal Number(TextBox field, string name)
    {
        if (!decimal.TryParse(field.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal n)
            || Math.Abs(n) > 100000000m)
            throw new ArgumentException($"Проверьте поле «{name}». Допустимый модуль числа до 10⁸.");
        return n;
    }

    void Calculate(object sender, RoutedEventArgs e)
    {
        InvalidateResult();
        try
        {
            var f = new Formula(Expression.Text).Parse();
            if (!int.TryParse(Limit.Text, out int max) || max < 1 || max > 50000)
                throw new ArgumentException("Введите целое число итераций от 1 до 50 000.");
            var r = Descent.Run(f, Number(StartX, "X₀"), Number(StartY, "Y₀"), Number(StartZ, "Z₀"), Number(FixedStep, "h"), Number(Tolerance, "ε"), max);
            Plot.SetData(f, r);
            result = r;
            var p = r.Path[^1];
            Answer.Text = $"X = {p.X:G12}\nY = {p.Y:G12}\nZ = {p.Z:G12}\nf(x, y, z) = {r.Value:G12}";
            if (!r.Finished) Answer.Text += "\nДостигнут лимит итераций";
            Controls.IsEnabled = r.Path.Count > 1;
            ShowStep(r.Path.Count - 1);
        }
        catch (ArgumentException error)
        {
            Answer.Text = error.Message;
        }
    }

    void InvalidateResult()
    {
        Pause();
        result = null;
        Plot.Clear();
        Controls.IsEnabled = false;
        Answer.Text = "—";
        Count.Text = Slice.Text = "";
    }

    void Clear(object sender, RoutedEventArgs e)
    {
        foreach (var box in new[] { Expression, StartX, StartY, StartZ, FixedStep, Tolerance, Limit }) box.Clear();
        Expression.Focus();
    }

    void ShowStep(int i)
    {
        if (result == null || i < 0) return;
        int end = result.Path.Count - 1;
        i = Math.Min(i, end);
        Plot.Seek(i);
        UpdateSliceLabel();
        Count.Text = $"{i} / {end}";
        if (i == end) Pause();
    }

    void Pause()
    {
        if (!playing) return;
        CompositionTarget.Rendering -= Animate;
        playing = false;
        previousFrame = null;
        PlayButton.Content = "Пуск";
    }

    void Play(object sender, RoutedEventArgs e)
    {
        if (playing) { Pause(); return; }
        if (result == null || result.Path.Count < 2) return;
        if (Plot.Index == result.Path.Count - 1) ShowStep(0);
        PlayButton.Content = "Пауза";
        playing = true;
        CompositionTarget.Rendering += Animate;
    }

    void Animate(object? sender, EventArgs e)
    {
        if (!playing || result == null) return;
        var now = ((RenderingEventArgs)e).RenderingTime;
        var elapsed = (now - (previousFrame ?? now)).TotalMilliseconds;
        previousFrame = now;
        if (elapsed <= 0) return;

        // После задержки окна не перескакиваем через длинный участок пути.
        double time = Plot.Elapsed + Math.Min(elapsed, 64);
        int i = Plot.Index;
        int end = result.Path.Count - 1;
        while (i < end && time >= Plot.Duration(i + 1))
        {
            time -= Plot.Duration(i + 1);
            i++;
        }
        if (i != Plot.Index) ShowStep(i);
        if (i < end)
        {
            double z = Plot.CurrentZ;
            Plot.Advance(time);
            if (Plot.CurrentZ != z) UpdateSliceLabel();
        }
    }
    void UpdateSliceLabel() => Slice.Text = $"Срез Z = {Plot.CurrentZ:G6}";
    void Move(int delta) => ShowStep(Math.Max(0, Plot.Index + delta));
    void First(object sender, RoutedEventArgs e) { Pause(); ShowStep(0); }
    void Previous(object sender, RoutedEventArgs e) { Pause(); Move(-1); }
    void Next(object sender, RoutedEventArgs e) { Pause(); Move(1); }
    void Reset(object sender, RoutedEventArgs e) => Plot.Reset();
    void TopView(object sender, RoutedEventArgs e) => Plot.Reset(true);

    void Help(object sender, RoutedEventArgs e) => MessageBox.Show(Window.GetWindow(this),
        "По каждой оси X, Y, Z программа идёт с шагом h до первой пробы без улучшения. В интервале от −h до +h вокруг лучшей точки она уточняет минимум методом золотого сечения до ширины ε.\n\n" +
        "Поиск завершается, когда расстояние между точками до и после полного цикла строго меньше ε. При достижении лимита показан промежуточный результат.\n\n" +
        "Формула: x, y, z, pi, e, +, −, *, /, ^, скобки, sin, cos, tan (радианы), abs, sqrt, exp, ln, log (натуральный). Умножение пишите явно, например 2*x^2 + y^2 + z^2.\n\n" +
        "Высота и цвет поверхности показывают f(x, y, z) при текущем Z. При изменении Z поверхность перестраивается. Оранжевая линия показывает проекцию пройденного пути на текущую поверхность.\n\n" +
        "Пуск показывает движение точки по траектории. Слева всегда показан итог.", "Метод покоординатного спуска");
}
