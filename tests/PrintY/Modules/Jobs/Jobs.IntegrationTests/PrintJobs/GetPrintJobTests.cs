using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Http;
using Jobs.Contracts;
using Jobs.Domain;

namespace Jobs.IntegrationTests.PrintJobs;

/// <summary><c>GET /api/v1/print-jobs/{printJobId}</c> on the real host and database.</summary>
public sealed class GetPrintJobTests(JobsApiFactory api)
{
    [Fact]
    public async Task Getting_an_added_print_job_at_its_location_returns_200_with_it()
    {
        var printerId = await CreatePrinterAsync();
        var key = $"jobs/models/{Guid.NewGuid():N}/model.stl";
        var saved = await api.Files.SaveAsync(key, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);
        Assert.True(saved.IsSuccess);
        using var added = await api.SendAsync(
            new(HttpMethod.Post, $"/api/v1/printers/{printerId}/print-jobs") { Content = JsonContent.Create(new { modelKey = key, comment = "Red" }) },
            api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var job = await added.Content.ReadFromJsonAsync<PrintJobBody>(TestContext.Current.CancellationToken);

        using var response = await api.SendAsync(new(HttpMethod.Get, added.Headers.Location), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var got = await response.Content.ReadFromJsonAsync<PrintJobBody>(TestContext.Current.CancellationToken);
        Assert.Equal(job, got);
        Assert.Equal((printerId, key, "Red", "Queued"), (got!.PrinterId, got.ModelKey, got.Comment, got.Status));
    }

    [Fact]
    public async Task Getting_an_unknown_print_job_returns_404_with_its_code()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/print-jobs/{PrintJobId.New().Value}"), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(JobsErrors.PrintJobNotFound.Code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    [Fact]
    public async Task Getting_a_print_job_without_a_token_returns_401()
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/print-jobs/{PrintJobId.New().Value}"), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Getting_a_print_job_without_the_PrintY_admin_role_returns_403(string role)
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/print-jobs/{PrintJobId.New().Value}"), api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>A new organization, site and printer, created through Fleet's API as a client would.</summary>
    private async Task<Guid> CreatePrinterAsync()
    {
        var organizationId = await PostAsync("/api/v1/organizations", new { name = $"Farm {Guid.NewGuid()}" });
        var siteId = await PostAsync($"/api/v1/organizations/{organizationId}/sites", new { name = "Hall A" });
        return await PostAsync(
            $"/api/v1/sites/{siteId}/printers",
            new { name = "Bay 1", manufacturer = "Prusa", model = "MK4S", serialNumber = $"SN{Guid.NewGuid():N}", nozzleSize = 0.4m });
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
