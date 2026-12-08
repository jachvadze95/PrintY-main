using System.Text.Json;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.UnitTests.Http;

public sealed class ErrorProblemDetailsExtensionsTests
{
    public static TheoryData<ErrorType, int> StatusCodesByType => new()
    {
        { ErrorType.Validation, 400 },
        { ErrorType.Unauthorized, 401 },
        { ErrorType.Forbidden, 403 },
        { ErrorType.NotFound, 404 },
        { ErrorType.Conflict, 409 },
        { ErrorType.Failure, 422 },
    };

    [Theory]
    [MemberData(nameof(StatusCodesByType))]
    public void Each_error_type_maps_to_its_status_code(ErrorType type, int expectedStatus) =>
        Assert.Equal(expectedStatus, type.ToStatusCode());

    [Fact]
    public void Unknown_error_type_throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ((ErrorType)99).ToStatusCode());

    [Fact]
    public void Problem_details_carry_status_title_type_detail_and_code()
    {
        var error = Error.NotFound("Printer.NotFound", "Printer 42 was not found.");

        var problem = error.ToProblemDetails();

        Assert.Equal(404, problem.Status);
        Assert.Equal("Not Found", problem.Title);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.5", problem.Type);
        Assert.Equal("Printer 42 was not found.", problem.Detail);
        Assert.Equal("Printer.NotFound", problem.Extensions["code"]);
    }

    [Fact]
    public void Validation_error_maps_to_validation_problem_details_with_field_errors()
    {
        var fields = new Dictionary<string, string[]> { ["name"] = ["Name is required."] };
        var error = Error.Validation("Printer.Invalid", "Printer is invalid.", fields);

        var problem = Assert.IsType<HttpValidationProblemDetails>(error.ToProblemDetails());

        Assert.Equal(400, problem.Status);
        Assert.Equal(["Name is required."], problem.Errors["name"]);
        Assert.Equal("Printer.Invalid", problem.Extensions["code"]);
    }

    [Fact]
    public void To_problem_returns_a_problem_result_with_the_status_code()
    {
        var result = Error.Conflict("Printer.Duplicate", "Serial already exists.").ToProblem();

        Assert.Equal(409, result.StatusCode);
        Assert.Equal("Printer.Duplicate", result.ProblemDetails.Extensions["code"]);
    }

    [Fact]
    public async Task To_problem_writes_code_and_errors_to_the_response_body()
    {
        var fields = new Dictionary<string, string[]> { ["name"] = ["Name is required."] };
        var result = Error.Validation("Printer.Invalid", "Printer is invalid.", fields).ToProblem();
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = body;

        await result.ExecuteAsync(context);

        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(400, context.Response.StatusCode);
        Assert.Equal("Printer.Invalid", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("Name is required.", json.RootElement.GetProperty("errors").GetProperty("name")[0].GetString());
    }
}
