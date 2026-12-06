namespace PKGKh_Aviakassa.Models;

public class Airplane
{
    public int AirplaneId { get; set; }
    public string Model { get; set; } = string.Empty;
    public int SeatsEconomy { get; set; }
    public int SeatsBusiness { get; set; }

    public override string ToString() => $"{Model} (Эконом: {SeatsEconomy}, Бизнес: {SeatsBusiness})";
}
