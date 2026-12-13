namespace booking.Services.Storage
{
    // Files live outside the database. The application only ever uses keys it made itself.
    public interface IFileStorage
    {
        Task PutAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken);

        // Null when there is no such file. The caller disposes the stream.
        Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken);

        // Deleting a file that is not there succeeds.
        Task DeleteAsync(string key, CancellationToken cancellationToken);
    }
}
