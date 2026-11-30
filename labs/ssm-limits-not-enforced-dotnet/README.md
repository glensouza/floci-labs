# SSM Parameter Store in .NET: the limits Floci does not enforce

> Write, version, read and delete SSM parameters from a single C# file, using the official AWS SDK, then send four `PutParameter` calls the AWS documentation says Parameter Store refuses: an oversized value, a reserved name, an empty path level and a KMS key that does not exist. Floci 2.6.0 accepts all four.

## What it shows

- Parameter Store from .NET with **one official package** (`AWSSDK.SimpleSystemsManagement`) and no Floci-specific library. Three lines of config are the whole emulator story.
- `PutParameter` is **not an upsert**. A second put without `Overwrite = true` gets `ParameterAlreadyExists`, and Floci gets that right.
- `Overwrite` creates **version 2**. It doesn't replace version 1.
- **The gotcha:** Floci 2.6.0 accepts a 5,000-character value on the standard tier (the documented limit is 4,096), a name starting with the reserved prefix `ssm`, a name with an empty level (`//`) and a `SecureString` encrypted with a KMS key alias that does not exist. The AWS-side rules are from the AWS documentation; this lab was not run against a real account.
- What used to be wrong and is fixed: a `SecureString` read with `WithDecryption = false` now returns ciphertext (it returned plaintext on 1.7.0), and `name:version` selectors resolve (they answered `ParameterNotFound`). See `lab/ssm-parameter-store-dotnet`, which is superseded.
- The lab prints what it saw and says which way it went, so it tells you if Floci starts validating.

## Stack

- Language / runtime: C# on .NET 10, as a [file-based app](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps) (`dotnet run lab.cs`, no `.csproj`)
- AWS services used: SSM Parameter Store
- NuGet: `AWSSDK.SimpleSystemsManagement` 4.0.102, pinned in the `#:package` line at the top of `lab.cs`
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

Expected output:

```text
PutParameter            -> version 1
PutParameter (no flag)  -> ParameterAlreadyExists, as real SSM does
PutParameter Overwrite  -> version 2
GetParameter            -> "hello, v2" (version 2)

5,000-character value (limit 4,096)         -> accepted
Name starting with ssm (reserved)           -> accepted
Name with an empty level (//)               -> accepted
SecureString, KMS alias that is not there   -> accepted

Floci accepted all four. A test that expects a validation error does not get one here, and code
  that sends an oversized or badly named parameter passes locally and fails against AWS.

DeleteParameters        -> removed 5
```

Set `FLOCI_ENDPOINT` if your Floci is somewhere else.

## How it works

**The endpoint is `127.0.0.1`, not `localhost`.** `localhost` also resolves to IPv6 `::1`, and a published Docker port only binds IPv4. On Windows, every new connection waits out the dead IPv6 attempt first, which costs about 2 seconds per connection pool. Using the literal address avoids that.

**Only three lines know about Floci:** `ServiceURL`, the `test`/`test` credentials (Floci parses SigV4 but doesn't verify it), and `MaxErrorRetry = 0`. The retry setting isn't needed for correctness. The SDK default is 4 retries with backoff, so a stopped emulator takes about 8 seconds per call to report the failure. Delete those three lines and this is the code you would run against real AWS.

**Every run uses a fresh GUID path** (`/floci-labs/<guid>/...`), and cleanup runs in a `finally`. A crashed run can't break the next one, and you can run the lab repeatedly.

**The read checks the value**, not just the HTTP 200. A demo that goes green on any 200 will call a broken emulator working.

## Try changing...

- Read the plain parameter by version, `plainName + ":1"`. Real SSM returns version 1. On Floci 2.1.0 this returned `ParameterNotFound`, even though the versions are recorded. Labels (`:stable`) behave the same way.
- Replace `GetParameter` with `GetParametersByPath` on `prefix` with `Recursive = true`. This is how most apps load their config at startup.
- Remove the `Overwrite = true` and watch step 3 fail the same way step 2 does.
- Point it at real AWS by deleting the three Floci lines, and see that the `SecureString` comes back as ciphertext.
- **Move the secret to a different cloud.** Floci also emulates Azure (`floci/floci-az`, port 4577), GCP (`floci/floci-gcp`, port 4588) and OCI (`floci/floci-oci`, port 4599). Store `hunter2` in that cloud's secrets service with its own official SDK, and compare what each one does with the value. FlociLab has working .NET samples to start from: [Azure Key Vault secrets](https://github.com/glensouza/flocilab/tree/main/samples/azure/keyvaultsecrets), [GCP Secret Manager](https://github.com/glensouza/flocilab/tree/main/samples/gcp/secretmanager) and [OCI Secrets](https://github.com/glensouza/flocilab/tree/main/samples/oci/secrets).

## Author

Glen Souza · built for the **FlociLab** series (Floci is pronounced "floss-see")

- Video: _link to come_
- Blog post: _link to come_
- Full sample, with a Blazor demo page and an integration test, in a .NET Aspire gallery covering Floci's AWS, Azure, GCP and OCI emulators: [github.com/glensouza/flocilab](https://github.com/glensouza/flocilab)
