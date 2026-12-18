using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SmartUniversity.SchedulePlanning.Api.DTOs;

namespace SmartUniversity.SchedulePlanning.Tests;

public sealed class PlanningApiTests : IClassFixture<PlanningApiFactory>
{
    private readonly PlanningApiFactory _factory;

    public PlanningApiTests(PlanningApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Health_IsAnonymous()
    {
        var client = TestTokens.Client(_factory, null);
        var body = await TestJson.Read<JsonElement>(await client.GetAsync("/health"));
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal("SmartUniversity.SchedulePlanning.Api", body.GetProperty("service").GetString());
    }

    [Fact]
    public async Task Import_WithoutToken_IsUnauthorized()
    {
        var client = TestTokens.Client(_factory, null);
        using var content = SampleContent();
        var response = await client.PostAsync("/api/workload/import", content);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Import_Sample_ReturnsColumnsAndSixRows_AndPlansPairsBySemesterLength()
    {
        var teacher = Guid.NewGuid().ToString();
        var client = TestTokens.Client(_factory, teacher);
        using var content = SampleContent();
        var importResponse = await client.PostAsync("/api/workload/import", content);
        Assert.Equal(HttpStatusCode.Created, importResponse.StatusCode);
        var imported = await TestJson.Read<WorkloadImportDto>(importResponse);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/workload/imports/" + imported.Id)).StatusCode);
        Assert.Equal(6, imported.RowCount);
        Assert.Equal("Леонова Н.Г.", imported.TeacherName);
        Assert.Equal("2025-2026", imported.AcademicYear);
        Assert.Equal("БИиММЭ", imported.Department);
        Assert.Equal("Доцент", imported.Position);
        Assert.Equal(34, imported.Columns.Count);
        Assert.Empty(imported.UnmappedColumns);
        Assert.Equal("Фамилия преподавателя", imported.Columns[^1]);

        var rows = await TestJson.Read<List<WorkloadRowDto>>(await client.GetAsync("/api/workload"));
        Assert.Equal(6, rows.Count);
        Assert.All(rows, row => Assert.Equal("Леонова Н.Г.", row.TeacherName));
        Assert.Equal(17, rows[0].SemesterWeeks);
        Assert.Equal(18, rows[3].SemesterWeeks);
        Assert.Contains("17 недель", rows[0].WeekRule);
        Assert.Contains("18 недель", rows[3].WeekRule);

        var other = TestTokens.Client(_factory, Guid.NewGuid().ToString());
        var hidden = await TestJson.Read<List<WorkloadRowDto>>(await other.GetAsync("/api/workload"));
        Assert.Empty(hidden);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/workload/" + rows[0].Id)).StatusCode);

        var oddWeeks = await TestJson.Read<SemesterWeeksDto>(await client.GetAsync("/api/planning/weeks?semester=3"));
        var evenWeeks = await TestJson.Read<SemesterWeeksDto>(await client.GetAsync("/api/planning/weeks?semester=6"));
        Assert.Equal(17, oddWeeks.Weeks);
        Assert.Equal(18, evenWeeks.Weeks);

        var lecture = await TestJson.Read<PlanSlotDto>(await client.PostAsJsonAsync("/api/planning", new CreatePlanSlotRequest
        {
            WorkloadRowId = rows[0].Id,
            Activity = "Lecture",
            DayOfWeek = 1,
            PairNumber = 1
        }));
        Assert.Equal(17, lecture.SemesterWeeks);
        Assert.Equal(12, lecture.WeeksPlaced);
        Assert.Equal(24, lecture.HoursPlaced);

        var secondLecture = await client.PostAsJsonAsync("/api/planning", new CreatePlanSlotRequest
        {
            WorkloadRowId = rows[0].Id,
            Activity = "Lecture",
            DayOfWeek = 2,
            PairNumber = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, secondLecture.StatusCode);

        var clash = await client.PostAsJsonAsync("/api/planning", new CreatePlanSlotRequest
        {
            WorkloadRowId = rows[0].Id,
            Activity = "Practice",
            DayOfWeek = 1,
            PairNumber = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, clash.StatusCode);

        var practice = await TestJson.Read<PlanSlotDto>(await client.PostAsJsonAsync("/api/planning", new CreatePlanSlotRequest
        {
            WorkloadRowId = rows[0].Id,
            Activity = "Practice",
            DayOfWeek = 3,
            PairNumber = 2
        }));
        Assert.Equal(17, practice.WeeksPlaced);
        Assert.Equal(34, practice.HoursPlaced);

        var moved = await TestJson.Read<PlanSlotDto>(await client.PutAsJsonAsync("/api/planning/" + practice.Id, new UpdatePlanSlotRequest
        {
            DayOfWeek = 4,
            PairNumber = 3
        }));
        Assert.Equal(4, moved.DayOfWeek);
        Assert.Equal(3, moved.PairNumber);
        Assert.Equal(34, moved.HoursPlaced);

        var even = await TestJson.Read<PlanSlotDto>(await client.PostAsJsonAsync("/api/planning", new CreatePlanSlotRequest
        {
            WorkloadRowId = rows[3].Id,
            Activity = "Practice",
            DayOfWeek = 1,
            PairNumber = 1
        }));
        Assert.Equal(18, even.SemesterWeeks);
        Assert.Equal(14, even.WeeksPlaced);
        Assert.Equal(28, even.HoursPlaced);

        var badDay = await client.PostAsJsonAsync("/api/planning", new CreatePlanSlotRequest
        {
            WorkloadRowId = rows[2].Id,
            Activity = "Laboratory",
            DayOfWeek = 7,
            PairNumber = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, badDay.StatusCode);

        var delete = await client.DeleteAsync("/api/planning/" + lecture.Id);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var again = await TestJson.Read<PlanSlotDto>(await client.PostAsJsonAsync("/api/planning", new CreatePlanSlotRequest
        {
            WorkloadRowId = rows[0].Id,
            Activity = "Lecture",
            DayOfWeek = 5,
            PairNumber = 4
        }));
        Assert.Equal(24, again.HoursPlaced);
    }

    [Fact]
    public async Task Import_RejectsPdf()
    {
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString());
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent("not a workbook"u8.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(file, "file", "load.pdf");
        var response = await client.PostAsync("/api/workload/import", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static MultipartFormDataContent SampleContent()
    {
        var content = new MultipartFormDataContent();
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "nagruzka.xlsx"));
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "нагрузка.xlsx");
        return content;
    }
}
