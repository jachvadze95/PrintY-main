using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Infrastructure.Http;
using Catalog.Contracts;
using Catalog.Domain;

namespace Catalog.IntegrationTests.Models;

/// <summary><c>POST /api/v1/models/{id}/file</c> on the real host and database, with an in-memory file storage.</summary>
public sealed class ModelFileEndpointTests(CatalogApiFactory api)
{
    [Fact]
    public async Task A_valid_stl_is_attached_and_shown_without_its_storage_key()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);
        var bytes = BinaryStl();

        using var response = await Upload(model, owner, "dragon.STL", bytes);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal((true, "stl", bytes.Length, true), ReadFile(body));
        Assert.DoesNotContain("catalog/models", body, StringComparison.Ordinal);
        Assert.Single(await Keys(model));

        using var got = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/models/{model}"), owner);
        Assert.Equal((true, "stl", bytes.Length, true), ReadFile(await got.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));

        using var list = await api.SendAsync(new(HttpMethod.Get, "/api/v1/models"), owner);
        using var page = JsonDocument.Parse(await list.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("stl", page.RootElement.GetProperty("items")[0].GetProperty("file").GetProperty("format").GetString());
    }

    [Fact]
    public async Task A_valid_3mf_and_a_valid_obj_are_attached_and_not_printable()
    {
        var owner = api.Token(Guid.NewGuid());
        var threeMf = await CreateModel(owner);
        var obj = await CreateModel(owner);

        using var first = await Upload(threeMf, owner, "scene.3mf", ThreeMf());
        using var second = await Upload(obj, owner, "scene.obj", Encoding.ASCII.GetBytes("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n"));

        Assert.Equal((true, "3mf", false), ReadFileKind(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
        Assert.Equal((true, "obj", false), ReadFileKind(await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_wrong_extension_returns_422_and_stores_nothing()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);

        using var response = await Upload(model, owner, "virus.exe", BinaryStl());

        await AssertProblem(response, HttpStatusCode.UnprocessableEntity, CatalogErrors.ModelFileFormatUnsupported.Code);
        Assert.Empty(await Keys(model));
    }

    [Fact]
    public async Task Content_that_is_not_the_extensions_format_returns_422_and_stores_nothing()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);

        using var response = await Upload(model, owner, "model.stl", [.. "MZ"u8, .. new byte[200]]);

        await AssertProblem(response, HttpStatusCode.UnprocessableEntity, CatalogErrors.ModelFileContentMismatch(Catalog.Domain.Models.ModelFileFormat.Stl).Code);
        Assert.Empty(await Keys(model));
    }

    [Fact]
    public async Task A_file_over_the_limit_returns_413_and_stores_nothing()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);

        using var response = await Upload(model, owner, "big.stl", BinaryStl(triangles: (int)(CatalogApiFactory.MaxFileBytes / 50) + 10));

        await AssertProblem(response, HttpStatusCode.RequestEntityTooLarge, CatalogErrors.ModelFileTooLarge.Code);
        Assert.Empty(await Keys(model));
    }

    [Fact]
    public async Task A_second_upload_returns_409_and_keeps_the_first_file()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);
        using var first = await Upload(model, owner, "a.stl", BinaryStl());

        using var second = await Upload(model, owner, "b.stl", BinaryStl(triangles: 5));

        await AssertProblem(second, HttpStatusCode.Conflict, CatalogErrors.ModelFileAlreadyExists.Code);
        Assert.Single(await Keys(model));
    }

    [Fact]
    public async Task The_model_of_another_user_and_an_unknown_model_return_404_and_store_nothing()
    {
        var model = await CreateModel(api.Token(Guid.NewGuid()));
        var stranger = api.Token(Guid.NewGuid());

        using var other = await Upload(model, stranger, "a.stl", BinaryStl());
        using var unknown = await Upload(ModelId.New().Value, stranger, "a.stl", BinaryStl());
        using var notMultipartOnOther = await api.SendAsync(
            new(HttpMethod.Post, $"/api/v1/models/{model}/file") { Content = JsonContent.Create(new { }) }, stranger);

        await AssertProblem(other, HttpStatusCode.NotFound, CatalogErrors.ModelNotFound.Code);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        // The framework rejects a non-multipart body by content type, before routing to the handler, for every model alike.
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, notMultipartOnOther.StatusCode);
        Assert.Empty(await Keys(model));
    }

    [Fact]
    public async Task A_body_that_is_not_multipart_returns_415()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);

        using var response = await api.SendAsync(new(HttpMethod.Post, $"/api/v1/models/{model}/file") { Content = JsonContent.Create(new { }) }, owner);

        await AssertProblem(response, HttpStatusCode.UnsupportedMediaType, "Request.UnsupportedMediaType");
    }

    [Fact]
    public async Task A_multipart_body_without_a_file_part_returns_400()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);
        using var form = new MultipartFormDataContent { { new StringContent("hello"), "note" } };

        using var response = await api.SendAsync(new(HttpMethod.Post, $"/api/v1/models/{model}/file") { Content = form }, owner);

        await AssertProblem(response, HttpStatusCode.BadRequest, CatalogErrors.ModelFileMissing.Code);
    }

    [Fact]
    public async Task An_upload_without_a_token_returns_401()
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(BinaryStl()), "file", "a.stl" } };

        using var response = await api.SendAsync(new(HttpMethod.Post, $"/api/v1/models/{ModelId.New().Value}/file") { Content = form }, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_model_without_a_file_shows_no_file()
    {
        var owner = api.Token(Guid.NewGuid());
        var model = await CreateModel(owner);

        using var got = await api.SendAsync(new(HttpMethod.Get, $"/api/v1/models/{model}"), owner);

        Assert.False(ReadFile(await got.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Present);
    }

    private async Task<Guid> CreateModel(string token)
    {
        using var created = await api.SendAsync(new(HttpMethod.Post, "/api/v1/models") { Content = JsonContent.Create(new { name = "Dragon" }) }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> Upload(Guid model, string token, string fileName, byte[] bytes)
    {
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var form = new MultipartFormDataContent { { part, "file", fileName } };
        return api.SendAsync(new(HttpMethod.Post, $"/api/v1/models/{model}/file") { Content = form }, token);
    }

    private async Task<IReadOnlyList<string>> Keys(Guid model) =>
        (await api.Files.ListAsync($"catalog/models/{model:N}/", TestContext.Current.CancellationToken)).Value;

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    private static (bool Present, string? Format, long Size, bool Printable) ReadFile(string json)
    {
        using var body = JsonDocument.Parse(json);
        if (!body.RootElement.TryGetProperty("file", out var file) || file.ValueKind == JsonValueKind.Null)
        {
            return (false, null, 0, false);
        }

        return (true, file.GetProperty("format").GetString(), file.GetProperty("sizeBytes").GetInt64(), file.GetProperty("isPrintable").GetBoolean());
    }

    private static (bool Present, string? Format, bool Printable) ReadFileKind(string json)
    {
        var (present, format, _, printable) = ReadFile(json);
        return (present, format, printable);
    }

    private static byte[] BinaryStl(int triangles = 2)
    {
        var bytes = new byte[84 + (triangles * 50)];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), (uint)triangles);
        return bytes;
    }

    private static byte[] ThreeMf()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(zip.CreateEntry("3D/3dmodel.model").Open());
            writer.Write("<model/>");
        }

        return stream.ToArray();
    }
}
