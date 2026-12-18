namespace SmartUniversity.SchedulePlanning.Api.Data.Entities;

public sealed class WorkloadImport
{
    public Guid Id { get; set; }
    public string TeacherId { get; set; } = "";
    public string FileName { get; set; } = "";
    public string? AcademicYear { get; set; }
    public string? Department { get; set; }
    public string? TeacherName { get; set; }
    public string? Position { get; set; }
    public int RowCount { get; set; }
    public string ColumnsJson { get; set; } = "[]";
    public string UnmappedColumnsJson { get; set; } = "[]";
    public DateTimeOffset ImportedAt { get; set; }
    public List<WorkloadRow> Rows { get; set; } = [];
}

public sealed class WorkloadRow
{
    public Guid Id { get; set; }
    public Guid ImportId { get; set; }
    public WorkloadImport? Import { get; set; }
    public string TeacherId { get; set; } = "";
    public string? AcademicYear { get; set; }
    public string? TeacherName { get; set; }
    public string? Section { get; set; }
    public int SheetRow { get; set; }
    public int? LineNumber { get; set; }
    public string Direction { get; set; } = "";
    public string Discipline { get; set; } = "";
    public string StudyForm { get; set; } = "";
    public int Semester { get; set; }
    public int SortOrder { get; set; }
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
    public List<PlanSlot> Slots { get; set; } = [];
}

public sealed class PlanSlot
{
    public Guid Id { get; set; }
    public string TeacherId { get; set; } = "";
    public Guid WorkloadRowId { get; set; }
    public WorkloadRow? Row { get; set; }
    public string Activity { get; set; } = "";
    public int DayOfWeek { get; set; }
    public int PairNumber { get; set; }
    public int SemesterWeeks { get; set; }
    public int WeeksPlaced { get; set; }
    public decimal HoursPlaced { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
