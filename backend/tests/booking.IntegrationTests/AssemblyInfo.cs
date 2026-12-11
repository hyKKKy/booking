using booking.IntegrationTests.Infrastructure;

[assembly: AssemblyFixture(typeof(ApiFixture))]

// All tests share one database, so they run one after another. Parallel requests
// inside a test are what exercise concurrency.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
