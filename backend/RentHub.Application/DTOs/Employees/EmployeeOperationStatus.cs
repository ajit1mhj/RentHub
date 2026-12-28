using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Employees;

public enum EmployeeOperationStatus
{
    Success,
    InvalidRequest,
    DuplicateAccount,
    NotFound,
    Unauthorized,
    Forbidden,
    Conflict,
    RoleUnavailable
}