# Route 53 Resolver in .NET: the wait Floci skips

> Create a Route 53 Resolver rule and associate it with a VPC from a single C# file, then disassociate it and delete the rule straight away. On AWS the association stays `DELETING` for a while and that delete is refused, so production code polls. Floci drops the association at once, so a teardown with no wait passes here and fails there. (Floci 2.6.0 does refuse to delete a rule a VPC still uses, as AWS does.)

## What it shows

- Route 53 Resolver from .NET with the official `AWSSDK.Route53Resolver` package, and no Floci-specific library.
- **A rule a VPC still uses cannot be deleted.** Floci 2.6.0 answers `ResourceInUseException`, as AWS does. (Floci 2.1.0 and 2.2.0 deleted it and left the association listed; see `lab/route53resolver-delete-in-use-dotnet`, which is superseded.)
- **Disassociation is instant on Floci.** `DisassociateResolverRule` answers `DELETING`, and `DeleteResolverRule` straight after succeeds. On AWS the association stays `DELETING` for a while and that delete is refused, so the teardown has to poll `ListResolverRuleAssociations` first.
- The lab prints what it saw and says which way it went, so it tells you if Floci changes.

## Stack

- Language / runtime: C# on .NET 10, as a [file-based app](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps) (`dotnet run lab.cs`, no `.csproj`)
- AWS services used: Route 53 Resolver
- NuGet: `AWSSDK.Route53Resolver` 4.0.100.15, pinned in the `#:package` line at the top of `lab.cs`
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

Expected output (ids and names change every run):

```text
CreateResolverRule                         -> rslvr-rr-ec164add55404 SYSTEM corp-bb350afcbd6a.lab.test, COMPLETE
AssociateResolverRule                      -> rslvr-rrassoc-6d716013e4804 vpc-0123456789abcdef0, COMPLETE
DeleteResolverRule, VPC still associated   -> refused: ResourceInUseException
DisassociateResolverRule                   -> DELETING
DeleteResolverRule, straight after         -> accepted (DELETING)

Floci dropped the association at once, so deleting the rule straight after disassociating works.
  On AWS the association stays DELETING for a while and that delete is refused, so a teardown with
  no wait passes here and fails there.

Cleanup -> done
```

Set `FLOCI_ENDPOINT` if your Floci is somewhere else.

## How it works

**The endpoint is `127.0.0.1`, not `localhost`.** `localhost` also resolves to IPv6 `::1`, and a published Docker port only binds IPv4. On Windows, every new connection waits out the dead IPv6 attempt first, which costs about 2 seconds per connection pool.

**Only three lines know about Floci:** `ServiceURL`, the `test`/`test` credentials and `MaxErrorRetry = 0`. The disassociate-then-poll-then-delete order in the `finally` is production code, not a lab workaround. Keep it when you point this at AWS.

**The VPC id is a placeholder.** Floci doesn't check that it exists. Against a real account, put one of your own VPC ids in `VpcId`, or the association step fails.

**It's a `SYSTEM` rule, not a `FORWARD` rule.** A `FORWARD` rule needs an outbound resolver endpoint, and on Floci 2.1.0 no SDK can create one: `CreateResolverEndpoint` answers `InvalidParameterException: IpAddressRequests is required`, but the real API and the SDK send the addresses as `IpAddresses`.

## Try changing...

- Poll `ListResolverRuleAssociations` after the disassociation, the way the gallery sample does, and count the polls. On Floci it returns on the first one.
- Associate the same rule and VPC twice. Floci 2.6.0 accepts it; the AWS API reference says `ResourceExistsException`.

## Author

Glen Souza · built for the **FlociLab** series (Floci is pronounced "floss-see")

- Video: _link to come_
- Blog post: _link to come_
- Full sample, with a Blazor demo page and an integration test, in a .NET Aspire gallery covering Floci's AWS, Azure, GCP and OCI emulators: [github.com/glensouza/flocilab](https://github.com/glensouza/flocilab)
