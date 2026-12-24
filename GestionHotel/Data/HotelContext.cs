using GestionHotel.Models;
using Microsoft.EntityFrameworkCore;

namespace GestionHotel.Data;

public interface ITenantContext
{
    int TenantId { get; }
}

public sealed class HotelContext(DbContextOptions<HotelContext> options, ITenantContext tenant)
    : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationRoom> ReservationRooms => Set<ReservationRoom>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<HotelService> Services => Set<HotelService>();
    public DbSet<ServiceOrder> ServiceOrders => Set<ServiceOrder>();
    public DbSet<EmployeeRole> EmployeeRoles => Set<EmployeeRole>();
    public DbSet<Employee> Employees => Set<Employee>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Customer>().HasIndex(x => x.Email).IsUnique();
        b.Entity<Reservation>().HasIndex(x => x.SessionId).IsUnique();
        b.Entity<Reservation>().HasIndex(x => x.IntentId).IsUnique();
        b.Entity<Reservation>().Property(x => x.Status).IsConcurrencyToken();
        b.Entity<Role>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Role>()
            .HasData(new Role { Id = 1, Name = "Admin" }, new Role { Id = 2, Name = "Personnel" });
        b.Entity<EmployeeRole>()
            .HasData(
                new EmployeeRole { Id = 1, Name = "Réception" },
                new EmployeeRole { Id = 2, Name = "Comptabilité" },
                new EmployeeRole { Id = 3, Name = "Ménage" },
                new EmployeeRole { Id = 4, Name = "Autre" }
            );
        b.Entity<User>().HasIndex(x => x.Username).IsUnique();
        b.Entity<User>().HasIndex(x => x.Email).IsUnique();
        b.Entity<Room>().HasIndex(x => new { x.TenantId, x.RoomNumber }).IsUnique();
        b.Entity<Invoice>().HasIndex(x => new { x.TenantId, x.ReservationId }).IsUnique();
        b.Entity<ReservationRoom>().HasIndex(x => new { x.ReservationId, x.RoomId }).IsUnique();
        b.Entity<ReservationRoom>().HasIndex(x => new { x.RoomId, x.ReservationId });
        foreach (
            var type in b
                .Model.GetEntityTypes()
                .Where(t => typeof(ITenantEntity).IsAssignableFrom(t.ClrType))
        )
        {
            var method = typeof(HotelContext)
                .GetMethod(
                    nameof(SetTenantFilter),
                    System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Instance
                )!
                .MakeGenericMethod(type.ClrType);
            method.Invoke(this, [b]);
        }
        b.Entity<User>()
            .HasOne(x => x.Role)
            .WithMany()
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Reservation>()
            .HasOne(x => x.Guest)
            .WithMany()
            .HasForeignKey(x => x.GuestId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Reservation>()
            .HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<ReservationRoom>()
            .HasOne(x => x.Reservation)
            .WithMany(x => x.Rooms)
            .HasForeignKey(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<ReservationRoom>()
            .HasOne(x => x.Room)
            .WithMany()
            .HasForeignKey(x => x.RoomId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Invoice>()
            .HasOne(x => x.Reservation)
            .WithOne()
            .HasForeignKey<Invoice>(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Payment>()
            .HasOne(x => x.Invoice)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<ServiceOrder>()
            .HasOne(x => x.Reservation)
            .WithMany()
            .HasForeignKey(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<ServiceOrder>()
            .HasOne(x => x.Service)
            .WithMany()
            .HasForeignKey(x => x.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Room>()
            .HasOne(x => x.RoomType)
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Employee>()
            .HasOne(x => x.EmployeeRole)
            .WithMany()
            .HasForeignKey(x => x.EmployeeRoleId)
            .OnDelete(DeleteBehavior.Restrict);
        foreach (
            var p in b
                .Model.GetEntityTypes()
                .SelectMany(t => t.GetProperties())
                .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?))
        )
        {
            p.SetPrecision(12);
            p.SetScale(2);
        }
    }

    private void SetTenantFilter<TEntity>(ModelBuilder b)
        where TEntity : class, ITenantEntity
    {
        b.Entity<TEntity>().HasQueryFilter(x => x.TenantId == tenant.TenantId);
        b.Entity<TEntity>()
            .HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public override int SaveChanges()
    {
        AssignTenant();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        AssignTenant();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void AssignTenant()
    {
        foreach (
            var entry in ChangeTracker
                .Entries<ITenantEntity>()
                .Where(e => e.State == EntityState.Added)
        )
        {
            if (tenant.TenantId <= 0)
                continue;
            entry.Entity.TenantId = tenant.TenantId;
        }
    }
}
