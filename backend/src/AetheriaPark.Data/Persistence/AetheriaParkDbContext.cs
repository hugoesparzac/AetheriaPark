using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Features.Users;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Persistence;

public sealed class AetheriaParkDbContext(DbContextOptions<AetheriaParkDbContext> options)
    : DbContext(options)
{
    public DbSet<Buyer> Buyers => Set<Buyer>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<EmployeeRide> EmployeeRides => Set<EmployeeRide>();

    public DbSet<Ride> Rides => Set<Ride>();

    public DbSet<RideSchedule> RideSchedules => Set<RideSchedule>();

    public DbSet<Sale> Sales => Set<Sale>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        _ = modelBuilder.ApplyConfigurationsFromAssembly(typeof(AetheriaParkDbContext).Assembly);
    }
}
