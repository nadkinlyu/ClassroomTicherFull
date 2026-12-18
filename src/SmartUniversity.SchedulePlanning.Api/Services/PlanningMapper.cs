using System.Text.Json;
using SmartUniversity.SchedulePlanning.Api.Data.Entities;
using SmartUniversity.SchedulePlanning.Api.DTOs;
using SmartUniversity.SchedulePlanning.Api.Services.Workload;

namespace SmartUniversity.SchedulePlanning.Api.Services;

public static class PlanningMapper
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static WorkloadImportDto ToImport(WorkloadImport import) => new()
    {
        Id = import.Id,
        FileName = import.FileName,
        AcademicYear = import.AcademicYear,
        Department = import.Department,
        TeacherName = import.TeacherName,
        Position = import.Position,
        RowCount = import.RowCount,
        Columns = ReadList(import.ColumnsJson),
        UnmappedColumns = ReadList(import.UnmappedColumnsJson),
        ImportedAt = import.ImportedAt
    };

    public static WorkloadRowDto ToRow(WorkloadRow row) => new()
    {
        Id = row.Id,
        ImportId = row.ImportId,
        AcademicYear = row.AcademicYear,
        TeacherName = row.TeacherName,
        Section = row.Section,
        SheetRow = row.SheetRow,
        LineNumber = row.LineNumber,
        Direction = row.Direction,
        Discipline = row.Discipline,
        StudyForm = row.StudyForm,
        Semester = row.Semester,
        SemesterWeeks = SemesterCalendar.Weeks(row.Semester),
        WeekRule = SemesterCalendar.Describe(row.Semester),
        StreamCount = row.StreamCount,
        GroupCount = row.GroupCount,
        SubgroupCount = row.SubgroupCount,
        StudentCount = row.StudentCount,
        LecturesPlan = row.LecturesPlan,
        LecturesTotal = row.LecturesTotal,
        PracticePlan = row.PracticePlan,
        PracticeTotal = row.PracticeTotal,
        LaboratoryPlan = row.LaboratoryPlan,
        LaboratoryTotal = row.LaboratoryTotal,
        Consultations = row.Consultations,
        Credits = row.Credits,
        Exams = row.Exams,
        CorrespondenceControls = row.CorrespondenceControls,
        CourseWorks = row.CourseWorks,
        CourseDefenses = row.CourseDefenses,
        EducationalPractice = row.EducationalPractice,
        IndustrialPracticeIndividual = row.IndustrialPracticeIndividual,
        IndustrialPracticeGroup = row.IndustrialPracticeGroup,
        WrittenWorks = row.WrittenWorks,
        DiplomaSupervision = row.DiplomaSupervision,
        PostgraduateSupervision = row.PostgraduateSupervision,
        OrganizationalSupport = row.OrganizationalSupport,
        StateCommission = row.StateCommission,
        DepartmentManagement = row.DepartmentManagement,
        StateCommissionPreparation = row.StateCommissionPreparation,
        IndividualLessons = row.IndividualLessons,
        TotalHours = row.TotalHours,
        StaffRate = row.StaffRate,
        Activities = Activities(row),
        Slots = row.Slots.OrderBy(x => x.DayOfWeek).ThenBy(x => x.PairNumber).Select(x => ToSlot(x, row)).ToList()
    };

    public static PlanSlotDto ToSlot(PlanSlot slot, WorkloadRow row)
    {
        var activity = ActivityCatalog.Find(slot.Activity);
        return new PlanSlotDto
        {
            Id = slot.Id,
            WorkloadRowId = row.Id,
            Discipline = row.Discipline,
            TeacherName = row.TeacherName,
            Activity = slot.Activity,
            ActivityTitle = activity?.Title ?? slot.Activity,
            DayOfWeek = slot.DayOfWeek,
            DayName = SemesterCalendar.DayName(slot.DayOfWeek),
            PairNumber = slot.PairNumber,
            Semester = row.Semester,
            AcademicYear = row.AcademicYear,
            SemesterWeeks = slot.SemesterWeeks,
            WeeksPlaced = slot.WeeksPlaced,
            HoursPlaced = slot.HoursPlaced
        };
    }

    public static string WriteList(IReadOnlyList<string> values) => JsonSerializer.Serialize(values, Json);

    private static IReadOnlyList<string> ReadList(string json) =>
        JsonSerializer.Deserialize<List<string>>(json, Json) ?? [];

    private static IReadOnlyList<WorkloadActivityDto> Activities(WorkloadRow row)
    {
        var list = new List<WorkloadActivityDto>();
        foreach (var activity in ActivityCatalog.All)
        {
            var hours = activity.Hours(row);
            if (hours <= 0)
            {
                continue;
            }

            var planned = row.Slots.Where(x => string.Equals(x.Activity, activity.Code, StringComparison.OrdinalIgnoreCase)).Sum(x => x.HoursPlaced);
            list.Add(new WorkloadActivityDto
            {
                Code = activity.Code,
                Title = activity.Title,
                Hours = hours,
                PlannedHours = planned,
                RemainingHours = hours > planned ? hours - planned : 0
            });
        }

        return list;
    }
}
