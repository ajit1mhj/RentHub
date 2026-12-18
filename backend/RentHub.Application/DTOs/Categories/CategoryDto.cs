using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Categories
{
    public record CategoryDto
    (
            Guid Id,
            Guid OrganizationId,
            string Name,
            string? Description

    );
}
