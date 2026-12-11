using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace FloodOnlineReportingTool.Database.Models.Users;

public record Team
{
    public Team(string? id, string? teamName, string? emailAddress, string? description)
    {
        Id = id;
        TeamName = teamName;
        EmailAddress = emailAddress;
        Description = description;
    }

    public string? Id { get; init; }
    public string? TeamName { get; init; }
    public string? EmailAddress { get; init; }
    public string? Description { get; init; }

    [NotMapped]
    public bool UserIsTeamAdmin { get; init; }
}