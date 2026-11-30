#:package AWSSDK.SimpleSystemsManagement@4.0.102

// SSM Parameter Store against Floci, with the official AWS SDK for .NET and nothing else.
// Run it with: dotnet run lab.cs
//
// Writes, versions and reads a parameter, then sends four PutParameter calls the AWS documentation
// says Parameter Store refuses: a value over the 4 KB standard-tier limit, a name starting with a
// reserved prefix, a name with an empty path level and a SecureString with a KMS key alias that does
// not exist. Floci 2.6.0 accepts all four. The lab prints what this Floci answered, so it tells you
// if that ever changes.
// The only Floci-specific lines are the endpoint, the dummy credentials and MaxErrorRetry.
// Delete those and this is the code you would run against real AWS.

using Amazon.Runtime;
using Amazon.SimpleSystemsManagement;
using Amazon.SimpleSystemsManagement.Model;

// 127.0.0.1, not localhost: localhost also resolves to ::1, a published Docker port binds IPv4
// only, and on Windows every new connection waits out a dead IPv6 attempt first (~2 s).
string endpoint = Environment.GetEnvironmentVariable("FLOCI_ENDPOINT") ?? "http://127.0.0.1:4566";

AmazonSimpleSystemsManagementConfig config = new AmazonSimpleSystemsManagementConfig
{
    ServiceURL = endpoint,
    AuthenticationRegion = "us-east-1",
    // The SDK default is 4 retries with backoff, so a stopped emulator takes ~8 s per call to
    // say so. Against real AWS you want the retries back.
    MaxErrorRetry = 0,
};

// Floci parses SigV4 but does not verify it, so any well-formed pair works.
using AmazonSimpleSystemsManagementClient client = new AmazonSimpleSystemsManagementClient(new BasicAWSCredentials("test", "test"), config);

// A fresh path per run, so a crashed run never breaks the next one.
string prefix = $"/floci-labs/{Guid.NewGuid():N}";
string plainName = $"{prefix}/greeting";
List<string> made = [plainName];

Console.WriteLine($"Floci endpoint: {endpoint}");
Console.WriteLine($"Parameter path: {prefix}");
Console.WriteLine();

try
{
    // 1. Create. The first put needs no Overwrite flag.
    PutParameterResponse v1 = await client.PutParameterAsync(new PutParameterRequest { Name = plainName, Value = "hello", Type = ParameterType.String });
    Console.WriteLine($"PutParameter            -> version {v1.Version}");

    // 2. Put is not an upsert. Without Overwrite, a second put on the same name is refused.
    try
    {
        await client.PutParameterAsync(new PutParameterRequest { Name = plainName, Value = "hello again", Type = ParameterType.String });
        Console.WriteLine("PutParameter (no flag)  -> accepted?! Real SSM refuses this.");
    }
    catch (ParameterAlreadyExistsException)
    {
        Console.WriteLine("PutParameter (no flag)  -> ParameterAlreadyExists, as real SSM does");
    }

    // 3. With Overwrite it becomes a new version rather than a replacement.
    PutParameterResponse v2 = await client.PutParameterAsync(new PutParameterRequest { Name = plainName, Value = "hello, v2", Type = ParameterType.String, Overwrite = true });
    Console.WriteLine($"PutParameter Overwrite  -> version {v2.Version}");

    GetParameterResponse current = await client.GetParameterAsync(new GetParameterRequest { Name = plainName });

    // Check the value, not just the HTTP 200. A read that returns the wrong thing did not round-trip.
    if (current.Parameter.Value != "hello, v2")
    {
        throw new InvalidOperationException($"Read back \"{current.Parameter.Value}\", not the value just written.");
    }

    Console.WriteLine($"GetParameter            -> \"{current.Parameter.Value}\" (version {current.Parameter.Version})");
    Console.WriteLine();

    // 4. The gotcha. Each of these is a call the AWS documentation says Parameter Store refuses.
    //    Watch what Floci answers.
    int accepted = 0;
    accepted += await TryAsync("5,000-character value (limit 4,096)", $"{prefix}/big", new string('a', 5000), ParameterType.String, null);
    accepted += await TryAsync("Name starting with ssm (reserved)", $"ssm-floci-labs-{Guid.NewGuid():N}", "x", ParameterType.String, null);
    accepted += await TryAsync("Name with an empty level (//)", $"{prefix}//double", "x", ParameterType.String, null);
    accepted += await TryAsync("SecureString, KMS alias that is not there", $"{prefix}/sealed", "x", ParameterType.SecureString, "alias/floci-labs-does-not-exist");

    Console.WriteLine();
    Console.WriteLine(accepted == 4
        ? "Floci accepted all four. A test that expects a validation error does not get one here, and code\n  that sends an oversized or badly named parameter passes locally and fails against AWS."
        : $"Floci accepted {accepted} of the four. Its validation changed: re-read this lab.");

    async Task<int> TryAsync(string label, string name, string value, ParameterType type, string? keyId)
    {
        made.Add(name);
        try
        {
            await client.PutParameterAsync(new PutParameterRequest { Name = name, Value = value, Type = type, KeyId = keyId });
            Console.WriteLine($"{label,-43} -> accepted");
            return 1;
        }
        catch (AmazonSimpleSystemsManagementException ex)
        {
            Console.WriteLine($"{label,-43} -> refused: {ex.ErrorCode}");
            return 0;
        }
    }
}
finally
{
    // Runs even when a step above throws, so the account is clean for the next run. Deleting a
    // name that was never created is not an error worth stopping for.
    DeleteParametersResponse deleted = await client.DeleteParametersAsync(new DeleteParametersRequest { Names = made });
    Console.WriteLine();
    Console.WriteLine($"DeleteParameters        -> removed {deleted.DeletedParameters?.Count ?? 0}");
}
