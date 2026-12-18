using Microsoft.EntityFrameworkCore;
using SmartUniversity.SchedulePlanning.Api.Data;
using SmartUniversity.SchedulePlanning.Api.Data.Entities;
using SmartUniversity.SchedulePlanning.Api.DTOs;

namespace SmartUniversity.SchedulePlanning.Api.Services.Workload;

public sealed class WorkloadService(PlanningDbContext db)
{
    private const long MaxBytes = 20 * 1024 * 1024;

    public async Task<ServiceResult<WorkloadImportDto>> ImportAsync(string teacherId, string fileName, Stream stream, CancellationToken cancellationToken)
    {
        if (stream.CanSeek && stream.Length > MaxBytes)
        {
            return ServiceResult<WorkloadImportDto>.Fail(StatusCodes.Status400BadRequest, "Файл слишком большой", "Размер файла не больше 20 МБ.");
        }

        try
        {
            var sheet = WorkloadWorkbookReader.Read(stream);
            var now = DateTimeOffset.UtcNow;
            var import = new WorkloadImport
            {
                Id = Guid.NewGuid(),
                TeacherId = teacherId,
                FileName = Trim(Path.GetFileName(fileName), 260),
                AcademicYear = sheet.AcademicYear,
                Department = sheet.Department,
                TeacherName = sheet.TeacherName,
                Position = sheet.Position,
                RowCount = sheet.Rows.Count,
                ColumnsJson = PlanningMapper.WriteList(sheet.Columns),
                UnmappedColumnsJson = PlanningMapper.WriteList(sheet.UnmappedColumns),
                ImportedAt = now
            };

            var order = 0;
            foreach (var line in sheet.Rows)
            {
                import.Rows.Add(new WorkloadRow
                {
                    Id = Guid.NewGuid(),
                    TeacherId = teacherId,
                    AcademicYear = sheet.AcademicYear,
                    TeacherName = line.TeacherName ?? sheet.TeacherName,
                    Section = line.Section,
                    SheetRow = line.SheetRow,
                    LineNumber = line.LineNumber,
                    Direction = line.Direction,
                    Discipline = line.Discipline,
                    StudyForm = line.StudyForm,
                    Semester = line.Semester,
                    SortOrder = order++,
                    StreamCount = line.StreamCount,
                    GroupCount = line.GroupCount,
                    SubgroupCount = line.SubgroupCount,
                    StudentCount = line.StudentCount,
                    LecturesPlan = line.LecturesPlan,
                    LecturesTotal = line.LecturesTotal,
                    PracticePlan = line.PracticePlan,
                    PracticeTotal = line.PracticeTotal,
                    LaboratoryPlan = line.LaboratoryPlan,
                    LaboratoryTotal = line.LaboratoryTotal,
                    Consultations = line.Consultations,
                    Credits = line.Credits,
                    Exams = line.Exams,
                    CorrespondenceControls = line.CorrespondenceControls,
                    CourseWorks = line.CourseWorks,
                    CourseDefenses = line.CourseDefenses,
                    EducationalPractice = line.EducationalPractice,
                    IndustrialPracticeIndividual = line.IndustrialPracticeIndividual,
                    IndustrialPracticeGroup = line.IndustrialPracticeGroup,
                    WrittenWorks = line.WrittenWorks,
                    DiplomaSupervision = line.DiplomaSupervision,
                    PostgraduateSupervision = line.PostgraduateSupervision,
                    OrganizationalSupport = line.OrganizationalSupport,
                    StateCommission = line.StateCommission,
                    DepartmentManagement = line.DepartmentManagement,
                    StateCommissionPreparation = line.StateCommissionPreparation,
                    IndividualLessons = line.IndividualLessons,
                    TotalHours = line.TotalHours,
                    StaffRate = line.StaffRate
                });
            }

            db.WorkloadImports.Add(import);
            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<WorkloadImportDto>.Created(PlanningMapper.ToImport(import));
        }
        catch (WorkloadReadException ex)
        {
            return ServiceResult<WorkloadImportDto>.Fail(StatusCodes.Status400BadRequest, "Файл нагрузки не разобран", ex.Message);
        }
    }

    public async Task<IReadOnlyList<WorkloadImportDto>> ListImportsAsync(string teacherId, CancellationToken cancellationToken)
    {
        var imports = await db.WorkloadImports
            .AsNoTracking()
            .Where(x => x.TeacherId == teacherId)
            .OrderByDescending(x => x.ImportedAt)
            .ToListAsync(cancellationToken);
        return imports.Select(PlanningMapper.ToImport).ToList();
    }

    public async Task<ServiceResult<WorkloadImportDto>> GetImportAsync(string teacherId, Guid id, CancellationToken cancellationToken)
    {
        var import = await db.WorkloadImports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.TeacherId == teacherId, cancellationToken);
        return import is null
            ? ServiceResult<WorkloadImportDto>.Fail(StatusCodes.Status404NotFound, "Импорт не найден", "Загрузка нагрузки не найдена.")
            : ServiceResult<WorkloadImportDto>.Ok(PlanningMapper.ToImport(import));
    }

    public async Task<ServiceResult<object>> DeleteImportAsync(string teacherId, Guid id, CancellationToken cancellationToken)
    {
        var import = await db.WorkloadImports.FirstOrDefaultAsync(x => x.Id == id && x.TeacherId == teacherId, cancellationToken);
        if (import is null)
        {
            return ServiceResult<object>.Fail(StatusCodes.Status404NotFound, "Импорт не найден", "Загрузка нагрузки не найдена.");
        }

        var rowIds = await db.WorkloadRows.Where(x => x.ImportId == id && x.TeacherId == teacherId).Select(x => x.Id).ToListAsync(cancellationToken);
        var slots = await db.PlanSlots.Where(x => rowIds.Contains(x.WorkloadRowId) && x.TeacherId == teacherId).ToListAsync(cancellationToken);
        db.PlanSlots.RemoveRange(slots);
        db.WorkloadImports.Remove(import);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.NoContent();
    }

    public async Task<IReadOnlyList<WorkloadRowDto>> ListRowsAsync(string teacherId, Guid? importId, CancellationToken cancellationToken)
    {
        var import = importId is Guid requested
            ? await db.WorkloadImports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == requested && x.TeacherId == teacherId, cancellationToken)
            : await db.WorkloadImports.AsNoTracking().Where(x => x.TeacherId == teacherId).OrderByDescending(x => x.ImportedAt).FirstOrDefaultAsync(cancellationToken);
        if (import is null)
        {
            return [];
        }

        var rows = await db.WorkloadRows
            .AsNoTracking()
            .Include(x => x.Slots)
            .Where(x => x.ImportId == import.Id && x.TeacherId == teacherId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);
        return rows.Select(PlanningMapper.ToRow).ToList();
    }

    public async Task<ServiceResult<WorkloadRowDto>> GetRowAsync(string teacherId, Guid id, CancellationToken cancellationToken)
    {
        var row = await db.WorkloadRows.AsNoTracking().Include(x => x.Slots).FirstOrDefaultAsync(x => x.Id == id && x.TeacherId == teacherId, cancellationToken);
        return row is null
            ? ServiceResult<WorkloadRowDto>.Fail(StatusCodes.Status404NotFound, "Строка не найдена", "Строка нагрузки не найдена.")
            : ServiceResult<WorkloadRowDto>.Ok(PlanningMapper.ToRow(row));
    }

    private static string Trim(string value, int max) => value.Length <= max ? value : value[..max];
}
