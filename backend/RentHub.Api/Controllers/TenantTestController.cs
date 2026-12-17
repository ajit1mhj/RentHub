using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using RentHub.Application.Common;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Data;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/tenant-test/branches")]
[Authorize(Roles = AppRoles.Owner)]
public class TenantTestController : ControllerBase
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;
    private readonly IWebHostEnvironment _environment;

    public TenantTestController(
        RentHubDbContext context,
        ICurrentTenant currentTenant,
        IWebHostEnvironment environment)
    {
        _context = context;
        _currentTenant = currentTenant;
        _environment = environment;
    }

    // Create a branch
    [HttpPost]
    public async Task<IActionResult> Create(
        TestBranchDto request)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
            return Unauthorized();

        var branch = new Branch
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId.Value,
            Name = request.Name.Trim(),
            Address = "Test location",
            Phone = string.Empty
        };

        _context.Branches.Add(branch);

        await _context.SaveChangesAsync();

        return Ok(new
        {
            branch.Id,
            branch.Name,
            branch.OrganizationId
        });
    }

    // Get all branches
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var branches = await _context.Branches
            .AsNoTracking()
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.OrganizationId
            })
            .ToListAsync();

        return Ok(branches);
    }

    // Get a specific branch
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var branch = await _context.Branches
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.OrganizationId
            })
            .FirstOrDefaultAsync();

        if (branch == null)
            return NotFound();

        return Ok(branch);
    }
}

public class TestBranchDto
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;
}