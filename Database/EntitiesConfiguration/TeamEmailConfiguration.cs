using FloodOnlineReportingTool.Database.Models.Lookups;
using FloodOnlineReportingTool.Database.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace FloodOnlineReportingTool.Database.EntitiesConfiguration;

internal class TeamEmailConfiguration : IEntityTypeConfiguration<TeamEmail>
{
    public void Configure(EntityTypeBuilder<TeamEmail> builder)
    {
        builder.HasNoKey();

        //builder
        //    .HasData(InitialData.TeamEmailData());
    }
}
