using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<RentHubDbContext>(options =>
            options.UseSqlServer(connectionString));

        return services;
    }
}