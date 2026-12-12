using booking.Common;
using booking.Data;
using booking.DTOs.Payments;
using booking.Entities;
using booking.Entities.Enums;
using booking.Services.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace booking.Services.Payments
{
    public class PaymentService : IPaymentService
    {
        private const int RefundBatchSize = 50;
        private const int HandleAttempts = 3;

        private readonly AppDbContext _context;
        private readonly IPaymentGateway _gateway;
        private readonly TimeProvider _timeProvider;
        private readonly PaymentOptions _options;
        private readonly IInventoryService _inventory;
        private readonly ILogger<PaymentService> _logger;

        public PaymentService(
            AppDbContext context,
            IPaymentGateway gateway,
            TimeProvider timeProvider,
            IOptions<PaymentOptions> options,
            IInventoryService inventory,
            ILogger<PaymentService> logger)
        {
            _context = context;
            _gateway = gateway;
            _timeProvider = timeProvider;
            _options = options.Value;
            _inventory = inventory;
            _logger = logger;
        }

        public async Task<Result<PaymentDto>> StartAsync(
            Guid bookingId, Actor actor, CancellationToken cancellationToken)
        {
            // Only the guest pays: hotel members and admins do not start payments for them.
            var booking = await _context.Bookings
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == bookingId && b.UserId == actor.UserId, cancellationToken);
            if (booking == null)
            {
                return Result<PaymentDto>.Failure(ErrorType.NotFound, $"Booking with ID {bookingId} not found.");
            }

            if (booking.Status != Status.Pending || booking.HoldExpiresAt <= _timeProvider.GetUtcNow())
            {
                return Result<PaymentDto>.Failure(ErrorType.Conflict, "Only a pending booking can be paid.");
            }

            var existing = await FindAsync(bookingId, cancellationToken);
            if (existing != null)
            {
                return Result<PaymentDto>.Success(ToDto(existing));
            }

            // The amount is the booking's own total, never something the client sends.
            var intent = await _gateway.CreateIntentAsync(
                booking.TotalPrice, _options.Currency, $"{bookingId:N}", cancellationToken);
            var payment = new Payment
            {
                BookingId = bookingId,
                Provider = _gateway.Name,
                ProviderPaymentId = intent.PaymentId,
                CheckoutUrl = intent.CheckoutUrl,
                Amount = booking.TotalPrice,
                Currency = _options.Currency,
                CreatedAt = _timeProvider.GetUtcNow()
            };
            _context.Payments.Add(payment);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.IsUniqueViolation())
            {
                // A parallel request started the same payment first.
                _context.ChangeTracker.Clear();
                var first = await FindAsync(bookingId, cancellationToken)
                    ?? throw new InvalidOperationException($"Payment of booking {bookingId} vanished.", exception);
                return Result<PaymentDto>.Success(ToDto(first));
            }

            return Result<PaymentDto>.Success(ToDto(payment));
        }

        public async Task<Result<PaymentDto>> GetAsync(
            Guid bookingId, Actor actor, CancellationToken cancellationToken)
        {
            var payment = await _context.Payments
                .Include(p => p.Booking)
                .Where(p => p.BookingId == bookingId && (actor.IsAdmin
                    || p.Booking.UserId == actor.UserId
                    || _context.HotelMembers.Any(
                        m => m.HotelId == p.Booking.RoomType.HotelId && m.UserId == actor.UserId)))
                .FirstOrDefaultAsync(cancellationToken);

            return payment == null
                ? Result<PaymentDto>.Failure(ErrorType.NotFound, $"Booking with ID {bookingId} has no payment.")
                : Result<PaymentDto>.Success(
                    // Only the guest gets the link to the payment page.
                    ToDto(payment, payment.Booking.UserId == actor.UserId));
        }

        public async Task<Result> HandleAsync(ProviderEvent providerEvent, CancellationToken cancellationToken)
        {
            // A cancellation or expiry saved at the same moment makes the first attempt stale. Deciding
            // again here does not depend on the provider delivering the event once more.
            for (int attempt = 1; attempt < HandleAttempts; attempt++)
            {
                try
                {
                    return await ApplyAsync(providerEvent, cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    _context.ChangeTracker.Clear();
                }
            }

            return await ApplyAsync(providerEvent, cancellationToken);
        }

        private async Task<Result> ApplyAsync(ProviderEvent providerEvent, CancellationToken cancellationToken)
        {
            // The record of the event and everything it causes are committed together: either both
            // happen, or the provider delivers again and finds neither.
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            int recorded = await _context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "WebhookEvents" ("Provider", "EventId", "ReceivedAt")
                VALUES ({_gateway.Name}, {providerEvent.Id}, {_timeProvider.GetUtcNow()})
                ON CONFLICT DO NOTHING
                """, cancellationToken);
            // A parallel delivery of the same event waits on the insert until the first one commits.
            if (recorded == 0)
            {
                return Result.Success();
            }

            if (providerEvent.Type != ProviderEvent.Succeeded)
            {
                // A declined card changes nothing: the guest may try again until the hold expires.
                await transaction.CommitAsync(cancellationToken);
                return Result.Success();
            }

            var payment = await _context.Payments
                .Include(p => p.Booking)
                .FirstOrDefaultAsync(
                    p => p.Provider == _gateway.Name && p.ProviderPaymentId == providerEvent.PaymentId,
                    cancellationToken);
            if (payment == null)
            {
                return Result.Failure(ErrorType.NotFound, "Unknown payment.");
            }

            if (payment.Amount != providerEvent.Amount || payment.Currency != providerEvent.Currency)
            {
                _logger.LogError(
                    "Provider reports {Amount} {Currency} for payment {PaymentId}, which differs from ours.",
                    providerEvent.Amount, providerEvent.Currency, payment.Id);
                // Money may have been taken, so this is kept rather than refused.
                if (payment.Status == PaymentStatus.RequiresAction)
                {
                    payment.Status = PaymentStatus.NeedsReview;
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }
            else if (payment.Status == PaymentStatus.RequiresAction)
            {
                var booking = payment.Booking;
                bool confirmed = booking.ConfirmPaid().IsSuccess;
                // A booking that was cancelled, expired or confirmed by hand has nothing left to pay for.
                payment.Status = confirmed ? PaymentStatus.Succeeded : PaymentStatus.RefundPending;
                // Booking first, then counters: the same order as every other status change.
                await _context.SaveChangesAsync(cancellationToken);

                if (confirmed)
                {
                    await _inventory.ConfirmHoldAsync(
                        booking.RoomTypeId, booking.CheckIn, booking.CheckOut, cancellationToken);
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        public async Task<int> SendDueRefundsAsync(CancellationToken cancellationToken)
        {
            var due = await _context.Payments
                .AsNoTracking()
                .Where(p => p.Status == PaymentStatus.RefundPending)
                // Never tried first, then the longest waiting: refunds that keep failing cannot
                // push the others out of the batch.
                .OrderBy(p => p.RefundAttemptedAt != null)
                .ThenBy(p => p.RefundAttemptedAt)
                .ThenBy(p => p.CreatedAt)
                .Take(RefundBatchSize)
                .ToListAsync(cancellationToken);

            int sent = 0;
            foreach (var payment in due)
            {
                try
                {
                    await _context.Payments
                        .Where(p => p.Id == payment.Id)
                        .ExecuteUpdateAsync(
                            set => set.SetProperty(p => p.RefundAttemptedAt, _timeProvider.GetUtcNow()),
                            cancellationToken);
                    // The key is the same on every attempt, so a repeat after a crash pays nothing twice.
                    await _gateway.RefundAsync(
                        payment.ProviderPaymentId, payment.Amount, payment.Currency,
                        $"refund_{payment.Id:N}", cancellationToken);
                    sent += await _context.Payments
                        .Where(p => p.Id == payment.Id && p.Status == PaymentStatus.RefundPending)
                        .ExecuteUpdateAsync(
                            set => set.SetProperty(p => p.Status, PaymentStatus.Refunded), cancellationToken);
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // Stays due and is tried again; the others are not held up by it.
                    _logger.LogError(exception, "Refund of payment {PaymentId} failed.", payment.Id);
                }
            }

            return sent;
        }

        public Task<string> GetProviderPaymentIdAsync(Guid paymentId, CancellationToken cancellationToken) =>
            _context.Payments.Where(p => p.Id == paymentId).Select(p => p.ProviderPaymentId).SingleAsync(cancellationToken);

        private Task<Payment?> FindAsync(Guid bookingId, CancellationToken cancellationToken) =>
            _context.Payments.FirstOrDefaultAsync(p => p.BookingId == bookingId, cancellationToken);

        private static PaymentDto ToDto(Payment source, bool forGuest = true) => new()
        {
            Id = source.Id,
            BookingId = source.BookingId,
            Amount = source.Amount,
            Currency = source.Currency,
            Status = source.Status,
            CheckoutUrl = forGuest ? source.CheckoutUrl : null
        };
    }
}
