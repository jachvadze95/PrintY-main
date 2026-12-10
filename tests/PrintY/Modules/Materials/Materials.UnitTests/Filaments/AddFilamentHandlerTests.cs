using BuildingBlocks.Domain.Results;
using BuildingBlocks.Testing.Time;
using Fleet.Contracts;
using Materials.Application.Features.Filaments.AddFilament;
using Materials.Application.Filaments;
using Materials.Contracts;
using Materials.Domain;
using Materials.Domain.Filaments;
using Wolverine;

namespace Materials.UnitTests.Filaments;

/// <summary>The handler's branches around Fleet's <see cref="FindOrganization"/> answer, with Wolverine's test bus.</summary>
public sealed class AddFilamentHandlerTests
{
    private static readonly OrganizationId _organizationId = OrganizationId.New();
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly TestMessageContext _bus = new();
    private readonly FakeFilamentRepository _filaments = new();

    [Fact]
    public async Task A_known_organization_gets_the_filament_added_and_returned()
    {
        Answer(new OrganizationSummary(_organizationId, "Prusa Farm"));

        var result = await HandleAsync();

        var added = Assert.Single(_filaments.Added);
        Assert.Equal(
            new FilamentResponse(added.Id, _organizationId, "Galaxy Black", "Prusament", "Black", "PETG", 1.75m, 240, 80, _clock.GetUtcNow()),
            result.Value);
    }

    [Fact]
    public async Task An_organization_Fleet_does_not_find_is_a_Materials_not_found()
    {
        Answer(Error.NotFound("Fleet.Organization.NotFound", "The organization does not exist."));

        var result = await HandleAsync();

        Assert.Equal(MaterialsErrors.OrganizationNotFound, result.Error);
        Assert.Empty(_filaments.Added);
    }

    [Fact]
    public async Task Any_other_failure_from_Fleet_passes_through_unchanged()
    {
        var failure = Error.Failure("Fleet.Something.Broken", "Something else went wrong.");
        Answer(failure);

        var result = await HandleAsync();

        Assert.Equal(failure, result.Error);
        Assert.Empty(_filaments.Added);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("pla")]
    [InlineData("Resin")]
    public async Task A_material_that_is_not_an_exact_name_fails_even_without_the_validator(string material)
    {
        Answer(new OrganizationSummary(_organizationId, "Prusa Farm"));

        var result = await HandleAsync(material);

        Assert.Equal(MaterialsErrors.FilamentMaterialInvalid, result.Error);
        Assert.Empty(_filaments.Added);
    }

    private void Answer(Result<OrganizationSummary> answer) =>
        _bus.WhenInvokedMessageOf<FindOrganization>(query => query.OrganizationId == _organizationId).RespondWith(answer);

    private Task<Result<FilamentResponse>> HandleAsync(string material = "PETG") =>
        AddFilamentHandler.HandleAsync(
            new AddFilamentCommand(_organizationId, " Galaxy Black ", "Prusament", "Black", material, 1.75m, 240, 80),
            _bus,
            _filaments,
            _clock,
            TestContext.Current.CancellationToken);

    private sealed class FakeFilamentRepository : IFilamentRepository
    {
        public List<Filament> Added { get; } = [];

        public void Add(Filament filament) => Added.Add(filament);

        public Task<Filament?> GetAsync(FilamentId id, CancellationToken cancellationToken) =>
            Task.FromResult(Added.SingleOrDefault(f => f.Id == id));
    }
}
