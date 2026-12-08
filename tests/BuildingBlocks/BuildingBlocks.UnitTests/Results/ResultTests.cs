using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.UnitTests.Results;

public sealed class ResultTests
{
    private static readonly Error _someError = Error.NotFound("Printer.NotFound", "Printer was not found.");

    [Fact]
    public void Success_is_success_and_not_failure()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
    }

    [Fact]
    public void Failure_exposes_the_error()
    {
        var result = Result.Failure(_someError);

        Assert.True(result.IsFailure);
        Assert.Same(_someError, result.Error);
    }

    [Fact]
    public void Reading_error_of_a_success_throws() =>
        Assert.Throws<InvalidOperationException>(() => Result.Success().Error);

    [Fact]
    public void Failure_with_null_error_throws() =>
        Assert.Throws<ArgumentNullException>(() => Result.Failure(null!));

    [Fact]
    public void Error_converts_implicitly_to_a_failed_result()
    {
        Result result = _someError;

        Assert.Same(_someError, result.Error);
    }

    [Fact]
    public void Generic_success_exposes_the_value()
    {
        var result = Result.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Generic_failure_exposes_the_error()
    {
        var result = Result.Failure<int>(_someError);

        Assert.True(result.IsFailure);
        Assert.Same(_someError, result.Error);
    }

    [Fact]
    public void Reading_value_of_a_failure_throws() =>
        Assert.Throws<InvalidOperationException>(() => Result.Failure<int>(_someError).Value);

    [Fact]
    public void Value_converts_implicitly_to_a_successful_result()
    {
        Result<string> result = "ok";

        Assert.Equal("ok", result.Value);
    }

    [Fact]
    public void Error_converts_implicitly_to_a_failed_generic_result()
    {
        Result<string> result = _someError;

        Assert.Same(_someError, result.Error);
    }

    [Fact]
    public void Match_on_success_calls_the_success_branch()
    {
        var outcome = Result.Success(2).Match(v => v * 10, _ => -1);

        Assert.Equal(20, outcome);
    }

    [Fact]
    public void Match_on_failure_calls_the_failure_branch()
    {
        var outcome = Result.Failure<int>(_someError).Match(_ => "value", e => e.Code);

        Assert.Equal("Printer.NotFound", outcome);
    }

    [Fact]
    public void Non_generic_match_on_success_calls_the_success_branch()
    {
        var outcome = Result.Success().Match(() => "ok", e => e.Code);

        Assert.Equal("ok", outcome);
    }

    [Fact]
    public void Non_generic_match_on_failure_calls_the_failure_branch()
    {
        var outcome = Result.Failure(_someError).Match(() => "ok", e => e.Code);

        Assert.Equal("Printer.NotFound", outcome);
    }
}
