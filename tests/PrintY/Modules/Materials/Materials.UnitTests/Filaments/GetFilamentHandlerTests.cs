using Fleet.Contracts;
using Materials.Application.Features.Filaments.GetFilament;
using Materials.Application.Filaments;
using Materials.Contracts;
using Materials.Domain;

namespace Materials.UnitTests.Filaments;

public sealed class GetFilamentHandlerTests
{
    private static readonly FilamentResponse _filament = new(
        FilamentId.New(), OrganizationId.New(), "Galaxy Black", "Prusament", "Black", "PETG", 1.75m, 240, 80, new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task A_filament_the_reader_finds_is_returned()
    {
        var result = await GetFilamentHandler.HandleAsync(new GetFilamentQuery(_filament.Id), new FakeFilamentReader(), TestContext.Current.CancellationToken);

        Assert.Equal(_filament, result.Value);
    }

    [Fact]
    public async Task A_filament_the_reader_does_not_find_is_not_found()
    {
        var result = await GetFilamentHandler.HandleAsync(new GetFilamentQuery(FilamentId.New()), new FakeFilamentReader(), TestContext.Current.CancellationToken);

        Assert.Equal(MaterialsErrors.FilamentNotFound, result.Error);
    }

    private sealed class FakeFilamentReader : IFilamentReader
    {
        public Task<FilamentResponse?> GetAsync(FilamentId id, CancellationToken cancellationToken) =>
            Task.FromResult(id == _filament.Id ? _filament : null);
    }
}
