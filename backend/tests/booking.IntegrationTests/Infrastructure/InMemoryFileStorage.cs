using System.Collections.Concurrent;
using booking.Services.Storage;

namespace booking.IntegrationTests.Infrastructure
{
    public sealed class InMemoryFileStorage : IFileStorage
    {
        private readonly ConcurrentDictionary<string, byte[]> _files = new();

        public IReadOnlyCollection<string> Keys => _files.Keys.ToList();

        // Set to make every write fail, as an unreachable storage server would.
        public bool Unavailable { get; set; }

        public void Reset()
        {
            _files.Clear();
            Unavailable = false;
        }

        public Task PutAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
        {
            if (Unavailable)
            {
                throw new IOException("Storage is unavailable.");
            }

            _files[key] = content;
            return Task.CompletedTask;
        }

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult<Stream?>(_files.TryGetValue(key, out var content) ? new MemoryStream(content) : null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken)
        {
            _files.TryRemove(key, out _);
            return Task.CompletedTask;
        }
    }
}
