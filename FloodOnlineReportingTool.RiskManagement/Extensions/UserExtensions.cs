using FloodOnlineReportingTool.Database.Models.Users;

namespace FloodOnlineReportingTool.RiskManagement.Extensions;

public static class UserExtensions
{
    public static IEnumerable<Team> ToTeams(this Microsoft.Graph.Models.GroupCollectionResponse? groups)
    {
        return groups?.Value?
            .Select(x => x.ToTeam())
            ?? [];
    }

    public static Team? ToTeam(this Microsoft.Graph.Models.GroupCollectionResponse? groups)
    {
        return groups?.Value?
            .FirstOrDefault()?
            .ToTeam()
            ?? null;
    }

    private static Team ToTeam(this Microsoft.Graph.Models.Group group)
    {
        return new(group.Id, group.DisplayName, group.Mail, group.Description);
    }
}
