using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.Interfaces
{
    public interface ICurrentTenant
    {
        Guid? OrganizationId { get; }

        Guid? UserId { get; }
    }
}
