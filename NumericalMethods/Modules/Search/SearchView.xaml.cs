using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NumericalMethods.Newton;

namespace NumericalMethods;

public partial class SearchView : UserControl
{
    private readonly SearchMethod method;
    private CancellationTokenSource? active;
    private IReadOnlyList<SearchStep> steps = [];

    public SearchView(SearchMethod method)
    {
        this.method = method;
        InitializeComponent();
        if (method == SearchMethod.Bisection) Modes.Visibility = Visibility.Collapsed;
        if (method == SearchMethod.Newton) PlotOnly.Visibility = Visibility.Collapsed;
        else Formula.Text = "x^2-2";
        InvalidateResult();
    }

    private void Changed(object sender, RoutedEventArgs e)
    {
        if (Plot != null) InvalidateResult();
    }

    private void InvalidateResult()
    {
        Guide.Text = method != SearchMethod.Newton ? "Границы отрезка" :
            Minimum.IsChecked == true || Maximum.IsChecked == true ? "Границы поиска" : "Касательная";
        Answer.Text = Status.Text = "";
        steps = [];
        History.ItemsSource = null;
        History.Visibility = Visibility.Collapsed;
        Plot.clear();
        UpdateStep();
    }

    private static double Read(TextBox box, string name) =>
        double.TryParse(box.Text.Replace(',', '.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double x)
            ? x : throw new InputException($"Введите число в поле «{name}».");

    private async void Calculate(object sender, RoutedEventArgs e)
    {
        if (active != null) return;
        InvalidateResult();
        using var source = new CancellationTokenSource();
        active = source;
        Parameters.IsEnabled = false;
        Cancel.Visibility = Visibility.Visible;
        try
        {
            if (!int.TryParse(Digits.Text,out int digits)) throw new InputException("Введите число знаков от 0 до 15.");
            var mode = Minimum.IsChecked == true ? SearchMode.MINIMUM :
                Maximum.IsChecked == true ? SearchMode.MAXIMUM : SearchMode.ROOT;
            var session = new SearchSession(method,Formula.Text,Read(Left,"a"),Read(Right,"b"),digits,mode);
            if (sender == PlotOnly) { Plot.Display(session,false); return; }
            Status.Text = "Выполняется расчёт…";
            var result = await Task.Run(() => session.Solve(source.Token),source.Token);
            source.Token.ThrowIfCancellationRequested();
            string title = mode switch { SearchMode.MINIMUM => "Минимум", SearchMode.MAXIMUM => "Максимум", _ => "Корень" };
            Answer.Text = result.Success ? $"{title}   x ≈ {result.X.ToString("F"+digits)}\nf(x) ≈ {result.Y:G9}" : "Решение не подтверждено";
            Status.Text = result.Message;
            steps = session.Steps;
            History.ItemsSource = steps.Select((s,i) => new { Index=i, X=s.X.ToString("G9"), Y=s.Y.ToString("G9") }).ToArray();
            History.Visibility = steps.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Plot.Display(session,result.Success);
            SelectStep(steps.Count-1);
        }
        catch (OperationCanceledException) { Status.Text = "Расчёт остановлен."; }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally
        {
            active = null;
            Parameters.IsEnabled = true;
            Cancel.Visibility = Visibility.Collapsed;
        }
    }

    private void SelectStep(int index)
    {
        if (steps.Count == 0) return;
        History.SelectedIndex = Math.Clamp(index,0,steps.Count-1);
        if (History.IsLoaded) History.ScrollIntoView(History.SelectedItem);
    }

    private void UpdateStep()
    {
        int i = History.SelectedIndex;
        Back.IsEnabled = i > 0;
        Forward.IsEnabled = End.IsEnabled = i >= 0 && i < steps.Count-1;
        Plot.showStep(i);
        Counter.Text = i < 0 ? "" : $"Шаг {i} из {steps.Count-1}";
        Details.Text = "";
        if (i < 0 || i >= steps.Count) return;
        var s = steps[i];
        Details.Text = s.Note;
        if (s.Left != null)
            Details.Text += $"   [{s.Left:G15}, {s.Right:G15}]\nx₁ = {s.X:G15}" +
                (s.Second == null ? "" : $"    x₂ = {s.Second:G15}");
        else if (Plot.input?.Tangents == true)
            Details.Text += $"    f′(x) = {Plot.input.Bounds!.derivatives(s.X).first:G8}";
    }

    private void PlotKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left: Previous(sender,e); break;
            case Key.Right: Next(sender,e); break;
            case Key.Home: SelectStep(0); break;
            case Key.End: Last(sender,e); break;
            case Key.Add: case Key.OemPlus: Plot.zoom(.8); break;
            case Key.Subtract: case Key.OemMinus: Plot.zoom(1.25); break;
            default: return;
        }
        e.Handled = true;
    }

    public void Stop() => active?.Cancel();
    private void CancelClick(object sender,RoutedEventArgs e) => Stop();
    private void Selected(object sender,SelectionChangedEventArgs e) => UpdateStep();
    private void Reset(object sender,RoutedEventArgs e) => Plot.Reset();
    private void Previous(object sender,RoutedEventArgs e) => SelectStep(History.SelectedIndex-1);
    private void Next(object sender,RoutedEventArgs e) => SelectStep(History.SelectedIndex+1);
    private void Last(object sender,RoutedEventArgs e) => SelectStep(steps.Count-1);
    private void Clear(object sender,RoutedEventArgs e)
    {
        Formula.Clear(); Left.Clear(); Right.Clear(); Digits.Clear();
        Formula.Focus();
    }
}
