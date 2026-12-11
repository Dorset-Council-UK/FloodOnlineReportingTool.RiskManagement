using FloodOnlineReportingTool.Database.Models.ResultModels;
using FloodOnlineReportingTool.Database.Models.Users;

namespace FloodOnlineReportingTool.RiskManagement.Services;

public interface IUserService
{
    Task<Result<string?>> CreateUserTeam(string groupID, string userID, CancellationToken cancellationToken);

    Task<DeleteResult<string?>> DeleteUserTeam(string groupID, string teamID, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<Team>> GetAllTeams(CancellationToken cancellationToken);

    Task<Team?> GetTeamByID(string teamID, CancellationToken cancellationToken);
    
    Task<IEnumerable<string>> GetTeamsUsers(string teamID, CancellationToken cancellationToken);
    
    Task<IEnumerable<Team>> GetUsersTeams(string userID, CancellationToken cancellationToken);
    
    Task<bool> IsUserAdminOfTeam(string userID, string teamID, CancellationToken cancellationToken);
}