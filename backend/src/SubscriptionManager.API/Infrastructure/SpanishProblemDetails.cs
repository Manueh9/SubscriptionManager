// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace SubscriptionManager.API.Infrastructure;

/// <summary>
/// Puts ASP.NET Core's own automatically-generated ProblemDetails (model validation, bare
/// NotFound()/BadRequest() results) in line with the rest of the API: a Spanish Title, and
/// camelCase keys in the validation "errors" dictionary, matching the JSON casing used
/// everywhere else. The two IExceptionHandlers write their own ProblemDetails directly,
/// already in Spanish and never go through this.
/// </summary>
public static class SpanishProblemDetails
{
    public static void Customize(ProblemDetailsContext context)
    {
        context.ProblemDetails.Title = context.ProblemDetails.Status switch
        {
            StatusCodes.Status400BadRequest => "Petición no válida.",
            StatusCodes.Status404NotFound => "No encontrado.",
            StatusCodes.Status409Conflict => "Conflicto.",
            _ => context.ProblemDetails.Title
        };

        if (context.ProblemDetails is ValidationProblemDetails validationProblemDetails)
        {
            validationProblemDetails.Errors = validationProblemDetails.Errors
                .ToDictionary(error => ToCamelCase(error.Key), error => error.Value);
        }
    }

    private static string ToCamelCase(string value) =>
        string.IsNullOrEmpty(value) ? value : string.Concat(char.ToLowerInvariant(value[0]), value[1..]);
}
