// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// HTTP-level tests of <c>POST /api/imports</c>, <c>POST /api/imports/{id}/files</c> (spec
/// 7.4, mini-fase G2) and <c>PUT /api/imports/{id}/files/{fileId}/mapping</c> (mini-fase G3).
/// </summary>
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

    private static MultipartFormDataContent BuildUpload(byte[] bytes, string fileName)
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", fileName);

        return form;
    }

    private static byte[] BuildTwoSheetWorkbook()
    {
        using var workbook = new XLWorkbook();

        var resumen = workbook.Worksheets.Add("Resumen");
        resumen.Cell(1, 1).Value = "Titular";
        resumen.Cell(2, 1).Value = "Juan Perez";

        var movimientos = workbook.Worksheets.Add("Movimientos");
        movimientos.Cell(1, 1).Value = "Fecha";
        movimientos.Cell(1, 2).Value = "Concepto";
        movimientos.Cell(1, 3).Value = "Importe";
        movimientos.Cell(2, 1).Value = new DateTime(2026, 2, 1);
        movimientos.Cell(2, 2).Value = "SUPERMERCADO";
        movimientos.Cell(2, 3).Value = -45.20;
        movimientos.Cell(3, 1).Value = new DateTime(2026, 2, 3);
        movimientos.Cell(3, 2).Value = "NOMINA";
        movimientos.Cell(3, 3).Value = 1500.00;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        return stream.ToArray();
    }

    private async Task<(string ImportId, string FileId)> UploadSampleCsv()
    {
        var response = await _client.PostAsync("/api/imports", BuildUpload(SampleCsv));
        var body = await response.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        return (body!.ImportId, body.Files[0].FileId);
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

    [Fact]
    public async Task UpdateMapping_CorrectsTheColumnsAndReanalyzes()
    {
        var (importId, fileId) = await UploadSampleCsv();
        var request = new UpdateImportMappingRequest(null, new ImportColumnMappingRequest(0, 2, 1, null, null, null)); // swap concepto/importe on purpose

        var response = await _client.PutAsJsonAsync($"/api/imports/{importId}/files/{fileId}/mapping", request, JsonOptions);
        var file = await response.Content.ReadFromJsonAsync<ImportedFileResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, file!.Mapping.AmountColumn);
        Assert.Equal(2, file.Mapping.ConceptColumn);
        Assert.Equal(ImportConfidence.High, file.MappingConfidence);
        Assert.False(file.NeedsConfirmation);
    }

    [Fact]
    public async Task UpdateMapping_SwitchesTheSheet_AndReanalyzesFromIt()
    {
        var upload = await _client.PostAsync("/api/imports", BuildUpload(BuildTwoSheetWorkbook(), "extracto.xlsx"));
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);
        var file = session!.Files[0];

        // The auto-selected sheet should already be "Movimientos" (more rows, detectable header) — switch it back to "Resumen" to prove the override takes effect.
        var request = new UpdateImportMappingRequest("Resumen", null);
        var response = await _client.PutAsJsonAsync($"/api/imports/{session.ImportId}/files/{file.FileId}/mapping", request, JsonOptions);
        var updated = await response.Content.ReadFromJsonAsync<ImportedFileResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Resumen", updated!.SheetName);
        Assert.Empty(updated.SampleRows);
    }

    [Fact]
    public async Task UpdateMapping_KeepsTheCurrentSheet_WhenOnlyCorrectingTheMapping()
    {
        var upload = await _client.PostAsync("/api/imports", BuildUpload(BuildTwoSheetWorkbook(), "extracto.xlsx"));
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);
        var file = session!.Files[0];
        Assert.Equal("Movimientos", file.SheetName);

        var request = new UpdateImportMappingRequest(null, new ImportColumnMappingRequest(0, 1, 2, null, null, null));
        var response = await _client.PutAsJsonAsync($"/api/imports/{session.ImportId}/files/{file.FileId}/mapping", request, JsonOptions);
        var updated = await response.Content.ReadFromJsonAsync<ImportedFileResponse>(JsonOptions);

        Assert.Equal("Movimientos", updated!.SheetName);
    }

    [Fact]
    public async Task UpdateMapping_Returns404_WithTheExpiredSessionMessage_WhenTheSessionDoesNotExist()
    {
        var request = new UpdateImportMappingRequest(null, new ImportColumnMappingRequest(0, 1, 2, null, null, null));

        var response = await _client.PutAsJsonAsync("/api/imports/does-not-exist/files/f1/mapping", request, JsonOptions);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("La importación ha caducado. Vuelve a subir el fichero.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UpdateMapping_Returns404_WithNoCustomMessage_WhenTheFileIdDoesNotExistInTheSession()
    {
        var (importId, _) = await UploadSampleCsv();
        var request = new UpdateImportMappingRequest(null, new ImportColumnMappingRequest(0, 1, 2, null, null, null));

        var response = await _client.PutAsJsonAsync($"/api/imports/{importId}/files/does-not-exist/mapping", request, JsonOptions);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("La importación ha caducado. Vuelve a subir el fichero.", problem.TryGetProperty("detail", out var detail) ? detail.GetString() : null);
    }

    [Fact]
    public async Task GetDetections_Returns200_WithDetectionsDiscardedAndAnnualSuggestions()
    {
        const string csv =
            "Fecha;Concepto;Importe\n" +
            "05/10/2025;NETFLIX.COM;-12,99\n" +
            "05/11/2025;NETFLIX.COM;-12,99\n" +
            "05/12/2025;NETFLIX.COM;-12,99\n" +
            "05/01/2026;NETFLIX.COM;-12,99\n" +
            "02/09/2025;BAR LA ESQUINA;-8,00\n" +
            "19/10/2025;BAR LA ESQUINA;-35,00\n" +
            "03/12/2025;BAR LA ESQUINA;-3,00\n" +
            "28/01/2026;BAR LA ESQUINA;-60,00\n";

        var upload = await _client.PostAsync("/api/imports", BuildUpload(csv));
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        var response = await _client.GetAsync($"/api/imports/{session!.ImportId}/detections");
        var body = await response.Content.ReadFromJsonAsync<ImportDetectionsResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);

        var netflix = Assert.Single(body.Detections);
        Assert.Equal("netflix", netflix.CatalogId);
        Assert.Equal(RecurrenceConfidence.High, netflix.Confidence);
        Assert.Equal(4, netflix.Movements.Count);

        var bar = Assert.Single(body.Discarded);
        Assert.Null(bar.CatalogId);

        Assert.True(body.AnnualSuggestions.CoveredMonths < 13);
        Assert.Contains(body.AnnualSuggestions.Items, item => item.Id == "ibi");
    }

    [Fact]
    public async Task GetDetections_Returns404_WithTheExpiredSessionMessage_WhenTheSessionDoesNotExist()
    {
        var response = await _client.GetAsync("/api/imports/does-not-exist/detections");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("La importación ha caducado. Vuelve a subir el fichero.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Delete_Returns204_AndMakesTheSessionUnreachable()
    {
        var (importId, _) = await UploadSampleCsv();

        var deleteResponse = await _client.DeleteAsync($"/api/imports/{importId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var afterDelete = await _client.GetAsync($"/api/imports/{importId}/detections");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Delete_Returns404_WithTheExpiredSessionMessage_WhenTheSessionDoesNotExist()
    {
        var response = await _client.DeleteAsync("/api/imports/does-not-exist");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("La importación ha caducado. Vuelve a subir el fichero.", problem.GetProperty("detail").GetString());
    }
}
