using FloodOnlineReportingTool.Database.DbContexts;
using FloodOnlineReportingTool.Database.Models.Users;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace FloodOnlineReportingTool.Database.Repositories;

public class UserRepository(IDbContextFactory<RiskManagementDbContext> contextFactory)
{
    public async Task<Team?> Get(Guid savedSearchId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.SavedSearches
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .FirstOrDefaultAsync(s => s.Id == savedSearchId, cancellationToken);
    }
}
