using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using NumericalMethods.Sorting;

namespace NumericalMethods;

public partial class MainWindow : Window
{
    private readonly Dictionary<int, FrameworkElement> pages = new();
    private readonly List<Button> buttons = new();
    private bool expanded = true;

    public MainWindow()
    {
        InitializeComponent();
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, area.Width);
        Height = Math.Min(Height, area.Height);
        MinWidth = Math.Min(800, Width);
        MinHeight = Math.Min(460, Height);
        if (Width == area.Width || Height == area.Height) WindowState = WindowState.Maximized;

        AddSection("Главная", "house");
        AddSection("Сортировки", "arrow-down-wide-narrow");
        AddSection("Дихотомия", "split");
        AddSection("Золотое сечение", "proportions");
        AddSection("Метод Ньютона", "chart-spline");
        AddSection("Интеграл", "chart-area");
        AddSection("МНК", "chart-scatter");
        AddSection("СЛАУ", "grid-3x3");
        AddSection("Покоординатный спуск", "axis-3d");
        AddSection("Справка", "circle-question-mark");
        AddSection("О программе", "info");
        Sidebar.SizeChanged += (_, e) =>
        {
            if (!e.HeightChanged) return;
            double height = Math.Clamp(Math.Floor((Sidebar.ActualHeight-16)/12)-4,28,44);
            MenuToggle.Height = height;
            foreach (var button in buttons) button.Height = height;
        };
        Select(0);
    }

    private void AddSection(string title, string icon)
    {
        int index = buttons.Count;
        var button = new Button { Style = (Style)FindResource("Navigation"),
            Tag = FindResource(icon), Content = title, ToolTip = title };
        button.Click += (_, _) => Select(index);
        buttons.Add(button);
        (index < 9 ? Sections : Footer).Children.Add(button);
    }

    private void Toggle(object sender, RoutedEventArgs e) => Expand(!expanded);

    private void Expand(bool open)
    {
        if (open == expanded) return;
        expanded = open;
        double target = open ? 266 : 64;
        var motion = new DoubleAnimation(Sidebar.ActualWidth, target, TimeSpan.FromMilliseconds(155))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        Sidebar.Width = target;
        if (SystemParameters.ClientAreaAnimation) Sidebar.BeginAnimation(WidthProperty, motion);
    }

    private void Select(int index)
    {
        for (int i = 0; i < buttons.Count; i++)
            buttons[i].FontWeight = i == index ? FontWeights.SemiBold : FontWeights.Normal;
        Expand(index == 0);
        foreach (var item in pages)
            item.Value.Visibility = item.Key == index ? Visibility.Visible : Visibility.Collapsed;
        if (index == 0 || pages.ContainsKey(index)) return;

        FrameworkElement content = index switch
        {
            1 => new SortingView(),
            2 => new SearchView(SearchMethod.Bisection),
            3 => new SearchView(SearchMethod.Golden),
            4 => new SearchView(SearchMethod.Newton),
            5 => new IntegralLab.IntegralView(),
            6 => new Mnk.App.LeastSquaresView(),
            7 => new SlauLab.App.LinearSystemsView(),
            8 => new DescentLab.DescentView(),
            _ => Information(index == 10)
        };
        string heading = index switch
        {
            5 => "Вычисление определённого интеграла",
            6 => "Метод наименьших квадратов",
            7 => "Системы линейных алгебраических уравнений",
            _ => (string)buttons[index].Content
        };
        var body = new DockPanel { Width = Workspace.ActualWidth, Height = Workspace.ActualHeight, MinWidth = index switch { 1 => 970, 5 or 6 => 1000, 7 => 910, _ => 800 },
            MinHeight = index switch { 1 => 610, 5 => 490, 8 => 430, 7 => 515, _ => 420 } };
        var title = new TextBlock { Text = heading, FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(16,12,16,6) };
        DockPanel.SetDock(title, Dock.Top);
        body.Children.Add(title);
        body.Children.Add(content);
        var page = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        // Ограничиваем измерение вложенных таблиц и графиков размером области просмотра.
        page.ScrollChanged += (_, e) =>
        {
            if (e.OriginalSource != page) return;
            if (page.ViewportWidth > 0) body.Width = page.ViewportWidth;
            if (page.ViewportHeight > 0) body.Height = page.ViewportHeight;
        };
        pages.Add(index, page);
        Workspace.Children.Add(page);
        Closed += (_, _) =>
        {
            switch (content)
            {
                case SortingView sort: sort.Stop(); break;
                case SearchView search: search.Stop(); break;
                case IntegralLab.IntegralView integral: integral.Shutdown(); break;
                case Mnk.App.LeastSquaresView fit: fit.Shutdown(); break;
                case SlauLab.App.LinearSystemsView systems: systems.Shutdown(); break;
            }
        };
    }

    private static FrameworkElement Information(bool about)
    {
        using var reader = new System.IO.StreamReader(typeof(App).Assembly.GetManifestResourceStream("LucideLicense")!);
        string text = about ? "Численные методы\nСеместровая работа по программированию · .NET 10 и WPF\n\nЗначки Lucide · lucide.dev\n\n" + reader.ReadToEnd() :
            """
            Выберите метод слева. Меню можно раскрыть верхней кнопкой. Данные разделов сохраняются до закрытия окна.

            В сортировках введите числа или импортируйте CSV, TXT, XLSX либо открытую Google Таблицу. Для анимации выберите до 49 чисел. Для BOGO задайте предел перестановок.

            Для дихотомии, золотого сечения и Ньютона введите, например, x^2-2 на [0, 2]. Используйте * для умножения. Точность задаётся числом знаков. При нескольких решениях сузьте интервал. Проверка на сетке может пропустить корень без смены знака. Колесо меняет масштаб, перетаскивание смещает график. Выберите строку для просмотра шага.

            Для интеграла выберите методы и точность или количество разбиений. Для метода Симпсона задайте чётное число разбиений.

            В МНК заполните таблицу точек или используйте генератор. Сравните модели, переключая их видимость. В СЛАУ задайте размер от 2 до 50 и заполните расширенную матрицу. Для доступа к закрытым Google Таблицам в СЛАУ нужен файл %LOCALAPPDATA%\SlauLab\Google\client.json.

            В покоординатном спуске задайте начальную точку и положительный шаг. Допуск задаёт ширину интервала уточнения и порог перемещения за полный цикл. Найденный минимум может зависеть от начальной точки.
            """;
        return new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18), LineHeight = 23, MaxWidth = 800, HorizontalAlignment = HorizontalAlignment.Left };
    }
}
