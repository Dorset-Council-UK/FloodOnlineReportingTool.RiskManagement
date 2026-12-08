using FloodOnlineReportingTool.Database.Models.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace FloodOnlineReportingTool.Database.EntitiesConfiguration;

internal class UserTeamConfiguration : IEntityTypeConfiguration<UserTeam>
{
    public void Configure(EntityTypeBuilder<UserTeam> builder)
    {
        builder
            .HasKey(ut => new { ut.TeamID, ut.UserID });

        //builder.HasMany(ut => ut.Teams)
        //    .WithOne()
        //    .HasForeignKey("TeamID")
        //    .IsRequired();            
    }
}
