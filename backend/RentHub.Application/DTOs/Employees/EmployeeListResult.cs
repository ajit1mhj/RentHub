using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Common;

namespace RentHub.Application.DTOs.Employees;

public record EmployeeListResult(
    EmployeeOperationStatus Status,
    PagedResult<EmployeeDto>? Employees = null,
    string? Message = null
);