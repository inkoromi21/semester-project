namespace NumericalMethods.Sorting;

public class SortRequest {
  public string AlgorithmName { get; }
  public Func<List<double>, bool, int, bool, int, CancellationToken, SortExecution> SortMethod { get; }

  public SortRequest(string algorithmName, Func<List<double>, bool, int, bool, int, CancellationToken, SortExecution> sortMethod) {
    AlgorithmName = algorithmName;
    SortMethod = sortMethod;
  }
}
