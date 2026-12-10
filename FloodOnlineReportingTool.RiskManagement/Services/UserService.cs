using FloodOnlineReportingTool.Database.Models.ResultModels;
using FloodOnlineReportingTool.Database.Models.Users;
using FloodOnlineReportingTool.RiskManagement.Authorization;
using FloodOnlineReportingTool.RiskManagement.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.Graph;
using Microsoft.Graph.Me.GetMemberGroups;
using System.Collections.Immutable;

namespace FloodOnlineReportingTool.RiskManagement.Services;

public class UserService(GraphServiceClient graphServiceClient) : IUserService
{
    [Authorize(Policy = PolicyNames.GroupsRead)]
    private async Task<Microsoft.Graph.Models.GroupCollectionResponse?> GetGroups(CancellationToken cancellationToken, string? requestConfigurationFilter = null)
    {
        return await graphServiceClient.Groups.GetAsync((requestConfiguration) =>
        {
            requestConfiguration.QueryParameters.Filter = requestConfigurationFilter; // "hasMembersWithLicenseErrors eq true";
            requestConfiguration.QueryParameters.Select = ["id", "displayName", "mail", "description"];
        }, cancellationToken: cancellationToken);
    }

    private async Task<Microsoft.Graph.Models.Group?> GetGroupByID(string groupID, CancellationToken cancellationToken)
    {
        var groups = await GetGroups(cancellationToken, $"id eq {groupID}");
        return groups?.Value?.FirstOrDefault();
    }

    //private async Task<IReadOnlyCollection<Team>> GetTeams(CancellationToken cancellationToken, string? requestConfigurationFilter = null)
    //{
    //    var groups = await GetGroups(cancellationToken, requestConfigurationFilter);
    //    return [.. groups.ToTeams()];
    //}    

    public async Task<IReadOnlyCollection<Team>> GetAllTeams(CancellationToken cancellationToken)
    {
        var groups = await GetGroups(cancellationToken);
        return [.. groups.ToTeams()];
    }


    public async Task<IEnumerable<Team>> GetUsersTeams(string userID, CancellationToken cancellationToken)
    {
        var groups = await GetGroups(cancellationToken);
        return [.. groups.ToTeams()];
        //await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        //IQueryable<UserTeam> usersTeams = context.UserTeams
        //    .Where(ut => ut.UserID == userID);

        //IQueryable<Team> teamsWithoutAdminSet = context.Teams
        //    .Where(t => usersTeams.Select(ut => ut.TeamID).Contains(t.Id));

        //List<Team> teams = [];
        //foreach (var team in teamsWithoutAdminSet)
        //{
        //    teams.Add(team with { UserIsTeamAdmin = usersTeams.First(ut => ut.TeamID == team.Id ).IsAdmin });
        //}

        //return teams;

        //return [new Team("123", "Team 1", "admin@team1.com", "a test team") with { UserIsTeamAdmin = true },
        //        new Team("456", "Team 2", "admin@team2.com", "another test team") with { UserIsTeamAdmin = false } ];
    }


    public async Task<Team?> GetTeamByID(string teamID, CancellationToken cancellationToken)
    {
        var groups = await GetGroups(cancellationToken);
        return groups.ToTeam();
        //await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        //return await context.Teams
        //    .FirstOrDefaultAsync(t => t.Id == teamID);
        //return new Team(new Guid(), "Team 1", "admin@team1.com", "a test team") with { UserIsTeamAdmin = true };
    }


    public async Task<bool> IsUserAdminOfTeam(string userID, string teamID, CancellationToken cancellationToken)
    {
        //await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        //return context.UserTeams.ToList()
        //    .Any(ut => ut.UserID.Equals(userID) && ut.TeamID == teamID && ut.IsAdmin);
        return true;
    }


    public async Task<IEnumerable<string>> GetTeamsUsers(string teamID, CancellationToken cancellationToken)
    {
        //var g = await GetGroup(cancellationToken, teamID);
        //g.Members.First()
        //await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        //IQueryable<string> usersTeams = context.UserTeams
        //    .Where(ut => ut.TeamID == teamID)
        //    .Select(ut2 => ut2.UserID);

        ////TODO: May want to return something more than this (using MS Graph?).
        //return await usersTeams
        //    .ToListAsync(cancellationToken);

        return ["Alice Andrews", "Bob Brown"];
    }


    public async Task<Result<string?>> CreateUserTeam(string groupID, string userID, CancellationToken cancellationToken)
    {
        var group = await GetGroupByID(groupID, cancellationToken);
        var x = graphServiceClient.Users.GetAsync()
        group.Members.Add
        throw new NotImplementedException();
        //await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        //UserTeam? existingUserTeam = await context.UserTeams
        //    .AsNoTracking()
        //    .FirstOrDefaultAsync(ut => ut.UserID == userTeam.UserID && ut.TeamID == userTeam.TeamID, cancellationToken);

        //if (existingUserTeam is not null)
        //{
        //    return Result<UserTeam?>.Failure([$"The user with ID '{userTeam.UserID}' already belongs to the team with ID '{userTeam.TeamID}'."]);
        //}

        //context.UserTeams.Add(userTeam);
        //await context.SaveChangesAsync(cancellationToken);

        //return Result<UserTeam?>.Success(userTeam);
    }


    public async Task<DeleteResult<string?>> DeleteUserTeam(string groupID, string teamID, CancellationToken cancellationToken)
    {
        var group = await GetGroupByID(groupID, cancellationToken);
        throw new NotImplementedException();
        //await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        //UserTeam? existingUserTeam = await context.UserTeams
        //    .FirstOrDefaultAsync(ut => ut.UserID == userID && ut.TeamID == teamID, cancellationToken);

        //if (existingUserTeam is null)
        //{
        //    return DeleteResult<UserTeam>.Failure([$"An error occurred deleting the user with ID '{userID}' from the team with ID '{teamID}'."]);
        //}

        //context.UserTeams.Remove(existingUserTeam);
        //await context.SaveChangesAsync(cancellationToken);

        //return DeleteResult<UserTeam>.Success();
    }
}
