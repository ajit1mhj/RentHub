using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Customers;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Staff + "," +
    AppRoles.Accountant)]
public class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomersController(
        ICustomerService customerService)
    {
        _customerService = customerService;
    }

    // GET: api/customers
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] CustomerQueryDto query,
        CancellationToken cancellationToken)
    {
        var result = await _customerService.GetAllAsync(
            query,
            cancellationToken);

        return Ok(result);
    }

    // GET: api/customers/{id}
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var customer = await _customerService.GetByIdAsync(
            id,
            cancellationToken);

        if (customer == null)
        {
            return NotFound(new
            {
                message = "Customer not found."
            });
        }

        return Ok(customer);
    }

    // POST: api/customers
    [HttpPost]
    [Authorize(Roles =
        AppRoles.Owner + "," +
        AppRoles.Manager + "," +
        AppRoles.Staff)]
    public async Task<IActionResult> Create(
        [FromBody] SaveCustomerDto request,
        CancellationToken cancellationToken)
    {
        var result = await _customerService.CreateAsync(
            request,
            cancellationToken);

        if (result.Status == CustomerOperationStatus.Success &&
            result.Customer != null)
        {
            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Customer.Id },
                result.Customer);
        }

        return ToResponse(result);
    }

    // PUT: api/customers/{id}
    [HttpPut("{id:guid}")]
    [Authorize(Roles =
        AppRoles.Owner + "," +
        AppRoles.Manager + "," +
        AppRoles.Staff)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] SaveCustomerDto request,
        CancellationToken cancellationToken)
    {
        var result = await _customerService.UpdateAsync(
            id,
            request,
            cancellationToken);

        return ToResponse(result);
    }

    // PATCH: api/customers/{id}/status
    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles =
        AppRoles.Owner + "," +
        AppRoles.Manager)]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        [FromBody] UpdateCustomerStatusDto request,
        CancellationToken cancellationToken)
    {
        if (request.IsActive is not bool isActive)
        {
            return BadRequest(new
            {
                message = "Customer status is required."
            });
        }

        var result = await _customerService.UpdateStatusAsync(
            id,
            isActive,
            cancellationToken);

        return ToResponse(result);
    }

    private IActionResult ToResponse(CustomerResult result)
    {
        return result.Status switch
        {
            CustomerOperationStatus.Success =>
                Ok(result.Customer),

            CustomerOperationStatus.NotFound =>
                NotFound(new
                {
                    message = "Customer not found."
                }),

            CustomerOperationStatus.DuplicateCode =>
                Conflict(new
                {
                    message = "Customer code already exists."
                }),

            _ => StatusCode(500)
        };
    }
}