using FloodOnlineReportingTool.Database.Models.ResultModels;
using FloodOnlineReportingTool.Database.Models.Users;

namespace FloodOnlineReportingTool.Database.Repositories;

public interface IUserRepository
{
    Task<Result<UserTeam?>> CreateUserTeam(UserTeam userTeam, CancellationToken cancellationToken);

    Task<DeleteResult<UserTeam>> DeleteUserTeam(string userID, Guid teamID, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<Team>> GetAllTeams(CancellationToken cancellationToken);

    Task<Team?> GetTeamByID(Guid teamID, CancellationToken cancellationToken);

    /// <summary>
    /// Get all the users in a team.
    /// </summary>
    /// <param name="teamID"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<IEnumerable<string>> GetTeamsUsers(Guid teamID, CancellationToken cancellationToken);

    /// <summary>
    /// Returns whether or not the specified user belongs to a specified team and has admnistrator access to that team.
    /// </summary>
    /// <param name="userID"></param>
    /// <param name="teamID"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<bool> IsUserAdminOfTeam(string userID, Guid teamID, CancellationToken cancellationToken);

    /// <summary>
    /// Get the teams to which a user belongs.
    /// </summary>
    /// <param name="userID"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<IEnumerable<Team>> GetUsersTeams(string userID, CancellationToken cancellationToken);
}