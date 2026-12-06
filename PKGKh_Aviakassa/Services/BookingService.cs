using System;

namespace PKGKh_Aviakassa.Services;

public class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}

public class BookingService
{
    /// <summary>
    /// Рассчитывает итоговую стоимость бронирования с учетом класса обслуживания, групповой наценки, багажа и льгот.
    /// </summary>
    /// <param name="ticketsCount">Запрашиваемое количество билетов (M).</param>
    /// <param name="availableSeats">Доступный остаток мест на рейсе (S).</param>
    /// <param name="serviceClass">Класс обслуживания («Эконом» или «Бизнес»).</param>
    /// <param name="basePrice">Базовый тариф одного билета.</param>
    /// <param name="withBaggage">Включен ли багаж (+2500 руб. за каждый билет).</param>
    /// <param name="hasBenefit">Применяется ли льготный тариф (-15%).</param>
    /// <returns>Итоговая стоимость заказа.</returns>
    public decimal CalculateTotalCost(
        int ticketsCount,
        int availableSeats,
        string serviceClass,
        decimal basePrice,
        bool withBaggage = false,
        bool hasBenefit = false)
    {
        if (ticketsCount <= 0)
        {
            throw new ValidationException("Введите корректное число");
        }

        if (ticketsCount > availableSeats)
        {
            throw new ValidationException("Недостаточно свободных мест на выбранный рейс");
        }

        decimal total = basePrice * ticketsCount;

        if (serviceClass == "Бизнес" || ticketsCount >= 5)
        {
            total *= 1.5m;
        }

        if (withBaggage)
        {
            total += 2500m * ticketsCount;
        }

        if (hasBenefit)
        {
            total *= 0.85m;
        }

        return Math.Round(total, 2);
    }

    public string GenerateBookingCode()
    {
        return $"AV-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
    }
}
