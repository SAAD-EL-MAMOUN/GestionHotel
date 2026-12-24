using System.ComponentModel.DataAnnotations;

namespace GestionHotel.Models;

public interface ITenantEntity
{
    int TenantId { get; set; }
}

public sealed class Tenant : IGallery
{
    public int Id { get; set; }

    [Required, StringLength(160)]
    public string Name { get; set; } = "";

    [StringLength(300)]
    public string? Address { get; set; }

    [StringLength(40)]
    public string? Phone { get; set; }

    [EmailAddress, StringLength(180)]
    public string? Email { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? ImageUrl { get; set; }
    public List<string>? ExtraPhotos { get; set; }
    public bool IsPublic { get; set; }
}

public sealed class Role
{
    public int Id { get; set; }

    [Required, StringLength(40)]
    public string Name { get; set; } = "";
}

public sealed class EmployeeRole
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "";
}

public sealed class User : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int RoleId { get; set; }

    [Required, StringLength(60)]
    public string Username { get; set; } = "";

    [Required, EmailAddress, StringLength(180)]
    public string Email { get; set; } = "";

    [Required]
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public Role? Role { get; set; }
}

public sealed class RoomType : ITenantEntity, IGallery
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    [StringLength(500)]
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public List<string>? ExtraPhotos { get; set; }

    [StringLength(400)]
    public string? Amenities { get; set; }
    public decimal BasePrice { get; set; }
    public int Capacity { get; set; } = 2;
}

public sealed class Room : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int RoomTypeId { get; set; }

    [Required, StringLength(20)]
    public string RoomNumber { get; set; } = "";
    public int Floor { get; set; }

    [Required, StringLength(30)]
    public string Status { get; set; } = "Disponible";
    public RoomType? RoomType { get; set; }
}

public sealed class Guest : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    [Required, StringLength(80)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(80)]
    public string LastName { get; set; } = "";

    [EmailAddress, StringLength(180)]
    public string? Email { get; set; }

    [StringLength(40)]
    public string? Phone { get; set; }

    [StringLength(80)]
    public string? IdentityNumber { get; set; }
}

public sealed class Reservation : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int GuestId { get; set; }
    public int? UserId { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? PartySize { get; set; }
    public DateTime? HoldUntil { get; set; }
    public string? SessionId { get; set; }
    public string? IntentId { get; set; }
    public string? RefundId { get; set; }
    public string? RefundStatus { get; set; }
    public decimal Deposit { get; set; }
    public DateTime ReservationDate { get; set; } = DateTime.UtcNow;

    [DataType(DataType.Date)]
    public DateTime CheckInDate { get; set; }

    [DataType(DataType.Date)]
    public DateTime CheckOutDate { get; set; }
    public DateTime? ActualCheckIn { get; set; }
    public DateTime? ActualCheckOut { get; set; }

    [Required, StringLength(30)]
    public string Status { get; set; } = StayStatus.Confirmed;
    public string Reference => $"RES-{Id:D6}";
    public string DisplayStatus => StayStatus.Display(this, DateTime.Today);
    public decimal TotalAmount { get; set; }
    public Guest? Guest { get; set; }
    public User? User { get; set; }
    public List<ReservationRoom> Rooms { get; set; } = [];
}

public sealed class ReservationRoom : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int ReservationId { get; set; }
    public int RoomId { get; set; }
    public decimal PricePerNight { get; set; }
    public Reservation? Reservation { get; set; }
    public Room? Room { get; set; }
}

public sealed class Invoice : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int ReservationId { get; set; }
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
    public decimal TotalAmount { get; set; }

    [Required, StringLength(30)]
    public string Status { get; set; } = "À payer";
    public Reservation? Reservation { get; set; }
    public List<Payment> Payments { get; set; } = [];
}

public sealed class Payment : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvoiceId { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;
    public decimal Amount { get; set; }

    [Required, StringLength(30)]
    public string Method { get; set; } = "Espèces";

    [Required, StringLength(30)]
    public string Status { get; set; } = "Confirmé";
    public Invoice? Invoice { get; set; }
}

public sealed class HotelService : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(500)]
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; } = true;
}

public sealed class ServiceOrder : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int ReservationId { get; set; }
    public int ServiceId { get; set; }
    public DateTime OrderDate { get; set; } = DateTime.UtcNow;
    public int Quantity { get; set; } = 1;
    public decimal TotalPrice { get; set; }

    [Required, StringLength(30)]
    public string Status { get; set; } = "Ajouté";
    public Reservation? Reservation { get; set; }
    public HotelService? Service { get; set; }
}

public sealed class Employee : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int EmployeeRoleId { get; set; }

    [Required, StringLength(80)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(80)]
    public string LastName { get; set; } = "";

    [EmailAddress, StringLength(180)]
    public string? Email { get; set; }

    [StringLength(40)]
    public string? Phone { get; set; }

    [DataType(DataType.Date)]
    public DateTime HireDate { get; set; } = DateTime.Today;
    public decimal Salary { get; set; }
    public bool IsActive { get; set; } = true;
    public EmployeeRole? EmployeeRole { get; set; }
}

public sealed class Customer
{
    public int Id { get; set; }

    [MaxLength(180)]
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Phone { get; set; }
}

public sealed class RegisterInput
{
    [Required, StringLength(160)]
    public string HotelName { get; set; } = "";

    [StringLength(300)]
    public string? Address { get; set; }

    [StringLength(40)]
    public string? Phone { get; set; }

    [Required, EmailAddress, StringLength(180)]
    public string Email { get; set; } = "";

    [Required, StringLength(60)]
    public string Username { get; set; } = "";

    [Required, MinLength(10), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [
        Required(ErrorMessage = "Confirmez le mot de passe."),
        DataType(DataType.Password),
        Compare(nameof(Password), ErrorMessage = "Les mots de passe ne correspondent pas.")
    ]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class LoginInput
{
    [Required]
    public string Username { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

public sealed class ReservationInput
{
    [Required]
    public int GuestId { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime CheckInDate { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime CheckOutDate { get; set; }

    [Required]
    public List<int> RoomIds { get; set; } = [];
}
