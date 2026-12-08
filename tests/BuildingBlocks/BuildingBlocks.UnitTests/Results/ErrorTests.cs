using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.UnitTests.Results;

public sealed class ErrorTests
{
    public static TheoryData<Func<string, string, Error>, ErrorType> Factories => new()
    {
        { Error.Failure, ErrorType.Failure },
        { (c, m) => Error.Validation(c, m), ErrorType.Validation },
        { Error.NotFound, ErrorType.NotFound },
        { Error.Conflict, ErrorType.Conflict },
        { Error.Forbidden, ErrorType.Forbidden },
        { Error.Unauthorized, ErrorType.Unauthorized },
    };

    [Theory]
    [MemberData(nameof(Factories))]
    public void Factory_sets_code_message_and_type(Func<string, string, Error> create, ErrorType expectedType)
    {
        var error = create("Printer.Busy", "Printer is busy.");

        Assert.Equal("Printer.Busy", error.Code);
        Assert.Equal("Printer is busy.", error.Message);
        Assert.Equal(expectedType, error.Type);
    }

    [Fact]
    public void Validation_keeps_field_errors()
    {
        var fields = new Dictionary<string, string[]> { ["name"] = ["Name is required."] };

        var error = Error.Validation("Printer.Invalid", "Printer is invalid.", fields);

        Assert.Equal(["Name is required."], error.FieldErrors["name"]);
    }

    [Fact]
    public void Non_validation_error_has_no_field_errors() =>
        Assert.Empty(Error.Conflict("Printer.Duplicate", "Serial already exists.").FieldErrors);

    [Fact]
    public void Blank_code_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Error.Failure(" ", "Message."));

    [Fact]
    public void Blank_message_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Error.Failure("Code", ""));
}
