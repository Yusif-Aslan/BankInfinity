// src/BankInfinity.Api/Extensions/ApiResultExtensions.cs
using BankInfinity.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace BankInfinity.Api.Extensions;

/// <summary>The only place that maps <see cref="ErrorType"/> to an HTTP status code.</summary>
public static class ApiResultExtensions
{
    public static IActionResult ToActionResult(this Result result) =>
        result.IsSuccess ? new NoContentResult() : ToProblemResult(result.Error!);

    public static IActionResult ToActionResult<T>(this Result<T> result) =>
        result.IsSuccess ? new OkObjectResult(result.Value) : ToProblemResult(result.Error!);

    public static IActionResult ToCreatedResult<T>(this Result<T> result, string actionName, object routeValues) =>
        result.IsSuccess
            ? new CreatedAtActionResult(actionName, null, routeValues, result.Value)
            : ToProblemResult(result.Error!);

    private static ObjectResult ToProblemResult(Error error)
    {
        var statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.ExternalService => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = error.Code,
            Detail = error.Message
        };

        if (error.Details is { Count: > 0 })
            problemDetails.Extensions["errors"] = error.Details;

        return new ObjectResult(problemDetails) { StatusCode = statusCode };
    }
}
