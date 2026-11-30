#:package AWSSDK.S3Tables@4.0.100.16

// Amazon S3 Tables against Floci, with the official AWS SDK for .NET and nothing else.
// Run it with: dotnet run lab.cs
//
// Creates a table bucket, reads its encryption configuration, then tries to set it. Every AWS
// table bucket is encrypted (SSE-S3, AES256, unless you pick a KMS key), and PutTableBucketEncryption
// is how you pick one. Floci 2.6.0 answers the read but has not built the write. The lab prints what
// this Floci answered and says which way it went, so it tells you if that ever changes.
// The Floci-specific lines are the endpoint, the dummy credentials and MaxErrorRetry.

using Amazon.Runtime;
using Amazon.S3Tables;
using Amazon.S3Tables.Model;

// 127.0.0.1, not localhost: localhost also resolves to ::1, a published Docker port binds IPv4
// only, and on Windows every new connection waits out a dead IPv6 attempt first (~2 s).
string endpoint = (Environment.GetEnvironmentVariable("FLOCI_ENDPOINT") ?? "http://127.0.0.1:4566").TrimEnd('/');

// Floci parses SigV4 but does not verify it, so any well-formed pair works. MaxErrorRetry = 0
// makes a stopped emulator fail fast instead of retrying for ~8 s; against real AWS, keep retries.
using AmazonS3TablesClient client = new AmazonS3TablesClient(
    new BasicAWSCredentials("test", "test"),
    new AmazonS3TablesConfig { ServiceURL = endpoint, AuthenticationRegion = "us-east-1", MaxErrorRetry = 0 });

string name = $"lab-{Guid.NewGuid().ToString("N")[..12]}";
string? bucketArn = null;

Console.WriteLine($"Floci endpoint: {endpoint}");
Console.WriteLine();

try
{
    bucketArn = (await client.CreateTableBucketAsync(new CreateTableBucketRequest { Name = name })).Arn;
    Console.WriteLine($"{"Table bucket",-34} -> {name}");

    GetTableBucketEncryptionResponse read = await client.GetTableBucketEncryptionAsync(new GetTableBucketEncryptionRequest { TableBucketARN = bucketArn });
    string algorithm = read.EncryptionConfiguration?.SseAlgorithm?.Value ?? "(none)";
    Console.WriteLine($"{"GetTableBucketEncryption",-34} -> {algorithm}");

    string put;
    bool refused = false;

    try
    {
        await client.PutTableBucketEncryptionAsync(new PutTableBucketEncryptionRequest
        {
            TableBucketARN = bucketArn,
            EncryptionConfiguration = new EncryptionConfiguration { SseAlgorithm = SSEAlgorithm.AES256 },
        });
        put = "accepted";
    }
    catch (AmazonS3TablesException ex)
    {
        refused = true;
        put = $"HTTP {(int)ex.StatusCode} {ex.ErrorCode}";
    }

    Console.WriteLine($"{"PutTableBucketEncryption AES256",-34} -> {put}");
    Console.WriteLine();

    Console.WriteLine(refused
        ? "Floci reads a table bucket's encryption but cannot set it: the write is not built, and the answer is\n  not a 501. You cannot try a KMS key here, so test encryption settings against AWS."
        : "Floci accepted PutTableBucketEncryption. It has changed: this lab's gotcha is gone.");
}
catch (AmazonServiceException ex)
{
    Console.WriteLine($"Floci answered HTTP {(int)ex.StatusCode} {ex.ErrorCode}: {ex.Message}");
}
finally
{
    Console.WriteLine();
    Console.WriteLine($"Cleanup -> {await CleanupAsync()}");
}

async Task<string> CleanupAsync()
{
    if (bucketArn is null)
    {
        return "nothing was created";
    }

    try
    {
        await client.DeleteTableBucketAsync(new DeleteTableBucketRequest { TableBucketARN = bucketArn });

        List<TableBucketSummary> left = (await client.ListTableBucketsAsync(new ListTableBucketsRequest { Prefix = name })).TableBuckets ?? [];

        return $"removed the table bucket; still listed: {(left.Count > 0 ? "yes" : "no")}";
    }
    catch (AmazonServiceException ex)
    {
        return $"HTTP {(int)ex.StatusCode} {ex.ErrorCode}: {ex.Message}";
    }
}
