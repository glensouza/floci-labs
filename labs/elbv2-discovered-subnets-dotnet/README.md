# ELB v2 in .NET: the default subnets Floci no longer names

> Create an Application Load Balancer from a single C# file. It needs subnets in two Availability Zones, and subnet ids live in EC2. Through Floci 2.5.0 the default VPC's subnets had fixed names (`subnet-default-us-east-1-a`), so a lab could name them; Floci 2.6.0 gave them hex ids, so the lab now asks EC2's wire API with one raw `DescribeSubnets` POST, no second SDK package. Floci then validates the list like AWS: a made-up id, one subnet and no subnets are all refused.

## What it shows

- Elastic Load Balancing v2 from .NET with the official `AWSSDK.ElasticLoadBalancingV2` package, and no Floci-specific library.
- **The default subnets have hex ids on Floci 2.6.0.** The lab finds them with a form-encoded `DescribeSubnets` POST whose credential scope names `ec2`. The old `subnet-default-<region>-a` names no longer exist. (See `lab/elbv2-subnets-without-ec2-dotnet`, which is superseded.)
- **Floci validates subnets like AWS:** a made-up id answers `SubnetNotFound`, and one subnet or none answers `ValidationError` ("At least two subnets in two different Availability Zones must be specified"). (Floci 2.1.0 accepted a load balancer with no subnets.)
- The lab prints what it saw and says which way it went, so it tells you if Floci changes.

## Stack

- Language / runtime: C# on .NET 10, as a [file-based app](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps) (`dotnet run lab.cs`, no `.csproj`)
- AWS services used: Elastic Load Balancing v2 (Application Load Balancer)
- NuGet: `AWSSDK.ElasticLoadBalancingV2` 4.0.101.11, pinned in the `#:package` line at the top of `lab.cs`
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
CreateLoadBalancer (found subnets  ) -> provisioning, VPC 'vpc-fb39587624bc3ffaa', zones [us-east-1a, us-east-1b]
CreateLoadBalancer (made-up subnets) -> refused: SubnetNotFound: The subnet ID 'subnet-0000000000000dead' does not exist
CreateLoadBalancer (one subnet     ) -> refused: ValidationError: At least two subnets in two different Availability Zones must be specified
CreateLoadBalancer (no subnets     ) -> refused: ValidationError: At least two subnets in two different Availability Zones must be specified

A load balancer in the two subnets DescribeSubnets listed works. The old deterministic names
  (subnet-default-<region>-a) no longer exist on Floci 2.6.0, so list them instead of naming them.
Floci validates subnets like AWS: an unknown id and a single zone are both refused.
A load balancer with no subnets was refused, as AWS refuses it.

Cleanup -> 1 load balancer(s) deleted
```

Set `FLOCI_ENDPOINT` if your Floci is somewhere else.

## How it works

**The endpoint is `127.0.0.1`, not `localhost`.** `localhost` also resolves to IPv6 `::1`, and a published Docker port only binds IPv4. On Windows, every new connection waits out the dead IPv6 attempt first, which costs about 2 seconds per connection pool.

**Only three lines know about Floci:** `ServiceURL`, the `test`/`test` credentials and `MaxErrorRetry = 0`. Then there's the subnet list, which is Floci's by necessity. That's the part to swap when the same code moves to AWS.

**Why not just call EC2?** In a real application that is the right move, and it costs one more package, `AWSSDK.EC2`. This lab keeps to one package to show that the load balancer itself needs nothing but ids, and to make it obvious which lines change for AWS.

**Cleanup is in a `finally`.** Every load balancer the run created is deleted, whichever cases succeeded.

## Author

Glen Souza · built for the **FlociLab** series (Floci is pronounced "floss-see")

- Video: _link to come_
- Blog post: _link to come_
- Full sample, with a listener, a listener rule, a target group and a Blazor demo page, in a .NET Aspire gallery covering Floci's AWS, Azure, GCP and OCI emulators: [github.com/glensouza/flocilab](https://github.com/glensouza/flocilab)
