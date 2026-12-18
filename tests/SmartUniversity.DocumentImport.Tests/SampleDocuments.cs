using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Xlsx = DocumentFormat.OpenXml.Spreadsheet;

namespace SmartUniversity.DocumentImport.Tests;

internal static class SampleDocuments
{
    public static byte[] FacultyDocx() => Docx(
        new Paragraph(new Run(new Text("РАСПИСАНИЕ УЧЕБНО-ЭКЗАМЕННАЦИОННОЙ СЕССИИ"))),
        FacultyTable());

    public static byte[] FacultyXlsx() => Sheet(
        [
            ["2 курс", "", "", "", "", ""],
            ["День недели / Дата", "№ пары", "38.04.01 направление «Экономика»", "", "38.04.02 направление «Менеджмент»", ""],
            ["День недели / Дата", "№ пары", "ЭФ25ВР68АК1 (22М) (13 чел.) с 07.12.2026 г. по 26.12.2026 г.", "", "ЭФ25ВР68УР1 (24М) (20 чел.) с 07.12.2026 г. по 26.12.2026 г.", ""],
            ["Понедельник 07.12.2026г.", "4", "Аудит в государственных учреждениях (лк)\nст.преп. Бурдюжа Н.В.", "209 / к.11", "WEB программирование (back-end) (лк)\nдоц. Надькин Л.Ю.", "210 / к.11"],
            ["Понедельник 07.12.2026г.", "5", "Эконометрика (продвинутый курс) (лк)\nдоц. Леонова Н.Г.", "112 / к.11", "", ""],
            ["Вторник 08.12.2026г.", "7", "", "", "WEB программирование (back-end) (лб) 1 подгруппа\nдоц. Надькин Л.Ю.", "314 / к.11"]
        ],
        []);

    private static Table FacultyTable() => Table(
        Row(Cell("2 курс")),
        Row("День недели / Дата", "№ пары", "38.04.01 направление «Экономика»", "", "38.04.02 направление «Менеджмент»", ""),
        Row(
            "День недели / Дата",
            "№ пары",
            "ЭФ25ВР68АК1 (22М) (13 чел.) с 07.12.2026 г. по 26.12.2026 г.",
            "",
            "ЭФ25ВР68УР1 (24М) (20 чел.) с 07.12.2026 г. по 26.12.2026 г.",
            ""),
        Row(
            Cell("Понедельник 07.12.2026г."),
            Cell("4"),
            Multiline("Аудит в государственных учреждениях (лк)", "ст.преп. Бурдюжа Н.В."),
            Cell("209 / к.11"),
            Multiline("WEB программирование (back-end) (лк)", "доц. Надькин Л.Ю."),
            Cell("210 / к.11")),
        Row(
            Cell("Понедельник 07.12.2026г."),
            Cell("5"),
            Multiline("Эконометрика (продвинутый курс) (лк)", "доц. Леонова Н.Г."),
            Cell("112 / к.11"),
            Cell(""),
            Cell("")),
        Row(
            Cell("Вторник 08.12.2026г."),
            Cell("7"),
            Cell(""),
            Cell(""),
            Multiline("WEB программирование (back-end) (лб) 1 подгруппа", "доц. Надькин Л.Ю."),
            Cell("314 / к.11")));

    public static byte[] ExcelDateXlsx()
    {
        var serial = new DateTime(2026, 12, 15).ToOADate().ToString(CultureInfo.InvariantCulture);
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var workbook = document.AddWorkbookPart();
            workbook.Workbook = new Xlsx.Workbook();
            var styles = workbook.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new Xlsx.Stylesheet(
                new Xlsx.Fonts(new Xlsx.Font()),
                new Xlsx.Fills(new Xlsx.Fill(new Xlsx.PatternFill { PatternType = Xlsx.PatternValues.None })),
                new Xlsx.Borders(new Xlsx.Border()),
                new Xlsx.CellFormats(
                    new Xlsx.CellFormat(),
                    new Xlsx.CellFormat { NumberFormatId = 14, ApplyNumberFormat = true }));
            var worksheetPart = workbook.AddNewPart<WorksheetPart>();
            var row = new Xlsx.Row { RowIndex = 1 };
            row.Append(new Xlsx.Cell
            {
                CellReference = "A1",
                StyleIndex = 1,
                CellValue = new Xlsx.CellValue(serial)
            });
            worksheetPart.Worksheet = new Xlsx.Worksheet(new Xlsx.SheetData(row));
            workbook.Workbook.Append(new Xlsx.Sheets(new Xlsx.Sheet
            {
                Id = workbook.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "Дата"
            }));
            workbook.Workbook.Save();
        }

        return stream.ToArray();
    }

    private static byte[] Sheet(string[][] rows, IReadOnlyList<string> merges)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var workbook = document.AddWorkbookPart();
            workbook.Workbook = new Xlsx.Workbook();
            var worksheetPart = workbook.AddNewPart<WorksheetPart>();
            var data = new Xlsx.SheetData();
            for (var rowIndex = 0; rowIndex < rows.Length; rowIndex++)
            {
                var row = new Xlsx.Row { RowIndex = (uint)(rowIndex + 1) };
                for (var column = 0; column < rows[rowIndex].Length; column++)
                {
                    if (rows[rowIndex][column].Length == 0)
                    {
                        continue;
                    }

                    row.Append(new Xlsx.Cell
                    {
                        CellReference = ColumnName(column) + (rowIndex + 1),
                        DataType = Xlsx.CellValues.InlineString,
                        InlineString = new Xlsx.InlineString(new Xlsx.Text(rows[rowIndex][column]) { Space = SpaceProcessingModeValues.Preserve })
                    });
                }

                data.Append(row);
            }

            var worksheet = new Xlsx.Worksheet(data);
            if (merges.Count > 0)
            {
                var merged = new Xlsx.MergeCells();
                foreach (var merge in merges)
                {
                    merged.Append(new Xlsx.MergeCell { Reference = merge });
                }

                worksheet.Append(merged);
            }

            worksheetPart.Worksheet = worksheet;
            workbook.Workbook.Append(new Xlsx.Sheets(new Xlsx.Sheet
            {
                Id = workbook.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "Расписание"
            }));
            workbook.Workbook.Save();
        }

        return stream.ToArray();
    }

    private static string ColumnName(int column)
    {
        var name = string.Empty;
        var index = column + 1;
        while (index > 0)
        {
            index--;
            name = (char)('A' + (index % 26)) + name;
            index /= 26;
        }

        return name;
    }

    private static byte[] Docx(params OpenXmlElement[] body)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document(new Body(body));
            main.Document.Save();
        }

        return stream.ToArray();
    }

    private static Table Table(params TableRow[] rows) => new(rows);

    private static TableRow Row(params string[] cells) => new(cells.Select(cell => Cell(cell)));

    private static TableRow Row(params TableCell[] cells) => new(cells);

    private static TableCell Cell(string text, MergedCellValues? merge = null)
    {
        var cell = new TableCell();
        if (merge is not null)
        {
            cell.Append(new TableCellProperties(new VerticalMerge { Val = merge }));
        }

        cell.Append(new Paragraph(new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve })));
        return cell;
    }

    private static TableCell Multiline(params string[] lines)
    {
        var cell = new TableCell();
        foreach (var line in lines)
        {
            cell.Append(new Paragraph(new Run(new Text(line) { Space = SpaceProcessingModeValues.Preserve })));
        }

        return cell;
    }
}
