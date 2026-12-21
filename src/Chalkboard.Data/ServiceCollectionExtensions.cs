using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chalkboard.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddChalkboardData(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Chalkboard")
            ?? "Data Source=chalkboard.db";

        services.AddDbContext<ChalkboardDbContext>(options =>
            options.UseSqlite(connectionString));

        return services;
    }
}
