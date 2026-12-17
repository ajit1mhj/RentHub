using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using RentHub.Application.DTOs.Branches;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class BranchService : IBranchService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public BranchService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    private Guid GetOrganizationId()
    {
        return _currentTenant.OrganizationId
            ?? throw new InvalidOperationException(
                "Organization context is missing.");
    }

    // Get all branches
    public async Task<IReadOnlyList<BranchDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        return await _context.Branches
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .OrderBy(x => x.Name)
            .Select(x => new BranchDto(
                x.Id,
                x.OrganizationId,
                x.Name,
                x.Address,
                x.Phone))
            .ToListAsync(cancellationToken);
    }

    // Get branch by ID
    public async Task<BranchDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        return await _context.Branches
            .AsNoTracking()
            .Where(x => x.Id == id &&
                        x.OrganizationId == organizationId)
            .Select(x => new BranchDto(
                x.Id,
                x.OrganizationId,
                x.Name,
                x.Address,
                x.Phone))
            .FirstOrDefaultAsync(cancellationToken);
    }

    // Create branch
    public async Task<BranchDto> CreateAsync(
        SaveBranchDto request,
        CancellationToken cancellationToken = default)
    {
        var branch = new Branch
        {
            Id = Guid.NewGuid(),
            OrganizationId = GetOrganizationId(),
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            Phone = request.Phone?.Trim() ?? string.Empty
        };

        _context.Branches.Add(branch);

        await _context.SaveChangesAsync(cancellationToken);

        return MapToDto(branch);
    }

    // Update branch
    public async Task<BranchDto?> UpdateAsync(
        Guid id,
        SaveBranchDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var branch = await _context.Branches
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId,
                cancellationToken);

        if (branch == null)
            return null;

        branch.Name = request.Name.Trim();
        branch.Address = request.Address.Trim();
        branch.Phone = request.Phone?.Trim() ?? string.Empty;
        branch.UpdatedAtUtc = DateTimeOffset.UtcNow;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        return MapToDto(branch);
    }

    // Delete branch
    public async Task<DeleteBranchResult> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var branch = await _context.Branches
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId,
                cancellationToken);

        if (branch == null)
            return DeleteBranchResult.NotFound;

        var hasAssets = await _context.Assets.AnyAsync(
            x => x.BranchId == id &&
                 x.OrganizationId == organizationId,
            cancellationToken);

        if (hasAssets)
            return DeleteBranchResult.InUse;

        _context.Branches.Remove(branch);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);

            return DeleteBranchResult.Deleted;
        }
        catch (DbUpdateConcurrencyException)
        {
            return DeleteBranchResult.NotFound;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException { Number: 547 })
        {
            return DeleteBranchResult.InUse;
        }
    }

    // Map entity to DTO
    private static BranchDto MapToDto(Branch branch)
    {
        return new BranchDto(
            branch.Id,
            branch.OrganizationId,
            branch.Name,
            branch.Address,
            branch.Phone);
    }
}