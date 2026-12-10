using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BuildingBlocks.UnitTests.Persistence;

public sealed class UniqueConstraintErrorsTests
{
    private const string Index = "IX_things_owner_id_name";
    private static readonly Error _nameTaken = Error.Conflict("Things.NameTaken", "The name is taken.");

    private readonly UniqueConstraintErrors _errors = new() { ByConstraint = { [Index] = _nameTaken } };

    [Fact]
    public void A_unique_violation_of_a_registered_index_inside_a_DbUpdateException_is_its_error()
    {
        var exception = new DbUpdateException("Saving failed.", Violation(PostgresErrorCodes.UniqueViolation, Index));

        Assert.Equal(new UniqueConstraintViolation(Index, _nameTaken), _errors.Find(exception));
    }

    [Fact]
    public void A_unique_violation_of_an_unregistered_index_has_no_error()
    {
        Assert.Null(_errors.Find(Violation(PostgresErrorCodes.UniqueViolation, "IX_other")));
    }

    [Fact]
    public void Another_violation_of_a_registered_name_has_no_error()
    {
        Assert.Null(_errors.Find(Violation(PostgresErrorCodes.ForeignKeyViolation, Index)));
    }

    [Fact]
    public void An_exception_without_a_database_error_has_no_error()
    {
        Assert.Null(_errors.Find(new InvalidOperationException("Something else.")));
    }

    private static PostgresException Violation(string sqlState, string constraint) =>
        new("violation", "ERROR", "ERROR", sqlState, constraintName: constraint);
}
