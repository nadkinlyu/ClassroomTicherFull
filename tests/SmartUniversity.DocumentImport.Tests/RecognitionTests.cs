using SmartUniversity.DocumentImport.Api.Services.DocumentReaders;
using SmartUniversity.DocumentImport.Api.Services.ScheduleParsers;
using SmartUniversity.DocumentImport.Api.Services.Validation;

namespace SmartUniversity.DocumentImport.Tests;

public sealed class RecognitionTests
{
    private static readonly TeacherCard Teacher = new()
    {
        UserId = "teacher-1",
        LastName = "Надькин",
        FirstName = "Леонид",
        MiddleName = "Юрьевич"
    };

    [Fact]
    public void Faculty_docx_reads_two_lessons_of_the_profile_and_skips_the_other_teacher()
    {
        var outcome = Parse(SampleDocuments.FacultyDocx());
        Assert.Equal("FacultySession", outcome.TemplateType);
        Assert.Equal(4, outcome.Lessons.Count);
        var own = outcome.Lessons.Where(x => x.TeacherRaw?.Contains("Надькин", StringComparison.Ordinal) == true).ToList();
        Assert.Equal(2, own.Count);
        var lecture = Assert.Single(own, x => x.PairNumber == 4);
        Assert.Equal(new DateOnly(2026, 12, 7), lecture.Date);
        Assert.Equal((int)DayOfWeek.Monday, lecture.DayOfWeek);
        Assert.Equal("WEB программирование (back-end)", lecture.Subject);
        Assert.Equal("Лекция", lecture.LessonType);
        Assert.Equal("ЭФ25ВР68УР1", Assert.Single(lecture.Groups));
        Assert.Equal("210", lecture.Room);
        Assert.Equal("Корпус 11", lecture.Building);
        var lab = Assert.Single(own, x => x.PairNumber == 7);
        Assert.Equal("Лабораторная", lab.LessonType);
        Assert.Equal("1 подгруппа", lab.Comment);
        Assert.Equal("314", lab.Room);
        Assert.Equal("ЭФ25ВР68УР1", Assert.Single(lab.Groups));
        Assert.Contains(outcome.Lessons, x => x.TeacherRaw != null && x.TeacherRaw.Contains("Леонова", StringComparison.Ordinal));
    }

    [Fact]
    public void Faculty_xlsx_keeps_the_group_when_the_left_cells_are_empty()
    {
        var path = Write(SampleDocuments.FacultyXlsx(), ".xlsx");
        var outcome = ParseContent(new XlsxDocumentReader().Read(path, 30));
        Assert.Equal("FacultySession", outcome.TemplateType);
        var lab = Assert.Single(outcome.Lessons, x => x.PairNumber == 7);
        Assert.Equal("ЭФ25ВР68УР1", Assert.Single(lab.Groups));
        Assert.Equal("WEB программирование (back-end)", lab.Subject);
        Assert.Equal("Лабораторная", lab.LessonType);
        Assert.Equal(new DateOnly(2026, 12, 8), lab.Date);
    }

