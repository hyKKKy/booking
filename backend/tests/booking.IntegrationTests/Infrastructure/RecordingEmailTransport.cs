using System.Collections.Concurrent;
using booking.Services.Email;

namespace booking.IntegrationTests.Infrastructure
{
    // Stands in for the mail server.
    public sealed class RecordingEmailTransport : IEmailTransport
    {
        private readonly ConcurrentQueue<OutgoingEmail> _sent = new();

        // While true, the server takes nothing.
        public bool Down { get; set; }

        public IReadOnlyList<OutgoingEmail> Sent => [.. _sent];

        public void Reset()
        {
            Down = false;
            _sent.Clear();
        }

        public Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken)
        {
            if (Down)
            {
                throw new IOException("The mail server is down.");
            }

            _sent.Enqueue(email);
            return Task.CompletedTask;
        }
    }
}
