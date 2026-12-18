using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartUniversity.DocumentImport.Api.Services.ScheduleParsers;

public static class ScheduleText
{
    private static readonly Dictionary<string, int> Months = new(StringComparer.Ordinal)
    {
        ["января"] = 1, ["февраля"] = 2, ["марта"] = 3, ["апреля"] = 4,
        ["мая"] = 5, ["июня"] = 6, ["июля"] = 7, ["августа"] = 8,
        ["сентября"] = 9, ["октября"] = 10, ["ноября"] = 11, ["декабря"] = 12
    };

    private static readonly Regex DateToken = new(@"(?<!\d)(\d{1,2})\.(\d{1,2})\.(\d{4})", RegexOptions.CultureInvariant);
    private static readonly Regex FacultyGroup = new(@"[А-ЯЁA-Z]{2}\d{2}[А-ЯЁA-Z]{2}\d{2}[А-ЯЁA-Z]{1,8}\d+", RegexOptions.CultureInvariant);
    private static readonly Regex TypeToken = new(@"\((лк|пр|лб|п)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex SubgroupToken = new(@"(\d)\s*подгруппа", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex RankPrefix = new(
        @"^(?:(?:ст|старш(?:ий)?)\.?\s*)?(?:преп(?:одаватель)?|доц(?:ент)?|проф(?:ессор)?|асс(?:истент)?)\.?\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex TeacherLine = new(@"^\p{Lu}[\p{L}\-]{1,}\s+\p{Lu}\.?\s*\p{Lu}\.?$", RegexOptions.CultureInvariant);
    private static readonly Regex PlaceToken = new(@"(\d{1,4})\s*(?:[/\\]\s*)?к\.?\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly (string Norm, string Type, string? Note)[] AssessmentMarkers =
    [
        ("зачет с оценкой", "Зачёт с оценкой", "Зачёт с оценкой"),
        ("защита курсовых работ", "Защита курсовых работ", "Защита курсовых работ"),
        ("экзамен", "Экзамен", null),
        ("зачет", "Зачёт", "Зачёт")
    ];

    public static string Norm(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var ch in value.Trim().ToLowerInvariant())
        {
            var current = ch == 'ё' ? 'е' : ch;
            builder.Append(char.IsLetterOrDigit(current) ? current : ' ');
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static bool TryDate(string? text, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var source = text.Trim().Replace('\u00A0', ' ');
        var dated = DateToken.Match(source);
        if (dated.Success
            && int.TryParse(dated.Groups[1].Value, out var numericDay)
            && int.TryParse(dated.Groups[2].Value, out var numericMonth)
            && int.TryParse(dated.Groups[3].Value, out var numericYear))
        {
            try
            {
                date = new DateOnly(numericYear, numericMonth, numericDay);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                date = default;
            }
        }

        foreach (var token in source.Split([' ', '\n', '\t', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (DateOnly.TryParseExact(token, ["dd.MM.yyyy", "d.M.yyyy", "dd.MM.yy", "d.M.yy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            {
                if (date.Year < 100)
                {
                    date = new DateOnly(2000 + date.Year, date.Month, date.Day);
                }

                return true;
            }
        }

        var parts = Norm(source).Split(' ');
        if (parts.Length >= 3
            && int.TryParse(parts[0], out var day)
            && Months.TryGetValue(parts[1], out var month)
            && int.TryParse(parts[2], out var year))
        {
            try
            {
                date = new DateOnly(year < 100 ? 2000 + year : year, month, day);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        return false;
    }

    public static bool TryTimeRange(string? text, out TimeOnly start, out TimeOnly end)
    {
        start = default;
        end = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var match = Regex.Match(text, @"(\d{1,2})[:.](\d{2})\s*[-–—]\s*(\d{1,2})[:.](\d{2})");
        if (!match.Success)
        {
            return false;
        }

        if (!TryClock(match.Groups[1].Value, match.Groups[2].Value, out start)
            || !TryClock(match.Groups[3].Value, match.Groups[4].Value, out end))
        {
            return false;
        }

        return end > start;
    }

    public static short? Pair(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var match = Regex.Match(text.Trim(), @"^(\d{1,2})");
        if (!match.Success || !short.TryParse(match.Groups[1].Value, out var number) || number is < 1 or > 20)
        {
            return null;
        }

        return number;
    }

    public static int? Day(string? text)
    {
        var n = Norm(text);
        if (n.Length == 0)
        {
            return null;
        }

        if (n.StartsWith("понедельник", StringComparison.Ordinal) || n == "пн") return (int)DayOfWeek.Monday;
        if (n.StartsWith("вторник", StringComparison.Ordinal) || n == "вт") return (int)DayOfWeek.Tuesday;
        if (n.StartsWith("сред", StringComparison.Ordinal) || n == "ср") return (int)DayOfWeek.Wednesday;
        if (n.StartsWith("четверг", StringComparison.Ordinal) || n == "чт") return (int)DayOfWeek.Thursday;
        if (n.StartsWith("пятниц", StringComparison.Ordinal) || n == "пт") return (int)DayOfWeek.Friday;
        if (n.StartsWith("суббот", StringComparison.Ordinal) || n == "сб") return (int)DayOfWeek.Saturday;
        if (n.StartsWith("воскресен", StringComparison.Ordinal) || n == "вс") return (int)DayOfWeek.Sunday;
        return null;
    }

    public static bool TryFacultyGroup(string? text, out string code)
    {
        code = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var compact = Regex.Replace(text.Replace('\u00A0', ' '), @"\s+", string.Empty);
        var match = FacultyGroup.Match(compact);
        if (!match.Success)
        {
            return false;
        }

        code = match.Value.ToUpperInvariant();
        return true;
    }

    public static bool TryFacultyLesson(string? text, out FacultyLesson lesson)
    {
        lesson = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var lines = text.Replace('\u00A0', ' ').Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0)
        {
            return false;
        }

        var firstNorm = Norm(lines[0]);
        foreach (var marker in AssessmentMarkers)
        {
            if (!firstNorm.StartsWith(marker.Norm, StringComparison.Ordinal))
            {
                continue;
            }

            var rest = CutNormPrefix(lines[0], marker.Norm);
            var subjectParts = new List<string>();
            if (rest.Length > 0)
            {
                subjectParts.Add(rest);
            }

            string? teacher = null;
            for (var i = 1; i < lines.Length; i++)
            {
                if (IsTeacherLine(lines[i]))
                {
                    teacher = lines[i].Trim();
                }
                else if (lines[i].Length > 0)
                {
                    subjectParts.Add(lines[i].Trim());
                }
            }

            var subject = Collapse(string.Join(' ', subjectParts));
            if (subject.Length == 0)
            {
                return false;
            }

            lesson = new FacultyLesson(subject, marker.Type, teacher, null, marker.Note);
            return true;
        }

        var typeMatch = TypeToken.Match(text);
        var subgroupMatch = SubgroupToken.Match(text);
        string? lessonType = typeMatch.Success ? TypeName(typeMatch.Groups[1].Value) : null;
        string? subgroup = subgroupMatch.Success ? subgroupMatch.Groups[1].Value : null;
        string? teacherLine = null;
        var bits = new List<string>();
        foreach (var line in lines)
        {
            if (IsTeacherLine(line))
            {
                teacherLine = line.Trim();
                continue;
            }

            var cleaned = Collapse(SubgroupToken.Replace(TypeToken.Replace(line, " "), " "));
            if (cleaned.Length > 0)
            {
                bits.Add(cleaned);
            }
        }

        var plainSubject = Collapse(string.Join(' ', bits)).Trim(' ', '-', '/', ',');
        if (plainSubject.Length == 0)
        {
            return false;
        }

        lesson = new FacultyLesson(plainSubject, lessonType, teacherLine, subgroup, null);
        return true;
    }

    public static void ReadPlace(string? text, out string? room, out string? building, out bool remote)
    {
        room = null;
        building = null;
        remote = false;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var source = text.Replace('\u00A0', ' ').Trim();
        if (Regex.IsMatch(source, @"^д\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            room = "Д";
            remote = true;
            return;
        }

        var match = PlaceToken.Match(source);
        if (!match.Success)
        {
            return;
        }

        room = match.Groups[1].Value;
        building = "Корпус " + match.Groups[2].Value;
    }

    public static string? LessonType(string? text)
    {
        var n = Norm(text);
        if (n.Length == 0)
        {
            return null;
        }

        if (n.Contains("лекц", StringComparison.Ordinal) || n is "лк" || n.Contains("lecture", StringComparison.Ordinal)) return "Лекция";
        if (n.Contains("практ", StringComparison.Ordinal) || n is "пр" or "п" || n.Contains("practice", StringComparison.Ordinal)) return "Практика";
        if (n.Contains("лаб", StringComparison.Ordinal) || n is "лб" || n.Contains("laboratory", StringComparison.Ordinal)) return "Лабораторная";
        if (n.Contains("консульт", StringComparison.Ordinal)) return "Консультация";
        if (n.Contains("экзам", StringComparison.Ordinal)) return "Экзамен";
        if (n.Contains("зачет с оценкой", StringComparison.Ordinal)) return "Зачёт с оценкой";
        if (n.Contains("зачет", StringComparison.Ordinal)) return "Зачёт";
        if (n.Contains("защита курсовых", StringComparison.Ordinal)) return "Защита курсовых работ";
        return text!.Trim();
    }

    public static string? LessonTypeCode(string? text)
    {
        var name = LessonType(text);
        return name switch
        {
            "Лекция" => "Lecture",
            "Практика" => "Practice",
            "Лабораторная" => "Laboratory",
            "Консультация" => "Consultation",
            "Экзамен" => "Exam",
            "Зачёт" => "Other",
            "Зачёт с оценкой" => "Other",
            "Защита курсовых работ" => "Other",
            null => null,
            _ => "Other"
        };
    }

    public static void ApplyBell(LessonDraft draft, IReadOnlyList<BellPair> bells)
    {
        if (draft.Start is not null || draft.PairNumber is null)
        {
            return;
        }

        var bell = bells.FirstOrDefault(x => x.PairNumber == draft.PairNumber);
        if (bell is null)
        {
            return;
        }

        draft.Start = bell.StartsAt;
        draft.End = bell.EndsAt;
    }

    private static string TypeName(string token) => token.ToLowerInvariant() switch
    {
        "лк" => "Лекция",
        "лб" => "Лабораторная",
        _ => "Практика"
    };

    private static bool IsTeacherLine(string line)
    {
        var stripped = line.Trim();
        while (true)
        {
            var next = RankPrefix.Replace(stripped, string.Empty, 1).Trim();
            if (next == stripped)
            {
                break;
            }

            stripped = next;
        }

        return TeacherLine.IsMatch(stripped);
    }

    private static string CutNormPrefix(string line, string normPrefix)
    {
        for (var i = 1; i <= line.Length; i++)
        {
            var current = Norm(line[..i]);
            if (current == normPrefix)
            {
                return line[i..].Trim().TrimStart('/', '—', '-', ':').Trim();
            }

            if (current.Length > normPrefix.Length)
            {
                break;
            }
        }

        return line.Trim();
    }

    private static string Collapse(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static bool TryClock(string hourText, string minuteText, out TimeOnly time)
    {
        time = default;
        if (!int.TryParse(hourText, out var hour) || !int.TryParse(minuteText, out var minute))
        {
            return false;
        }

        if (hour is < 0 or > 23 || minute is < 0 or > 59)
        {
            return false;
        }

        time = new TimeOnly(hour, minute);
        return true;
    }
}

public readonly record struct FacultyLesson(string Subject, string? LessonType, string? Teacher, string? Subgroup, string? Note);

public sealed class BellPair
{
    public short PairNumber { get; init; }
    public TimeOnly StartsAt { get; init; }
    public TimeOnly EndsAt { get; init; }
}

public sealed class LessonDraft
{
    public string? TeacherRaw { get; set; }
    public DateOnly? Date { get; set; }
    public int? DayOfWeek { get; set; }
    public short? PairNumber { get; set; }
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }
    public string? Subject { get; set; }
    public string? LessonType { get; set; }
    public List<string> Groups { get; } = [];
    public string? Room { get; set; }
    public string? Building { get; set; }
    public string? Comment { get; set; }
    public string OriginalText { get; set; } = string.Empty;
    public int? PageNumber { get; set; }
    public string? SourcePosition { get; set; }
    public string WeekKind { get; set; } = "Any";
    public double? OcrConfidence { get; set; }
    public int SourceRow { get; set; }
}

public sealed class ParseContext
{
    public DateOnly? PeriodFrom { get; init; }
    public DateOnly? PeriodTo { get; init; }
    public DateOnly? AcademicWeekStart { get; init; }
    public IReadOnlyList<BellPair> Bells { get; init; } = [];
}

public sealed class ParseOutcome
{
    public string TemplateType { get; init; } = string.Empty;
    public List<LessonDraft> Lessons { get; } = [];
    public List<string> Warnings { get; } = [];
}
