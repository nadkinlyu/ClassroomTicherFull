using Microsoft.AspNetCore.Mvc;
using SmartUniversity.SchedulePlanning.Api.Services;

namespace SmartUniversity.SchedulePlanning.Api.Controllers;

internal static class ControllerResults
{
    public static IActionResult From<T>(this ControllerBase controller, ServiceResult<T> result)
    {
        if (result.StatusCode == StatusCodes.Status204NoContent)
        {
            return controller.NoContent();
        }

        if (result.IsSuccess)
        {
            return controller.StatusCode(result.StatusCode, result.Value);
        }

        return controller.Problem(detail: result.Detail, statusCode: result.StatusCode, title: result.Title);
    }
}
