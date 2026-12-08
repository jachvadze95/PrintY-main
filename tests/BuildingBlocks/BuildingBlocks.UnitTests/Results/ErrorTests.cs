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

    [Fact]
    public void Errors_with_the_same_code_message_and_type_are_equal()
    {
        var first = Error.NotFound("Printer.NotFound", "Printer was not found.");
        var second = Error.NotFound("Printer.NotFound", "Printer was not found.");

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Errors_with_a_different_type_are_not_equal() =>
        Assert.NotEqual(Error.NotFound("Printer.X", "Message."), Error.Conflict("Printer.X", "Message."));

    [Fact]
    public void Validation_errors_with_the_same_field_errors_are_equal()
    {
        var first = Error.Validation("Printer.Invalid", "Invalid.", new Dictionary<string, string[]> { ["name"] = ["Required."] });
        var second = Error.Validation("Printer.Invalid", "Invalid.", new Dictionary<string, string[]> { ["name"] = ["Required."] });

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Validation_errors_with_the_same_field_errors_in_a_different_order_are_equal()
    {
        var first = Error.Validation(
            "Printer.Invalid",
            "Invalid.",
            new Dictionary<string, string[]> { ["name"] = ["Required."], ["serial"] = ["Too long."] });
        var second = Error.Validation(
            "Printer.Invalid",
            "Invalid.",
            new Dictionary<string, string[]> { ["serial"] = ["Too long."], ["name"] = ["Required."] });

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Validation_errors_with_different_field_messages_are_not_equal()
    {
        var first = Error.Validation("Printer.Invalid", "Invalid.", new Dictionary<string, string[]> { ["name"] = ["Required."] });
        var second = Error.Validation("Printer.Invalid", "Invalid.", new Dictionary<string, string[]> { ["name"] = ["Too long."] });

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Validation_errors_with_different_fields_are_not_equal()
    {
        var first = Error.Validation("Printer.Invalid", "Invalid.", new Dictionary<string, string[]> { ["name"] = ["Required."] });
        var second = Error.Validation("Printer.Invalid", "Invalid.", new Dictionary<string, string[]> { ["serial"] = ["Required."] });

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Non_validation_errors_share_one_empty_field_errors_instance() =>
        Assert.Same(Error.NotFound("A.B", "Message.").FieldErrors, Error.Conflict("C.D", "Message.").FieldErrors);

    [Fact]
    public void Changing_the_callers_dictionary_after_creation_does_not_change_the_error()
    {
        var fields = new Dictionary<string, string[]> { ["name"] = ["Required."] };
        var error = Error.Validation("Printer.Invalid", "Invalid.", fields);

        fields["serial"] = ["Required."];
        fields["name"][0] = "Changed.";

        Assert.Equal(["name"], error.FieldErrors.Keys);
        Assert.Equal(["Required."], error.FieldErrors["name"]);
    }
}
