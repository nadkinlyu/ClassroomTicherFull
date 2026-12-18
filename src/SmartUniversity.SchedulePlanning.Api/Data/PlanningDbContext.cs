using Microsoft.EntityFrameworkCore;
using SmartUniversity.SchedulePlanning.Api.Data.Entities;

namespace SmartUniversity.SchedulePlanning.Api.Data;

public sealed class PlanningDbContext(DbContextOptions<PlanningDbContext> options) : DbContext(options)
{
    public DbSet<WorkloadImport> WorkloadImports => Set<WorkloadImport>();
    public DbSet<WorkloadRow> WorkloadRows => Set<WorkloadRow>();
    public DbSet<PlanSlot> PlanSlots => Set<PlanSlot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var import = modelBuilder.Entity<WorkloadImport>();
        import.HasKey(x => x.Id);
        import.Property(x => x.TeacherId).HasMaxLength(450).IsRequired();
        import.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        import.Property(x => x.AcademicYear).HasMaxLength(32);
        import.Property(x => x.Department).HasMaxLength(200);
        import.Property(x => x.TeacherName).HasMaxLength(200);
        import.Property(x => x.Position).HasMaxLength(120);
        import.Property(x => x.ColumnsJson).IsRequired();
        import.Property(x => x.UnmappedColumnsJson).IsRequired();
        import.HasIndex(x => new { x.TeacherId, x.ImportedAt });
        import.HasMany(x => x.Rows).WithOne(x => x.Import).HasForeignKey(x => x.ImportId).OnDelete(DeleteBehavior.Cascade);

        var row = modelBuilder.Entity<WorkloadRow>();
        row.HasKey(x => x.Id);
        row.Property(x => x.TeacherId).HasMaxLength(450).IsRequired();
        row.Property(x => x.AcademicYear).HasMaxLength(32);
        row.Property(x => x.TeacherName).HasMaxLength(200);
        row.Property(x => x.Section).HasMaxLength(200);
        row.Property(x => x.Direction).HasMaxLength(500).IsRequired();
        row.Property(x => x.Discipline).HasMaxLength(500).IsRequired();
        row.Property(x => x.StudyForm).HasMaxLength(40).IsRequired();
        row.Property(x => x.StaffRate).HasPrecision(10, 2);
        foreach (var property in HourProperties)
        {
            row.Property(property).HasPrecision(10, 2);
        }

        row.HasIndex(x => new { x.TeacherId, x.ImportId });
        row.HasIndex(x => x.ImportId);
        row.HasMany(x => x.Slots).WithOne(x => x.Row).HasForeignKey(x => x.WorkloadRowId).OnDelete(DeleteBehavior.Cascade);

        var slot = modelBuilder.Entity<PlanSlot>();
        slot.HasKey(x => x.Id);
        slot.Property(x => x.TeacherId).HasMaxLength(450).IsRequired();
        slot.Property(x => x.Activity).HasMaxLength(40).IsRequired();
        slot.Property(x => x.HoursPlaced).HasPrecision(10, 2);
        slot.HasIndex(x => new { x.TeacherId, x.DayOfWeek, x.PairNumber });
        slot.HasIndex(x => x.WorkloadRowId);
    }

    private static readonly string[] HourProperties =
    [
        nameof(WorkloadRow.LecturesPlan),
        nameof(WorkloadRow.LecturesTotal),
        nameof(WorkloadRow.PracticePlan),
        nameof(WorkloadRow.PracticeTotal),
        nameof(WorkloadRow.LaboratoryPlan),
        nameof(WorkloadRow.LaboratoryTotal),
        nameof(WorkloadRow.Consultations),
        nameof(WorkloadRow.Credits),
        nameof(WorkloadRow.Exams),
        nameof(WorkloadRow.CorrespondenceControls),
        nameof(WorkloadRow.CourseWorks),
        nameof(WorkloadRow.CourseDefenses),
        nameof(WorkloadRow.EducationalPractice),
        nameof(WorkloadRow.IndustrialPracticeIndividual),
        nameof(WorkloadRow.IndustrialPracticeGroup),
        nameof(WorkloadRow.WrittenWorks),
        nameof(WorkloadRow.DiplomaSupervision),
        nameof(WorkloadRow.PostgraduateSupervision),
        nameof(WorkloadRow.OrganizationalSupport),
        nameof(WorkloadRow.StateCommission),
        nameof(WorkloadRow.DepartmentManagement),
        nameof(WorkloadRow.StateCommissionPreparation),
        nameof(WorkloadRow.IndividualLessons),
        nameof(WorkloadRow.TotalHours)
    ];
}
