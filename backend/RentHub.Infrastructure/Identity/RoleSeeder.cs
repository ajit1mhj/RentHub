using Microsoft.AspNetCore.Identity;
using RentHub.Application.Common;

namespace RentHub.Infrastructure.Identity;

public static class RoleSeeder
{
    public static async Task SeedAsync(
        RoleManager<IdentityRole<Guid>> roleManager)
    {
        string[] roles =
        {
            AppRoles.Owner,
            AppRoles.Manager,
            AppRoles.Staff,
            AppRoles.Accountant
        };

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole<Guid>
                    {
                        Id = Guid.NewGuid(),
                        Name = role
                    });

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Unable to create role: {role}");
                }
            }
        }
    }
}