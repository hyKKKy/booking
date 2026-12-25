namespace booking.DTOs.Reviews
{
    public class ReviewDto
    {
        public required Guid Id { get; set; }
        public required int Rating { get; set; }
        public string? Comment { get; set; }
        public required DateTimeOffset CreatedAt { get; set; }

        // First name only: a review is public, the guest's full name is not.
        public required string AuthorName { get; set; }
    }

    public class ReviewSummaryDto
    {
        public required int Count { get; set; }

        // One decimal; null when there are no reviews yet.
        public decimal? Average { get; set; }
    }
}
