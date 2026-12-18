using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using SmartUniversity.DocumentImport.Api.Models;

namespace SmartUniversity.DocumentImport.Api.Data;

public sealed class DocumentImportDbContext(DbContextOptions<DocumentImportDbContext> options) : DbContext(options)
{
    public DbSet<DocumentFile> Documents => Set<DocumentFile>();
    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();
    public DbSet<ExtractedLesson> ExtractedLessons => Set<ExtractedLesson>();
    public DbSet<ImportWarning> ImportWarnings => Set<ImportWarning>();
    public DbSet<RecognitionTemplate> RecognitionTemplates => Set<RecognitionTemplate>();
    public DbSet<ImportResult> ImportResults => Set<ImportResult>();
    public DbSet<TeacherSpelling> TeacherSpellings => Set<TeacherSpelling>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var document = modelBuilder.Entity<DocumentFile>();
        document.ToTable("Documents");
        document.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        document.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
        document.Property(x => x.StoredFileName).HasMaxLength(80).IsRequired();
        document.Property(x => x.FileFormat).HasMaxLength(16).IsRequired();
        document.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        document.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
        document.HasIndex(x => new { x.UserId, x.UploadedAt });
        if (Database.IsNpgsql())
        {
            document.HasIndex(x => new { x.UserId, x.Sha256 })
                .IsUnique()
                .HasFilter("\"IsDeleted\" = false");
        }

        var job = modelBuilder.Entity<ImportJob>();
        job.ToTable("ImportJobs");
        job.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        job.Property(x => x.Status).HasMaxLength(32).IsRequired();
        job.Property(x => x.Stage).HasMaxLength(80);
        job.Property(x => x.TemplateType).HasMaxLength(32);
        job.Property(x => x.RequestedTemplate).HasMaxLength(32);
        job.Property(x => x.ErrorMessage).HasMaxLength(2000);
        job.Property(x => x.ParserVersion).HasMaxLength(20).IsRequired();
        job.Property(x => x.TeacherLastName).HasMaxLength(150).IsRequired();
        job.Property(x => x.TeacherFirstName).HasMaxLength(150).IsRequired();
        job.Property(x => x.TeacherMiddleName).HasMaxLength(150);
        job.Property(x => x.ContextWarning).HasMaxLength(1000);
        job.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        job.HasIndex(x => new { x.UserId, x.CreatedAt });
        job.HasIndex(x => x.Status);
        job.HasOne(x => x.Document).WithMany(x => x.Jobs).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);

        var lesson = modelBuilder.Entity<ExtractedLesson>();
        lesson.ToTable("ExtractedLessons");
        lesson.Property(x => x.TeacherName).HasMaxLength(300);
        lesson.Property(x => x.TeacherId).HasMaxLength(450);
        lesson.Property(x => x.TeacherMatch).HasMaxLength(32).IsRequired();
        lesson.Property(x => x.Subject).HasMaxLength(300);
        lesson.Property(x => x.LessonType).HasMaxLength(80);
        lesson.Property(x => x.Groups).HasMaxLength(500);
        lesson.Property(x => x.Classroom).HasMaxLength(80);
        lesson.Property(x => x.Building).HasMaxLength(120);
        lesson.Property(x => x.Comment).HasMaxLength(1000);
        lesson.Property(x => x.OriginalText).HasMaxLength(2000);
        lesson.Property(x => x.SourcePosition).HasMaxLength(200);
        lesson.Property(x => x.RecognitionStatus).HasMaxLength(32).IsRequired();
        lesson.Property(x => x.WeekKind).HasMaxLength(32);
        lesson.Property(x => x.ExternalId).HasMaxLength(128).IsRequired();
        lesson.HasIndex(x => new { x.ImportJobId, x.ExternalId });
        lesson.HasOne(x => x.Job).WithMany(x => x.Lessons).HasForeignKey(x => x.ImportJobId).OnDelete(DeleteBehavior.Cascade);

        var warning = modelBuilder.Entity<ImportWarning>();
        warning.ToTable("ImportWarnings");
        warning.Property(x => x.Severity).HasMaxLength(16).IsRequired();
        warning.Property(x => x.ErrorCode).HasMaxLength(40).IsRequired();
        warning.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        warning.HasOne(x => x.Job).WithMany(x => x.Warnings).HasForeignKey(x => x.ImportJobId).OnDelete(DeleteBehavior.Cascade);
        warning.HasOne(x => x.Lesson).WithMany(x => x.Warnings).HasForeignKey(x => x.ExtractedLessonId).OnDelete(DeleteBehavior.Cascade);

        var template = modelBuilder.Entity<RecognitionTemplate>();
        template.ToTable("RecognitionTemplates");
        template.Property(x => x.Name).HasMaxLength(120).IsRequired();
        template.Property(x => x.Description).HasMaxLength(500).IsRequired();
        template.Property(x => x.ParserType).HasMaxLength(32).IsRequired();
        template.Property(x => x.Configuration).IsRequired();
        template.HasData(
            new RecognitionTemplate
            {
                Id = 1,
                Name = "Сессия факультета",
                Description = "Постоянный бланк учебно-экзаменационной сессии: день и дата, номер пары, для каждой группы колонки предмета и аудитории.",
                ParserType = TemplateTypes.FacultySession,
                Configuration = "{}",
                IsActive = true
            });

        var result = modelBuilder.Entity<ImportResult>();
        result.ToTable("ImportResults");
        result.Property(x => x.ErrorMessage).HasMaxLength(2000);
        result.HasOne(x => x.Job).WithMany(x => x.Results).HasForeignKey(x => x.ImportJobId).OnDelete(DeleteBehavior.Cascade);

        var spelling = modelBuilder.Entity<TeacherSpelling>();
        spelling.ToTable("TeacherSpellings");
        spelling.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        spelling.Property(x => x.Text).HasMaxLength(200).IsRequired();
        spelling.Property(x => x.Kind).HasMaxLength(16).IsRequired();
        spelling.HasIndex(x => x.UserId);
    }
}
