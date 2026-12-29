namespace NumericalMethods.Golden;

/// <summary>Найденная точка, значение исходной функции и оставшийся интервал.</summary>
public sealed record SearchResult(double x, double y, double left, double right);
