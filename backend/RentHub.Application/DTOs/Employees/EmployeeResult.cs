using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Employees;

public record EmployeeResult(
    EmployeeOperationStatus Status,
    EmployeeDto? Employee = null,
    string? Message = null,
    IReadOnlyList<string>? Errors = null
);