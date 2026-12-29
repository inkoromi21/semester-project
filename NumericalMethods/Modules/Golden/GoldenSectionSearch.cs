using System.Globalization;

namespace NumericalMethods.Golden;

/// <summary>Находит ответ методом золотого сечения и проверяет численные ограничения.</summary>
public sealed class GoldenSectionSearch {
  private static readonly double RATIO = (Math.Sqrt(5) - 1) / 2;
  private const int MAX_ITERATIONS = 2048;
  private const double ROOT_RELATIVE_TOLERANCE = 1e-12;

  private sealed record Basin(int first, int last);

  /// <summary>Проверяет интервал, запускает поиск и проверяет полученный ответ.</summary>
  public SearchResult find(SearchInput input, double?[] values,
      CancellationToken cancellationToken, Action<double,double,double,double>? trace = null) {
    cancellationToken.ThrowIfCancellationRequested();
    if (!double.IsFinite(input.a) || !double.IsFinite(input.b) || input.a >= input.b
        || !double.IsFinite(input.b - input.a)) {
      throw new InputException("Нужно задать конечные границы a < b.");
    }

    if (!double.IsFinite(input.epsilon) || input.epsilon <= 0 || input.digits is < 0 or > 15
        || !Enum.IsDefined(input.mode)) {
      throw new InputException("Проверьте задачу и точность.");
    }

    if (values.Length < 3) {
      throw new InputException("Недостаточно точек для поиска.");
    }

    int invalid = Array.FindIndex(values, value => value is null || !double.IsFinite(value.Value));
    if (invalid >= 0) {
      if (values.All(value => value is null || !double.IsFinite(value.Value))) {
        throw new InputException("Функция не определена в проверенных точках.");
      }

      string location = format(point(input, invalid, values.Length - 1));
      bool gap = values.Take(invalid).Any(value => value is double v && double.IsFinite(v))
          && values.Skip(invalid + 1).Any(value => value is double v && double.IsFinite(v));
      throw new InputException(
          gap
              ? $"Разрыв: f(x) не определена при x≈{location}."
              : $"f(x) не определена при x≈{location}.");
    }

    double[] samples = values.Select(value => value!.Value).ToArray();
    if (samples.All(value => value == samples[0])) {
      throw new InputException(
          input.mode == SearchMode.ROOT
              ? samples[0] == 0
                  ? "Функция равна нулю во всех проверенных точках."
                  : "Корня нет: функция постоянна и не равна нулю."
              : "Функция постоянна на проверенных точках.");
    }

    checkSignJumps(input, samples, cancellationToken);
    double[] objective = samples.Select(value => score(value, input.mode)).ToArray();
    List<Basin> basins = findBasins(objective);
    if (basins.Count > 1) {
      throw new InputException("Сузьте интервал.");
    }

    SearchResult result = minimize(input, input.a, input.b, input.mode, input.epsilon, true,
        cancellationToken, trace);
    // Уточняем тем же методом: минимум модуля ещё не означает наличие корня.
    SearchResult verified = minimize(input, result.left, result.right, input.mode, 0, false,
        cancellationToken, input.mode == SearchMode.ROOT ? trace : null);
    if (input.mode == SearchMode.ROOT) {
      var (left, right) = bounds(input, basins[0], samples.Length);
      double scale = Math.Max(Math.Abs(input.formula.evaluate(left)), Math.Abs(
          input.formula.evaluate(right)));
      if (!isRootCandidate(input, verified, scale)) {
        throw new InputException("Корень не найден: минимум |f(x)| больше нуля.");
      }

      return verified;
    }

    double sampleScale = samples.Max(value => Math.Abs(value));
    if (Math.Abs(verified.y) / Math.Max(sampleScale, double.Epsilon) > 1e12 && score(verified.y,
        input.mode) < score(result.y, input.mode)) {
      throw new InputException($"Возможный разрыв при x≈{format(verified.x)}.");
    }

    return result;
  }

