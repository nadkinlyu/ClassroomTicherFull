using System.Text.Json;
using SmartUniversity.SchedulePlanning.Api.Services;
using SmartUniversity.SchedulePlanning.Api.Services.Workload;

namespace SmartUniversity.SchedulePlanning.Tests;

public sealed class WorkloadReaderTests
{
    [Fact]
    public void SampleCard_ReadsSixDisciplineRows_AndBindsThemToTheTeacher()
    {
        var sheet = ReadSample();

        Assert.Equal("2025-2026", sheet.AcademicYear);
        Assert.Equal("БИиММЭ", sheet.Department);
        Assert.Equal("Леонова Н.Г.", sheet.TeacherName);
        Assert.Equal("Доцент", sheet.Position);
        Assert.Empty(sheet.UnmappedColumns);
        Assert.Equal(34, sheet.Columns.Count);
        Assert.Contains(sheet.Columns, x => x.Contains("Наименование дисциплины", StringComparison.Ordinal));
        Assert.Equal("Итого", sheet.Columns[^2]);
        Assert.Equal("Фамилия преподавателя", sheet.Columns[^1]);
        Assert.DoesNotContain(sheet.Columns, x => x.Contains("ставк", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(6, sheet.Rows.Count);
        Assert.Equal([9, 10, 11, 12, 13, 16], sheet.Rows.Select(x => x.SheetRow).ToArray());

        var first = sheet.Rows[0];
        Assert.Equal("ВПО(Дневное)", first.Section);
        Assert.Equal(20, first.LineNumber);
        Assert.Equal("Теория вероятностей и математическая статистика в экономике", first.Discipline);
        Assert.Equal("оч", first.StudyForm);
        Assert.Equal(3, first.Semester);
        Assert.Equal(17, SemesterCalendar.Weeks(first.Semester));
        Assert.Equal(1, first.StreamCount);
        Assert.Equal(2, first.GroupCount);
        Assert.Equal(3, first.SubgroupCount);
        Assert.Equal(53, first.StudentCount);
        Assert.Equal(24, first.LecturesPlan);
        Assert.Equal(24, first.LecturesTotal);
        Assert.Equal(30, first.PracticePlan);
        Assert.Equal(60, first.PracticeTotal);
        Assert.Equal(0, first.LaboratoryTotal);
        Assert.Equal(11, first.Credits);
        Assert.Equal(18, first.WrittenWorks);
        Assert.Equal(27, first.OrganizationalSupport);
        Assert.Equal(140, first.TotalHours);
        Assert.Null(first.StaffRate);
        Assert.Equal("Леонова Н.Г.", first.TeacherName);

        var labs = sheet.Rows[2];
        Assert.Equal("Теория вероятностей и математическая статистика", labs.Discipline);
        Assert.Equal(5, labs.Semester);
        Assert.Equal(17, SemesterCalendar.Weeks(labs.Semester));
        Assert.Equal(12, labs.LaboratoryPlan);
        Assert.Equal(12, labs.LaboratoryTotal);
        Assert.Equal(1, labs.Consultations);
        Assert.Equal(4, labs.Exams);
        Assert.Equal(59, labs.TotalHours);

        var even = sheet.Rows[3];
        Assert.Equal("Эконометрика", even.Discipline);
        Assert.Equal(6, even.Semester);
        Assert.Equal(18, SemesterCalendar.Weeks(even.Semester));
        Assert.Equal(14, even.LaboratoryPlan);
        Assert.Equal(56, even.LaboratoryTotal);
        Assert.Equal(167, even.TotalHours);

        var distance = sheet.Rows[5];
        Assert.Equal("ВПО(Заочное)", distance.Section);
        Assert.Equal("зо", distance.StudyForm);
        Assert.Equal(3, distance.Semester);
        Assert.Equal(16, distance.CorrespondenceControls);
        Assert.Equal(6, distance.Credits);
        Assert.Equal(32, distance.TotalHours);
        Assert.Equal("Леонова Н.Г.", distance.TeacherName);
        Assert.NotEqual("Надькин Л.Ю.", distance.TeacherName);
    }

    [Fact]
    public void FlatTable_ReadsTeacherFromTheLastColumn()
    {
        var bytes = WorkbookBuilder.Table(
            ["Дисциплина", "Семестр", "Лекции", "Фамилия"],
            [
                ["Математика", "1", "34", "Иванов И.И."],
                ["Физика", "2", "36", "Петров П.П."]
            ]);
        using var stream = new MemoryStream(bytes);
        var sheet = WorkloadWorkbookReader.Read(stream);

        Assert.Equal(2, sheet.Rows.Count);
        Assert.Equal("Фамилия", sheet.Columns[^1]);
        Assert.Equal("Иванов И.И.", sheet.Rows[0].TeacherName);
        Assert.Equal(34, sheet.Rows[0].LecturesTotal);
        Assert.Equal(1, sheet.Rows[0].Semester);
        Assert.Equal(17, SemesterCalendar.Weeks(sheet.Rows[0].Semester));
        Assert.Equal("Петров П.П.", sheet.Rows[1].TeacherName);
        Assert.Equal(18, SemesterCalendar.Weeks(sheet.Rows[1].Semester));
        Assert.Null(sheet.TeacherName);
    }

    [Fact]
    public void LastColumn_IsSurnameEvenWhenTheHeaderSaysStaffRate()
    {
        var bytes = WorkbookBuilder.Table(
            ["Дисциплина", "Семестр", "Лекции", "Итого", "итого ставок"],
            [
                ["Математика", "1", "34", "34", "Сидорова А.Б."],
                ["Физика", "2", "18", "18", "0.58"]
            ]);
        using var stream = new MemoryStream(bytes);
        var sheet = WorkloadWorkbookReader.Read(stream);

        Assert.Equal("Итого", sheet.Columns[^2]);
        Assert.Equal("Фамилия преподавателя", sheet.Columns[^1]);
        Assert.Equal("Сидорова А.Б.", sheet.Rows[0].TeacherName);
        Assert.Equal(34, sheet.Rows[0].TotalHours);
        Assert.Null(sheet.Rows[0].StaffRate);
        Assert.Null(sheet.Rows[1].TeacherName);
        Assert.Null(sheet.Rows[1].StaffRate);
        Assert.Equal(18, sheet.Rows[1].TotalHours);
        Assert.Equal("Сидорова А.Б.", sheet.TeacherName);
    }

    internal static WorkloadSheet ReadSample()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "nagruzka.xlsx");
        using var stream = File.OpenRead(path);
        return WorkloadWorkbookReader.Read(stream);
    }

    internal static string SampleColumns()
    {
        var sheet = ReadSample();
        return JsonSerializer.Serialize(new { sheet.Columns, sheet.UnmappedColumns, sheet.Rows.Count });
    }
}
