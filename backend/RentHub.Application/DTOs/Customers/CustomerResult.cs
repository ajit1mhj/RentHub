using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Customers;

public enum CustomerOperationStatus
{
    Success,
    NotFound,
    DuplicateCode
}

public record CustomerResult(
    CustomerOperationStatus Status,
    CustomerDto? Customer = null
);