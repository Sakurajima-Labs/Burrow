using Burrow.Startup.Models;

namespace Burrow.Startup.Helpers;

public static class InstanceResolver
{
    
    public static string[] BuildResolveEc2InstanceIdByAsgTagsCommand(string selectedAwsProfile, SsmConnectionConfiguration config)
    {
        var filterString = config.AsgTags.Select(tag => $"Name=tag:{tag.Key},Values={tag.Value}");
        
        return
        [
            "autoscaling",
            "describe-auto-scaling-groups",
            "--filters", ..filterString,
            "--query", "AutoScalingGroups[].Instances[] | [?LifecycleState=='InService' && HealthStatus=='Healthy'].InstanceId",
            "--region", config.Region,
            "--profile", selectedAwsProfile,
            "--output", "json"
        ];
    }
}