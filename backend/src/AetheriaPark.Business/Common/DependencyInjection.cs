using AetheriaPark.Business.Features.Auth;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Business.Features.Tickets;
using AetheriaPark.Business.Features.Users;
using AetheriaPark.Data.Common;
using AetheriaPark.Data.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace AetheriaPark.Business.Common;

public static class BusinessServiceCollectionExtensions
{
    public static IServiceCollection AddBusinessServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        _ = services.AddDataServices();
        _ = services.Replace(
            ServiceDescriptor.Scoped<IAuditActorAccessor, CurrentUserAuditActorAccessor>());
        _ = services.Configure<BootstrapAdminOptions>(
            configuration.GetSection(BootstrapAdminOptions.SectionName));
        _ = services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        _ = services.AddOptions<ParkOptions>()
            .Bind(configuration.GetSection(ParkOptions.SectionName))
            .ValidateOnStart();
        _ = services.AddSingleton<IValidateOptions<ParkOptions>, ParkOptionsValidator>();
        _ = services.AddSingleton(TimeProvider.System);
        _ = services.AddSingleton<ParkClock>();
        _ = services.AddScoped<AuthenticationService>();
        _ = services.AddScoped<BootstrapAdminSeeder>();
        _ = services.AddScoped<BuyerRequestValidator>();
        _ = services.AddScoped<BuyerService>();
        _ = services.AddScoped<EmployeeRequestValidator>();
        _ = services.AddScoped<EmployeeService>();
        _ = services.AddScoped<ReportService>();
        _ = services.AddScoped<RideRequestValidator>();
        _ = services.AddScoped<RideScheduleRequestValidator>();
        _ = services.AddScoped<RideScheduleService>();
        _ = services.AddScoped<RideService>();
        _ = services.AddScoped<SaleRequestValidator>();
        _ = services.AddScoped<SaleService>();
        _ = services.AddScoped<SaleTicketRescheduleRequestValidator>();
        _ = services.AddScoped<TicketCheckInRequestValidator>();
        _ = services.AddScoped<TicketCheckInService>();
        _ = services.AddSingleton<ITicketCodeGenerator, TicketCodeGenerator>();
        _ = services.AddScoped<SessionValidator>();
        _ = services.AddScoped<SignInRequestValidator>();
        _ = services.AddScoped<UserCreateRequestValidator>();
        _ = services.AddScoped<UserService>();
        _ = services.AddScoped<UserStatusRequestValidator>();
        _ = services.AddScoped<UserUpdateRequestValidator>();
        _ = services.AddSingleton(provider =>
            new JwtTokenIssuer(provider.GetRequiredService<IOptions<JwtOptions>>().Value));

        return services;
    }
}
