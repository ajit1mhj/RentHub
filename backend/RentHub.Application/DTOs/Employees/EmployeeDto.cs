using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Employees;

public record EmployeeDto(
    Guid Id,
    Guid OrganizationId,
    string FullName,
    string Email,
    bool IsActive,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAtUtc,
    bool IsInvitationPending = false
);