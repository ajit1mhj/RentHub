using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Employees;
using RentHub.Application.Interfaces;
using Microsoft.AspNetCore.RateLimiting;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/employees")]
[Authorize(Roles = AppRoles.Owner)]
public class EmployeesController : ControllerBase
{
    private readonly IEmployeeService _employeeService;
    private readonly IWebHostEnvironment _environment;

    public EmployeesController(
        IEmployeeService employeeService,
        IWebHostEnvironment environment)
    {
        _employeeService = employeeService;
        _environment = environment;
    }
    // CREATE EMPLOYEE
    // POST: api/employees
   

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateEmployeeDto request,
        CancellationToken cancellationToken)
    {
        // Initial-password provisioning is for
        // local development only

        if (!_environment.IsDevelopment())
        {
            return StatusCode(403, new
            {
                message =
                    "Employee invitation setup is required."
            });
        }

        var result = await _employeeService.CreateAsync(
            request,
            cancellationToken);

        if (result.Status ==
            EmployeeOperationStatus.Success)
        {
            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Employee!.Id },
                result.Employee);
        }

        return HandleResult(result);
    }

    // GET EMPLOYEE BY ID
    // GET: api/employees/{id}

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _employeeService.GetByIdAsync(
            id,
            cancellationToken);

        return HandleResult(result);
    }

    // HANDLE RESULT

    private IActionResult HandleResult(
        EmployeeResult result)
    {
        return result.Status switch
        {
            EmployeeOperationStatus.Success =>
                Ok(result.Employee),

            EmployeeOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message,
                    errors = result.Errors
                }),

            EmployeeOperationStatus.DuplicateAccount =>
                Conflict(new
                {
                    message = result.Message
                }),

            EmployeeOperationStatus.NotFound =>
                NotFound(new
                {
                    message = "Employee not found."
                }),

            EmployeeOperationStatus.Unauthorized =>
                Unauthorized(),

            EmployeeOperationStatus.Forbidden =>
                Forbid(),

            EmployeeOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            EmployeeOperationStatus.RoleUnavailable =>
                StatusCode(503, new
                {
                    message = result.Message
                }),

            _ => StatusCode(500)
        };
    }

    // GET: api/employees

    [HttpGet]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetAll(
        [FromQuery] EmployeeQueryDto query,
        CancellationToken cancellationToken)
    {
        var result = await _employeeService.GetAllAsync(
            query,
            cancellationToken);

        return result.Status switch
        {
            EmployeeOperationStatus.Success =>
                Ok(result.Employees),

            EmployeeOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            EmployeeOperationStatus.Unauthorized =>
                Unauthorized(),

            EmployeeOperationStatus.Forbidden =>
                Forbid(),

            _ => StatusCode(500)
        };
    }

    // PATCH: api/employees/{id}/role

    [HttpPatch("{id:guid}/role")]
    public async Task<IActionResult> UpdateRole(
        Guid id,
        UpdateEmployeeRoleDto request,
        CancellationToken cancellationToken)
    {
        var result = await _employeeService.UpdateRoleAsync(
            id,
            request,
            cancellationToken);

        return HandleResult(result);
    }

    // PATCH: api/employees/{id}/status

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        UpdateEmployeeStatusDto request,
        CancellationToken cancellationToken)
    {
        var result = await _employeeService.UpdateStatusAsync(
            id,
            request,
            cancellationToken);

        return HandleResult(result);
    }

    // POST: api/employees/invite

    [HttpPost("invite")]
    [EnableRateLimiting("AccountRecovery")]
    public async Task<IActionResult> Invite(
        InviteEmployeeDto request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return StatusCode(503);
        }

        var result = await _employeeService.InviteAsync(
            request,
            cancellationToken);

        if (result.Status == EmployeeOperationStatus.Success)
        {
            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Employee!.Id },
                new
                {
                    employee = result.Employee,
                    message = result.Message
                });
        }

        return HandleResult(result);
    }

    // POST: api/employees/{id}/resend-invitation

    [HttpPost("{id:guid}/resend-invitation")]
    [EnableRateLimiting("AccountRecovery")]
    public async Task<IActionResult> ResendInvitation(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return StatusCode(503);
        }

        var result =
            await _employeeService.ResendInvitationAsync(
                id,
                cancellationToken);

        if (result.Status == EmployeeOperationStatus.Success)
        {
            return Ok(new
            {
                employee = result.Employee,
                message = result.Message
            });
        }

        return HandleResult(result);
    }
}