using System.Security.Claims;

namespace SmartUniversity.SchedulePlanning.Api.Configuration;

public static class CurrentUser
{
    public static string? Id(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? user.FindFirstValue("sub");
}
