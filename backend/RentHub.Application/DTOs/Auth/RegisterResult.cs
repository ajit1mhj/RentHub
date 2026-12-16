using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Auth;

public record RegisterResult(
    bool Succeeded,
    string[] Errors,
    Guid? UserId = null,
    Guid? OrganizationId = null
);