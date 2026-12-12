using booking.Common;
using booking.DTOs.Payments;

namespace booking.Services.Payments
{
    public interface IPaymentService
    {
        // Starts paying a pending booking, or returns the payment already started for it.
        Task<Result<PaymentDto>> StartAsync(Guid bookingId, Actor actor, CancellationToken cancellationToken);

        // The payment of a booking, for its guest, its hotel or an admin.
        Task<Result<PaymentDto>> GetAsync(Guid bookingId, Actor actor, CancellationToken cancellationToken);

        // Applies a verified provider event. Repeated deliveries succeed without doing anything again.
        Task<Result> HandleAsync(ProviderEvent providerEvent, CancellationToken cancellationToken);

        // Sends refunds that are due to the provider and returns how many were accepted.
        Task<int> SendDueRefundsAsync(CancellationToken cancellationToken);

        Task<string> GetProviderPaymentIdAsync(Guid paymentId, CancellationToken cancellationToken);
    }
}
