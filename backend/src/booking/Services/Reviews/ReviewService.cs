using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Reviews;
using booking.Entities;
using booking.Entities.Enums;
using booking.Infrastructure;
using booking.Services.Audit;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Reviews
{
    public class ReviewService(AppDbContext context, IAuditLog audit, TimeProvider time) : IReviewService
    {
        public async Task<Result<ReviewDto>> CreateAsync(
            Guid bookingId, Guid userId, CreateReviewDto dto, CancellationToken cancellationToken)
        {
            // Someone else's booking looks the same as a missing one.
            var booking = await context.Bookings
                .Where(b => b.Id == bookingId && b.UserId == userId)
                .Select(b => new { b.Status, b.RoomType.HotelId })
                .FirstOrDefaultAsync(cancellationToken);
            if (booking == null)
            {
                return Result<ReviewDto>.Failure(ErrorType.NotFound, $"Booking with ID {bookingId} not found.");
            }

            if (booking.Status != Status.CheckedOut)
            {
                return Result<ReviewDto>.Failure(ErrorType.Conflict, "A stay can be reviewed after check-out.");
            }

            // A rating orders the search results, so the hotel's own people, also former ones, cannot add to it.
            bool isTeam = await context.HotelMembers
                .AnyAsync(m => m.HotelId == booking.HotelId && m.UserId == userId, cancellationToken)
                || await context.AuditEntries.AnyAsync(
                    a => a.HotelId == booking.HotelId && a.Action == AuditActions.MemberRemoved && a.TargetId == userId,
                    cancellationToken);
            if (isTeam)
            {
                return Result<ReviewDto>.Failure(ErrorType.Forbidden, "A hotel's team cannot review their own hotel.");
            }

            var comment = string.IsNullOrWhiteSpace(dto.Comment) ? null : dto.Comment;
            var review = new Review
            {
                Id = Guid.NewGuid(),
                BookingId = bookingId,
                HotelId = booking.HotelId,
                UserId = userId,
                Rating = dto.Rating,
                Comment = comment,
                CreatedAt = time.GetUtcNow()
            };
            context.Reviews.Add(review);
            audit.Record(userId, AuditActions.ReviewCreated, AuditTargets.Review, review.Id, booking.HotelId, $"rating {dto.Rating}");
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // The unique index on the booking: one review each, also for two requests at once.
                return Result<ReviewDto>.Failure(ErrorType.Conflict, "This stay has already been reviewed.");
            }

            return Result<ReviewDto>.Success(await ToDtoAsync(review, cancellationToken));
        }

        public async Task<Result<ReviewDto>> GetForBookingAsync(Guid bookingId, Guid userId, CancellationToken cancellationToken)
        {
            var review = await context.Reviews
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.BookingId == bookingId && r.UserId == userId, cancellationToken);
            return review == null
                ? Result<ReviewDto>.Failure(ErrorType.NotFound, "There is no review for this booking.")
                : Result<ReviewDto>.Success(await ToDtoAsync(review, cancellationToken));
        }

        public async Task<Result<PagedResult<ReviewDto>>> GetForHotelAsync(
            Guid hotelId, Actor? actor, PageQuery paging, CancellationToken cancellationToken)
        {
            if (!await CanSeeAsync(hotelId, actor, cancellationToken))
            {
                return Result<PagedResult<ReviewDto>>.Failure(ErrorType.NotFound, $"Hotel with ID {hotelId} not found.");
            }

            var page = await context.Reviews
                .AsNoTracking()
                .Where(r => r.HotelId == hotelId && !r.Hidden)
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .Select(r => new ReviewDto
                {
                    Id = r.Id,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt,
                    AuthorName = context.Users.Where(u => u.Id == r.UserId).Select(u => u.Name).FirstOrDefault() ?? ""
                })
                .ToPagedAsync(paging, cancellationToken);
            return Result<PagedResult<ReviewDto>>.Success(
                new PagedResult<ReviewDto>([.. page.Items.Select(WithFirstName)], page.TotalCount));
        }

        public async Task<Result<ReviewSummaryDto>> GetSummaryAsync(Guid hotelId, Actor? actor, CancellationToken cancellationToken)
        {
            if (!await CanSeeAsync(hotelId, actor, cancellationToken))
            {
                return Result<ReviewSummaryDto>.Failure(ErrorType.NotFound, $"Hotel with ID {hotelId} not found.");
            }

            var ratings = context.Reviews.Where(r => r.HotelId == hotelId && !r.Hidden);
            int count = await ratings.CountAsync(cancellationToken);
            double? average = count == 0 ? null : await ratings.AverageAsync(r => (double)r.Rating, cancellationToken);
            return Result<ReviewSummaryDto>.Success(new ReviewSummaryDto
            {
                Count = count,
                Average = RatingRules.Average(average)
            });
        }

        public async Task<Result> SetHiddenAsync(Guid reviewId, bool hidden, Actor admin, CancellationToken cancellationToken)
        {
            var review = await context.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken);
            if (review == null)
            {
                return Result.Failure(ErrorType.NotFound, $"Review with ID {reviewId} not found.");
            }

            if (review.Hidden == hidden)
            {
                return Result.Failure(
                    ErrorType.Conflict, hidden ? "The review is already hidden." : "The review is not hidden.");
            }

            review.Hidden = hidden;
            audit.Record(
                admin.UserId,
                hidden ? AuditActions.ReviewHidden : AuditActions.ReviewRestored,
                AuditTargets.Review,
                review.Id,
                review.HotelId);
            await context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        // Reviews of a hotel the public cannot see are visible only to its team and to admins.
        private async Task<bool> CanSeeAsync(Guid hotelId, Actor? actor, CancellationToken cancellationToken)
        {
            var status = await context.Hotels
                .Where(h => h.Id == hotelId)
                .Select(h => (HotelStatus?)h.Status)
                .FirstOrDefaultAsync(cancellationToken);
            if (status == null)
            {
                return false;
            }

            return status == HotelStatus.Active
                || (actor != null && await context.CanManageAsync(hotelId, actor, cancellationToken));
        }

        private async Task<ReviewDto> ToDtoAsync(Review review, CancellationToken cancellationToken)
        {
            var name = await context.Users
                .Where(u => u.Id == review.UserId)
                .Select(u => u.Name)
                .FirstOrDefaultAsync(cancellationToken);
            return WithFirstName(new ReviewDto
            {
                Id = review.Id,
                Rating = review.Rating,
                Comment = review.Comment,
                CreatedAt = review.CreatedAt,
                AuthorName = name ?? ""
            });
        }

        private static ReviewDto WithFirstName(ReviewDto dto)
        {
            dto.AuthorName = dto.AuthorName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            return dto;
        }
    }
}
