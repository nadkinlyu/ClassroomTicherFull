using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace SmartUniversity.DocumentImport.Api.Services.DocumentReaders;

public sealed class XlsxDocumentReader : IDocumentReader
{
    public string Format => "xlsx";

    public DocumentContent Read(string path, int maxPages)
    {
        try
        {
            using var document = SpreadsheetDocument.Open(path, false);
            var workbook = document.WorkbookPart ?? throw new DocumentReadException("В XLSX нет книги.");
            var sheets = workbook.Workbook.Sheets?.Elements<Sheet>().ToList() ?? [];
            if (sheets.Count == 0)
            {
                throw new DocumentReadException("В XLSX нет листа.");
            }

            if (sheets.Count > maxPages)
            {
                throw new DocumentReadException($"В XLSX {sheets.Count} листов. Лимит — {maxPages}.");
            }

            var shared = workbook.SharedStringTablePart?.SharedStringTable;
            var styles = workbook.WorkbookStylesPart?.Stylesheet;
            var content = new DocumentContent();
            var pageNumber = 1;
            foreach (var sheet in sheets)
            {
                if (sheet.Id?.Value is null)
                {
                    throw new DocumentReadException("Лист XLSX не связан с данными.");
                }

                var worksheet = ((WorksheetPart)workbook.GetPartById(sheet.Id.Value)).Worksheet;
                var page = new DocumentPage { Number = pageNumber };
                page.Tables.Add(ReadSheet(worksheet, shared, styles, pageNumber));
                content.Pages.Add(page);
                pageNumber++;
            }

            return content;
        }
        catch (DocumentReadException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DocumentReadException("Файл XLSX повреждён или не является книгой Excel. " + ex.Message);
        }
    }

    private static DocumentTable ReadSheet(Worksheet worksheet, SharedStringTable? shared, Stylesheet? styles, int pageNumber)
    {
        var slots = new Dictionary<(int Row, int Column), Slot>();
        foreach (var row in worksheet.Descendants<Row>())
        {
            var fallbackRow = row.RowIndex?.Value is uint number ? (int)number : 0;
            foreach (var cell in row.Elements<Cell>())
            {
                var excelRow = RowNumber(cell.CellReference?.Value, fallbackRow);
                if (excelRow <= 0)
                {
                    continue;
                }

                var column = ColumnNumber(cell.CellReference?.Value);
                slots[(excelRow, column)] = new Slot { Text = CellText(cell, shared, styles) };
            }
        }

        foreach (var merge in worksheet.Elements<MergeCells>().SelectMany(item => item.Elements<MergeCell>()))
        {
            if (!TrySpan(merge.Reference?.Value, out var row1, out var column1, out var row2, out var column2))
            {
                continue;
            }

            var text = slots.GetValueOrDefault((row1, column1))?.Text ?? string.Empty;
            for (var row = row1; row <= row2; row++)
            {
                for (var column = column1; column <= column2; column++)
                {
                    var origin = row == row1 && column == column1;
                    var vertical = row != row1 && column == column1;
                    slots[(row, column)] = new Slot
                    {
                        Text = origin || vertical ? text : string.Empty,
                        HorizontalContinuation = column != column1,
                        VerticalContinuation = vertical
                    };
                }
            }
        }

        if (slots.Count > 0)
        {
            var maxColumn = slots.Keys.Max(key => key.Column);
            foreach (var existingRow in slots.Keys.Select(key => key.Row).Distinct().ToList())
            {
                for (var column = 0; column <= maxColumn; column++)
                {
                    slots.TryAdd((existingRow, column), new Slot());
                }
            }
        }

        var table = new DocumentTable { PageNumber = pageNumber };
        foreach (var rowNumber in slots.Keys.Select(x => x.Row).Distinct().Order())
        {
            var model = new DocumentRow { Index = rowNumber - 1 };
            foreach (var column in slots.Keys.Where(x => x.Row == rowNumber).Select(x => x.Column).Order())
            {
                var slot = slots[(rowNumber, column)];
                model.Cells.Add(new DocumentCell
                {
                    Column = column,
                    Text = slot.Text,
                    HorizontalContinuation = slot.HorizontalContinuation,
                    VerticalContinuation = slot.VerticalContinuation
                });
            }

            table.Rows.Add(model);
        }

        return table;
    }