    [Fact]
    public void Real_faculty_template_reads_every_filled_cell()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "faculty-session.docx");
        var content = new DocxDocumentReader().Read(path, 30);
        var inherited = content.Pages[0].Tables[0].Rows[18].Cells.Single(cell => cell.Column == 0);
        Assert.True(inherited.VerticalContinuation);
        Assert.Contains("10.12.2026", inherited.Text, StringComparison.Ordinal);

        var outcome = ParseContent(content);
        Assert.Equal("FacultySession", outcome.TemplateType);
        Assert.Equal(315, outcome.Lessons.Count);
        Assert.All(outcome.Lessons, lesson => Assert.NotNull(lesson.Date));
        Assert.All(outcome.Lessons, lesson => Assert.False(string.IsNullOrWhiteSpace(lesson.Subject)));
        Assert.All(outcome.Lessons, lesson => Assert.NotNull(lesson.PairNumber));
        Assert.All(outcome.Lessons, lesson =>
        {
            if (lesson.DayOfWeek is int day && lesson.Date is DateOnly date)
            {
                Assert.Equal(day, (int)date.DayOfWeek);
            }
        });

        var own = outcome.Lessons.Where(x => x.TeacherRaw?.Contains("Надькин", StringComparison.Ordinal) == true).ToList();
        Assert.Equal(44, own.Count);

        var split = Assert.Single(outcome.Lessons, x =>
            x.Date == new DateOnly(2026, 12, 10)
            && x.PairNumber == 5
            && x.Subject == "Программная инженерия проектов"
            && x.Comment == "2 подгруппа");
        Assert.Equal("Лабораторная", split.LessonType);
        Assert.Equal("314", split.Room);
        Assert.Equal("Корпус 11", split.Building);
        Assert.Equal("ЭФ25ВР68УР1", Assert.Single(split.Groups));
        Assert.Contains("Надькин", split.TeacherRaw, StringComparison.Ordinal);

        var typedOnNextLine = Assert.Single(own, x => x.Date == new DateOnly(2026, 12, 12) && x.PairNumber == 5);
        Assert.Equal("WEB программирование (back-end)", typedOnNextLine.Subject);
        Assert.Equal("Лабораторная", typedOnNextLine.LessonType);
        Assert.Equal("2 подгруппа", typedOnNextLine.Comment);

        var credit = Assert.Single(own, x => x.Date == new DateOnly(2026, 12, 21) && x.LessonType == "Зачёт");
        Assert.Equal("Программная инженерия проектов", credit.Subject);
        Assert.Equal((short)5, credit.PairNumber);
        Assert.Equal("Зачёт", credit.Comment);

        var exam = Assert.Single(own, x => x.LessonType == "Экзамен");
        Assert.Equal(new DateOnly(2026, 12, 26), exam.Date);
        Assert.Equal((short)1, exam.PairNumber);
        Assert.Equal("WEB программирование (back-end)", exam.Subject);

        var defense = Assert.Single(outcome.Lessons, x => x.LessonType == "Защита курсовых работ");
        Assert.Equal("WEB программирование (back-end)", defense.Subject);
        Assert.Null(defense.TeacherRaw);
        Assert.Equal("112", defense.Room);
        Assert.Equal(new DateOnly(2026, 12, 23), defense.Date);

        var remote = Assert.Single(outcome.Lessons, x =>
            x.Date == new DateOnly(2026, 12, 16)
            && x.PairNumber == 5
            && x.Subject == "Инновационный менеджмент");
        Assert.Equal("Д", remote.Room);
        Assert.Equal("Дистанционно", remote.Comment);
        Assert.Equal("Практика", remote.LessonType);
        Assert.Equal("ЭФ25ВР68ЭУ1", Assert.Single(remote.Groups));

        var shortPractice = Assert.Single(outcome.Lessons, x => x.LessonType == "Практика" && x.Subject!.Contains("Новации", StringComparison.Ordinal) && x.Date == new DateOnly(2026, 12, 23) && x.PairNumber == 7);
        Assert.Equal("ЭФ25ВР68ФЭ1", Assert.Single(shortPractice.Groups));
        Assert.Contains("Человская", shortPractice.TeacherRaw, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Надькин Леонид Юрьевич", "Exact")]
    [InlineData("Надькин Л. Ю.", "Exact")]
    [InlineData("Надькин Л.Ю.", "Exact")]
    [InlineData("доц. Надькин Л.Ю.", "Exact")]
    [InlineData("Надькин Л.Ю., доцент", "Exact")]
    [InlineData("Надькин", "Probable")]
    [InlineData("Надкин Л.Ю.", "Probable")]
    [InlineData("Иванов И.И.", "None")]
    [InlineData("ст.преп. Бурдюжа Н.В.", "None")]
    [InlineData("ст. преподаватель Павлин Е.В.", "None")]
    public void Teacher_name_variants_have_three_levels(string raw, string level)
    {
        var match = TeacherMatcher.Match(raw, Teacher, []);
        Assert.Equal(level, match.Level);
        Assert.Equal(level == "Exact" ? Teacher.UserId : null, match.UserId);
    }

    [Fact]
    public void Senior_lecturer_title_does_not_hide_the_surname()
    {
        var card = new TeacherCard
        {
            UserId = "pavlin",
            LastName = "Павлин",
            FirstName = "Елена",
            MiddleName = "Викторовна"
        };
        var match = TeacherMatcher.Match("ст. преподаватель Павлин Е.В.", card, []);
        Assert.Equal("Exact", match.Level);
        Assert.Equal("pavlin", match.UserId);
    }

    [Fact]
    public void Namesake_with_the_same_initials_is_not_chosen()
    {
        var namesake = new TeacherCard { LastName = "Надькин", FirstName = "Леонид", MiddleName = "Юрьевич" };
        var match = TeacherMatcher.Match("Надькин Л.Ю.", Teacher, [namesake]);
        Assert.Equal("Ambiguous", match.Level);
        Assert.Null(match.UserId);
    }

    [Fact]
    public void Alias_matches_when_the_profile_spelling_differs()
    {
        var card = new TeacherCard
        {
            UserId = Teacher.UserId,
            LastName = "Надькин",
            FirstName = "Леонид",
            MiddleName = "Юрьевич",
            Aliases = ["Надькин Л.Ю."]
        };
        var match = TeacherMatcher.Match("Надькин Л.Ю.", card, []);
        Assert.Equal("Exact", match.Level);
    }

    [Fact]
    public void Xlsx_excel_date_serial_becomes_calendar_text()
    {
        var path = Write(SampleDocuments.ExcelDateXlsx(), ".xlsx");
        var page = Assert.Single(new XlsxDocumentReader().Read(path, 30).Pages);
        var cell = Assert.Single(Assert.Single(page.Tables).Rows).Cells.Single();
        Assert.Equal("15.12.2026", cell.Text);
    }

    [Fact]
    public void Bell_fills_the_pair_when_the_cell_has_no_clock()
    {
        var outcome = Parse(SampleDocuments.FacultyDocx());
        var lecture = Assert.Single(outcome.Lessons, x => x.PairNumber == 4 && x.Subject == "WEB программирование (back-end)");
        Assert.Equal(new TimeOnly(8, 0), lecture.Start);
        Assert.Equal(new TimeOnly(9, 30), lecture.End);
    }

    private static ParseOutcome Parse(byte[] bytes)
    {
        var path = Write(bytes, ".docx");
        return ParseContent(new DocxDocumentReader().Read(path, 30));
    }

    private static ParseOutcome ParseContent(DocumentContent content)
    {
        var parsers = new ScheduleParserSet([new FacultySessionScheduleParser()]);
        return parsers.Parse(content, new ParseContext
        {
            Bells = [new BellPair { PairNumber = 4, StartsAt = new TimeOnly(8, 0), EndsAt = new TimeOnly(9, 30) }]
        }, null);
    }

    private static string Write(byte[] bytes, string extension)
    {
        var path = Path.Combine(Path.GetTempPath(), "su-sample-" + Guid.NewGuid().ToString("N") + extension);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
