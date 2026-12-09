using System.Text.Json;

namespace PrintX.Api.IntegrationTests;

/// <summary>
/// The OpenAPI document the build writes and the repo commits (docs/standards/api.md), from which the TypeScript client (#92) is
/// generated. A build that changes the API changes this file, so the change shows in the PR diff.
/// </summary>
public sealed class OpenApiDocumentTests
{
    [Fact]
    public void Committed_document_has_the_current_user_operation()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(DocumentPath()));

        var operation = document.RootElement.GetProperty("paths").GetProperty("/api/v1/me").GetProperty("get");

        Assert.Equal("GetCurrentUser", operation.GetProperty("operationId").GetString());
    }

    [Fact]
    public void Committed_document_declares_the_jwt_bearer_scheme()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(DocumentPath()));

        var scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");

        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", scheme.GetProperty("bearerFormat").GetString());
    }

    [Fact]
    public void Committed_document_requires_the_bearer_scheme_on_the_current_user_operation()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(DocumentPath()));

        var operation = document.RootElement.GetProperty("paths").GetProperty("/api/v1/me").GetProperty("get");

        var requirement = Assert.Single(operation.GetProperty("security").EnumerateArray());
        Assert.Equal(0, requirement.GetProperty("Bearer").GetArrayLength());
    }

    private static string DocumentPath()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Join(root.FullName, "PrintVerse.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return Path.Join(root.FullName, "src", "PrintX", "PrintX.Api", "openapi", "printx-api.json");
    }
}
