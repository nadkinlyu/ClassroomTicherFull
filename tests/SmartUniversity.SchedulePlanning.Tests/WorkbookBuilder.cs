using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace SmartUniversity.SchedulePlanning.Tests;

internal static class WorkbookBuilder
{
    public static byte[] Table(IReadOnlyList<string> headers, IReadOnlyList<string[]> rows)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();
            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var sheetData = new SheetData();
            worksheetPart.Worksheet = new Worksheet(sheetData);
            var sheets = workbookPart.Workbook.AppendChild(new Sheets());
            sheets.Append(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "Load"
            });
            sheetData.Append(Row(1, headers));
            for (var i = 0; i < rows.Count; i++)
            {
                sheetData.Append(Row(i + 2, rows[i]));
            }

            workbookPart.Workbook.Save();
        }

        return stream.ToArray();
    }

    private static Row Row(int index, IReadOnlyList<string> values)
    {
        var row = new Row { RowIndex = (uint)index };
        for (var column = 0; column < values.Count; column++)
        {
            row.Append(new Cell
            {
                CellReference = ColumnName(column + 1) + index.ToString(),
                DataType = CellValues.String,
                CellValue = new CellValue(values[column])
            });
        }

        return row;
    }

    private static string ColumnName(int column)
    {
        var name = "";
        while (column > 0)
        {
            column--;
            name = (char)('A' + column % 26) + name;
            column /= 26;
        }

        return name;
    }
}
