using System;

namespace PKGKh_Aviakassa.Models;

public class Booking
{
    public int BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public int FlightId { get; set; }
    public string FlightNumber { get; set; } = string.Empty;
    public int OperatorId { get; set; }
    public string ServiceClass { get; set; } = string.Empty;
    public int TicketsCount { get; set; }
    public decimal TotalCost { get; set; }
    public DateTime CreatedAt { get; set; }
}
