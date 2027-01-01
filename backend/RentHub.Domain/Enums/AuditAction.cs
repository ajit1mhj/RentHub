namespace RentHub.Domain.Enums;

public enum AuditAction
{
    // Business activities

    Created = 1,
    Updated = 2,
    Deleted = 3,

    // Employee management

    EmployeeCreated = 4,
    EmployeeInvited = 5,
    InvitationResent = 6,
    InvitationAccepted = 7,
    RoleChanged = 8,
    AccountActivated = 9,
    AccountDeactivated = 10,

    // Authentication

    PasswordReset = 11,
    LoginAuthenticated = 12
}