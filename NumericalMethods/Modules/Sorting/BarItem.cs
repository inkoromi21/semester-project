using System.ComponentModel;

namespace NumericalMethods.Sorting;

public sealed class BarItem : INotifyPropertyChanged {
  private double width;
  public double Height { get; set; }
  public double Width {
    get => width;
    set {
      if (value == width) return;
      width = value;
      PropertyChanged?.Invoke(this, new(nameof(Width)));
    }
  }
  public string Label { get; set; } = "";
  public event PropertyChangedEventHandler? PropertyChanged;
}
