namespace SmartUniversity.Mobile.Modules.SchedulePlanning.Models;

public sealed class PlanningImport
{
    public Guid Id { get; set; }
    public string? AcademicYear { get; set; }
    public string? Department { get; set; }
    public string? TeacherName { get; set; }
    public string? Position { get; set; }
    public int RowCount { get; set; }
    public List<string> Columns { get; set; } = [];
    public string? WeekRule { get; set; }
}

public sealed class PlanningRow
{
    public Guid Id { get; set; }
    public string? Section { get; set; }
    public string? Direction { get; set; }
    public string Discipline { get; set; } = "";
    public string StudyForm { get; set; } = "";
    public int Semester { get; set; }
    public int SemesterWeeks { get; set; }
    public string WeekRule { get; set; } = "";
    public int StudentCount { get; set; }
    public decimal TotalHours { get; set; }
    public List<PlanningActivity> Activities { get; set; } = [];
    public List<PlanningSlot> Slots { get; set; } = [];
}

public sealed class PlanningActivity
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public decimal Hours { get; set; }
    public decimal PlannedHours { get; set; }
    public decimal RemainingHours { get; set; }
    public string Display => $"{Title}: {Hours} ч, занято {PlannedHours}, осталось {RemainingHours}";
}

public sealed class PlanningSlot
{
    public Guid Id { get; set; }
    public Guid WorkloadRowId { get; set; }
    public string Discipline { get; set; } = "";
    public string Activity { get; set; } = "";
    public string ActivityTitle { get; set; } = "";
    public int DayOfWeek { get; set; }
    public string DayName { get; set; } = "";
    public int PairNumber { get; set; }
    public int Semester { get; set; }
    public int SemesterWeeks { get; set; }
    public int WeeksPlaced { get; set; }
    public decimal HoursPlaced { get; set; }
    public string Line => $"{ActivityTitle}, {DayName}, {PairNumber} пара, {WeeksPlaced} из {SemesterWeeks} нед., {HoursPlaced} ч";
}

public sealed class DayChoice
{
    public int Number { get; init; }
    public string Title { get; init; } = "";
}

public sealed class PairChoice
{
    public int Number { get; init; }
    public string Title { get; init; } = "";
}
