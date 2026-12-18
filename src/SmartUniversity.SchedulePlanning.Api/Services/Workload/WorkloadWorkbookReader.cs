using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace SmartUniversity.SchedulePlanning.Api.Services.Workload;

public sealed class WorkloadReadException : Exception
{
    public WorkloadReadException(string message) : base(message)
    {
    }
}

public sealed class WorkloadSheet
{
    public string? AcademicYear { get; init; }
    public string? Department { get; init; }
    public string? TeacherName { get; init; }
    public string? Position { get; init; }
    public IReadOnlyList<string> Columns { get; init; } = [];
    public IReadOnlyList<string> UnmappedColumns { get; init; } = [];
    public IReadOnlyList<WorkloadLine> Rows { get; init; } = [];
}

public sealed class WorkloadLine
{
    public string? Section { get; set; }
    public int SheetRow { get; set; }
    public int? LineNumber { get; set; }
    public string Direction { get; set; } = "";
    public string Discipline { get; set; } = "";
    public string StudyForm { get; set; } = "";
    public int Semester { get; set; }
    public string? TeacherName { get; set; }
    public int StreamCount { get; set; }
    public int GroupCount { get; set; }
    public int SubgroupCount { get; set; }
    public int StudentCount { get; set; }
    public decimal LecturesPlan { get; set; }
    public decimal LecturesTotal { get; set; }
    public decimal PracticePlan { get; set; }
    public decimal PracticeTotal { get; set; }
    public decimal LaboratoryPlan { get; set; }
    public decimal LaboratoryTotal { get; set; }
    public decimal Consultations { get; set; }
    public decimal Credits { get; set; }
    public decimal Exams { get; set; }
    public decimal CorrespondenceControls { get; set; }
    public decimal CourseWorks { get; set; }
    public decimal CourseDefenses { get; set; }
    public decimal EducationalPractice { get; set; }
    public decimal IndustrialPracticeIndividual { get; set; }
    public decimal IndustrialPracticeGroup { get; set; }
    public decimal WrittenWorks { get; set; }
    public decimal DiplomaSupervision { get; set; }
    public decimal PostgraduateSupervision { get; set; }
    public decimal OrganizationalSupport { get; set; }
    public decimal StateCommission { get; set; }
    public decimal DepartmentManagement { get; set; }
    public decimal StateCommissionPreparation { get; set; }
    public decimal IndividualLessons { get; set; }
    public decimal TotalHours { get; set; }
    public decimal? StaffRate { get; set; }
}

public static class WorkloadWorkbookReader
{
    private static readonly Regex YearRegex = new(@"(\d{4})\s*[-–—]\s*(\d{4})", RegexOptions.Compiled);
    private static readonly Regex PersonRegex = new(@"^[А-ЯЁ][а-яё]+(?:-[А-ЯЁ][а-яё]+)?\s+[А-ЯЁ]\.\s*[А-ЯЁ]\.?$", RegexOptions.Compiled);

    public static WorkloadSheet Read(Stream stream)
    {
        MemoryStream buffer;
        if (stream is MemoryStream memory && memory.CanSeek)
        {
            buffer = memory;
            buffer.Position = 0;
        }
        else
        {
            buffer = new MemoryStream();
            stream.CopyTo(buffer);
            buffer.Position = 0;
        }

        SpreadsheetDocument document;
        try
        {
            document = SpreadsheetDocument.Open(buffer, false);
        }
        catch (Exception ex) when (ex is InvalidDataException or OpenXmlPackageException or IOException)
        {
            throw new WorkloadReadException("Не удалось прочитать книгу Excel. Нужен файл .xlsx.");
        }

        using (document)
        {
            var workbook = document.WorkbookPart ?? throw new WorkloadReadException("В книге нет рабочей книги.");
            var shared = workbook.SharedStringTablePart?.SharedStringTable;
            WorkloadReadException? last = null;
            foreach (var sheet in workbook.Workbook.Sheets?.Elements<Sheet>() ?? [])
            {
                if (workbook.GetPartById(sheet.Id!) is not WorksheetPart part)
                {
                    continue;
                }

                try
                {
                    var parsed = Interpret(part.Worksheet, shared);
                    if (parsed.Rows.Count > 0)
                    {
                        return parsed;
                    }

                    last = new WorkloadReadException("В файле не найдены строки учебной нагрузки.");
                }
                catch (WorkloadReadException ex)
                {
                    last = ex;
                }
            }

            throw last ?? new WorkloadReadException("В книге нет листа с учебной нагрузкой.");
        }
    }

