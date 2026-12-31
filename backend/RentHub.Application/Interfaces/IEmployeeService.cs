using System;
using System.Collections.Generic;

using RentHub.Application.DTOs.Employees;

namespace RentHub.Application.Interfaces;

public interface IEmployeeService
{
    Task<EmployeeResult> CreateAsync(
        CreateEmployeeDto request,
        CancellationToken cancellationToken = default);

    Task<EmployeeResult> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<EmployeeListResult> GetAllAsync(
        EmployeeQueryDto query,
        CancellationToken cancellationToken = default);

    Task<EmployeeResult> UpdateRoleAsync(
    Guid id,
    UpdateEmployeeRoleDto request,
    CancellationToken cancellationToken = default);

    Task<EmployeeResult> UpdateStatusAsync(
    Guid id,
    UpdateEmployeeStatusDto request,
    CancellationToken cancellationToken = default);
    Task<EmployeeResult> InviteAsync(
    InviteEmployeeDto request,
    CancellationToken cancellationToken = default);

    Task<EmployeeResult> ResendInvitationAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> AcceptInvitationAsync(
        AcceptInvitationDto request,
        CancellationToken cancellationToken = default);
}