using booking.Common;
using booking.Data;
using booking.DTOs.Payments;
using booking.Entities;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace booking.Services.Payments
{
    public class PaymentService : IPaymentService
    {
        private readonly AppDbContext _context;
        private readonly IPaymentGateway _gateway;
        private readonly TimeProvider _timeProvider;
        private readonly PaymentOptions _options;

        public PaymentService(
            AppDbContext context,
            IPaymentGateway gateway,
            TimeProvider timeProvider,
            IOptions<PaymentOptions> options)
        {
            _context = context;
            _gateway = gateway;
            _timeProvider = timeProvider;
            _options = options.Value;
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
                .Where(p => p.BookingId == bookingId && (actor.IsAdmin
                    || p.Booking.UserId == actor.UserId
                    || _context.HotelMembers.Any(
                        m => m.HotelId == p.Booking.RoomType.HotelId && m.UserId == actor.UserId)))
                .FirstOrDefaultAsync(cancellationToken);

            return payment == null
                ? Result<PaymentDto>.Failure(ErrorType.NotFound, $"Booking with ID {bookingId} has no payment.")
                : Result<PaymentDto>.Success(ToDto(payment));
        }

        private Task<Payment?> FindAsync(Guid bookingId, CancellationToken cancellationToken) =>
            _context.Payments.FirstOrDefaultAsync(p => p.BookingId == bookingId, cancellationToken);

        private static PaymentDto ToDto(Payment source) => new()
        {
            Id = source.Id,
            BookingId = source.BookingId,
            Amount = source.Amount,
            Currency = source.Currency,
            Status = source.Status,
            CheckoutUrl = source.CheckoutUrl
        };
    }
}
