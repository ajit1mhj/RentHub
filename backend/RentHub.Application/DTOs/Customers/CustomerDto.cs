using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Customers;

public record CustomerDto(
    Guid Id,
    Guid OrganizationId,
    string CustomerCode,
    string FullName,
    string Phone,
    string? Email,
    string? Address,
    string? Notes,
    bool IsActive,
    DateTimeOffset CreatedAtUtc
);