  /// <summary>Сужает интервал, сравнивая значения в двух точках золотого сечения.</summary>
  private static SearchResult minimize(SearchInput input, double left, double right,
      SearchMode mode, double tolerance, bool requirePrecision, CancellationToken token, Action<double,double,double,double>? trace = null) {
    double originalLeft = left;
    double originalRight = right;
    double x1 = right - RATIO * (right - left);
    double x2 = left + RATIO * (right - left);
    double f1 = evaluate(input, x1, mode);
    double f2 = evaluate(input, x2, mode);
    int iteration = 0;
    while (right - left > tolerance) {
      trace?.Invoke(left,right,x1,x2);
      token.ThrowIfCancellationRequested();
      if (iteration++ >= MAX_ITERATIONS || !(left < x1 && x1 < x2 && x2 < right)) {
        if (requirePrecision) {
          throw new InputException($"Недостаточно точности чисел для {input.digits} знаков.");
        }

        break;
      }

      if (f1 < f2) {
        right = x2;
        x2 = x1;
        f2 = f1;
        x1 = right - RATIO * (right - left);
        f1 = evaluate(input, x1, mode);
      } else if (f1 > f2) {
        left = x1;
        x1 = x2;
        f1 = f2;
        x2 = left + RATIO * (right - left);
        f2 = evaluate(input, x2, mode);
      } else {
        double middle = left + (right - left) / 2;
        double fMiddle = evaluate(input, middle, mode);
        if (fMiddle > f1) {
          throw new InputException("Сузьте интервал.");
        }

        if (fMiddle == f1) {
          if (requirePrecision) {
            throw new InputException("Значения функции не различаются. Уменьшите число знаков.");
          }

          break;
        }

        left = x1;
        right = x2;
        x1 = right - RATIO * (right - left);
        x2 = left + RATIO * (right - left);
        f1 = evaluate(input, x1, mode);
        f2 = evaluate(input, x2, mode);
      }
    }

    double x = left + (right - left) / 2;
    double y = input.formula.evaluate(x);
    if (!double.IsFinite(y)) {
      throw new InputException($"f(x) не определена при x≈{format(x)}.");
    }

    // На закрытом интервале оптимум может находиться на границе.
    foreach (double endpoint in new[] {
      originalLeft,
      originalRight
    }) {
      if (endpoint < left || endpoint > right) {
        continue;
      }

      double endpointY = input.formula.evaluate(endpoint);
      if (double.IsFinite(endpointY) && score(endpointY, mode) < score(y, mode)) {
        x = endpoint;
        y = endpointY;
      }
    }

    return new SearchResult(x, y, left, right);
  }

  /// <summary>Проверяет, не вызвана ли смена знака разрывом вместо корня.</summary>
  private static void checkSignJumps(SearchInput input, double[] values, CancellationToken token) {
    for (int i = 0; i < values.Length - 1; i++) {
      token.ThrowIfCancellationRequested();
      if (values[i] == 0 || values[i + 1] == 0 || Math.Sign(values[i]) == Math.Sign(values[i
          + 1])) {
        continue;
      }

      double left = point(input, i, values.Length - 1);
      double right = point(input, i + 1, values.Length - 1);
      SearchResult candidate;
      try {
        candidate = minimize(input, left, right, SearchMode.ROOT, 0, false, token);
      } catch (InputException) {
        throw new InputException($"Возможный разрыв при x≈{format(left + (right - left) / 2)}.");
      }

      double scale = Math.Min(Math.Abs(values[i]), Math.Abs(values[i + 1]));
      if (!isRootCandidate(input, candidate, scale)) {
        throw new InputException($"Возможный разрыв при x≈{format(left + (right - left) / 2)}.");
      }
    }
  }

  /// <summary>Ищет впадины целевой функции по предварительно вычисленным точкам.</summary>
  private static List<Basin> findBasins(double[] values) {
    var basins = new List<Basin>();
    for (int first = 0; first < values.Length;) {
      int last = first;
      while (last + 1 < values.Length && values[last + 1] == values[first]) {
        last++;
      }

      if ((first == 0 || values[first] < values[first - 1]) && (last == values.Length - 1
          || values[last] < values[last + 1])) {
        basins.Add(new Basin(first, last));
      }

      first = last + 1;
    }

    return basins;
  }

  private static (double left, double right) bounds(SearchInput input, Basin basin, int count) {
    return (point(input, Math.Max(0, basin.first - 1), count - 1), point(input, Math.Min(count - 1,
        basin.last + 1), count - 1));
  }

  private static double evaluate(SearchInput input, double x, SearchMode mode) {
    double y = input.formula.evaluate(x);
    if (!double.IsFinite(y)) {
      throw new InputException($"f(x) не определена при x≈{format(x)}.");
    }

    return score(y, mode);
  }

  /// <summary>Сводит максимум и поиск корня к задаче минимизации.</summary>
  private static double score(double y, SearchMode mode) {
    return mode switch {
      SearchMode.MAXIMUM => -y,
      SearchMode.ROOT => Math.Abs(y),
      _ => y
    };
  }

  private static bool isRootCandidate(SearchInput input, SearchResult result, double scale) {
    if (result.y == 0 || scale > 0 && Math.Abs(result.y) / scale <= ROOT_RELATIVE_TOLERANCE) {
      return true;
    }

    // Корень может лежать между соседними числами double, как sin(x)=0 около pi.
    // Смену знака учитываем лишь после сужения до машинной точности.
    double spacing = Math.Max(Math.Abs(Math.BitIncrement(result.left) - result.left), Math.Abs(
        result.right - Math.BitDecrement(result.right)));
    if (result.right - result.left > spacing * 8) {
      return false;
    }

    double leftY = input.formula.evaluate(result.left);
    double rightY = input.formula.evaluate(result.right);
    return double.IsFinite(leftY) && double.IsFinite(rightY) && Math.Sign(leftY) != Math.Sign(
        rightY);
  }

  private static double point(SearchInput input, int index, int steps) {
    return index == steps ? input.b : input.a + (input.b - input.a) * index / steps;
  }

  private static string format(double value) {
    return value.ToString("G6", CultureInfo.CurrentCulture);
  }
}
