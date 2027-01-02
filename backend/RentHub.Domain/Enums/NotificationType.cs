using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Domain.Enums;

public enum NotificationType
{
    General = 1,
    ReservationCreated = 2,
    ReservationDueToday = 3,
    ReservationOverdue = 4,
    MaintenanceOverdue = 5,
    MaintenanceCompleted = 6,
    PaymentDue = 7,
    EmployeeRoleChanged = 8,
    Welcome = 9,

    ReservationDueTomorrow = 10,
    MaintenanceDueToday = 11
}