    private static string CellText(Cell cell, SharedStringTable? shared, Stylesheet? styles)
    {
        if (cell.DataType?.Value == CellValues.SharedString && int.TryParse(cell.CellValue?.InnerText, out var index))
        {
            var item = shared?.Elements<SharedStringItem>().ElementAtOrDefault(index);
            return item is null ? string.Empty : SharedText(item);
        }

        if (cell.DataType?.Value == CellValues.InlineString)
        {
            return cell.InlineString?.InnerText ?? string.Empty;
        }

        var type = cell.DataType?.Value;
        if (type == CellValues.String || type == CellValues.Error)
        {
            return cell.CellValue?.InnerText ?? string.Empty;
        }

        var raw = cell.CellValue?.InnerText ?? string.Empty;
        if (raw.Length == 0)
        {
            return string.Empty;
        }

        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && IsDate(styles, cell))
        {
            return FormatExcelDate(number);
        }

        return raw.Trim();
    }

    private static string SharedText(SharedStringItem item)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var node in item.Descendants())
        {
            if (node is Text text)
            {
                builder.Append(text.Text);
            }
            else if (node is DocumentFormat.OpenXml.Spreadsheet.Break)
            {
                builder.Append('\n');
            }
        }

        return builder.Length == 0 ? item.InnerText : builder.ToString();
    }

    private static bool IsDate(Stylesheet? styles, Cell cell)
    {
        if (cell.StyleIndex?.Value is not uint index || styles?.CellFormats is null)
        {
            return false;
        }

        var format = styles.CellFormats.Elements<CellFormat>().ElementAtOrDefault((int)index);
        var formatId = format?.NumberFormatId?.Value;
        if (formatId is null)
        {
            return false;
        }

        if (formatId is >= 14 and <= 22 or >= 45 and <= 47)
        {
            return true;
        }

        var code = styles.NumberingFormats?.Elements<NumberingFormat>()
            .FirstOrDefault(item => item.NumberFormatId?.Value == formatId)?.FormatCode?.Value;
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var plain = code.Replace("\"", string.Empty, StringComparison.Ordinal);
        return plain.Contains('y') || plain.Contains('d') || plain.Contains('m') || plain.Contains('Y') || plain.Contains('D') || plain.Contains('M');
    }

    private static string FormatExcelDate(double number)
    {
        try
        {
            var date = DateTime.FromOADate(number);
            return date.TimeOfDay == TimeSpan.Zero
                ? date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
                : date.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        }
        catch (ArgumentException)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }
    }

    private static bool TrySpan(string? reference, out int row1, out int column1, out int row2, out int column2)
    {
        row1 = column1 = row2 = column2 = 0;
        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        var parts = reference.Split(':');
        if (parts.Length == 1)
        {
            parts = [parts[0], parts[0]];
        }

        if (parts.Length != 2)
        {
            return false;
        }

        column1 = ColumnNumber(parts[0]);
        row1 = RowNumber(parts[0], 0);
        column2 = ColumnNumber(parts[1]);
        row2 = RowNumber(parts[1], 0);
        if (row1 <= 0 || row2 <= 0)
        {
            return false;
        }

        if (row2 < row1)
        {
            (row1, row2) = (row2, row1);
        }

        if (column2 < column1)
        {
            (column1, column2) = (column2, column1);
        }

        return true;
    }

    private static int ColumnNumber(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return 0;
        }

        var index = 0;
        foreach (var character in reference)
        {
            if (!char.IsLetter(character))
            {
                break;
            }

            index = (index * 26) + (char.ToUpperInvariant(character) - 'A' + 1);
        }

        return Math.Max(0, index - 1);
    }

    private static int RowNumber(string? reference, int fallback)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return fallback;
        }

        var digits = new string(reference.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var row) ? row : fallback;
    }

    private sealed class Slot
    {
        public string Text { get; init; } = string.Empty;
        public bool HorizontalContinuation { get; init; }
        public bool VerticalContinuation { get; init; }
    }
}
