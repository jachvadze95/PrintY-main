using BuildingBlocks.Domain.Results;
using Fleet.Contracts;
using Materials.Application.Filaments;
using Materials.Domain;
using Materials.Domain.Filaments;
using Wolverine;

namespace Materials.Application.Features.Filaments.AddFilament;

public static class AddFilamentHandler
{
    /// <summary>
    /// The organization is checked through Fleet's <see cref="FindOrganization"/> query, never Fleet's tables. Fleet's
    /// not-found becomes <see cref="MaterialsErrors.OrganizationNotFound"/>; any other failure passes through.
    /// </summary>
    public static async Task<Result<FilamentResponse>> HandleAsync(
        AddFilamentCommand command,
        IMessageBus bus,
        IFilamentRepository filaments,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(filaments);

        var found = await bus.InvokeAsync<Result<OrganizationSummary>>(new FindOrganization(command.OrganizationId), cancellationToken);
        if (found.IsFailure)
        {
            return found.Error.Type == ErrorType.NotFound ? MaterialsErrors.OrganizationNotFound : found.Error;
        }

        var details = new FilamentDetails(
            command.Name,
            command.Brand,
            command.Color,
            Enum.Parse<Material>(command.Material),
            command.Diameter,
            command.Temperature,
            command.BedTemperature);
        var created = Filament.Create(found.Value.Id.ToDomain(), details, clock);
        if (created.IsFailure)
        {
            return created.Error;
        }

        filaments.Add(created.Value);
        return FilamentResponse.From(created.Value);
    }
}
