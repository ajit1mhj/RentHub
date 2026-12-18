using RentHub.Application.DTOs.Categories;

namespace RentHub.Application.Interfaces;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<CategoryDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<CategoryResult> CreateAsync(
        SaveCategoryDto request,
        CancellationToken cancellationToken = default);

    Task<CategoryResult> UpdateAsync(
        Guid id,
        SaveCategoryDto request,
        CancellationToken cancellationToken = default);

    Task<CategoryStatus> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}