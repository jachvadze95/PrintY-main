using BuildingBlocks.Application.Storage;
using BuildingBlocks.Infrastructure.Storage;

namespace BuildingBlocks.UnitTests.Storage;

public sealed class InMemoryFileStorageTests : FileStorageContractTests
{
    protected override IFileStorage Storage { get; } = new InMemoryFileStorage();
}
