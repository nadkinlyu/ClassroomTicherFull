using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartUniversity.DocumentImport.Api.Models;
using SmartUniversity.DocumentImport.Api.Services;

namespace SmartUniversity.DocumentImport.Tests;

public sealed class ApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Health_is_anonymous()
    {
        await using var factory = new DocumentImportFactory();
        var client = TestTokens.Client(factory, null);
        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Upload_without_a_token_is_unauthorized()
    {
        await using var factory = new DocumentImportFactory();
        var client = TestTokens.Client(factory, null);
        using var content = DocxContent(SampleDocuments.FacultyDocx());
        var response = await client.PostAsync("/api/documents/upload", content);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Faculty_docx_is_recognized_edited_confirmed_and_sent_without_a_teacher_id()
    {
        await using var factory = new DocumentImportFactory();
        var client = TestTokens.Client(factory, "teacher-a");
        var uploaded = await UploadAsync(client, SampleDocuments.FacultyDocx(), "session.docx");
        var job = await StartAsync(client, uploaded, template: null, from: null, to: null);
        await ProcessAsync(factory, job);
        var result = await client.GetFromJsonAsync<ResultBody>("/api/import/result/" + job, Json);
        Assert.NotNull(result);
        Assert.Equal("Ready", result.Job.Status);
        Assert.Equal("FacultySession", result.Job.TemplateType);
        Assert.Equal(2, result.Lessons.Count);
        Assert.All(result.Lessons, lesson => Assert.Equal("Exact", lesson.TeacherMatch));
        Assert.All(result.Lessons, lesson => Assert.Equal("Recognized", lesson.RecognitionStatus));
        Assert.Contains(result.Lessons, lesson => lesson.Subject == "WEB программирование (back-end)" && lesson.LessonDate == "2026-12-07");

        var edited = result.Lessons[0];
        var update = await client.PutAsJsonAsync("/api/import/result/" + job, new
        {
            lessons = new[]
            {
                new
                {
                    id = edited.Id,
                    subject = "WEB программирование (back-end)",
                    lessonDate = "2026-12-07",
                    startTime = "09:40",
                    endTime = "11:10",
                    lessonType = "Лабораторная",
                    groups = new[] { "ЭФ25ВР68УР1" },
                    classroom = "305",
                    isConfirmed = true
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var confirm = await client.PostAsJsonAsync("/api/import/confirm/" + job, new { confirmRecognized = true });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var send = await client.PostAsync("/api/import/send/" + job, null);
        var sentBody = await send.Content.ReadAsStringAsync();
        Assert.True(send.IsSuccessStatusCode, sentBody);
        var sent = JsonSerializer.Deserialize<SendBody>(sentBody, Json);
        Assert.NotNull(sent);
        Assert.Equal(2, sent.Created);
        Assert.Equal("Sent", sent.Status);
        var payload = factory.Schedule.Payloads.Single();
        Assert.DoesNotContain("teacherId", payload, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("externalId", payload);
        Assert.Contains("lessonTypeCode", payload);

        var again = await client.PostAsync("/api/import/send/" + job, null);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var replay = await again.Content.ReadFromJsonAsync<SendBody>(Json);
        Assert.NotNull(replay);
        Assert.Equal(0, replay.Created);
        Assert.Equal(2, replay.Skipped);
        Assert.Single(factory.Schedule.Keys);
    }

    [Fact]
    public async Task Unavailable_schedule_keeps_the_result_and_the_same_key_retries()
    {
        await using var factory = new DocumentImportFactory();
        factory.Schedule.Unavailable = true;
        var client = TestTokens.Client(factory, "teacher-a");
        var uploaded = await UploadAsync(client, SampleDocuments.FacultyDocx(), "session.docx");
        var job = await StartAsync(client, uploaded, null, null, null);
        await ProcessAsync(factory, job);
        var confirm = await client.PostAsJsonAsync("/api/import/confirm/" + job, new { confirmRecognized = true });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var failed = await client.PostAsync("/api/import/send/" + job, null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        var status = await client.GetFromJsonAsync<JobBody>("/api/import/status/" + job, Json);
        Assert.Equal("SendFailed", status!.Status);

        factory.Schedule.Unavailable = false;
        var retried = await client.PostAsync("/api/import/send/" + job, null);
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        var body = await retried.Content.ReadFromJsonAsync<SendBody>(Json);
        Assert.Equal(2, body!.Created);
        Assert.Single(factory.Schedule.Keys);
    }

    [Fact]
    public async Task Repeating_the_same_file_does_not_open_another_users_document()
    {
        await using var factory = new DocumentImportFactory();
        var owner = TestTokens.Client(factory, "teacher-a");
        var other = TestTokens.Client(factory, "teacher-b");
        var bytes = SampleDocuments.FacultyDocx();
        var first = await UploadAsync(owner, bytes, "week.docx");
        using var duplicate = DocxContent(bytes, "week.docx");
        var again = await owner.PostAsync("/api/documents/upload", duplicate);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var problem = await again.Content.ReadAsStringAsync();
        Assert.Contains(first.ToString(), problem);

        var hidden = await other.GetAsync("/api/documents/" + first);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task Unsupported_and_damaged_files_are_rejected()
    {
        await using var factory = new DocumentImportFactory();
        var client = TestTokens.Client(factory, "teacher-a");
        using var text = new MultipartFormDataContent();
        text.Add(new ByteArrayContent("просто текст"u8.ToArray()), "file", "notes.txt");
        var unsupported = await client.PostAsync("/api/documents/upload", text);
        Assert.Equal(HttpStatusCode.BadRequest, unsupported.StatusCode);

        using var broken = new MultipartFormDataContent();
        broken.Add(new ByteArrayContent([0x50, 0x4B, 0x03, 0x04, 0x00]), "file", "broken.docx");
        var damaged = await client.PostAsync("/api/documents/upload", broken);
        Assert.Equal(HttpStatusCode.BadRequest, damaged.StatusCode);
        Assert.Contains("поврежд", await damaged.Content.ReadAsStringAsync());

        using var photo = new MultipartFormDataContent();
        photo.Add(new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xD9]), "file", "scan.jpg");
        var image = await client.PostAsync("/api/documents/upload", photo);
        Assert.Equal(HttpStatusCode.BadRequest, image.StatusCode);
        Assert.Contains("DOCX", await image.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Xlsx_faculty_table_is_recognized_like_docx()
    {
        await using var factory = new DocumentImportFactory();
        var client = TestTokens.Client(factory, "teacher-a");
        var uploaded = await UploadAsync(client, SampleDocuments.FacultyXlsx(), "session.xlsx");
        var job = await StartAsync(client, uploaded, template: null, from: null, to: null);
        await ProcessAsync(factory, job);
        var result = await client.GetFromJsonAsync<ResultBody>("/api/import/result/" + job, Json);
        Assert.NotNull(result);
        Assert.Equal("Ready", result.Job.Status);
        Assert.Equal("FacultySession", result.Job.TemplateType);
        Assert.Equal(2, result.Lessons.Count);
        Assert.All(result.Lessons, lesson => Assert.Equal("Exact", lesson.TeacherMatch));
        Assert.Contains(result.Lessons, lesson => lesson.Subject == "WEB программирование (back-end)" && lesson.LessonDate == "2026-12-08");
    }

    [Fact]
    public async Task Real_faculty_file_keeps_only_the_profile_lessons()
    {
        await using var factory = new DocumentImportFactory();
        var client = TestTokens.Client(factory, "teacher-a");
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "faculty-session.docx"));
        var uploaded = await UploadAsync(client, bytes, "расписание.docx");
        var job = await StartAsync(client, uploaded, template: "FacultySession", from: null, to: null);
        await ProcessAsync(factory, job);
        var result = await client.GetFromJsonAsync<ResultBody>("/api/import/result/" + job, Json);
        Assert.NotNull(result);
        Assert.Equal("Ready", result.Job.Status);
        Assert.Equal("FacultySession", result.Job.TemplateType);
        Assert.Equal(45, result.Lessons.Count);
        var recognized = result.Lessons.Where(lesson => lesson.RecognitionStatus == "Recognized").ToList();
        Assert.Equal(44, recognized.Count);
        Assert.All(recognized, lesson => Assert.Equal("Exact", lesson.TeacherMatch));
        var review = Assert.Single(result.Lessons, lesson => lesson.RecognitionStatus == "NeedsReview");
        Assert.Equal("WEB программирование (back-end)", review.Subject);
        Assert.Equal("None", review.TeacherMatch);
        Assert.Contains(result.Lessons, lesson => lesson.Subject == "WEB программирование (back-end)" && lesson.LessonDate == "2026-12-26");
    }

    [Fact]
    public async Task Running_job_returns_to_the_queue_after_restart()
    {
        await using var factory = new DocumentImportFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Api.Data.DocumentImportDbContext>();
        var document = new DocumentFile
        {
            Id = Guid.NewGuid(),
            UserId = "teacher-a",
            OriginalFileName = "a.docx",
            StoredFileName = "a.docx",
            FileFormat = "docx",
            Sha256 = "abc",
            UploadedAt = DateTimeOffset.UtcNow,
            StoragePath = "missing"
        };
        var job = new ImportJob
        {
            Id = Guid.NewGuid(),
            DocumentId = document.Id,
            UserId = "teacher-a",
            Status = JobStatuses.Running,
            CreatedAt = DateTimeOffset.UtcNow,
            StartedAt = DateTimeOffset.UtcNow.AddMinutes(-5),
            TeacherLastName = "Надькин",
            TeacherFirstName = "Леонид",
            ScheduleBatchId = Guid.NewGuid(),
            IdempotencyKey = "di-test"
        };
        db.Documents.Add(document);
        db.ImportJobs.Add(job);
        await db.SaveChangesAsync();
        var queue = scope.ServiceProvider.GetRequiredService<ImportQueue>();
        var recovered = await queue.RecoverAsync(CancellationToken.None);
        Assert.Equal(1, recovered);
        await using var read = factory.Services.CreateAsyncScope();
        var stored = await read.ServiceProvider.GetRequiredService<Api.Data.DocumentImportDbContext>().ImportJobs.SingleAsync();
        Assert.Equal(JobStatuses.Pending, stored.Status);
    }

    private static async Task<Guid> UploadAsync(HttpClient client, byte[] bytes, string name)
    {
        using var content = DocxContent(bytes, name);
        var response = await client.PostAsync("/api/documents/upload", content);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return JsonSerializer.Deserialize<DocumentBody>(body, Json)!.Id;
    }

    private static async Task<Guid> StartAsync(HttpClient client, Guid documentId, string? template, DateOnly? from, DateOnly? to)
    {
        var response = await client.PostAsJsonAsync("/api/import/start", new
        {
            documentId,
            templateType = template,
            periodFrom = from,
            periodTo = to
        });
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return JsonSerializer.Deserialize<JobBody>(body, Json)!.Id;
    }

    private static async Task ProcessAsync(DocumentImportFactory factory, Guid jobId)
    {
        var processor = factory.Services.GetRequiredService<ImportProcessor>();
        await processor.ProcessAsync(jobId, CancellationToken.None);
    }

    private static MultipartFormDataContent DocxContent(byte[] bytes, string name = "schedule.docx")
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        content.Add(file, "file", name);
        return content;
    }

    private sealed class DocumentBody
    {
        public Guid Id { get; set; }
    }

    private sealed class JobBody
    {
        public Guid Id { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? TemplateType { get; set; }
    }

    private sealed class ResultBody
    {
        public JobBody Job { get; set; } = new();
        public List<LessonBody> Lessons { get; set; } = [];
    }

    private sealed class LessonBody
    {
        public Guid Id { get; set; }
        public string? Subject { get; set; }
        public string? LessonDate { get; set; }
        public string? TeacherMatch { get; set; }
        public string? RecognitionStatus { get; set; }
    }

    private sealed class SendBody
    {
        public string Status { get; set; } = string.Empty;
        public int Created { get; set; }
        public int Skipped { get; set; }
    }
}
