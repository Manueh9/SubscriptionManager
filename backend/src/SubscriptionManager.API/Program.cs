// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Imports;
using SubscriptionManager.API.Infrastructure;
using SubscriptionManager.API.Infrastructure.Persistence;

// Vite's dev server origin (spec 14's "no outbound network requests" is about the app's own
// calls out, not about the browser's same-origin policy — the frontend still needs CORS to
// reach the API from a different port during development).
const string FrontendDevCorsPolicy = "FrontendDev";
const string FrontendDevOrigin = "http://localhost:5173";

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10 MB upload limit.
});

// Add services to the container.
// Enums as their C# member name (spec 7.1: "status": "Active", not "status": 0) — no naming
// policy, so the value itself stays PascalCase while property names stay camelCase (the
// default already does that for property names). AllowIntegerValues stays true (the
// default), so an undefined numeric value like `"kind": 999` is still accepted here and only
// rejected afterward by [EnumDataType] — same 400 flow as before this converter existed.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.AddCors(options => options.AddPolicy(FrontendDevCorsPolicy, policy =>
    policy.WithOrigins(FrontendDevOrigin).AllowAnyMethod().AllowAnyHeader()));

builder.Services.AddExceptionHandler<ArgumentExceptionHandler>();
builder.Services.AddExceptionHandler<DbUpdateExceptionHandler>();

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = SpanishProblemDetails.Customize);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CatalogService>(); // loads catalog.es.json once (spec 10.1), kept in memory for the app's lifetime

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ImportSessionStore>(); // spec 9.9 — import sessions, 30-minute sliding expiration, never the database

var connectionString = DatabaseConnectionStringProvider.Resolve(
    builder.Configuration.GetConnectionString("DefaultConnection"));

builder.Services.AddDbContext<SubscriptionManagerDbContext>(options =>
    options.UseSqlite(connectionString));

var app = builder.Build();

// This API has no authentication, so it must never be reachable from the network —
// fail fast at startup instead of silently listening somewhere it shouldn't.
StartupSecurity.EnsureLoopbackOnly(app.Urls);

app.UseHostFiltering();
app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseCors(FrontendDevCorsPolicy);
}

app.UseHttpsRedirection();

app.MapControllers();

// The Testing environment swaps in its own in-memory database, created directly via
// EnsureCreated() — applying migrations here as well would race against that setup.
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<SubscriptionManagerDbContext>();
    var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
    DatabaseMigrationService.ApplyPendingMigrations(dbContext, connectionString, timeProvider);
}

app.Run();