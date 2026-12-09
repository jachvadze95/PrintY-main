using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// The domain error of each named unique index or constraint, so a race past a module's own uniqueness check is
/// answered with that error (for example a 409) instead of a 500. The module host kit's exception handler reads it.
/// </summary>
public sealed class UniqueConstraintErrors
{
    /// <summary>Errors by PostgreSQL constraint or unique index name (ordinal).</summary>
    public Dictionary<string, Error> ByConstraint { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The registered violation of a PostgreSQL unique constraint in <paramref name="exception"/> or its inner
    /// exceptions (EF Core wraps it in a <c>DbUpdateException</c>), or <see langword="null"/>.
    /// </summary>
    public UniqueConstraintViolation? Find(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: { } name }
                && ByConstraint.TryGetValue(name, out var error))
            {
                return new UniqueConstraintViolation(name, error);
            }
        }

        return null;
    }
}

/// <summary>A unique violation of a registered constraint, and the domain error that answers it.</summary>
public sealed record UniqueConstraintViolation(string ConstraintName, Error Error);

public static class UniqueConstraintErrorsExtensions
{
    /// <summary>
    /// Answers a unique violation of <paramref name="constraintName"/> with <paramref name="error"/>. Register it in
    /// <c>Add&lt;Module&gt;Infrastructure</c>, with the index name set by <c>HasDatabaseName</c> in the entity configuration.
    /// </summary>
    public static IServiceCollection AddUniqueConstraintError(this IServiceCollection services, string constraintName, Error error)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(constraintName);
        ArgumentNullException.ThrowIfNull(error);

        services.Configure<UniqueConstraintErrors>(errors => errors.ByConstraint[constraintName] = error);
        return services;
    }
}
