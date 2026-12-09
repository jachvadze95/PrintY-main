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
