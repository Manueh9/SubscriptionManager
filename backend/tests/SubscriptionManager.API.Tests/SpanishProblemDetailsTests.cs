// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SubscriptionManager.API.Infrastructure;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="SpanishProblemDetails.Customize"/> — no server, no HTTP.
/// </summary>
public class SpanishProblemDetailsTests
{
    [Theory]
    [InlineData(StatusCodes.Status400BadRequest, "Petición no válida.")]
    [InlineData(StatusCodes.Status404NotFound, "No encontrado.")]
    public void Customize_TranslatesTitle_ForKnownStatusCodes(int statusCode, string expectedTitle)
    {
        var context = new ProblemDetailsContext
        {
            HttpContext = new DefaultHttpContext(),
            ProblemDetails = new ProblemDetails { Status = statusCode }
        };

        SpanishProblemDetails.Customize(context);

        Assert.Equal(expectedTitle, context.ProblemDetails.Title);
    }

    [Fact]
    public void Customize_LeavesTitleUntouched_ForUnlistedStatusCodes()
    {
        var context = new ProblemDetailsContext
        {
            HttpContext = new DefaultHttpContext(),
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status500InternalServerError, Title = "Original" }
        };

        SpanishProblemDetails.Customize(context);

        Assert.Equal("Original", context.ProblemDetails.Title);
    }

    [Fact]
    public void Customize_ConvertsValidationErrorKeys_ToCamelCase()
    {
        var validationProblemDetails = new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            ["BillingCycle"] = ["El ciclo de facturación indicado no es válido."]
        })
        {
            Status = StatusCodes.Status400BadRequest
        };

        var context = new ProblemDetailsContext
        {
            HttpContext = new DefaultHttpContext(),
            ProblemDetails = validationProblemDetails
        };

        SpanishProblemDetails.Customize(context);

        Assert.True(validationProblemDetails.Errors.ContainsKey("billingCycle"));
        Assert.False(validationProblemDetails.Errors.ContainsKey("BillingCycle"));
    }
}
