using Burrow.Startup.Helpers;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Unit.Helpers;

[TestFixture]
public class InstanceResolverTests
{
    [Test]
    public void BuildResolveEc2InstanceIdByAsgTagsCommand_WithMultipleTags_BuildsExpectedAwsCliArgs()
    {
        var config = TestDataFactory.CreateAsgTagConfig(
            asgTags: new Dictionary<string, string>
            {
                ["Environment"] = "prod",
                ["Service"] = "bastion"
            },
            region: "ap-southeast-2");

        var args = InstanceResolver.BuildResolveEc2InstanceIdByAsgTagsCommand("my-profile", config);

        Assert.That(args, Is.EqualTo(new[]
        {
            "autoscaling",
            "describe-auto-scaling-groups",
            "--filters",
            "Name=tag:Environment,Values=prod",
            "Name=tag:Service,Values=bastion",
            "--query",
            "AutoScalingGroups[].Instances[] | [?LifecycleState=='InService' && HealthStatus=='Healthy'].InstanceId",
            "--region",
            "ap-southeast-2",
            "--profile",
            "my-profile",
            "--output",
            "json"
        }));
    }

    [Test]
    public void BuildResolveEc2InstanceIdByAsgTagsCommand_WithSingleTag_BuildsSingleFilterEntry()
    {
        var config = TestDataFactory.CreateAsgTagConfig(
            asgTags: new Dictionary<string, string> { ["Name"] = "jumpbox" },
            region: "us-east-1");

        var args = InstanceResolver.BuildResolveEc2InstanceIdByAsgTagsCommand("default", config);

        Assert.That(args, Is.EqualTo(new[]
        {
            "autoscaling",
            "describe-auto-scaling-groups",
            "--filters",
            "Name=tag:Name,Values=jumpbox",
            "--query",
            "AutoScalingGroups[].Instances[] | [?LifecycleState=='InService' && HealthStatus=='Healthy'].InstanceId",
            "--region",
            "us-east-1",
            "--profile",
            "default",
            "--output",
            "json"
        }));
    }

    [Test]
    public void BuildResolveEc2InstanceIdByAsgTagsCommand_WithNoTags_EmitsNoFilterValues()
    {
        var config = TestDataFactory.CreateAsgTagConfig(
            asgTags: new Dictionary<string, string>(),
            region: "eu-west-1");

        var args = InstanceResolver.BuildResolveEc2InstanceIdByAsgTagsCommand("dev", config);

        Assert.That(args, Is.EqualTo(new[]
        {
            "autoscaling",
            "describe-auto-scaling-groups",
            "--filters",
            "--query",
            "AutoScalingGroups[].Instances[] | [?LifecycleState=='InService' && HealthStatus=='Healthy'].InstanceId",
            "--region",
            "eu-west-1",
            "--profile",
            "dev",
            "--output",
            "json"
        }));
    }
}
