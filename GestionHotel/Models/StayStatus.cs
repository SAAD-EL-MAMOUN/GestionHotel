namespace GestionHotel.Models;

public static class StayStatus
{
    public const string Confirmed = "Confirmée";
    public const string Pending = "En attente";
    public const string Active = "En cours";
    public const string Finished = "Terminée";
    public const string Cancelled = "Annulée";
    public const string Arrival = "Arrivée prévue";
    public const string Departure = "Départ prévu";
    public const string NoShow = "Non présentée";
    public static readonly string[] All =
    [
        Confirmed,
        Pending,
        Arrival,
        Active,
        Departure,
        Finished,
        Cancelled,
        NoShow,
    ];

    public static string Display(Reservation stay, DateTime today) =>
        stay.Status switch
        {
            Confirmed when stay.CheckInDate < today => NoShow,
            Confirmed when stay.CheckInDate == today => Arrival,
            Active when stay.CheckOutDate == today => Departure,
            _ => stay.Status,
        };

    public static string Color(string status) =>
        status switch
        {
            Arrival => "arrival",
            Departure => "warning",
            NoShow => "missed",
            Confirmed => "primary",
            Pending => "warning",
            Active => "success",
            Cancelled => "danger",
            _ => "secondary",
        };
}

public class StayFilter
{
    public string? Statut { get; set; }
    public DateTime? Arrivee { get; set; }
    public DateTime? Depart { get; set; }

    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public List<Reservation> Results { get; set; } = [];
}
