using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Branches
{
    public enum DeleteBranchResult
    {
        Deleted,
        NotFound,
        InUse
    }
}
