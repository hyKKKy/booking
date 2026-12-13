using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace booking.Services.Storage
{
    public sealed class S3FileStorage : IFileStorage, IDisposable
    {
        private readonly AmazonS3Client _client;
        private readonly StorageOptions _options;

        public S3FileStorage(IOptions<StorageOptions> options)
        {
            _options = options.Value;
            _client = new AmazonS3Client(
                new BasicAWSCredentials(_options.AccessKey, _options.SecretKey),
                new AmazonS3Config
                {
                    ServiceURL = _options.ServiceUrl,
                    AuthenticationRegion = _options.Region,
                    // Bucket in the path, not in the host name: works with a local container.
                    ForcePathStyle = true,
                    // Several S3-compatible services reject the checksums the SDK adds by default.
                    RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                    ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
                    Timeout = TimeSpan.FromSeconds(30)
                });
        }

        public async Task PutAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
        {
            try
            {
                await UploadAsync(key, content, contentType, cancellationToken);
            }
            catch (AmazonS3Exception exception) when (_options.CreateBucket && exception.ErrorCode == "NoSuchBucket")
            {
                await CreateBucketAsync(cancellationToken);
                await UploadAsync(key, content, contentType, cancellationToken);
            }
        }

        public async Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
        {
            try
            {
                var response = await _client.GetObjectAsync(_options.Bucket, key, cancellationToken);
                return response.ResponseStream;
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        public async Task DeleteAsync(string key, CancellationToken cancellationToken) =>
            await _client.DeleteObjectAsync(_options.Bucket, key, cancellationToken);

        public void Dispose() => _client.Dispose();

        private async Task UploadAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
        {
            using var stream = new MemoryStream(content, writable: false);
            await _client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = _options.Bucket,
                    Key = key,
                    InputStream = stream,
                    ContentType = contentType
                },
                cancellationToken);
        }

        private async Task CreateBucketAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _client.PutBucketAsync(_options.Bucket, cancellationToken);
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.Conflict)
            {
                // Another request created it first.
            }
        }
    }
}
