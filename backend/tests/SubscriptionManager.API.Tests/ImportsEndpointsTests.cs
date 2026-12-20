// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>HTTP-level tests of <c>POST /api/imports</c> and <c>POST /api/imports/{id}/files</c> (spec 7.4, mini-fase G2).</summary>
public class ImportsEndpointsTests : IClassFixture<WebApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private const string SampleCsv = "Fecha;Concepto;Importe\n01/02/2026;SUPERMERCADO;-45,20\n03/02/2026;NOMINA;1500,00\n05/02/2026;LUZ;-60,00\n";

    private readonly HttpClient _client;

    public ImportsEndpointsTests(WebApiFactory factory) => _client = factory.CreateClient();

    private static MultipartFormDataContent BuildUpload(string csvContent, string fileName = "movimientos.csv")
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csvContent));
        form.Add(fileContent, "file", fileName);

        return form;
    }

    [Fact]
    public async Task Create_Returns200_WithTheSessionAndItsAnalyzedFile()
    {
        var response = await _client.PostAsync("/api/imports", BuildUpload(SampleCsv));
        var body = await response.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body.ImportId));

        var file = Assert.Single(body.Files);
        Assert.Equal("movimientos.csv", file.FileName);
        Assert.Equal(["Fecha", "Concepto", "Importe"], file.Columns);
        Assert.Equal(0, file.Mapping.DateColumn);
        Assert.Equal(1, file.Mapping.ConceptColumn);
        Assert.Equal(2, file.Mapping.AmountColumn);
        Assert.Equal(ImportConfidence.High, file.MappingConfidence);
        Assert.False(file.NeedsConfirmation);
        Assert.False(file.UsedSavedProfile);
        Assert.Equal(3, file.SampleRows.Count);
        Assert.Equal(0, file.SkippedRows);
        Assert.Equal(new DateOnly(2026, 2, 1), file.DateFrom);
        Assert.Equal(new DateOnly(2026, 2, 5), file.DateTo);
    }

    [Fact]
    public async Task Create_GeneratesADifferentImportId_EachTime()
    {
        var first = await _client.PostAsync("/api/imports", BuildUpload(SampleCsv));
        var second = await _client.PostAsync("/api/imports", BuildUpload(SampleCsv));

        var firstBody = await first.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);
        var secondBody = await second.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        Assert.NotEqual(firstBody!.ImportId, secondBody!.ImportId);
    }

    [Fact]
    public async Task AddFile_AddsASecondFile_ToTheSameSession()
    {
        const string secondCsv = "Fecha;Concepto;Importe\n01/03/2026;ALQUILER;-650,00\n02/03/2026;NOMINA;1500,00\n";

        var created = await _client.PostAsync("/api/imports", BuildUpload(SampleCsv, "banco-a.csv"));
        var session = await created.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        var response = await _client.PostAsync($"/api/imports/{session!.ImportId}/files", BuildUpload(secondCsv, "banco-b.csv"));
        var body = await response.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, body!.Files.Count);
        Assert.Contains(body.Files, f => f.FileName == "banco-a.csv");
        Assert.Contains(body.Files, f => f.FileName == "banco-b.csv");
    }

    [Fact]
    public async Task AddFile_Returns404_WithTheExpiredSessionMessage_WhenTheSessionDoesNotExist()
    {
        var response = await _client.PostAsync("/api/imports/does-not-exist/files", BuildUpload(SampleCsv));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("La importación ha caducado. Vuelve a subir el fichero.", problem.GetProperty("detail").GetString());
    }
}
