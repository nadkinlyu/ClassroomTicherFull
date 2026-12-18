using SmartUniversity.DocumentImport.Api.Models;
using SmartUniversity.DocumentImport.Api.Services.DocumentReaders;
using SmartUniversity.DocumentImport.Api.Services;

namespace SmartUniversity.DocumentImport.Api.Services.ScheduleParsers;

public interface IScheduleParser
{
    string TemplateType { get; }

    int Score(DocumentContent content);

    ParseOutcome Parse(DocumentContent content, ParseContext context);
}

public sealed class ScheduleParserSet(IEnumerable<IScheduleParser> parsers)
{
    private readonly IReadOnlyList<IScheduleParser> _parsers = parsers.ToList();

    public ParseOutcome Parse(DocumentContent content, ParseContext context, string? forced)
    {
        IScheduleParser parser;
        if (!string.IsNullOrWhiteSpace(forced))
        {
            parser = _parsers.FirstOrDefault(x => x.TemplateType == forced)
                ?? throw new DocumentReadException("Неизвестный шаблон расписания: " + forced);
        }
        else
        {
            parser = _parsers.OrderByDescending(x => x.Score(content)).First();
            if (parser.Score(content) == 0)
            {
                var empty = parser.Parse(content, context);
                empty.Warnings.Add("Шаблон расписания не определён. В файле нет таблицы сессии с кодом группы.");
                return empty;
            }
        }

        return parser.Parse(content, context);
    }
}

/// <summary>
/// Постоянный бланк учебно-экзаменационной сессии: строка группы с кодом вида ЭФ25ВР68УР1,
/// затем строки «день и дата | номер пары | предмет | аудитория» по каждой группе.
/// Вертикальное объединение дня или пары не создаёт второе занятие.
/// </summary>
public sealed class FacultySessionScheduleParser : IScheduleParser
{
    public string TemplateType => TemplateTypes.FacultySession;

    public int Score(DocumentContent content)
    {
        var header = false;
        var group = false;
        foreach (var row in content.Pages.SelectMany(page => page.Tables).SelectMany(table => table.Rows))
        {
            foreach (var cell in Logical(row))
            {
                var norm = ScheduleText.Norm(cell.Text);
                if (norm.StartsWith("день недели", StringComparison.Ordinal))
                {
                    header = true;
                }

                if (ScheduleText.TryFacultyGroup(cell.Text, out _))
                {
                    group = true;
                }
            }
        }

        return header && group ? 100 : 0;
    }

    public ParseOutcome Parse(DocumentContent content, ParseContext context)
    {
        var outcome = new ParseOutcome { TemplateType = TemplateType };
        var tableNumber = 0;
        foreach (var table in content.Pages.SelectMany(page => page.Tables))
        {
            var groups = new List<string>();
            DateOnly? carriedDate = null;
            int? carriedDay = null;
            short? carriedPair = null;
            foreach (var row in table.Rows)
            {
                var cells = Logical(row);
                var codes = new List<string>();
                foreach (var cell in cells)
                {
                    if (ScheduleText.TryFacultyGroup(cell.Text, out var code) && !codes.Contains(code, StringComparer.Ordinal))
                    {
                        codes.Add(code);
                    }
                }

                if (codes.Count > 0)
                {
                    groups = codes;
                    continue;
                }

                if (cells.Count < 4)
                {
                    continue;
                }

                if (ScheduleText.Norm(cells[0].Text).StartsWith("день недели", StringComparison.Ordinal))
                {
                    continue;
                }

                DateOnly date;
                if (ScheduleText.TryDate(cells[0].Text, out var parsedDate))
                {
                    date = parsedDate;
                    carriedDate = parsedDate;
                    carriedDay = ScheduleText.Day(cells[0].Text) ?? carriedDay;
                }
                else if (cells[0].VerticalContinuation && carriedDate is DateOnly inherited)
                {
                    date = inherited;
                }
                else
                {
                    continue;
                }

                var pair = ScheduleText.Pair(cells[1].Text) ?? (cells[1].VerticalContinuation ? carriedPair : null);
                if (pair is not null)
                {
                    carriedPair = pair;
                }

                var lanes = cells.Skip(2).ToList();
                for (var lane = 0; lane < lanes.Count / 2; lane++)
                {
                    var subjectCell = lanes[lane * 2];
                    var roomCell = lanes[lane * 2 + 1];
                    if (subjectCell.VerticalContinuation || string.IsNullOrWhiteSpace(subjectCell.Text))
                    {
                        continue;
                    }

                    if (!ScheduleText.TryFacultyLesson(subjectCell.Text, out var parsed))
                    {
                        continue;
                    }

                    ScheduleText.ReadPlace(roomCell.Text, out var room, out var building, out var remote);
                    var draft = new LessonDraft
                    {
                        PageNumber = table.PageNumber,
                        SourcePosition = $"t{tableNumber}-r{row.Index}-c{subjectCell.Column}",
                        SourceRow = row.Index,
                        OriginalText = string.IsNullOrWhiteSpace(roomCell.Text)
                            ? subjectCell.Text.Trim()
                            : subjectCell.Text.Trim() + "\n" + roomCell.Text.Trim(),
                        Date = date,
                        DayOfWeek = ScheduleText.Day(cells[0].Text) ?? carriedDay,
                        PairNumber = pair,
                        Subject = parsed.Subject,
                        LessonType = parsed.LessonType,
                        TeacherRaw = parsed.Teacher,
                        Room = room,
                        Building = building
                    };
                    if (lane < groups.Count)
                    {
                        draft.Groups.Add(groups[lane]);
                    }

                    var notes = new List<string>();
                    if (!string.IsNullOrWhiteSpace(parsed.Note))
                    {
                        notes.Add(parsed.Note);
                    }

                    if (parsed.Subgroup is not null)
                    {
                        notes.Add(parsed.Subgroup + " подгруппа");
                    }

                    if (remote)
                    {
                        notes.Add("Дистанционно");
                    }

                    draft.Comment = notes.Count == 0 ? null : string.Join('\n', notes);
                    ScheduleText.ApplyBell(draft, context.Bells);
                    outcome.Lessons.Add(draft);
                }
            }

            tableNumber++;
        }

        return outcome;
    }

    private static List<DocumentCell> Logical(DocumentRow row) =>
        row.Cells.Where(cell => !cell.HorizontalContinuation).ToList();
}
