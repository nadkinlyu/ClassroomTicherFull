using SmartUniversity.Mobile.Core.Configuration;
using SmartUniversity.Mobile.Core.Networking;
using SmartUniversity.Mobile.Modules.SchedulePlanning.Models;

namespace SmartUniversity.Mobile.Modules.SchedulePlanning.Services;

public sealed class PlanningApiService(IApiClient api)
{
    public async Task<PlanningImport> ImportAsync(string fileName, byte[] bytes, CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", fileName);
        var imported = await api.PostMultipartAsync<PlanningImport>(ServiceNames.SchedulePlanning, "api/workload/import", content, cancellationToken);
        return imported ?? throw new ApiException("Сервер не вернул результат загрузки нагрузки.");
    }

    public async Task<List<PlanningRow>> RowsAsync(CancellationToken cancellationToken = default) =>
        await api.GetAsync<List<PlanningRow>>(ServiceNames.SchedulePlanning, "api/workload", cancellationToken) ?? [];

    public Task<PlanningRow?> RowAsync(Guid id, CancellationToken cancellationToken = default) =>
        api.GetAsync<PlanningRow>(ServiceNames.SchedulePlanning, "api/workload/" + id.ToString("D"), cancellationToken);

    public Task<PlanningSlot?> CreateAsync(Guid rowId, string activity, int dayOfWeek, int pairNumber, CancellationToken cancellationToken = default) =>
        api.PostAsync<object, PlanningSlot>(ServiceNames.SchedulePlanning, "api/planning", new
        {
            workloadRowId = rowId,
            activity,
            dayOfWeek,
            pairNumber
        }, cancellationToken);

    public Task<PlanningSlot?> MoveAsync(Guid id, int dayOfWeek, int pairNumber, CancellationToken cancellationToken = default) =>
        api.PutAsync<object, PlanningSlot>(ServiceNames.SchedulePlanning, "api/planning/" + id.ToString("D"), new { dayOfWeek, pairNumber }, cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        api.DeleteAsync(ServiceNames.SchedulePlanning, "api/planning/" + id.ToString("D"), cancellationToken);
}
