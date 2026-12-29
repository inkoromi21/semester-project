using NumericalMethods.Newton;

namespace NumericalMethods;

public enum SearchMethod { Bisection, Golden, Newton }

public record SearchStep(double X, double Y, string Note, double? Left = null,
    double? Right = null, double? Second = null);

public record SearchAnswer(double X, double Y, string Message, bool Success = true);

// Каждый решатель получает формулу в своём исходном формате.
public sealed class SearchSession
{
    public double A { get; }
    public double B { get; }
    public Func<double, double> Evaluate { get; }
    public CompiledFormula? Bounds { get; }
    public List<SearchStep> Steps { get; } = new();
    public bool Tangents { get; }
    private readonly Func<CancellationToken, SearchAnswer> solve;

    public SearchSession(SearchMethod method, string text, double a, double b, int digits, SearchMode mode)
    {
        if (!double.IsFinite(a) || !double.IsFinite(b) || a >= b || !double.IsFinite(b-a))
            throw new InputException("Укажите конечные границы a < b.");
        double step = (b-a)/256;
        if (a+step <= a || b-step >= b) throw new InputException("Слишком узкий интервал.");
        if (digits is < 0 or > 15) throw new InputException("Допустимо от 0 до 15 знаков.");
        A = a;
        B = b;
        double epsilon = Math.Pow(10, -digits);
        try { Bounds = FormulaInput.compile(text); }
        catch (InputException) when (method != SearchMethod.Newton) { }

        switch (method)
        {
            case SearchMethod.Bisection:
                var bisect = new Bisection.SearchInput(a,b,epsilon,digits,Bisection.FormulaInput.Compile(text));
                Evaluate = bisect.Formula.Evaluate;
                solve = token =>
                {
                    var r = new Bisection.RootFinder().Find(bisect, Samples(), token,
                        (l,h,x,y) => Steps.Add(new(x,y,"Середина отрезка",l,h)));
                    Steps.Add(new(r.X,r.Y,r.Note,r.Left,r.Right));
                    return new(r.X,r.Y,r.Note);
                };
                break;
            case SearchMethod.Golden:
                var golden = new Golden.SearchInput(a,b,epsilon,digits,Golden.FormulaInput.compile(text),(Golden.SearchMode)mode);
                Evaluate = golden.formula.evaluate;
                solve = token =>
                {
                    var r = new Golden.GoldenSectionSearch().find(golden, Samples(), token,
                        (l,h,x,z) => Steps.Add(new(x,Evaluate(x),"Пробные точки",l,h,z)));
                    Steps.Add(new(r.x,r.y,"Результат",r.left,r.right));
                    return new(r.x,r.y,"Поиск завершён.");
                };
                break;
            default:
                var input = new SearchInput(a,b,digits,Bounds!,mode);
                Evaluate = input.formula.evaluate;
                Tangents = mode == SearchMode.ROOT;
                solve = token =>
                {
                    var r = new NewtonSearch().find(input,token);
                    Steps.AddRange(r.steps.Select(s => new SearchStep(s.x,s.y,s.note)));
                    return new(r.x,r.y,r.message.Length == 0 ? "Достигнут предел точности." : r.message,r.hasSolution);
                };
                break;
        }
    }

    private double?[] Samples()
    {
        var values = new double?[257];
        for (int i = 0; i <= 256; i++)
        {
            double y = Evaluate(i == 256 ? B : A + (B-A)*(i/256d));
            if (double.IsFinite(y)) values[i] = y;
        }
        return values;
    }

    public SearchAnswer Solve(CancellationToken token)
    {
        Steps.Clear();
        return solve(token);
    }
}
