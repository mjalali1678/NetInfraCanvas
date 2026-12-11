using ClosedXML.Excel;

namespace NetInfraCanvas.Api.Services;

public interface IExcelExportService { byte[] Create<T>(IEnumerable<T> rows, string worksheetName); }
public sealed class ExcelExportService : IExcelExportService
{
    public byte[] Create<T>(IEnumerable<T> rows, string worksheetName) { using var workbook = new XLWorkbook(); var sheet = workbook.Worksheets.Add(string.IsNullOrWhiteSpace(worksheetName) ? "Export" : worksheetName[..Math.Min(31, worksheetName.Length)]); sheet.Cell(1,1).InsertTable(rows, true); sheet.Row(1).Style.Font.Bold = true; sheet.SheetView.FreezeRows(1); sheet.Columns().AdjustToContents(4, 60); using var stream = new MemoryStream(); workbook.SaveAs(stream); return stream.ToArray(); }
}
