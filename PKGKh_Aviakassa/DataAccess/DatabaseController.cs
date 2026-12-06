using System;
using System.Collections.Generic;
using MySqlConnector;
using PKGKh_Aviakassa.Models;
using PKGKh_Aviakassa.Services;

namespace PKGKh_Aviakassa.DataAccess;

public class DatabaseController
{
    private readonly string _connectionString =
        "Server=localhost;Port=3306;Database=aviakassa_db;Uid=root;Pwd=;CharSet=utf8mb4;SslMode=Disabled;AllowPublicKeyRetrieval=True;";

    public User? Authenticate(string login, string password)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand(
                "SELECT user_id, login, password_hash, full_name, role FROM users WHERE login = @login AND password_hash = @pass",
                conn);
            cmd.Parameters.AddWithValue("@login", login);
            cmd.Parameters.AddWithValue("@pass", password);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new User
                {
                    UserId = reader.GetInt32(0),
                    Login = reader.GetString(1),
                    PasswordHash = reader.GetString(2),
                    FullName = reader.GetString(3),
                    Role = reader.GetString(4)
                };
            }
            return null;
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

    public List<FlightInfo> SearchFlights(string? departureCity, string? arrivalCity, DateTime? date, string? serviceClass)
    {
        try
        {
            var result = new List<FlightInfo>();
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string sql = @"
                SELECT f.flight_id, f.flight_number, f.airplane_id, a.model,
                       f.departure_city, f.arrival_city, f.departure_date, f.departure_time,
                       s.service_class, s.remaining_seats, p.base_price
                FROM flights f
                JOIN airplanes a ON f.airplane_id = a.airplane_id
                JOIN available_seats s ON f.flight_id = s.flight_id
                JOIN prices p ON f.flight_id = p.flight_id AND s.service_class = p.service_class
                WHERE (@dep = '' OR f.departure_city = @dep)
                  AND (@arr = '' OR f.arrival_city = @arr)
                  AND (@useDate = 0 OR f.departure_date = @depDate)
                  AND (@cls = '' OR s.service_class = @cls)
                ORDER BY f.departure_date, f.departure_time;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@dep", string.IsNullOrWhiteSpace(departureCity) || departureCity == "Все города" ? "" : departureCity);
            cmd.Parameters.AddWithValue("@arr", string.IsNullOrWhiteSpace(arrivalCity) || arrivalCity == "Все города" ? "" : arrivalCity);
            cmd.Parameters.AddWithValue("@useDate", date.HasValue ? 1 : 0);
            cmd.Parameters.AddWithValue("@depDate", date?.Date ?? DateTime.Today);
            cmd.Parameters.AddWithValue("@cls", string.IsNullOrWhiteSpace(serviceClass) || serviceClass == "Все классы" ? "" : serviceClass);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new FlightInfo
                {
                    FlightId = reader.GetInt32(0),
                    FlightNumber = reader.GetString(1),
                    AirplaneId = reader.GetInt32(2),
                    AirplaneModel = reader.GetString(3),
                    DepartureCity = reader.GetString(4),
                    ArrivalCity = reader.GetString(5),
                    DepartureDate = reader.GetDateTime(6),
                    DepartureTime = reader.GetTimeSpan(7),
                    ServiceClass = reader.GetString(8),
                    RemainingSeats = reader.GetInt32(9),
                    BasePrice = reader.GetDecimal(10)
                });
            }
            return result;
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

    /// <summary>
    /// Выполняет транзакционное бронирование билетов со списанием свободных мест в MySQL.
    /// </summary>
    public string CreateBookingTransaction(FlightInfo flight, int operatorId, int ticketsCount, BookingService bookingService, bool withBaggage = false, bool hasBenefit = false)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();

            try
            {
                int currentSeats;
                decimal basePrice;

                using (var lockCmd = new MySqlCommand(
                    @"SELECT s.remaining_seats, p.base_price
                      FROM available_seats s
                      JOIN prices p ON s.flight_id = p.flight_id AND s.service_class = p.service_class
                      WHERE s.flight_id = @fid AND s.service_class = @cls
                      FOR UPDATE;", conn, tx))
                {
                    lockCmd.Parameters.AddWithValue("@fid", flight.FlightId);
                    lockCmd.Parameters.AddWithValue("@cls", flight.ServiceClass);

                    using var reader = lockCmd.ExecuteReader();
                    if (!reader.Read())
                    {
                        throw new ValidationException("Недостаточно свободных мест на выбранный рейс");
                    }
                    currentSeats = reader.GetInt32(0);
                    basePrice = reader.GetDecimal(1);
                }

                decimal totalCost = bookingService.CalculateTotalCost(ticketsCount, currentSeats, flight.ServiceClass, basePrice, withBaggage, hasBenefit);

                using (var updateCmd = new MySqlCommand(
                    @"UPDATE available_seats
                      SET remaining_seats = remaining_seats - @cnt
                      WHERE flight_id = @fid AND service_class = @cls;", conn, tx))
                {
                    updateCmd.Parameters.AddWithValue("@cnt", ticketsCount);
                    updateCmd.Parameters.AddWithValue("@fid", flight.FlightId);
                    updateCmd.Parameters.AddWithValue("@cls", flight.ServiceClass);
                    updateCmd.ExecuteNonQuery();
                }

                string bookingCode = bookingService.GenerateBookingCode();

                using (var insertCmd = new MySqlCommand(
                    @"INSERT INTO bookings (booking_code, flight_id, operator_id, service_class, tickets_count, total_cost)
                      VALUES (@code, @fid, @opid, @cls, @cnt, @cost);", conn, tx))
                {
                    insertCmd.Parameters.AddWithValue("@code", bookingCode);
                    insertCmd.Parameters.AddWithValue("@fid", flight.FlightId);
                    insertCmd.Parameters.AddWithValue("@opid", operatorId);
                    insertCmd.Parameters.AddWithValue("@cls", flight.ServiceClass);
                    insertCmd.Parameters.AddWithValue("@cnt", ticketsCount);
                    insertCmd.Parameters.AddWithValue("@cost", totalCost);
                    insertCmd.ExecuteNonQuery();
                }

                tx.Commit();
                return bookingCode;
            }
            catch (ValidationException)
            {
                tx.Rollback();
                throw;
            }
            catch (Exception)
            {
                tx.Rollback();
                throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
            }
        }
        catch (ValidationException)
        {
            throw;
        }
        catch (Exception ex) when (ex.Message.Contains("Ошибка подключения"))
        {
            throw;
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

    public List<Booking> GetBookings()
    {
        try
        {
            var list = new List<Booking>();
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string sql = @"
                SELECT b.booking_id, b.booking_code, b.flight_id, f.flight_number,
                       b.operator_id, b.service_class, b.tickets_count, b.total_cost, b.created_at
                FROM bookings b
                JOIN flights f ON b.flight_id = f.flight_id
                ORDER BY b.created_at DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Booking
                {
                    BookingId = reader.GetInt32(0),
                    BookingCode = reader.GetString(1),
                    FlightId = reader.GetInt32(2),
                    FlightNumber = reader.GetString(3),
                    OperatorId = reader.GetInt32(4),
                    ServiceClass = reader.GetString(5),
                    TicketsCount = reader.GetInt32(6),
                    TotalCost = reader.GetDecimal(7),
                    CreatedAt = reader.GetDateTime(8)
                });
            }
            return list;
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

        public void CancelBookingTransaction(Booking booking)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();

            using (var restoreCmd = new MySqlCommand(
                @"UPDATE available_seats
                  SET remaining_seats = remaining_seats + @cnt
                  WHERE flight_id = @fid AND service_class = @cls;", conn, tx))
            {
                restoreCmd.Parameters.AddWithValue("@cnt", booking.TicketsCount);
                restoreCmd.Parameters.AddWithValue("@fid", booking.FlightId);
                restoreCmd.Parameters.AddWithValue("@cls", booking.ServiceClass);
                restoreCmd.ExecuteNonQuery();
            }

            using (var delCmd = new MySqlCommand("DELETE FROM bookings WHERE booking_id = @bid;", conn, tx))
            {
                delCmd.Parameters.AddWithValue("@bid", booking.BookingId);
                delCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

    public List<Airplane> GetAirplanes()
    {
        try
        {
            var list = new List<Airplane>();
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand("SELECT airplane_id, model, seats_economy, seats_business FROM airplanes ORDER BY airplane_id", conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Airplane
                {
                    AirplaneId = reader.GetInt32(0),
                    Model = reader.GetString(1),
                    SeatsEconomy = reader.GetInt32(2),
                    SeatsBusiness = reader.GetInt32(3)
                });
            }
            return list;
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

    public void AddFlight(string flightNumber, int airplaneId, string depCity, string arrCity, DateTime date, TimeSpan time, decimal priceEconomy, decimal priceBusiness)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();

            int flightId;
            using (var cmd = new MySqlCommand(
                @"INSERT INTO flights (flight_number, airplane_id, departure_city, arrival_city, departure_date, departure_time)
                  VALUES (@num, @aid, @dep, @arr, @dt, @tm);
                  SELECT LAST_INSERT_ID();", conn, tx))
            {
                cmd.Parameters.AddWithValue("@num", flightNumber);
                cmd.Parameters.AddWithValue("@aid", airplaneId);
                cmd.Parameters.AddWithValue("@dep", depCity);
                cmd.Parameters.AddWithValue("@arr", arrCity);
                cmd.Parameters.AddWithValue("@dt", date.Date);
                cmd.Parameters.AddWithValue("@tm", time);
                flightId = Convert.ToInt32(cmd.ExecuteScalar());
            }

            int ecoSeats = 100;
            int busSeats = 10;
            using (var planeCmd = new MySqlCommand("SELECT seats_economy, seats_business FROM airplanes WHERE airplane_id = @aid", conn, tx))
            {
                planeCmd.Parameters.AddWithValue("@aid", airplaneId);
                using var r = planeCmd.ExecuteReader();
                if (r.Read())
                {
                    ecoSeats = r.GetInt32(0);
                    busSeats = r.GetInt32(1);
                }
            }

            using (var seatsCmd = new MySqlCommand(
                @"INSERT INTO available_seats (flight_id, service_class, remaining_seats) VALUES
                  (@fid, 'Эконом', @eco), (@fid, 'Бизнес', @bus);", conn, tx))
            {
                seatsCmd.Parameters.AddWithValue("@fid", flightId);
                seatsCmd.Parameters.AddWithValue("@eco", ecoSeats);
                seatsCmd.Parameters.AddWithValue("@bus", busSeats);
                seatsCmd.ExecuteNonQuery();
            }

            using (var priceCmd = new MySqlCommand(
                @"INSERT INTO prices (flight_id, service_class, base_price) VALUES
                  (@fid, 'Эконом', @pe), (@fid, 'Бизнес', @pb);", conn, tx))
            {
                priceCmd.Parameters.AddWithValue("@fid", flightId);
                priceCmd.Parameters.AddWithValue("@pe", priceEconomy);
                priceCmd.Parameters.AddWithValue("@pb", priceBusiness);
                priceCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

    public void UpdateFlightPrice(int flightId, string serviceClass, decimal newPrice)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand(
                "UPDATE prices SET base_price = @price WHERE flight_id = @fid AND service_class = @cls;",
                conn);
            cmd.Parameters.AddWithValue("@price", newPrice);
            cmd.Parameters.AddWithValue("@fid", flightId);
            cmd.Parameters.AddWithValue("@cls", serviceClass);
            cmd.ExecuteNonQuery();
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }

    public void DeleteFlight(int flightId)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var cmd = new MySqlCommand("DELETE FROM flights WHERE flight_id = @fid", conn);
            cmd.Parameters.AddWithValue("@fid", flightId);
            cmd.ExecuteNonQuery();
        }
        catch (Exception)
        {
            throw new Exception("Ошибка подключения к базе данных. Проверьте соединение с сервером");
        }
    }
}
