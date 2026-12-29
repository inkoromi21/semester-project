using System.Globalization;

namespace DescentLab;

// Разбор выражения один раз, до построения сетки и поиска.
public class Formula(string input)
{
    private readonly string s = input.ToLowerInvariant().Replace(',', '.').Replace('−', '-');
    private int pos;
    private delegate double Expr(double x, double y, double z);

    public Func<double, double, double, double> Parse()
    {
        if (s.Length > 240) throw new ArgumentException("Формула слишком длинная.");
        var value = Sum();
        if (pos != s.Length) throw Error();
        return value.Invoke;
    }

    private ArgumentException Error() => new($"Ошибка в формуле на позиции {pos + 1}. Проверьте скобки и знаки операций.");

    private bool Take(char c)
    {
        while (pos < s.Length && char.IsWhiteSpace(s[pos])) pos++;
        if (pos == s.Length || s[pos] != c) return false;
        pos++;
        return true;
    }

    private Expr Sum()
    {
        var result = Product();
        while (Take('+') || Take('-'))
        {
            bool add = s[pos - 1] == '+';
            var a = result;
            var b = Product();
            result = (x, y, z) => add ? a(x, y, z) + b(x, y, z) : a(x, y, z) - b(x, y, z);
        }
        return result;
    }

    private Expr Product()
    {
        var result = Unary();
        while (Take('*') || Take('/'))
        {
            bool multiply = s[pos - 1] == '*';
            var a = result;
            var b = Unary();
            result = (x, y, z) => multiply ? a(x, y, z) * b(x, y, z) : a(x, y, z) / b(x, y, z);
        }
        return result;
    }

    private Expr Unary()
    {
        if (Take('+')) return Unary();
        if (Take('-'))
        {
            var operand = Unary();
            return (x, y, z) => -operand(x, y, z);
        }
        var a = Atom();
        if (!Take('^')) return a;
        var b = Unary();
        return (x, y, z) => Math.Pow(a(x, y, z), b(x, y, z));
    }

    private Expr Atom()
    {
        if (Take('(')) return Group();
        int start = pos;
        while (pos < s.Length && (char.IsAsciiDigit(s[pos]) || s[pos] == '.')) pos++;
        if (pos > start)
        {
            if (!double.TryParse(s[start..pos], NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out double n) || !double.IsFinite(n)) throw Error();
            return (_, _, _) => n;
        }
        while (pos < s.Length && char.IsAsciiLetter(s[pos])) pos++;
        string name = s[start..pos];
        switch (name)
        {
            case "x": return (x, _, _) => x;
            case "y": return (_, y, _) => y;
            case "z": return (_, _, z) => z;
            case "pi": return (_, _, _) => Math.PI;
            case "e": return (_, _, _) => Math.E;
        }
        Func<double, double> op = name switch
        {
            "sin" => Math.Sin,
            "cos" => Math.Cos,
            "tan" => Math.Tan,
            "exp" => Math.Exp,
            "ln" or "log" => Math.Log,
            "sqrt" => Math.Sqrt,
            "abs" => Math.Abs,
            _ => throw Error()
        };
        if (!Take('(')) throw Error();
        var arg = Group();
        return (x, y, z) => op(arg(x, y, z));
    }

    private Expr Group()
    {
        var value = Sum();
        if (!Take(')')) throw Error();
        return value;
    }
}
