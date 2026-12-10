using BuildingBlocks.Domain.Results;
using Materials.Application.Filaments;
using Materials.Domain;

namespace Materials.Application.Features.Filaments.GetFilament;

public static class GetFilamentHandler
{
    public static async Task<Result<FilamentResponse>> HandleAsync(GetFilamentQuery query, IFilamentReader filaments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(filaments);

        return await filaments.GetAsync(query.FilamentId, cancellationToken) is { } filament
            ? filament
            : MaterialsErrors.FilamentNotFound;
    }
}
