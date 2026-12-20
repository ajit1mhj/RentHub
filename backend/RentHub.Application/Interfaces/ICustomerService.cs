using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Customers;

namespace RentHub.Application.Interfaces;

public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> GetAllAsync(
        CustomerQueryDto query,
        CancellationToken cancellationToken = default);

    Task<CustomerDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<CustomerResult> CreateAsync(
        SaveCustomerDto request,
        CancellationToken cancellationToken = default);

    Task<CustomerResult> UpdateAsync(
        Guid id,
        SaveCustomerDto request,
        CancellationToken cancellationToken = default);

    Task<CustomerResult> UpdateStatusAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken = default);
}