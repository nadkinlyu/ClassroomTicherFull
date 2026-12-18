using SmartUniversity.SchedulePlanning.Api.Data.Entities;

namespace SmartUniversity.SchedulePlanning.Api.Services.Workload;

public static class ActivityCodes
{
    public const string Lecture = "Lecture";
    public const string Practice = "Practice";
    public const string Laboratory = "Laboratory";
    public const string Consultation = "Consultation";
    public const string Credit = "Credit";
    public const string Exam = "Exam";
    public const string EducationalPractice = "EducationalPractice";
    public const string IndustrialPracticeIndividual = "IndustrialPracticeIndividual";
    public const string IndustrialPracticeGroup = "IndustrialPracticeGroup";
}

public sealed record ActivitySpec(string Code, string Title, Func<WorkloadRow, decimal> Hours);

public static class ActivityCatalog
{
    public static readonly IReadOnlyList<ActivitySpec> All =
    [
        new(ActivityCodes.Lecture, "Лекции", row => Prefer(row.LecturesTotal, row.LecturesPlan)),
        new(ActivityCodes.Practice, "Практические и семинарские", row => Prefer(row.PracticeTotal, row.PracticePlan)),
        new(ActivityCodes.Laboratory, "Лабораторные", row => Prefer(row.LaboratoryTotal, row.LaboratoryPlan)),
        new(ActivityCodes.Consultation, "Консультации", row => row.Consultations),
        new(ActivityCodes.Credit, "Зачёты", row => row.Credits),
        new(ActivityCodes.Exam, "Экзамены", row => row.Exams),
        new(ActivityCodes.EducationalPractice, "Учебная практика", row => row.EducationalPractice),
        new(ActivityCodes.IndustrialPracticeIndividual, "Производственная практика (индивидуальная)", row => row.IndustrialPracticeIndividual),
        new(ActivityCodes.IndustrialPracticeGroup, "Производственная практика (групповая)", row => row.IndustrialPracticeGroup)
    ];

    public static ActivitySpec? Find(string? code) =>
        All.FirstOrDefault(x => string.Equals(x.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static decimal Prefer(decimal total, decimal plan) => total > 0 ? total : plan;
}
