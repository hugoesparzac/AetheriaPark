using AetheriaPark.Data.Common;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Reports;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Features.Tickets;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AetheriaPark.Data.Persistence;

public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddDataServices(this IServiceCollection services)
    {
        services.TryAddScoped<IAuditActorAccessor, NullAuditActorAccessor>();
        _ = services.AddScoped<AuditSaveChangesInterceptor>();
        _ = services.AddDbContext<AetheriaParkDbContext>((serviceProvider, options) =>
        {
            IConfiguration configuration = serviceProvider.GetRequiredService<IConfiguration>();
            string connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' is not configured.");

            _ = options
                .UseNpgsql(connectionString)
                .AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>());
        });
        _ = services.AddScoped<IBuyerRepository, BuyerRepository>();
        _ = services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        _ = services.AddScoped<IRideRepository, RideRepository>();
        _ = services.AddScoped<IRideScheduleRepository, RideScheduleRepository>();
        _ = services.AddScoped<IReportRepository, ReportRepository>();
        _ = services.AddScoped<ISaleRepository, SaleRepository>();
        _ = services.AddScoped<ITicketCheckInRepository, TicketCheckInRepository>();
        _ = services.AddScoped<IUserRepository, UserRepository>();

        return services;
    }
}
