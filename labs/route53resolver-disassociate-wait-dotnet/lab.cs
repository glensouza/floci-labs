#:package AWSSDK.Route53Resolver@4.0.100.15

// AWS Route 53 Resolver against Floci, with the official AWS SDK for .NET and nothing else.
// Run it with: dotnet run lab.cs
//
// Creates a SYSTEM forwarding rule, associates it with a VPC, disassociates it and deletes the rule
// straight away, without waiting. On real AWS the association sits in DELETING for a while, and a
// delete before it goes is refused with ResourceInUseException, so production code has to poll.
// Floci drops the association at once, so a missing wait never fails here. The lab also tries the
// delete while the VPC is still associated, which Floci 2.6.0 refuses, as AWS does. The lab prints
// what this Floci answered, so it tells you if that ever changes.
// The Floci-specific lines are the endpoint, the dummy credentials and MaxErrorRetry.

using Amazon.Route53Resolver;
using Amazon.Route53Resolver.Model;
using Amazon.Runtime;

// 127.0.0.1, not localhost: localhost also resolves to ::1, a published Docker port binds IPv4
// only, and on Windows every new connection waits out a dead IPv6 attempt first (~2 s).
string endpoint = (Environment.GetEnvironmentVariable("FLOCI_ENDPOINT") ?? "http://127.0.0.1:4566").TrimEnd('/');

// Floci parses SigV4 but does not verify it, so any well-formed pair works. MaxErrorRetry = 0
// makes a stopped emulator fail fast instead of retrying for ~8 s; against real AWS, keep retries.
BasicAWSCredentials credentials = new BasicAWSCredentials("test", "test");
using AmazonRoute53ResolverClient resolver = new AmazonRoute53ResolverClient(credentials, new AmazonRoute53ResolverConfig { ServiceURL = endpoint, AuthenticationRegion = "us-east-1", MaxErrorRetry = 0 });

// Floci does not check that the VPC exists; real AWS does, so against a real account put one of
// yours here. .test is reserved (RFC 2606), so the rule can never shadow a real domain.
const string VpcId = "vpc-0123456789abcdef0";
string run = Guid.NewGuid().ToString("N")[..12];

string? ruleId = null;
bool associated = false;
bool ruleDeleted = false;

Console.WriteLine($"Floci endpoint: {endpoint}");
Console.WriteLine();

try
{
    CreateResolverRuleResponse rule = await resolver.CreateResolverRuleAsync(new CreateResolverRuleRequest
    {
        CreatorRequestId = run,
        Name = $"lab-{run}",
        RuleType = RuleTypeOption.SYSTEM,
        DomainName = $"corp-{run}.lab.test",
    });
    ruleId = rule.ResolverRule.Id;
    Console.WriteLine($"{"CreateResolverRule",-42} -> {ruleId} {rule.ResolverRule.RuleType} {rule.ResolverRule.DomainName}, {rule.ResolverRule.Status}");

    associated = true;
    AssociateResolverRuleResponse association = await resolver.AssociateResolverRuleAsync(new AssociateResolverRuleRequest { ResolverRuleId = ruleId, VPCId = VpcId });
    Console.WriteLine($"{"AssociateResolverRule",-42} -> {association.ResolverRuleAssociation.Id} {VpcId}, {association.ResolverRuleAssociation.Status}");

    // The call production code must never make: the VPC is still using the rule. AWS refuses it.
    string whileAssociated;
    try
    {
        await resolver.DeleteResolverRuleAsync(new DeleteResolverRuleRequest { ResolverRuleId = ruleId });
        ruleDeleted = true;
        whileAssociated = "accepted";
    }
    catch (ResourceInUseException ex)
    {
        whileAssociated = $"refused: {ex.ErrorCode}";
    }

    Console.WriteLine($"{"DeleteResolverRule, VPC still associated",-42} -> {whileAssociated}");

    if (!ruleDeleted)
    {
        DisassociateResolverRuleResponse gone = await resolver.DisassociateResolverRuleAsync(new DisassociateResolverRuleRequest { ResolverRuleId = ruleId, VPCId = VpcId });
        associated = false;
        Console.WriteLine($"{"DisassociateResolverRule",-42} -> {gone.ResolverRuleAssociation.Status}");

        // No wait. On AWS the association is still DELETING here and this delete is refused.
        string straightAfter;
        try
        {
            DeleteResolverRuleResponse deleted = await resolver.DeleteResolverRuleAsync(new DeleteResolverRuleRequest { ResolverRuleId = ruleId });
            ruleDeleted = true;
            straightAfter = $"accepted ({deleted.ResolverRule.Status})";
        }
        catch (ResourceInUseException ex)
        {
            straightAfter = $"refused: {ex.ErrorCode}";
        }

        Console.WriteLine($"{"DeleteResolverRule, straight after",-42} -> {straightAfter}");
        Console.WriteLine();

        Console.WriteLine(ruleDeleted
            ? "Floci dropped the association at once, so deleting the rule straight after disassociating works.\n  On AWS the association stays DELETING for a while and that delete is refused, so a teardown with\n  no wait passes here and fails there."
            : "Floci refused the delete straight after the disassociation, as AWS does. It has changed: this lab's gotcha is gone.");
    }
}
finally
{
    Console.WriteLine();

    if (ruleId is not null && associated)
    {
        await resolver.DisassociateResolverRuleAsync(new DisassociateResolverRuleRequest { ResolverRuleId = ruleId, VPCId = VpcId });
    }

    if (ruleId is not null && !ruleDeleted)
    {
        // Production code waits for the association to go first; poll the way it must.
        DateTime started = DateTime.UtcNow;
        while ((await AssociationsAsync(ruleId)).Count != 0 && DateTime.UtcNow - started < TimeSpan.FromSeconds(60))
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        await resolver.DeleteResolverRuleAsync(new DeleteResolverRuleRequest { ResolverRuleId = ruleId });
    }

    Console.WriteLine("Cleanup -> done");
}

async Task<List<ResolverRuleAssociation>> AssociationsAsync(string id)
{
    ListResolverRuleAssociationsResponse response = await resolver.ListResolverRuleAssociationsAsync(new ListResolverRuleAssociationsRequest
    {
        Filters = [new Filter { Name = "ResolverRuleId", Values = [id] }],
    });

    return (response.ResolverRuleAssociations ?? []).FindAll(a => a.VPCId == VpcId && a.ResolverRuleId == id);
}
