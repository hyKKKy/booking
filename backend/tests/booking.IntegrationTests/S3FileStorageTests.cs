using System.Text;
using booking.Services.Storage;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Options;

namespace booking.IntegrationTests
{
    // The real client against the same storage server that docker compose starts.
    public sealed class S3FileStorageTests : IAsyncLifetime
    {
        private const string AccessKey = "storage-test";
        private const string SecretKey = "storage-test-secret";

        private readonly IContainer _server = new ContainerBuilder("chrislusf/seaweedfs:4.57")
            .WithCommand("server", "-s3", "-dir=/data")
            .WithEnvironment("AWS_ACCESS_KEY_ID", AccessKey)
            .WithEnvironment("AWS_SECRET_ACCESS_KEY", SecretKey)
            .WithPortBinding(8333, assignRandomHostPort: true)
            // 403 means the S3 API is up and already asks for credentials.
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                request => request.ForPort(8333).ForStatusCode(System.Net.HttpStatusCode.Forbidden)))
            .Build();

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        public async ValueTask InitializeAsync() => await _server.StartAsync();

        public ValueTask DisposeAsync() => _server.DisposeAsync();

        [Fact]
        public async Task A_file_can_be_written_read_and_deleted_in_a_bucket_that_did_not_exist()
        {
            using var storage = Create(createBucket: true);

            await storage.PutAsync("hotels/1/a.txt", Encoding.UTF8.GetBytes("hello"), "text/plain", Ct);

            await using (var stream = await storage.OpenReadAsync("hotels/1/a.txt", Ct))
            {
                Assert.NotNull(stream);
                using var reader = new StreamReader(stream);
                Assert.Equal("hello", await reader.ReadToEndAsync(Ct));
            }

            await storage.DeleteAsync("hotels/1/a.txt", Ct);

            Assert.Null(await storage.OpenReadAsync("hotels/1/a.txt", Ct));
            // Deleting again is not an error.
            await storage.DeleteAsync("hotels/1/a.txt", Ct);
        }

        private S3FileStorage Create(bool createBucket) => new(Options.Create(new StorageOptions
        {
            ServiceUrl = $"http://{_server.Hostname}:{_server.GetMappedPublicPort(8333)}",
            AccessKey = AccessKey,
            SecretKey = SecretKey,
            Bucket = "photos-test",
            CreateBucket = createBucket
        }));
    }
}