    private static WorkloadSheet Interpret(Worksheet worksheet, SharedStringTable? shared)
    {
        var grid = ReadGrid(worksheet, shared);
        if (grid.MaxRow == 0)
        {
            throw new WorkloadReadException("Лист Excel пуст.");
        }

        var headerRow = FindHeaderRow(grid);
        var subheaderRow = 0;
        var cursor = headerRow + 1;
        if (IsNumberRow(grid, cursor))
        {
            cursor++;
        }
        else if (LooksLikeSubheader(grid, cursor))
        {
            subheaderRow = cursor;
            cursor++;
            if (IsNumberRow(grid, cursor))
            {
                cursor++;
            }
        }

        var mapped = MapColumns(grid, headerRow, subheaderRow);
        if (!mapped.Any(x => x.Field == WorkloadField.Discipline))
        {
            throw new WorkloadReadException("В таблице нет столбца с наименованием дисциплины.");
        }

        if (!mapped.Any(x => x.Field == WorkloadField.Semester))
        {
            throw new WorkloadReadException("В таблице нет столбца «Семестр».");
        }

        var preamble = Preamble(grid, headerRow);
        var rows = new List<WorkloadLine>();
        string? section = null;
        for (var rowIndex = cursor; rowIndex <= grid.MaxRow && rows.Count < 5000; rowIndex++)
        {
            if (IsTotalRow(grid, mapped, rowIndex))
            {
                continue;
            }

            var discipline = Collapse(Text(grid, mapped, rowIndex, WorkloadField.Discipline));
            if (discipline.Length == 0)
            {
                if (!HasMetric(grid, mapped, rowIndex))
                {
                    var banner = Banner(grid, mapped, rowIndex);
                    if (banner.Length > 0)
                    {
                        section = banner;
                    }
                }

                continue;
            }

            if (Norm(discipline) == "итого")
            {
                continue;
            }

            if (!TryInt(Text(grid, mapped, rowIndex, WorkloadField.Semester), out var semester) || semester is < 1 or > 12)
            {
                continue;
            }

            var line = new WorkloadLine
            {
                Section = section,
                SheetRow = rowIndex,
                Discipline = TrimTo(discipline, 500),
                Direction = TrimTo(Collapse(Text(grid, mapped, rowIndex, WorkloadField.Direction)), 500),
                StudyForm = TrimTo(Collapse(Text(grid, mapped, rowIndex, WorkloadField.StudyForm)), 40),
                Semester = semester,
                TeacherName = ReadSurname(Text(grid, mapped, rowIndex, WorkloadField.Teacher))
            };

            if (TryInt(Text(grid, mapped, rowIndex, WorkloadField.LineNumber), out var lineNumber))
            {
                line.LineNumber = lineNumber;
            }

            line.StreamCount = Count(grid, mapped, rowIndex, WorkloadField.Streams);
            line.GroupCount = Count(grid, mapped, rowIndex, WorkloadField.Groups);
            line.SubgroupCount = Count(grid, mapped, rowIndex, WorkloadField.Subgroups);
            line.StudentCount = Count(grid, mapped, rowIndex, WorkloadField.Students);
            ApplyHours(grid, mapped, rowIndex, line);
            if (string.IsNullOrWhiteSpace(line.TeacherName))
            {
                line.TeacherName = preamble.TeacherName;
            }

            rows.Add(line);
        }

        if (rows.Count == 0)
        {
            throw new WorkloadReadException("В файле не найдены строки учебной нагрузки.");
        }

        var names = rows.Select(x => x.TeacherName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var teacherName = names.Count switch
        {
            1 => names[0],
            0 => preamble.TeacherName,
            _ => null
        };

        return new WorkloadSheet
        {
            AcademicYear = preamble.AcademicYear,
            Department = preamble.Department,
            TeacherName = teacherName,
            Position = preamble.Position,
            Columns = mapped.Where(x => x.Field != WorkloadField.Ignore).Select(x => x.Label).ToList(),
            UnmappedColumns = mapped.Where(x => x.Field == WorkloadField.Ignore).Select(x => x.Label).ToList(),
            Rows = rows
        };
    }

    private static List<MappedColumn> MapColumns(Grid grid, int headerRow, int subheaderRow)
    {
        var columns = new List<MappedColumn>();
        for (var col = 1; col <= grid.MaxColumn; col++)
        {
            var parent = HeaderText(grid, headerRow, col);
            var child = subheaderRow == 0 ? "" : Collapse(grid.Get(subheaderRow, col));
            if (parent.Length == 0 && child.Length == 0)
            {
                continue;
            }

            var field = MatchField(parent, child);
            var side = SideOf(child);
            if (field == WorkloadField.Practice && Norm(parent) is "практика" or "практика учебная")
            {
                field = MatchPractice(child);
            }

            columns.Add(new MappedColumn(col, Label(parent, child), field, side));
        }

        if (columns.Count > 0)
        {
            var last = columns[^1];
            columns[^1] = last with
            {
                Field = WorkloadField.Teacher,
                Side = HourSide.None,
                Label = SurnameColumnLabel(last.Label)
            };
        }

        return columns;
    }

    private static string SurnameColumnLabel(string header)
    {
        var text = Norm(header);
        if (text.Contains("фамил") || text.Contains("препод") || text == "фио")
        {
            return header;
        }

        return "Фамилия преподавателя";
    }

    private static string HeaderText(Grid grid, int headerRow, int col)
    {
        var direct = Collapse(grid.Get(headerRow, col));
        if (direct.Length > 0)
        {
            return direct;
        }

        foreach (var merge in grid.Merges)
        {
            if (merge.Contains(headerRow, col))
            {
                return Collapse(grid.Get(merge.R1, merge.C1));
            }
        }

        return "";
    }

    private static WorkloadField MatchField(string parent, string child)
    {
        var raw = parent.Trim();
        if (raw is "№" or "#" or "N" or "No" or "№ п/п")
        {
            return WorkloadField.LineNumber;
        }

        var text = Norm(parent);
        if (text.Length == 0)
        {
            text = Norm(child);
        }

        if (text.Contains("ставк"))
        {
            return WorkloadField.StaffRate;
        }

        if (text is "итого" || text.StartsWith("итого ", StringComparison.Ordinal))
        {
            return WorkloadField.TotalHours;
        }

        if (text.Contains("наименован") || text.Contains("дисциплин"))
        {
            return WorkloadField.Discipline;
        }

        if (text.Contains("направлен") || text.Contains("профил"))
        {
            return WorkloadField.Direction;
        }

        if (text.Contains("форма обучен") || text == "форма")
        {
            return WorkloadField.StudyForm;
        }

        if (text.Contains("семестр"))
        {
            return WorkloadField.Semester;
        }

        if (text.Contains("поток"))
        {
            return WorkloadField.Streams;
        }

        if (text.Contains("подгруп"))
        {
            return WorkloadField.Subgroups;
        }

        if (text.Contains("груп"))
        {
            return WorkloadField.Groups;
        }

        if (text.Contains("письмен"))
        {
            return WorkloadField.WrittenWorks;
        }

        if ((text.Contains("контр") && text.Contains("студент")) || (text.Contains("з о") && text.Contains("студент")))
        {
            return WorkloadField.CorrespondenceControls;
        }

        if (text.Contains("студент"))
        {
            return WorkloadField.Students;
        }

        if (text.Contains("лекц"))
        {
            return WorkloadField.Lectures;
        }

        if (text.Contains("семин") || (text.Contains("практ") && text.Contains("семин")))
        {
            return WorkloadField.Practice;
        }

        if (text is "практика" || text.StartsWith("практика ", StringComparison.Ordinal))
        {
            return MatchPractice(child);
        }

        if (text.Contains("лабор"))
        {
            return WorkloadField.Laboratory;
        }

        if (text.Contains("консультац"))
        {
            return WorkloadField.Consultations;
        }

        if (text.Contains("зачет"))
        {
            return WorkloadField.Credits;
        }

        if (text.Contains("начит"))
        {
            return WorkloadField.StateCommissionPreparation;
        }

        if (text.Contains("экзамен"))
        {
            return WorkloadField.Exams;
        }

        if (text.Contains("прием") && text.Contains("курс"))
        {
            return WorkloadField.CourseDefenses;
        }

        if (text.Contains("курс"))
        {
            return WorkloadField.CourseWorks;
        }

        if (text.Contains("дипл"))
        {
            return WorkloadField.DiplomaSupervision;
        }

        if (text.Contains("аспирант"))
        {
            return WorkloadField.PostgraduateSupervision;
        }

        if (text.Contains("обеспечен"))
        {
            return WorkloadField.OrganizationalSupport;
        }

        if (text.Contains("кафедр"))
        {
            return WorkloadField.DepartmentManagement;
        }

        if (text.Contains("гак"))
        {
            return WorkloadField.StateCommission;
        }

        if (text.Contains("инд") && text.Contains("занят"))
        {
            return WorkloadField.IndividualLessons;
        }

        if (text.Contains("фамил") || text.Contains("препод") || text == "фио")
        {
            return WorkloadField.Teacher;
        }

        if (text.Contains("практ"))
        {
            return WorkloadField.Practice;
        }

        return WorkloadField.Ignore;
    }

    private static WorkloadField MatchPractice(string child)
    {
        var text = Norm(child);
        if (text.Contains("инд"))
        {
            return WorkloadField.IndustrialPracticeIndividual;
        }

        if (text.Contains("гр"))
        {
            return WorkloadField.IndustrialPracticeGroup;
        }

        return WorkloadField.EducationalPractice;
    }

    private static HourSide SideOf(string child)
    {
        var text = Norm(child);
        if (text.Contains("по плану") || text == "план")
        {
            return HourSide.Plan;
        }

        if (text.Contains("всего"))
        {
            return HourSide.Total;
        }

        return HourSide.None;
    }

    private static void ApplyHours(Grid grid, IReadOnlyList<MappedColumn> columns, int row, WorkloadLine line)
    {
        foreach (var column in columns)
        {
            if (!TryDecimal(grid.Get(row, column.Index), out var value))
            {
                continue;
            }

            switch (column.Field, column.Side)
            {
                case (WorkloadField.Lectures, HourSide.Plan): line.LecturesPlan = value; break;
                case (WorkloadField.Lectures, _): line.LecturesTotal = value; break;
                case (WorkloadField.Practice, HourSide.Plan): line.PracticePlan = value; break;
                case (WorkloadField.Practice, _): line.PracticeTotal = value; break;
                case (WorkloadField.Laboratory, HourSide.Plan): line.LaboratoryPlan = value; break;
                case (WorkloadField.Laboratory, _): line.LaboratoryTotal = value; break;
                case (WorkloadField.Consultations, _): line.Consultations = value; break;
                case (WorkloadField.Credits, _): line.Credits = value; break;
                case (WorkloadField.Exams, _): line.Exams = value; break;
                case (WorkloadField.CorrespondenceControls, _): line.CorrespondenceControls = value; break;
                case (WorkloadField.CourseWorks, _): line.CourseWorks = value; break;
                case (WorkloadField.CourseDefenses, _): line.CourseDefenses = value; break;
                case (WorkloadField.EducationalPractice, _): line.EducationalPractice = value; break;
                case (WorkloadField.IndustrialPracticeIndividual, _): line.IndustrialPracticeIndividual = value; break;
                case (WorkloadField.IndustrialPracticeGroup, _): line.IndustrialPracticeGroup = value; break;
                case (WorkloadField.WrittenWorks, _): line.WrittenWorks = value; break;
                case (WorkloadField.DiplomaSupervision, _): line.DiplomaSupervision = value; break;
                case (WorkloadField.PostgraduateSupervision, _): line.PostgraduateSupervision = value; break;
                case (WorkloadField.OrganizationalSupport, _): line.OrganizationalSupport = value; break;
                case (WorkloadField.StateCommission, _): line.StateCommission = value; break;
                case (WorkloadField.DepartmentManagement, _): line.DepartmentManagement = value; break;
                case (WorkloadField.StateCommissionPreparation, _): line.StateCommissionPreparation = value; break;
                case (WorkloadField.IndividualLessons, _): line.IndividualLessons = value; break;
                case (WorkloadField.TotalHours, _): line.TotalHours = value; break;
                case (WorkloadField.StaffRate, _): line.StaffRate = value; break;
            }
        }
    }

    private static PreambleInfo Preamble(Grid grid, int headerRow)
    {
        string? year = null;
        string? teacher = null;
        string? position = null;
        string? department = null;
        foreach (var cell in grid.Cells.Where(x => x.Row < headerRow).OrderBy(x => x.Row).ThenBy(x => x.Col))
        {
            var text = Collapse(cell.Text);
            if (text.Length == 0)
            {
                continue;
            }

            if (year is null && YearRegex.Match(text) is { Success: true } match)
            {
                year = match.Groups[1].Value + "-" + match.Groups[2].Value;
            }

            if (teacher is null && IsPersonName(text))
            {
                teacher = text;
            }

            if (position is null && IsPosition(text))
            {
                position = text;
            }

            if (department is null && IsDepartment(text))
            {
                department = text;
            }
        }

        return new PreambleInfo(year, department, teacher, position);
    }

    private static bool IsDepartment(string text)
    {
        if (text.Length is < 2 or > 30 || IsPersonName(text) || IsPosition(text) || YearRegex.IsMatch(text))
        {
            return false;
        }

        var norm = Norm(text);
        return !norm.Contains("нагруз") && !norm.Contains("уч год") && !norm.Contains("распредел") && !norm.Contains("соглас");
    }

    private static bool IsPersonName(string text) => PersonRegex.IsMatch(text.Trim());

    private static bool IsPosition(string text)
    {
        var norm = Norm(text);
        return norm is "доцент" or "профессор" or "преподаватель" or "старший преподаватель" or "ассистент" or "заведующий кафедрой";
    }

    private static bool IsTotalRow(Grid grid, IReadOnlyList<MappedColumn> columns, int row)
    {
        foreach (var column in columns)
        {
            var norm = Norm(grid.Get(row, column.Index));
            if (norm == "итого")
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasMetric(Grid grid, IReadOnlyList<MappedColumn> columns, int row)
    {
        foreach (var column in columns)
        {
            if (!IsMetric(column.Field))
            {
                continue;
            }

            if (TryDecimal(grid.Get(row, column.Index), out var value) && value != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static string Banner(Grid grid, IReadOnlyList<MappedColumn> columns, int row)
    {
        var parts = new List<string>();
        foreach (var column in columns)
        {
            if (column.Field is WorkloadField.Discipline or WorkloadField.Semester or WorkloadField.Teacher)
            {
                continue;
            }

            var text = Collapse(grid.Get(row, column.Index));
            if (text.Length == 0 || TryDecimal(text, out _))
            {
                continue;
            }

            parts.Add(text);
        }

        return TrimTo(string.Join(' ', parts), 200);
    }

    private static string Text(Grid grid, IReadOnlyList<MappedColumn> columns, int row, WorkloadField field)
    {
        var column = columns.FirstOrDefault(x => x.Field == field);
        return column is null ? "" : grid.Get(row, column.Index);
    }

    private static int Count(Grid grid, IReadOnlyList<MappedColumn> columns, int row, WorkloadField field) =>
        TryInt(Text(grid, columns, row, field), out var value) ? value : 0;

    private static int FindHeaderRow(Grid grid)
    {
        int? fallback = null;
        foreach (var cell in grid.Cells)
        {
            var norm = Norm(cell.Text);
            if (norm.Contains("наименование дисциплины"))
            {
                return cell.Row;
            }

            if (fallback is null && norm.Contains("дисциплин") && cell.Text.Trim().Length <= 80)
            {
                fallback = cell.Row;
            }
        }

        return fallback ?? throw new WorkloadReadException("В файле не найдена шапка таблицы нагрузки.");
    }

    private static bool LooksLikeSubheader(Grid grid, int row)
    {
        var hits = 0;
        for (var col = 1; col <= grid.MaxColumn; col++)
        {
            var norm = Norm(grid.Get(row, col));
            if (norm is "по плану" or "всего" or "план" || norm.Contains("учебн") || norm.Contains("производ"))
            {
                hits++;
            }
        }

        return hits >= 2;
    }

    private static bool IsNumberRow(Grid grid, int row)
    {
        if (row > grid.MaxRow)
        {
            return false;
        }

        var numbers = new List<int>();
        var other = 0;
        for (var col = 1; col <= grid.MaxColumn; col++)
        {
            var text = grid.Get(row, col).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                numbers.Add(number);
            }
            else
            {
                other++;
            }
        }

        if (other > 0 || numbers.Count < 8)
        {
            return false;
        }

        for (var i = 1; i < numbers.Count; i++)
        {
            if (numbers[i] < numbers[i - 1])
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsMetric(WorkloadField field) => field is not (
        WorkloadField.Ignore or
        WorkloadField.LineNumber or
        WorkloadField.Direction or
        WorkloadField.Discipline or
        WorkloadField.StudyForm or
        WorkloadField.Semester or
        WorkloadField.Teacher);

    private static Grid ReadGrid(Worksheet worksheet, SharedStringTable? shared)
    {
        var cells = new Dictionary<(int Row, int Col), string>();
        var list = new List<GridCell>();
        var maxRow = 0;
        var maxColumn = 0;
        foreach (var row in worksheet.GetFirstChild<SheetData>()?.Elements<Row>() ?? [])
        {
            foreach (var cell in row.Elements<Cell>())
            {
                if (cell.CellReference?.Value is not string reference)
                {
                    continue;
                }

                var (col, rowIndex) = ParseRef(reference);
                var text = CellText(cell, shared);
                cells[(rowIndex, col)] = text;
                if (text.Length > 0)
                {
                    list.Add(new GridCell(rowIndex, col, text));
                }

                maxRow = Math.Max(maxRow, rowIndex);
                maxColumn = Math.Max(maxColumn, col);
            }
        }

        var merges = new List<Merge>();
        foreach (var merge in worksheet.Elements<MergeCells>().SelectMany(x => x.Elements<MergeCell>()))
        {
            var reference = merge.Reference?.Value;
            if (string.IsNullOrWhiteSpace(reference) || !reference.Contains(':'))
            {
                continue;
            }

            var parts = reference.Split(':');
            var start = ParseRef(parts[0]);
            var end = ParseRef(parts[1]);
            merges.Add(new Merge(start.Row, start.Col, end.Row, end.Col));
            maxRow = Math.Max(maxRow, end.Row);
            maxColumn = Math.Max(maxColumn, end.Col);
        }

        return new Grid(cells, list, merges, maxRow, maxColumn);
    }

    private static string CellText(Cell cell, SharedStringTable? shared)
    {
        if (cell.DataType?.Value == CellValues.SharedString && int.TryParse(cell.CellValue?.InnerText, out var index))
        {
            var item = shared?.Elements<SharedStringItem>().ElementAtOrDefault(index);
            return item is null ? "" : SharedText(item).Trim();
        }

        if (cell.DataType?.Value == CellValues.InlineString)
        {
            return (cell.InlineString?.InnerText ?? "").Trim();
        }

        if (cell.DataType?.Value == CellValues.Error)
        {
            return "";
        }

        return (cell.CellValue?.InnerText ?? "").Trim();
    }

    private static string SharedText(SharedStringItem item)
    {
        var builder = new StringBuilder();
        foreach (var node in item.Descendants())
        {
            if (node is Text text)
            {
                builder.Append(text.Text);
            }
        }

        return builder.Length == 0 ? item.InnerText : builder.ToString();
    }

    private static (int Col, int Row) ParseRef(string reference)
    {
        var col = 0;
        var index = 0;
        while (index < reference.Length && char.IsLetter(reference[index]))
        {
            col = col * 26 + (char.ToUpperInvariant(reference[index]) - 'A' + 1);
            index++;
        }

        var row = int.Parse(reference[index..], CultureInfo.InvariantCulture);
        return (col, row);
    }

    private static string? ReadSurname(string raw)
    {
        var text = TrimTo(Collapse(raw), 200);
        if (text.Length == 0 || TryDecimal(text, out _))
        {
            return null;
        }

        var norm = Norm(text);
        if (norm is "итого" or "итого ставок" || norm.Contains("ставк"))
        {
            return null;
        }

        return text;
    }

    private static bool TryDecimal(string text, out decimal value)
    {
        text = text.Trim().Replace(',', '.');
        if (text.Length == 0)
        {
            value = 0;
            return false;
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryInt(string text, out int value)
    {
        if (!TryDecimal(text, out var number) || number != decimal.Truncate(number))
        {
            value = 0;
            return false;
        }

        value = (int)number;
        return true;
    }

    internal static string Norm(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value.Trim().ToLowerInvariant())
        {
            var mapped = ch switch
            {
                'ё' => 'е',
                'a' => 'а',
                'c' => 'с',
                'e' => 'е',
                'o' => 'о',
                'p' => 'р',
                'x' => 'х',
                'y' => 'у',
                'k' => 'к',
                'm' => 'м',
                't' => 'т',
                'h' => 'н',
                'b' => 'в',
                _ => ch
            };
            if (char.IsLetterOrDigit(mapped))
            {
                builder.Append(mapped);
            }
            else if (builder.Length > 0 && builder[^1] != ' ')
            {
                builder.Append(' ');
            }
        }

        return builder.ToString().Trim();
    }

    private static string Collapse(string value)
    {
        var parts = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts);
    }

    private static string Label(string parent, string child)
    {
        if (child.Length == 0)
        {
            return parent;
        }

        if (parent.Length == 0)
        {
            return child;
        }

        return parent + " (" + child + ")";
    }

    private static string TrimTo(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private sealed class Grid(Dictionary<(int Row, int Col), string> cells, List<GridCell> list, List<Merge> merges, int maxRow, int maxColumn)
    {
        public IReadOnlyList<GridCell> Cells { get; } = list;
        public IReadOnlyList<Merge> Merges { get; } = merges;
        public int MaxRow { get; } = maxRow;
        public int MaxColumn { get; } = maxColumn;

        public string Get(int row, int col) => cells.TryGetValue((row, col), out var text) ? text : "";
    }

    private readonly record struct GridCell(int Row, int Col, string Text);
    private readonly record struct Merge(int R1, int C1, int R2, int C2)
    {
        public bool Contains(int row, int col) => row >= R1 && row <= R2 && col >= C1 && col <= C2;
    }

    private sealed record MappedColumn(int Index, string Label, WorkloadField Field, HourSide Side);
    private sealed record PreambleInfo(string? AcademicYear, string? Department, string? TeacherName, string? Position);

    private enum WorkloadField
    {
        Ignore,
        LineNumber,
        Direction,
        Discipline,
        StudyForm,
        Semester,
        Streams,
        Groups,
        Subgroups,
        Students,
        Lectures,
        Practice,
        Laboratory,
        Consultations,
        Credits,
        Exams,
        CorrespondenceControls,
        CourseWorks,
        CourseDefenses,
        EducationalPractice,
        IndustrialPracticeIndividual,
        IndustrialPracticeGroup,
        WrittenWorks,
        DiplomaSupervision,
        PostgraduateSupervision,
        OrganizationalSupport,
        StateCommission,
        DepartmentManagement,
        StateCommissionPreparation,
        IndividualLessons,
        TotalHours,
        StaffRate,
        Teacher
    }

    private enum HourSide
    {
        None,
        Plan,
        Total
    }
}
