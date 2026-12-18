using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using RentHub.Application.DTOs.Categories;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class CategoryService : ICategoryService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public CategoryService(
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

    // Get all categories
    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        return await _context.Categories
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .OrderBy(x => x.Name)
            .Select(x => new CategoryDto(
                x.Id,
                x.OrganizationId,
                x.Name,
                x.Description))
            .ToListAsync(cancellationToken);
    }

    // Get category by ID
    public async Task<CategoryDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        return await _context.Categories
            .AsNoTracking()
            .Where(x => x.Id == id &&
                        x.OrganizationId == organizationId)
            .Select(x => new CategoryDto(
                x.Id,
                x.OrganizationId,
                x.Name,
                x.Description))
            .FirstOrDefaultAsync(cancellationToken);
    }

    // Create category
    public async Task<CategoryResult> CreateAsync(
        SaveCategoryDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();
        var name = request.Name.Trim();

        var exists = await _context.Categories.AnyAsync(
            x => x.OrganizationId == organizationId &&
                 x.Name == name,
            cancellationToken);

        if (exists)
            return new CategoryResult(CategoryStatus.DuplicateName);

        var category = new Category
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            Name = name,
            Description = request.Description?.Trim()
        };

        _context.Categories.Add(category);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 })
        {
            return new CategoryResult(CategoryStatus.DuplicateName);
        }

        return new CategoryResult(
            CategoryStatus.Success,
            MapToDto(category));
    }

    // Update category
    public async Task<CategoryResult> UpdateAsync(
        Guid id,
        SaveCategoryDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var category = await _context.Categories
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId,
                cancellationToken);

        if (category == null)
            return new CategoryResult(CategoryStatus.NotFound);

        var name = request.Name.Trim();

        var duplicateExists = await _context.Categories.AnyAsync(
            x => x.OrganizationId == organizationId &&
                 x.Name == name &&
                 x.Id != id,
            cancellationToken);

        if (duplicateExists)
            return new CategoryResult(CategoryStatus.DuplicateName);

        category.Name = name;
        category.Description = request.Description?.Trim();
        category.UpdatedAtUtc = DateTimeOffset.UtcNow;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CategoryResult(CategoryStatus.NotFound);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 })
        {
            return new CategoryResult(CategoryStatus.DuplicateName);
        }

        return new CategoryResult(
            CategoryStatus.Success,
            MapToDto(category));
    }

    // Delete category
    public async Task<CategoryStatus> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var category = await _context.Categories
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId,
                cancellationToken);

        if (category == null)
            return CategoryStatus.NotFound;

        var hasAssets = await _context.Assets.AnyAsync(
            x => x.CategoryId == id &&
                 x.OrganizationId == organizationId,
            cancellationToken);

        if (hasAssets)
            return CategoryStatus.InUse;

        _context.Categories.Remove(category);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);

            return CategoryStatus.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            return CategoryStatus.NotFound;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException { Number: 547 })
        {
            return CategoryStatus.InUse;
        }
    }

    private static CategoryDto MapToDto(Category category)
    {
        return new CategoryDto(
            category.Id,
            category.OrganizationId,
            category.Name,
            category.Description);
    }
}