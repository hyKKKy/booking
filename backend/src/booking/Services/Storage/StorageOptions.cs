using System.ComponentModel.DataAnnotations;

namespace booking.Services.Storage
{
    // Any S3-compatible service: SeaweedFS locally, a cloud provider in production.
    public class StorageOptions
    {
        public const string SectionName = "Storage";

        [Required]
        public string ServiceUrl { get; set; } = string.Empty;

        [Required]
        public string AccessKey { get; set; } = string.Empty;

        [Required]
        public string SecretKey { get; set; } = string.Empty;

        [Required]
        public string Bucket { get; set; } = string.Empty;

        // Only used to sign requests; most S3-compatible services accept any value.
        [Required]
        public string Region { get; set; } = "us-east-1";

        // For local development. In production the bucket is created once, with its access rules.
        public bool CreateBucket { get; set; }
    }
}
