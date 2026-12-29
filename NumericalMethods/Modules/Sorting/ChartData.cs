using System.Collections.ObjectModel;

namespace NumericalMethods.Sorting;

public class ChartData {
  public ObservableCollection<BarItem> Bars { get; } = new ObservableCollection<BarItem>();
}
