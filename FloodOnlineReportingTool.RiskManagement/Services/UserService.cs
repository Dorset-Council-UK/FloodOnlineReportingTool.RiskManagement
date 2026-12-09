using FloodOnlineReportingTool.Database.Models.ResultModels;
using FloodOnlineReportingTool.Database.Models.Users;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.Graph;
using Microsoft.Graph.Me.GetMemberGroups;

namespace FloodOnlineReportingTool.RiskManagement.Services;

public class UserService(GraphServiceClient graphServiceClient) : IUserService
{
    private Action<Microsoft.Kiota.Abstractions.RequestConfiguration<Microsoft.Graph.Groups.GroupsRequestBuilder.GroupsRequestBuilderGetQueryParameters>>? RequestConfiguration()
        => (requestConfiguration) =>
        {
            //requestConfiguration.QueryParameters.Filter = "hasMembersWithLicenseErrors eq true";
            requestConfiguration.QueryParameters.Select = new string[] { "id", "displayName", "mail", "description" };
        };

    private async Task<IReadOnlyCollection<Team>> GetTeams(CancellationToken cancellationToken, string? requestConfigurationFilter = null)
    {
        Microsoft.Graph.Models.GroupCollectionResponse? groups = await graphServiceClient.Groups.GetAsync(RequestConfiguration(), cancellationToken: cancellationToken);
        return groups?.Value?.Select(x => new Team(x.Id, x.DisplayName, x.Mail, x.Description)).ToList() ?? [];
    }


    public async Task<IReadOnlyCollection<Team>> GetAllTeams(CancellationToken cancellationToken)
    {
        return await GetTeams(cancellationToken);
    }


    public async Task<IEnumerable<Team>> GetUsersTeams(string userID, CancellationToken cancellationToken)
    {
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

        return [new Team("123", "Team 1", "admin@team1.com", "a test team") with { UserIsTeamAdmin = true },
                new Team("456", "Team 2", "admin@team2.com", "another test team") with { UserIsTeamAdmin = false } ];
    }


    public async Task<Team?> GetTeamByID(string teamID, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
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
        //await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        //IQueryable<string> usersTeams = context.UserTeams
        //    .Where(ut => ut.TeamID == teamID)
        //    .Select(ut2 => ut2.UserID);

        ////TODO: May want to return something more than this (using MS Graph?).
        //return await usersTeams
        //    .ToListAsync(cancellationToken);

        return ["Alice Andrews", "Bob Brown"];
    }


    public async Task<Result<UserTeam?>> CreateUserTeam(UserTeam userTeam, CancellationToken cancellationToken)
    {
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


    public async Task<DeleteResult<UserTeam>> DeleteUserTeam(string userID, string teamID, CancellationToken cancellationToken)
    {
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
