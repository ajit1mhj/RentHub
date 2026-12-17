using RentHub.Application.DTOs.Branches;

namespace RentHub.Application.Interfaces;

public interface IBranchService
{
    Task<IReadOnlyList<BranchDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<BranchDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<BranchDto> CreateAsync(
        SaveBranchDto request,
        CancellationToken cancellationToken = default);

    Task<BranchDto?> UpdateAsync(
        Guid id,
        SaveBranchDto request,
        CancellationToken cancellationToken = default);

    Task<DeleteBranchResult> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}