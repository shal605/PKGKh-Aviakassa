using System;

namespace PKGKh_Aviakassa.Models;

public class FlightInfo
{
    public int FlightId { get; set; }
    public string FlightNumber { get; set; } = string.Empty;
    public int AirplaneId { get; set; }
    public string AirplaneModel { get; set; } = string.Empty;
    public string DepartureCity { get; set; } = string.Empty;
    public string ArrivalCity { get; set; } = string.Empty;
    public DateTime DepartureDate { get; set; }
    public TimeSpan DepartureTime { get; set; }
    public string ServiceClass { get; set; } = "Эконом";
    public int RemainingSeats { get; set; }
    public decimal BasePrice { get; set; }

    public string FormattedDate => DepartureDate.ToString("dd.MM.yyyy");
    public string FormattedTime => DepartureTime.ToString(@"hh\:mm");
}
