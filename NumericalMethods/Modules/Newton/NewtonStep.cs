namespace NumericalMethods.Newton;

public sealed record NewtonStep(double x, double y, string note = "Шаг Ньютона",
    double? angle = null);
