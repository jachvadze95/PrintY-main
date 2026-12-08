using System.Reflection;
using BuildingBlocks.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BuildingBlocks.Infrastructure.Persistence;

public static class StronglyTypedIdConventions
{
    /// <summary>
    /// Maps every <see cref="IStronglyTypedId{TSelf}"/> declared in <paramref name="assemblies"/> to a PostgreSQL
    /// <c>uuid</c> column through <see cref="StronglyTypedIdValueConverter{TId}"/>, for keys, foreign keys and plain
    /// properties, nullable or not. Call it once in the module DbContext:
    /// <code>
    /// protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =&gt;
    ///     configurationBuilder.MapStronglyTypedIds(typeof(Printer).Assembly);
    /// </code>
    /// </summary>
    /// <remarks>
    /// Pass the module's Domain assembly, plus any <c>*.Contracts</c> assembly whose IDs the module stores. An ID type
    /// from an assembly not passed here is not mapped, and EF Core fails when it builds the model. Passing no assembly
    /// throws <see cref="ArgumentException"/>. LINQ comparisons on the ID (<c>p.Id == id</c>) translate to SQL on the <c>uuid</c> column.
    /// </remarks>
    public static ModelConfigurationBuilder MapStronglyTypedIds(
        this ModelConfigurationBuilder configurationBuilder,
        params IEnumerable<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        ArgumentNullException.ThrowIfNull(assemblies);

        var assemblyList = assemblies.ToList();
        if (assemblyList.Count == 0)
        {
            throw new ArgumentException(
                "Pass at least one assembly: the module's Domain assembly and any *.Contracts assembly whose IDs it stores.",
                nameof(assemblies));
        }

        var idTypes = assemblyList
            .SelectMany(a => a.GetTypes())
            .Where(StronglyTypedId.IsIdType)
            .Distinct();

        foreach (var idType in idTypes)
        {
            configurationBuilder
                .Properties(idType)
                .HaveConversion(typeof(StronglyTypedIdValueConverter<>).MakeGenericType(idType));
        }

        return configurationBuilder;
    }
}

/// <summary>Stores a strongly typed ID as its <see cref="Guid"/> (a PostgreSQL <c>uuid</c>).</summary>
public sealed class StronglyTypedIdValueConverter<TId>() : ValueConverter<TId, Guid>(id => id.Value, value => FromGuid(value))
    where TId : struct, IStronglyTypedId<TId>
{
    // Expression trees cannot call a static abstract member (TId.From) directly.
    private static TId FromGuid(Guid value) => TId.From(value);
}
