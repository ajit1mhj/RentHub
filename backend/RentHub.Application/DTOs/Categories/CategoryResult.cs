using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Categories
{
    public enum CategoryStatus
    {
        Success,
        NotFound,
        DuplicateName,
        InUse
    }
    public record CategoryResult
    (
        CategoryStatus Status,
        CategoryDto? Category = null
    );
}
