using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Testing.Time;
using Catalog.Application.Features.Models.CreateModel;
using Catalog.Application.Features.Models.GetModel;
using Catalog.Application.Features.Models.ListModels;
using Catalog.Application.Models;
using Catalog.Contracts;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.UnitTests.Models;

public sealed class HandlerTests
{
    private const string Owner = "owner-1";

    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeModels _models = new();

    [Fact]
    public void Creating_adds_a_model_owned_by_the_caller()
    {
        var result = CreateModelHandler.Handle(new("Dragon", null), new FakeUser(Owner), _models, _clock);

        Assert.True(result.IsSuccess);
        var added = Assert.Single(_models.Added);
        Assert.Equal((Owner, "Dragon", result.Value.Id), (added.OwnerId, added.Name, added.Id));
    }

    [Fact]
    public void Creating_with_an_invalid_name_adds_nothing()
    {
        var result = CreateModelHandler.Handle(new(" ", null), new FakeUser(Owner), _models, _clock);

        Assert.Equal(CatalogErrors.ModelNameInvalid, result.Error);
        Assert.Empty(_models.Added);
    }

    [Fact]
    public void Creating_without_a_caller_subject_fails_unauthenticated()
    {
        Assert.Equal(CatalogErrors.Unauthenticated, CreateModelHandler.Handle(new("Dragon", null), new FakeUser(null), _models, _clock).Error);
    }

    [Fact]
    public async Task Getting_asks_the_reader_for_the_callers_own_model()
    {
        var id = ModelId.New();
        _models.Found = new ModelResponse(id, "Dragon", null, _clock.GetUtcNow());

        var result = await GetModelHandler.HandleAsync(new(id), new FakeUser(Owner), _models, TestContext.Current.CancellationToken);

        Assert.Equal(id, result.Value.Id);
        Assert.Equal((id, Owner), _models.AskedFor);
    }

    [Fact]
    public async Task Getting_a_model_the_reader_does_not_return_is_not_found()
    {
        var result = await GetModelHandler.HandleAsync(new(ModelId.New()), new FakeUser(Owner), _models, TestContext.Current.CancellationToken);

        Assert.Equal(CatalogErrors.ModelNotFound, result.Error);
    }

    [Fact]
    public async Task Getting_without_a_caller_subject_fails_unauthenticated()
    {
        var result = await GetModelHandler.HandleAsync(new(ModelId.New()), new FakeUser(null), _models, TestContext.Current.CancellationToken);

        Assert.Equal(CatalogErrors.Unauthenticated, result.Error);
    }

    [Fact]
    public async Task Listing_pages_the_callers_own_models()
    {
        var result = await ListModelsHandler.HandleAsync(new(2, 5), new FakeUser(Owner), _models, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal((Owner, 2, 5), _models.Listed);
    }

    [Fact]
    public async Task Listing_without_a_caller_subject_fails_unauthenticated()
    {
        var result = await ListModelsHandler.HandleAsync(new(), new FakeUser(null), _models, TestContext.Current.CancellationToken);

        Assert.Equal(CatalogErrors.Unauthenticated, result.Error);
    }

    private sealed class FakeUser(string? subject) : ICurrentUser
    {
        public bool IsAuthenticated => subject is not null;

        public string? Subject => subject;

        public bool IsInRole(string role) => false;
    }

    private sealed class FakeModels : IModelRepository, IModelReader
    {
        public List<Model> Added { get; } = [];

        public ModelResponse? Found { get; set; }

        public (ModelId, string)? AskedFor { get; private set; }

        public (string, int, int)? Listed { get; private set; }

        public void Add(Model model) => Added.Add(model);

        public Task<Model?> GetOwnedAsync(ModelId id, string ownerId, CancellationToken cancellationToken) => Task.FromResult<Model?>(null);

        public Task<bool> TrySaveAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<ModelResponse?> GetAsync(ModelId id, string ownerId, CancellationToken cancellationToken)
        {
            AskedFor = (id, ownerId);
            return Task.FromResult(Found);
        }

        public Task<PagedResponse<ModelResponse>> ListAsync(string ownerId, int page, int pageSize, CancellationToken cancellationToken)
        {
            Listed = (ownerId, page, pageSize);
            return Task.FromResult(new PagedResponse<ModelResponse>([], page, pageSize, 0));
        }
    }
}
