# S3 Tables in .NET: the encryption Floci reads but cannot set

> Create an S3 table bucket from a single C# file, read its encryption configuration, then try to set it. Every AWS table bucket is encrypted (AES256 unless you choose a KMS key), and `PutTableBucketEncryption` is how you choose one. Floci 2.6.0 answers the read with `AES256` but answers the write with HTTP 405.

## What it shows

- S3 Tables from .NET with the official `AWSSDK.S3Tables` package, and no Floci-specific library: `CreateTableBucket`, `GetTableBucketEncryption`, `PutTableBucketEncryption`, `DeleteTableBucket`.
- **The read works.** `GetTableBucketEncryption` answers `AES256`, AWS's default for a table bucket.
- **The write is not built.** `PutTableBucketEncryption` answers HTTP 405, not a 501, so code that treats only 501 as "not implemented" reads it as a bug in the request. You cannot try a KMS key against Floci, so test encryption settings against AWS.
- Two things this lab used to be about are fixed in Floci 2.6.0: `RenameTable` now keeps the table's ARN (it ended in the table's name on 2.2.0 to 2.5.0, and a rename moved it), and `TagResource` works (it answered HTTP 404 on 2.2.0 to 2.5.0). See `lab/s3tables-rename-arn-dotnet`, which is superseded.
- The lab prints what it saw and says which way it went, so it tells you if Floci changes.

## Stack

- Language / runtime: C# on .NET 10, as a [file-based app](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps) (`dotnet run lab.cs`, no `.csproj`)
- AWS services used: S3 Tables
- NuGet: `AWSSDK.S3Tables` 4.0.100.16, pinned in the `#:package` line at the top of `lab.cs`
- Last verified against: Floci 2.6.0 (`floci/floci:latest`, November 2026)

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The lab assumes Floci is running on port 4566. If it isn't:

```bash
docker run -d --name floci -p 4566:4566 floci/floci:latest
```

Then:

```bash
dotnet run lab.cs
```

Expected output (the bucket name changes every run):

```text
Table bucket                       -> lab-1b2aea1272e6
GetTableBucketEncryption           -> AES256
PutTableBucketEncryption AES256    -> HTTP 405

Floci reads a table bucket's encryption but cannot set it: the write is not built, and the answer is
  not a 501. You cannot try a KMS key here, so test encryption settings against AWS.

Cleanup -> removed the table bucket; still listed: no
```

Set `FLOCI_ENDPOINT` if your Floci is somewhere else.

## How it works

**The endpoint is `127.0.0.1`, not `localhost`.** `localhost` also resolves to IPv6 `::1`, and a published Docker port only binds IPv4. On Windows, every new connection waits out the dead IPv6 attempt first, which costs about 2 seconds per connection pool.

**Only three lines know about Floci:** `ServiceURL`, the `test`/`test` credentials and `MaxErrorRetry = 0`.

**There is no table.** Encryption is a table bucket setting, so the lab creates only the bucket. The full sample in the gallery creates a namespace and an Iceberg table too.

**Cleanup** deletes the bucket and lists the bucket prefix to check it is gone.

**Don't run this against a real account as written.** It creates real resources. It cleans up after itself, but it was verified against Floci only.

## Try changing...

- Send a `KmsKeyArn` in the `EncryptionConfiguration` with `SseAlgorithm = SSEAlgorithm.AwsKms`. Does the answer change?
- Tag the table bucket with `TagResource`, read the tags back with `ListTagsForResource` and remove one with `UntagResource`. They work on Floci 2.6.0.

## Author

Glen Souza · built for the **FlociLab** series (Floci is pronounced "floss-see")

- Video: _link to come_
- Blog post: _link to come_
- Full sample, with a Blazor demo page and an integration test, in a .NET Aspire gallery covering Floci's AWS, Azure, GCP and OCI emulators: [github.com/glensouza/flocilab](https://github.com/glensouza/flocilab)
