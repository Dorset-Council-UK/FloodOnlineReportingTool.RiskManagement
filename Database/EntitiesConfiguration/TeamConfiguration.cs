using FloodOnlineReportingTool.Database.Models.Users;
using FloodOnlineReportingTool.Database.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace FloodOnlineReportingTool.Database.EntitiesConfiguration;

internal class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        //builder
        //    .Property(t => t.Id)
        //    .ValueGeneratedNever();

        builder.HasKey(t => t.Id);

        builder.HasIndex(t => t.TeamName)
            .IsUnique();

        builder
            .ToTable(o => o.HasComment("Teams to which users can belong"));

        //builder.ToTable("Lk_FloodProblems");
        //builder
        //    .Property(o => o.Id)
        //    .ValueGeneratedNever();

        //builder
        //    .ToTable(o => o.HasComment("All possible flood problems and their user friendly descriptions"));

        //builder
        //    .HasData(InitialData.FloodProblemData());
    }
}