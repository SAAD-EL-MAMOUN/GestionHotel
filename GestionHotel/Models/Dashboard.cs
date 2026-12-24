namespace GestionHotel.Models;

public record ChartPoint(string Label, decimal Value);

public class Dashboard
{
    public string HotelName { get; init; } = "";
    public int Rooms { get; init; }
    public int Available { get; init; }
    public int Occupied { get; init; }
    public int Arrivals { get; init; }
    public int Departures { get; init; }
    public int Active { get; init; }
    public decimal Outstanding { get; set; }
    public List<ChartPoint> Revenue { get; set; } = [];
    public List<ChartPoint> Occupancy { get; init; } = [];
    public List<Reservation> Upcoming { get; init; } = [];
}
