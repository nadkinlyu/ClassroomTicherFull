using System.Security.Claims;

namespace SmartUniversity.Elibrary.Api.Services.Authentication;

public static class TeacherContext
{
    public static string? GetTeacherId(ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? user.FindFirstValue("sub");

    public static bool TryGetTeacherId(ClaimsPrincipal user, out string teacherId)
    {
        teacherId = GetTeacherId(user) ?? "";
        return !string.IsNullOrWhiteSpace(teacherId);
    }
}
