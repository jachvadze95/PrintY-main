using BuildingBlocks.Application.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BuildingBlocks.Testing.Storage;

public static class FileStorageWebHostBuilderExtensions
{
    /// <summary>
    /// Makes a host that registers file storage in <c>Program</c> start in tests: gives it a root path, which its options
    /// check at startup, and replaces <see cref="IFileStorage"/> with <paramref name="storage"/>, which tests seed. The
    /// root path is never written to: the replaced adapter is the only one that is used.
    /// </summary>
    public static IWebHostBuilder UseInMemoryFileStorage(this IWebHostBuilder builder, InMemoryFileStorage storage)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(storage);

        builder.UseSetting("FileStorage:Local:RootPath", Path.Join(Path.GetTempPath(), "printverse-test-file-storage"));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IFileStorage>();
            services.AddSingleton<IFileStorage>(storage);
        });
        return builder;
    }
}
