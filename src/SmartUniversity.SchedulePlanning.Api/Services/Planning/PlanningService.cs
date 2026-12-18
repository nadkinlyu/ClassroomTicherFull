using Microsoft.EntityFrameworkCore;
using SmartUniversity.SchedulePlanning.Api.Data;
using SmartUniversity.SchedulePlanning.Api.Data.Entities;
using SmartUniversity.SchedulePlanning.Api.DTOs;
using SmartUniversity.SchedulePlanning.Api.Services.Workload;

namespace SmartUniversity.SchedulePlanning.Api.Services.Planning;

public sealed class PlanningService(PlanningDbContext db)
{
    public SemesterWeeksDto Weeks(int semester)
    {
        if (semester is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(semester));
        }

        return new SemesterWeeksDto
        {
            Semester = semester,
            Weeks = SemesterCalendar.Weeks(semester),
            WeekRule = SemesterCalendar.Describe(semester)
        };
    }

    public async Task<IReadOnlyList<PlanSlotDto>> ListAsync(string teacherId, int? semester, CancellationToken cancellationToken)
    {
        var slots = await db.PlanSlots
            .AsNoTracking()
            .Include(x => x.Row)
            .Where(x => x.TeacherId == teacherId)
            .ToListAsync(cancellationToken);
        return slots
            .Where(x => x.Row is not null && (semester is null || x.Row.Semester == semester))
            .OrderBy(x => x.Row!.Semester)
            .ThenBy(x => x.DayOfWeek)
            .ThenBy(x => x.PairNumber)
            .Select(x => PlanningMapper.ToSlot(x, x.Row!))
            .ToList();
    }

    public async Task<ServiceResult<PlanSlotDto>> CreateAsync(string teacherId, CreatePlanSlotRequest request, CancellationToken cancellationToken)
    {
        if (PlaceError(request.DayOfWeek, request.PairNumber) is string placeError)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status400BadRequest, "Пара не поставлена", placeError);
        }

        var activity = ActivityCatalog.Find(request.Activity);
        if (activity is null)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status400BadRequest, "Пара не поставлена", "Укажите вид занятия: лекции, практика, лабораторные, консультации, зачёт, экзамен или практика.");
        }

        var row = await db.WorkloadRows.Include(x => x.Slots).FirstOrDefaultAsync(x => x.Id == request.WorkloadRowId && x.TeacherId == teacherId, cancellationToken);
        if (row is null)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status404NotFound, "Строка не найдена", "Строка нагрузки не найдена.");
        }

        var budget = activity.Hours(row);
        if (budget <= 0)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status400BadRequest, "Пара не поставлена", "В этой строке нет часов для выбранного вида занятия.");
        }

        var used = row.Slots.Where(x => string.Equals(x.Activity, activity.Code, StringComparison.OrdinalIgnoreCase)).Sum(x => x.HoursPlaced);
        var remaining = budget - used;
        if (remaining < SemesterCalendar.HoursPerPair)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status400BadRequest, "Пара не поставлена", "Для этой активности не осталось часов на ещё одну пару.");
        }

        var semesterWeeks = SemesterCalendar.Weeks(row.Semester);
        var weeksPlaced = Math.Min(semesterWeeks, (int)Math.Floor(remaining / SemesterCalendar.HoursPerPair));
        var hoursPlaced = weeksPlaced * SemesterCalendar.HoursPerPair;
        if (Conflict(teacherId, row, request.DayOfWeek, request.PairNumber, null) is string conflict)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status400BadRequest, "Пара занята", conflict);
        }

        var now = DateTimeOffset.UtcNow;
        var slot = new PlanSlot
        {
            Id = Guid.NewGuid(),
            TeacherId = teacherId,
            WorkloadRowId = row.Id,
            Row = row,
            Activity = activity.Code,
            DayOfWeek = request.DayOfWeek,
            PairNumber = request.PairNumber,
            SemesterWeeks = semesterWeeks,
            WeeksPlaced = weeksPlaced,
            HoursPlaced = hoursPlaced,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.PlanSlots.Add(slot);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<PlanSlotDto>.Created(PlanningMapper.ToSlot(slot, row));
    }

    public async Task<ServiceResult<PlanSlotDto>> UpdateAsync(string teacherId, Guid id, UpdatePlanSlotRequest request, CancellationToken cancellationToken)
    {
        if (PlaceError(request.DayOfWeek, request.PairNumber) is string placeError)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status400BadRequest, "Пара не перенесена", placeError);
        }

        var slot = await db.PlanSlots.Include(x => x.Row).FirstOrDefaultAsync(x => x.Id == id && x.TeacherId == teacherId, cancellationToken);
        if (slot?.Row is null)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status404NotFound, "Пара не найдена", "Занятие в расписании не найдено.");
        }

        if (Conflict(teacherId, slot.Row, request.DayOfWeek, request.PairNumber, slot.Id) is string conflict)
        {
            return ServiceResult<PlanSlotDto>.Fail(StatusCodes.Status400BadRequest, "Пара занята", conflict);
        }

        slot.DayOfWeek = request.DayOfWeek;
        slot.PairNumber = request.PairNumber;
        slot.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<PlanSlotDto>.Ok(PlanningMapper.ToSlot(slot, slot.Row));
    }

    public async Task<ServiceResult<object>> DeleteAsync(string teacherId, Guid id, CancellationToken cancellationToken)
    {
        var slot = await db.PlanSlots.FirstOrDefaultAsync(x => x.Id == id && x.TeacherId == teacherId, cancellationToken);
        if (slot is null)
        {
            return ServiceResult<object>.Fail(StatusCodes.Status404NotFound, "Пара не найдена", "Занятие в расписании не найдено.");
        }

        db.PlanSlots.Remove(slot);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.NoContent();
    }

    private string? Conflict(string teacherId, WorkloadRow row, int day, int pair, Guid? exceptId)
    {
        var hit = db.PlanSlots
            .Include(x => x.Row)
            .Where(x => x.TeacherId == teacherId && x.DayOfWeek == day && x.PairNumber == pair && x.Id != exceptId)
            .AsEnumerable()
            .FirstOrDefault(x => x.Row is not null && x.Row.Semester == row.Semester && x.Row.AcademicYear == row.AcademicYear);
        if (hit?.Row is null)
        {
            return null;
        }

        return $"В {row.AcademicYear ?? "этом учебном году"}, семестр {row.Semester}, {SemesterCalendar.DayName(day)}, пара {pair} уже занята: {hit.Row.Discipline}.";
    }

    private static string? PlaceError(int day, int pair)
    {
        if (day is < 1 or > 6)
        {
            return "День недели от 1 (понедельник) до 6 (суббота).";
        }

        if (pair is < 1 or > 8)
        {
            return "Номер пары от 1 до 8.";
        }

        return null;
    }
}
