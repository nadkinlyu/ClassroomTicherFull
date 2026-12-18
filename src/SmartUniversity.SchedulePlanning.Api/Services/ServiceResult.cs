namespace SmartUniversity.SchedulePlanning.Api.Services;

public sealed class ServiceResult<T>
{
    public T? Value { get; private init; }
    public string? Detail { get; private init; }
    public string? Title { get; private init; }
    public int StatusCode { get; private init; }
    public bool IsSuccess => StatusCode is >= 200 and < 300;

    public static ServiceResult<T> Ok(T value) => new() { Value = value, StatusCode = StatusCodes.Status200OK };
    public static ServiceResult<T> Created(T value) => new() { Value = value, StatusCode = StatusCodes.Status201Created };
    public static ServiceResult<T> NoContent() => new() { StatusCode = StatusCodes.Status204NoContent };

    public static ServiceResult<T> Fail(int statusCode, string title, string detail) => new()
    {
        StatusCode = statusCode,
        Title = title,
        Detail = detail
    };
}
