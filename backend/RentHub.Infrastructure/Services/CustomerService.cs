using System;
using System.Collections.Generic;
using System.Text;
using System.Linq.Expressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Customers;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class CustomerService : ICustomerService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public CustomerService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    private Guid GetOrganizationId()
    {
        return _currentTenant.OrganizationId
            ?? throw new UnauthorizedAccessException(
                "Organization context is missing.");
    }

    private IQueryable<Customer> TenantCustomers()
    {
        var organizationId = GetOrganizationId();

        return _context.Customers.Where(
            x => x.OrganizationId == organizationId);
    }

    // Convert entity to DTO
    private static readonly Expression<Func<Customer, CustomerDto>>
        Projection = x => new CustomerDto(
            x.Id,
            x.OrganizationId,
            x.CustomerCode,
            x.FullName,
            x.Phone,
            x.Email,
            x.Address,
            x.Notes,
            x.IsActive,
            x.CreatedAtUtc
        );

    private static readonly Func<Customer, CustomerDto>
        MapToDto = Projection.Compile();

    // GET ALL CUSTOMERS
    public async Task<PagedResult<CustomerDto>> GetAllAsync(
        CustomerQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var customers = TenantCustomers().AsNoTracking();

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        // Search
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();

            customers = customers.Where(x =>
                x.FullName.Contains(search) ||
                x.CustomerCode.Contains(search) ||
                x.Phone.Contains(search) ||
                (x.Email != null && x.Email.Contains(search)));
        }

        // Filter by status
        if (query.IsActive.HasValue)
        {
            customers = customers.Where(
                x => x.IsActive == query.IsActive.Value);
        }

        var totalCount = await customers.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<CustomerDto>(
                Array.Empty<CustomerDto>(),
                page,
                pageSize,
                totalCount);
        }

        // Pagination
        var items = await customers
            .OrderBy(x => x.FullName)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerDto>(
            items,
            page,
            pageSize,
            totalCount);
    }

    // GET CUSTOMER BY ID
    public async Task<CustomerDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await TenantCustomers()
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(Projection)
            .FirstOrDefaultAsync(cancellationToken);
    }

    // CREATE CUSTOMER
    public async Task<CustomerResult> CreateAsync(
        SaveCustomerDto request,
        CancellationToken cancellationToken = default)
    {
        var customerCode = request.CustomerCode
            .Trim()
            .ToUpperInvariant();

        var exists = await TenantCustomers().AnyAsync(
            x => x.CustomerCode == customerCode,
            cancellationToken);

        if (exists)
        {
            return new CustomerResult(
                CustomerOperationStatus.DuplicateCode);
        }

        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            OrganizationId = GetOrganizationId(),
            IsActive = true
        };

        ApplyDetails(customer, request);

        _context.Customers.Add(customer);

        return await SaveAsync(
            customer,
            cancellationToken);
    }

    // UPDATE CUSTOMER
    public async Task<CustomerResult> UpdateAsync(
        Guid id,
        SaveCustomerDto request,
        CancellationToken cancellationToken = default)
    {
        var customer = await TenantCustomers()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (customer == null)
        {
            return new CustomerResult(
                CustomerOperationStatus.NotFound);
        }

        var customerCode = request.CustomerCode
            .Trim()
            .ToUpperInvariant();

        var exists = await TenantCustomers().AnyAsync(
            x => x.CustomerCode == customerCode &&
                 x.Id != id,
            cancellationToken);

        if (exists)
        {
            return new CustomerResult(
                CustomerOperationStatus.DuplicateCode);
        }

        ApplyDetails(customer, request);

        customer.UpdatedAtUtc = DateTimeOffset.UtcNow;

        return await SaveAsync(
            customer,
            cancellationToken);
    }

    // ACTIVATE OR DEACTIVATE CUSTOMER
    public async Task<CustomerResult> UpdateStatusAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var customer = await TenantCustomers()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (customer == null)
        {
            return new CustomerResult(
                CustomerOperationStatus.NotFound);
        }

        customer.IsActive = isActive;
        customer.UpdatedAtUtc = DateTimeOffset.UtcNow;

        return await SaveAsync(
            customer,
            cancellationToken);
    }

    // MAP REQUEST TO ENTITY
    private static void ApplyDetails(
        Customer customer,
        SaveCustomerDto request)
    {
        customer.CustomerCode = request.CustomerCode
            .Trim()
            .ToUpperInvariant();

        customer.FullName = request.FullName.Trim();
        customer.Phone = request.Phone.Trim();
        customer.Email = NormalizeOptional(request.Email);
        customer.Address = NormalizeOptional(request.Address);
        customer.Notes = NormalizeOptional(request.Notes);
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    // SAVE DATABASE CHANGES
    private async Task<CustomerResult> SaveAsync(
        Customer customer,
        CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(
                cancellationToken);

            return new CustomerResult(
                CustomerOperationStatus.Success,
                MapToDto(customer));
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 })
        {
            return new CustomerResult(
                CustomerOperationStatus.DuplicateCode);
        }
    }
}