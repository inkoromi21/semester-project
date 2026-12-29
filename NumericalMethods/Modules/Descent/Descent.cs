namespace DescentLab;

public readonly record struct PathPoint(double X, double Y, double Z, double Delta);
public record Result(IReadOnlyList<PathPoint> Path, double Value, int Cycles, bool Finished, double H);

public static class Descent
{
    private const int MaxMoves = 150_000;

    public static Result Run(Func<double, double, double, double> f, decimal x, decimal y, decimal z, decimal h, decimal epsilon, int limit)
    {
        if (h <= 0) throw new ArgumentException("Шаг h должен быть положительным.");
        if (epsilon <= 0) throw new ArgumentException("Точность ε должна быть положительной.");
        if (limit < 1) throw new ArgumentException("Задайте положительное число итераций.");

        // Сетка задаётся десятичными числами. В double переходим только для функции и вывода.
        double Evaluate(decimal px, decimal py, decimal pz) => f((double)px, (double)py, (double)pz);
        double value = Evaluate(x, y, z);
        if (!double.IsFinite(value)) throw new ArgumentException("Функция не определена в начальной точке.");
        var path = new List<PathPoint>();
        void AddPoint(decimal delta)
        {
            if (path.Count > MaxMoves)
                throw new ArgumentException($"Минимум не найден за {MaxMoves} шагов. Проверьте функцию и шаг.");
            path.Add(new((double)x, (double)y, (double)z, (double)delta));
        }

        AddPoint(0);
        for (int cycle = 1; cycle <= limit; cycle++)
        {
            decimal x0 = x, y0 = y, z0 = z;
            SearchAxis('X', ref x);
            SearchAxis('Y', ref y);
            SearchAxis('Z', ref z);

            double dx = (double)(x - x0), dy = (double)(y - y0), dz = (double)(z - z0);
            double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (distance < (double)epsilon) return new(path, value, cycle, true, (double)h);
        }
        return new(path, value, limit, false, (double)h);

        void SearchAxis(char axis, ref decimal coordinate)
        {
            double Probe(decimal trial)
            {
                double candidate = axis switch
                {
                    'X' => Evaluate(trial, y, z),
                    'Y' => Evaluate(x, trial, z),
                    _ => Evaluate(x, y, trial)
                };
                if (!double.IsFinite(candidate))
                    throw new ArgumentException("Пробная точка вне области функции или переполнение. Измените старт или шаг.");
                return candidate;
            }

            double Neighbour(decimal current, decimal offset)
            {
                decimal trial = current + offset;
                if ((double)trial == (double)current)
                    throw new ArgumentException("Шаг слишком мал для текущих координат. Увеличьте h.");
                return Probe(trial);
            }

            double plus = Neighbour(coordinate, h);
            double minus = Neighbour(coordinate, -h);
            double nextValue = Math.Min(plus, minus);
            decimal delta = plus <= minus ? h : -h;
            while (nextValue < value)
            {
                coordinate += delta;
                value = nextValue;
                AddPoint(delta);
                nextValue = Neighbour(coordinate, delta);
            }

            // Соседние пробы ограничивают минимум и при отсутствии полных шагов.
            var best = Refine(Probe, coordinate, value, h, epsilon);
            if (best.Value < value)
            {
                decimal adjustment = best.Position - coordinate;
                coordinate = best.Position;
                value = best.Value;
                AddPoint(adjustment);
            }
        }
    }

    private static (decimal Position, double Value) Refine(
        Func<decimal, double> probe, decimal center, double value, decimal h, decimal epsilon)
    {
        const decimal ratio = 0.6180339887498948482045868344m;
        decimal left = center - h, right = center + h;
        var best = (Position: center, Value: value);
        if (right - left <= epsilon) return best;

        double Sample(decimal point)
        {
            double sample = probe(point);
            if (sample < best.Value) best = (point, sample);
            return sample;
        }

        decimal a = right - ratio * (right - left);
        decimal b = left + ratio * (right - left);
        double fa = Sample(a), fb = Sample(b);
        while (right - left > epsilon)
        {
            if (!(left < a && a < b && b < right) || (double)a == (double)b)
                throw new ArgumentException("Не хватает разрядности для уточнения. Увеличьте ε.");
            // Одна внутренняя проба сохраняется при каждом сужении интервала.
            if (fa <= fb)
            {
                right = b;
                b = a;
                fb = fa;
                a = right - ratio * (right - left);
                fa = Sample(a);
            }
            else
            {
                left = a;
                a = b;
                fa = fb;
                b = left + ratio * (right - left);
                fb = Sample(b);
            }
        }
        Sample(left + (right - left) / 2);
        return best;
    }
}
