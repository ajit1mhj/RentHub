using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Auth;

public record LoginResult(
    Guid UserId,
    Guid OrganizationId,
    string FullName,
    string Email,
    IReadOnlyList<string> Roles,
    Guid TokenVersion
);