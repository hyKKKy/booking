using System.ComponentModel.DataAnnotations;
using booking.Common;

namespace booking.DTOs.Reviews
{
    public class CreateReviewDto
    {
        [Range(ReviewLimits.RatingMin, ReviewLimits.RatingMax, ErrorMessage = "Rating must be between {1} and {2}.")]
        public required int Rating { get; set; }

        [StringLength(ReviewLimits.CommentMax, ErrorMessage = "Comment cannot exceed {1} characters.")]
        public string? Comment { get; set; }
    }
}
