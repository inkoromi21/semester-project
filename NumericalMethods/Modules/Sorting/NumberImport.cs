using Microsoft.VisualBasic.FileIO;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Globalization;

namespace NumericalMethods.Sorting;

internal static class NumberImport {
  internal static List<double> ReadTextValues(string text) {
    List<double> values = new List<double>();
    using StringReader reader = new StringReader(text);
    string? line;

    while ((line = reader.ReadLine()) != null) {
      string[] fields = Regex.Split(line.Trim(), @"[;\s]+");
      AddNumericRow(fields, values);
    }

    return values;
  }

  internal static List<double> ReadCsvValues(string text, string delimiter) {
    List<double> values = new List<double>();
    using StringReader reader = new StringReader(text);
    using TextFieldParser parser = new TextFieldParser(reader);
    parser.SetDelimiters(delimiter);
    parser.HasFieldsEnclosedInQuotes = true;

    while (!parser.EndOfData) {
      string[]? fields = parser.ReadFields();

      if (fields != null) {
        AddNumericRow(fields, values);
      }
    }

    return values;
  }

  internal static string DetectCsvDelimiter(string text) {
    using StringReader reader = new StringReader(text);
    string? line;

    while ((line = reader.ReadLine()) != null) {
      if (line.Trim().Length == 0) {
        continue;
      }

      if (line.Contains(';')) {
        return ";";
      }

      if (line.Contains(',')) {
        return ",";
      }
    }

    return ",";
  }

  internal static void AddNumericRow(string[] fields, List<double> values) {
    List<double> rowValues = new List<double>();

    foreach (string field in fields) {
      string valueText = field.Trim();

      if (valueText.Length == 0) {
        continue;
      }

      double value;

      if (!TryParseNumber(valueText, out value)) {
        return;
      }

      rowValues.Add(value);
    }

    values.AddRange(rowValues);
  }

  internal static string CreateGoogleCsvUrl(string sourceUrl) {
    if (!Uri.TryCreate(sourceUrl.Trim(), UriKind.Absolute, out var url)
        || url.Scheme != "https" || url.Host != "docs.google.com")
      throw new FormatException("Укажите ссылку на Google Таблицу.");
    var match = Regex.Match(url.AbsolutePath, @"/spreadsheets/d/([\w-]+)");
    if (!match.Success) throw new FormatException("Не найден идентификатор таблицы.");
    var gid = Regex.Match(url.Query + url.Fragment, @"[?#&]gid=(\d+)");
    string sheet = gid.Success ? "&gid=" + gid.Groups[1].Value : "";
    return $"https://docs.google.com/spreadsheets/d/{match.Groups[1].Value}/export?format=csv{sheet}";
  }

  internal static List<double> ReadExcelValues(string filePath) {
    string firstExcelSheetPath = "xl/worksheets/sheet1.xml";
    XNamespace sheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    List<double> values = new List<double>();
    using ZipArchive archive = ZipFile.OpenRead(filePath);
    ZipArchiveEntry? sheet = archive.GetEntry(firstExcelSheetPath);

    if (sheet == null) {
      throw new InvalidOperationException("Первый лист Excel не найден.");
    }

    List<string> sharedStrings = ReadSharedStrings(archive, sheetNamespace);
    using Stream sheetStream = sheet.Open();
    XDocument document = XDocument.Load(sheetStream);

    foreach (XElement row in document.Descendants(sheetNamespace + "row")) {
      List<string> fields = new List<string>();

      foreach (XElement cell in row.Elements(sheetNamespace + "c")) {
        fields.Add(ReadExcelCell(cell, sharedStrings, sheetNamespace));
      }

      AddNumericRow(fields.ToArray(), values);
    }

    return values;
  }

  internal static List<string> ReadSharedStrings(ZipArchive archive, XNamespace sheetNamespace) {
    List<string> sharedStrings = new List<string>();
    ZipArchiveEntry? entry = archive.GetEntry("xl/sharedStrings.xml");

    if (entry == null) {
      return sharedStrings;
    }

    using Stream stringStream = entry.Open();
    XDocument document = XDocument.Load(stringStream);

    foreach (XElement item in document.Descendants(sheetNamespace + "si")) {
      string text = "";

      foreach (XElement part in item.Descendants(sheetNamespace + "t")) {
        text += part.Value;
      }

      sharedStrings.Add(text);
    }

    return sharedStrings;
  }

  internal static string ReadExcelCell(XElement cell, List<string> sharedStrings, XNamespace sheetNamespace) {
    string cellType = (string?)cell.Attribute("t") ?? "";
    string valueText = cell.Element(sheetNamespace + "v")?.Value ?? "";

    if (cellType == "s") {
      int stringIndex;

      if (int.TryParse(valueText, out stringIndex) && stringIndex >= 0 && stringIndex < sharedStrings.Count) {
        return sharedStrings[stringIndex];
      }

      return "Неверное текстовое значение";
    }

    if (cellType == "inlineStr") {
      valueText = "";

      foreach (XElement part in cell.Descendants(sheetNamespace + "t")) {
        valueText += part.Value;
      }
    }

    if (cellType == "b") {
      return valueText == "1" ? "TRUE" : "FALSE";
    }

    return valueText;
  }

  internal static double ParseNumber(string text) {
    double value;

    if (TryParseNumber(text, out value)) {
      return value;
    }

    throw new FormatException("Значение «" + text + "» не является числом.");
  }

  internal static bool TryParseNumber(string text, out double value) {
    if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) && double.IsFinite(value)) {
      return true;
    }

    return double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
           double.IsFinite(value);
  }

}
