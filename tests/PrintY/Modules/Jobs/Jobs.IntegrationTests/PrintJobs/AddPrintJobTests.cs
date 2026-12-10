using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Contracts;
using Jobs.Contracts;
using Jobs.Domain;
using Jobs.Domain.PrintJobs;
using Microsoft.EntityFrameworkCore;

namespace Jobs.IntegrationTests.PrintJobs;

/// <summary><c>POST /api/v1/printers/{printerId}/print-jobs</c> on the real host and database.</summary>
public sealed class AddPrintJobTests(JobsApiFactory api)
{
    [Fact]
    public async Task Adding_a_print_job_returns_201_with_its_location_and_the_printers_organization()
    {
        var (organizationId, printerId) = await CreatePrinterAsync();
        var key = await StoreModelAsync();

        using var response = await AddPrintJobAsync(printerId, new { modelKey = key, comment = " Use the red filament " }, api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var job = (await response.Content.ReadFromJsonAsync<PrintJobBody>(TestContext.Current.CancellationToken))!;
        Assert.Equal($"/api/v1/print-jobs/{job.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(new PrintJobBody(job.Id, organizationId, printerId, key, "Use the red filament", "Queued", JobsApiFactory.Start), job);
        var stored = await api.QueryAsync(db => db.PrintJobs.AsNoTracking().SingleAsync(j => j.Id == PrintJobId.From(job.Id), TestContext.Current.CancellationToken));
        Assert.Equal(
            (FleetOrganizationId.From(organizationId), FleetPrinterId.From(printerId), key, "Use the red filament", PrintJobStatus.Queued, JobsApiFactory.Start),
            (stored.OrganizationId, stored.PrinterId, stored.ModelKey, stored.Comment, stored.Status, stored.CreatedAt));
    }

    [Fact]
    public async Task A_job_without_a_comment_has_a_null_comment()
    {
        var (_, printerId) = await CreatePrinterAsync();
        var key = await StoreModelAsync();

        using var response = await AddPrintJobAsync(printerId, new { modelKey = key }, api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var job = (await response.Content.ReadFromJsonAsync<PrintJobBody>(TestContext.Current.CancellationToken))!;
        Assert.Null(job.Comment);
    }

    [Fact]
    public async Task Adding_a_print_job_with_a_key_outside_the_models_prefix_returns_400_naming_the_field()
    {
        var (_, printerId) = await CreatePrinterAsync();
        var key = $"slicer/work/{Guid.NewGuid():N}/model.stl";
        await api.Files.SaveAsync(key, new MemoryStream([1]), TestContext.Current.CancellationToken);

        using var response = await AddPrintJobAsync(printerId, new { modelKey = key }, api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("ModelKey", out _));
    }

    [Fact]
    public async Task Adding_a_print_job_for_an_unknown_printer_returns_404()
    {
        var key = await StoreModelAsync();

        using var response = await AddPrintJobAsync(PrinterId.New().Value, new { modelKey = key }, api.Token(RealmRoles.PrintYAdmin));

        await AssertProblemAsync(response, HttpStatusCode.NotFound, JobsErrors.PrinterNotFound.Code);
    }

    [Fact]
    public async Task Adding_a_print_job_whose_model_file_is_not_stored_returns_422()
    {
        var (_, printerId) = await CreatePrinterAsync();

        using var response = await AddPrintJobAsync(printerId, new { modelKey = $"jobs/models/{Guid.NewGuid():N}/model.stl" }, api.Token(RealmRoles.PrintYAdmin));

        await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, JobsErrors.PrintJobModelFileNotFound.Code);
    }

    [Fact]
    public async Task A_comment_over_the_maximum_length_returns_400()
    {
        var (_, printerId) = await CreatePrinterAsync();
        var key = await StoreModelAsync();

        using var response = await AddPrintJobAsync(printerId, new { modelKey = key, comment = new string('a', PrintJob.CommentMaxLength + 1) }, api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Adding_a_print_job_without_a_token_returns_401()
    {
        using var response = await AddPrintJobAsync(PrinterId.New().Value, new { modelKey = "jobs/models/a/model.stl" }, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Adding_a_print_job_without_the_PrintY_admin_role_returns_403(string role)
    {
        using var response = await AddPrintJobAsync(PrinterId.New().Value, new { modelKey = "jobs/models/a/model.stl" }, api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    private Task<HttpResponseMessage> AddPrintJobAsync(Guid printerId, object body, string? token) =>
        api.SendAsync(new(HttpMethod.Post, $"/api/v1/printers/{printerId}/print-jobs") { Content = JsonContent.Create(body) }, token);

    /// <summary>Seeds a model file in the host's storage, under the key layout order intake will write.</summary>
    private async Task<string> StoreModelAsync()
    {
        var key = $"jobs/models/{Guid.NewGuid():N}/model.stl";
        var saved = await api.Files.SaveAsync(key, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);
        Assert.True(saved.IsSuccess);
        return key;
    }

    /// <summary>A new organization, site and printer, created through Fleet's API as a client would.</summary>
    private async Task<(Guid OrganizationId, Guid PrinterId)> CreatePrinterAsync()
    {
        var organizationId = await PostAsync("/api/v1/organizations", new { name = $"Farm {Guid.NewGuid()}" });
        var siteId = await PostAsync($"/api/v1/organizations/{organizationId}/sites", new { name = "Hall A" });
        var printerId = await PostAsync(
            $"/api/v1/sites/{siteId}/printers",
            new { name = "Bay 1", manufacturer = "Prusa", model = "MK4S", serialNumber = $"SN{Guid.NewGuid():N}", nozzleSize = 0.4m });
        return (organizationId, printerId);
    }

    private async Task<Guid> PostAsync(string path, object body)
    {
        using var response = await api.SendAsync(new(HttpMethod.Post, path) { Content = JsonContent.Create(body) }, api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IdBody>(TestContext.Current.CancellationToken))!.Id;
    }

    private sealed record IdBody(Guid Id);

    private sealed record PrintJobBody(Guid Id, Guid OrganizationId, Guid? PrinterId, string ModelKey, string? Comment, string Status, DateTimeOffset CreatedAt);
}
