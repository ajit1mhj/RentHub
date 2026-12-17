using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Branches;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = AppRoles.Owner + "," +
                   AppRoles.Manager + "," +
                   AppRoles.Staff + "," +
                   AppRoles.Accountant)]
public class BranchesController : ControllerBase
{
    private readonly IBranchService _branchService;

    public BranchesController(IBranchService branchService)
    {
        _branchService = branchService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        var branches = await _branchService
            .GetAllAsync(cancellationToken);

        return Ok(branches);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var branch = await _branchService
            .GetByIdAsync(id, cancellationToken);

        if (branch == null)
            return NotFound();

        return Ok(branch);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Create(
        SaveBranchDto request,
        CancellationToken cancellationToken)
    {
        var branch = await _branchService
            .CreateAsync(request, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = branch.Id },
            branch);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Update(
        Guid id,
        SaveBranchDto request,
        CancellationToken cancellationToken)
    {
        var branch = await _branchService
            .UpdateAsync(id, request, cancellationToken);

        if (branch == null)
            return NotFound();

        return Ok(branch);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Owner)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _branchService
            .DeleteAsync(id, cancellationToken);

        return result switch
        {
            DeleteBranchResult.Deleted => NoContent(),

            DeleteBranchResult.NotFound => NotFound(),

            DeleteBranchResult.InUse => Conflict(new
            {
                Message = "Branch cannot be deleted because it is in use."
            }),

            _ => StatusCode(500)
        };
    }
}