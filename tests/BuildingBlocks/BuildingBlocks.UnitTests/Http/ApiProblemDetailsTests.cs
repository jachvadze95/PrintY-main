using System.Text.Json;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.UnitTests.Http;

/// <summary>The default <c>code</c> that <c>AddApiProblemDetails</c> gives error responses the framework writes.</summary>
public sealed class ApiProblemDetailsTests
{
    [Theory]
    [InlineData(400, "Request.Invalid")]
    [InlineData(401, "Request.Unauthenticated")]
    [InlineData(403, "Request.Forbidden")]
    [InlineData(404, "Request.NotFound")]
    [InlineData(405, "Request.MethodNotAllowed")]
    [InlineData(415, "Request.UnsupportedMediaType")]
    [InlineData(409, "Request.Failed")]
    [InlineData(429, "Request.Failed")]
    [InlineData(500, "Server.Error")]
    [InlineData(503, "Server.Error")]
    public void Problem_without_a_code_gets_the_code_of_its_status(int status, string expectedCode)
    {
        var problem = new ProblemDetails { Status = status };

        Customize(problem);

        Assert.Equal(expectedCode, problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension]);
    }

    [Fact]
    public void Problem_without_a_status_gets_the_code_of_the_response_status()
    {
        var problem = new ProblemDetails();

        Customize(problem, responseStatus: 404);

        Assert.Equal(HttpErrorCodes.NotFound, problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension]);
    }

    [Fact]
    public void Problem_with_a_code_keeps_it()
    {
        var problem = new ProblemDetails { Status = 404 };
        problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension] = "Printer.NotFound";

        Customize(problem);

        Assert.Equal("Printer.NotFound", problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension]);
    }

    [Fact]
    public void Callback_set_after_the_host_runs_and_the_default_code_is_kept()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddApiProblemDetails()
            .AddProblemDetails(o => o.CustomizeProblemDetails = c => c.ProblemDetails.Extensions["module"] = "later")
            .BuildServiceProvider();
        var problem = new ProblemDetails { Status = 404 };

        Customize(services, problem);

        Assert.Equal("later", problem.Extensions["module"]);
        Assert.Equal(HttpErrorCodes.NotFound, problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension]);
    }

    [Fact]
    public void Callback_set_before_the_host_still_runs()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails(o => o.CustomizeProblemDetails = c => c.ProblemDetails.Extensions["module"] = "earlier")
            .AddApiProblemDetails()
            .BuildServiceProvider();
        var problem = new ProblemDetails { Status = 404 };

        Customize(services, problem);

        Assert.Equal("earlier", problem.Extensions["module"]);
        Assert.Equal(HttpErrorCodes.NotFound, problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension]);
    }

    [Fact]
    public void Module_callback_that_sets_the_code_keeps_it()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddApiProblemDetails()
            .AddProblemDetails(o => o.CustomizeProblemDetails =
                c => c.ProblemDetails.Extensions[ErrorProblemDetailsExtensions.CodeExtension] = "Printer.Offline")
            .BuildServiceProvider();
        var problem = new ProblemDetails { Status = 404 };

        Customize(services, problem);

        Assert.Equal("Printer.Offline", problem.Extensions[ErrorProblemDetailsExtensions.CodeExtension]);
    }

    [Fact]
    public async Task Error_written_as_problem_keeps_its_own_code()
    {
        using var services = Services();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();

        await Error.NotFound("Printer.NotFound", "Printer 42 was not found.").ToProblem().ExecuteAsync(context);

        context.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Printer.NotFound", body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }

    private static void Customize(ProblemDetails problem, int responseStatus = 200)
    {
        using var services = Services();
        Customize(services, problem, responseStatus);
    }

    private static void Customize(ServiceProvider services, ProblemDetails problem, int responseStatus = 200)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.StatusCode = responseStatus;
        var options = services.GetRequiredService<IOptions<ProblemDetailsOptions>>().Value;

        options.CustomizeProblemDetails!(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
    }

    private static ServiceProvider Services() =>
        new ServiceCollection().AddLogging().AddApiProblemDetails().BuildServiceProvider();
}
