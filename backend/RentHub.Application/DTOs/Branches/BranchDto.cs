using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Branches
{
    public record BranchDto(
        Guid Id,
        Guid OrganiazationId,
        string Name,
        string Address,
        string Phone);
}
