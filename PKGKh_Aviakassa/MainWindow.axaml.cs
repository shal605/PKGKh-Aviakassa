using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PKGKh_Aviakassa.DataAccess;
using PKGKh_Aviakassa.Models;
using PKGKh_Aviakassa.Services;

namespace PKGKh_Aviakassa;

public partial class MainWindow : Window
{
    private readonly DatabaseController _db = new();
    private readonly BookingService _bookingService = new();
    private User? _currentUser;
    private Action? _pendingConfirmAction;
    private List<Booking> _allBookings = new();

    public MainWindow()
    {
        InitializeComponent();
        FlightDatePicker.SelectedDate = DateTimeOffset.Now.AddDays(1);
    }

    private void ShowMessage(string title, string message, Action? onConfirm = null)
    {
        DialogTitle.Text = title;
        DialogMessage.Text = message;
        _pendingConfirmAction = onConfirm;
        DialogCancelBtn.IsVisible = onConfirm != null;
        DialogOverlay.IsVisible = true;
    }

    private void OnDialogOkClick(object? sender, RoutedEventArgs e)
    {
        DialogOverlay.IsVisible = false;
        var action = _pendingConfirmAction;
        _pendingConfirmAction = null;
        action?.Invoke();
    }

    private void OnDialogCancelClick(object? sender, RoutedEventArgs e)
    {
        DialogOverlay.IsVisible = false;
        _pendingConfirmAction = null;
    }

    private void OnLoginClick(object? sender, RoutedEventArgs e)
    {
        string login = LoginBox.Text?.Trim() ?? string.Empty;
        string pass = PasswordBox.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(pass))
        {
            ShowMessage("Ошибка ввода", "Заполните все обязательные поля!");
            return;
        }

        try
        {
            var user = _db.Authenticate(login, pass);
            if (user == null)
            {
                ShowMessage("Ошибка авторизации", "Неверный логин или пароль.");
                return;
            }

            _currentUser = user;
            string roleName = user.IsAdmin ? "Администратор" : "Оператор авиакассы";
            UserInfoText.Text = $"{user.FullName} ({roleName})";
            LogoutButton.IsVisible = true;
            LoginPanel.IsVisible = false;
            WorkspacePanel.IsVisible = true;
            AdminPanel.IsVisible = user.IsAdmin;

            if (user.IsAdmin)
            {
                NewPlaneCombo.ItemsSource = _db.GetAirplanes();
                if (NewPlaneCombo.ItemCount > 0) NewPlaneCombo.SelectedIndex = 0;
            }

            LoadFlights(showEmptyAlert: false);
            LoadBookings();
            StatusBarText.Text = $"Выполнен вход: {user.FullName}. База данных: MySQL (aviakassa_db).";
        }
        catch (Exception ex)
        {
            ShowMessage("Ошибка", ex.Message);
        }
    }

    private void OnLogoutClick(object? sender, RoutedEventArgs e)
    {
        _currentUser = null;
        LoginBox.Text = string.Empty;
        PasswordBox.Text = string.Empty;
        UserInfoText.Text = "Не авторизован";
        LogoutButton.IsVisible = false;
        WorkspacePanel.IsVisible = false;
        LoginPanel.IsVisible = true;
        StatusBarText.Text = "Выход выполнен. Введите учетные данные.";
    }

    private void OnSearchClick(object? sender, RoutedEventArgs e)
    {
        LoadFlights(showEmptyAlert: true);
    }

    private void LoadFlights(bool showEmptyAlert)
    {
        try
        {
            string? dep = (DepCityCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();
            string? arr = (ArrCityCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();
            string? cls = (ClassCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();
            DateTime? date = UseDateCheck.IsChecked == true && FlightDatePicker.SelectedDate.HasValue
                ? FlightDatePicker.SelectedDate.Value.DateTime
                : null;

            var flights = _db.SearchFlights(dep, arr, date, cls);
            FlightsGrid.ItemsSource = flights;
            StatusBarText.Text = $"Найдено рейсов: {flights.Count}";

            if (showEmptyAlert && flights.Count == 0)
            {
                ShowMessage("Поиск рейсов", "Подходящих рейсов не найдено. Попробуйте изменить параметры поиска");
            }
        }
        catch (Exception ex)
        {
            ShowMessage("Ошибка", ex.Message);
        }
    }

    private void LoadBookings()
    {
        try
        {
            _allBookings = _db.GetBookings();
            BookingsGrid.ItemsSource = _allBookings;
        }
        catch (Exception ex)
        {
            ShowMessage("Ошибка", ex.Message);
        }
    }

    private void OnFlightSelectionChanged(object? sender, SelectionChangedEventArgs e) => UpdateCostPreview();
    private void OnTicketsCountChanged(object? sender, TextChangedEventArgs e) => UpdateCostPreview();
    private void OnOptionChanged(object? sender, RoutedEventArgs e) => UpdateCostPreview();

    private void UpdateCostPreview()
    {
        if (FlightsGrid.SelectedItem is not FlightInfo flight)
        {
            SelectedFlightLabel.Text = "Выберите рейс в таблице для оформления бронирования";
            CalculatedCostLabel.Text = "Итоговая стоимость: 0 ₽";
            return;
        }

        SelectedFlightLabel.Text = $"Рейс {flight.FlightNumber}: {flight.DepartureCity} → {flight.ArrivalCity} ({flight.ServiceClass}, свободно: {flight.RemainingSeats})";

        if (int.TryParse(TicketsCountBox.Text, out int count) && count > 0)
        {
            try
            {
                bool baggage = BaggageCheckBox.IsChecked == true;
                bool benefit = BenefitCheckBox.IsChecked == true;
                decimal cost = _bookingService.CalculateTotalCost(count, flight.RemainingSeats, flight.ServiceClass, flight.BasePrice, baggage, benefit);

                var notes = new List<string>();
                if (flight.ServiceClass == "Бизнес" || count >= 5) notes.Add("тариф ×1.5");
                if (baggage) notes.Add("багаж +2500 ₽/бил.");
                if (benefit) notes.Add("льгота -15%");

                string info = notes.Count > 0 ? $" ({string.Join(", ", notes)})" : "";
                CalculatedCostLabel.Text = $"Итоговая стоимость: {cost:N2} ₽{info}";
            }
            catch (ValidationException ex)
            {
                CalculatedCostLabel.Text = $"Внимание: {ex.Message}";
            }
        }
        else
        {
            CalculatedCostLabel.Text = "Итоговая стоимость: введите корректное число билетов";
        }
    }

    private void OnBookClick(object? sender, RoutedEventArgs e)
    {
        if (_currentUser == null) return;

        if (FlightsGrid.SelectedItem is not FlightInfo flight)
        {
            ShowMessage("Внимание", "Выберите рейс в таблице перед оформлением брони.");
            return;
        }

        if (!int.TryParse(TicketsCountBox.Text?.Trim(), out int ticketsCount))
        {
            ShowMessage("Ошибка ввода", "Введите корректное число");
            return;
        }

        bool baggage = BaggageCheckBox.IsChecked == true;
        bool benefit = BenefitCheckBox.IsChecked == true;

        try
        {
            string code = _db.CreateBookingTransaction(flight, _currentUser.UserId, ticketsCount, _bookingService, baggage, benefit);
            LoadFlights(showEmptyAlert: false);
            LoadBookings();
            ShowMessage("Бронирование успешно", $"Билеты забронированы!\nУникальный код брони: {code}\nРейс: {flight.FlightNumber} ({flight.ServiceClass}), мест: {ticketsCount}.\nБагаж: {(baggage ? "Да" : "Нет")}, Льгота: {(benefit ? "Да (-15%)" : "Нет")}.");
            StatusBarText.Text = $"Оформлена бронь {code} на рейс {flight.FlightNumber}.";
        }
        catch (ValidationException ex)
        {
            ShowMessage("Ошибка бронирования", ex.Message);
        }
        catch (Exception ex)
        {
            ShowMessage("Ошибка", ex.Message);
        }
    }

    private void OnFilterBookingsClick(object? sender, RoutedEventArgs e)
    {
        string query = SearchBookingCodeBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(query))
        {
            BookingsGrid.ItemsSource = _allBookings;
            return;
        }
        BookingsGrid.ItemsSource = _allBookings
            .Where(b => b.BookingCode.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private void OnRefreshBookingsClick(object? sender, RoutedEventArgs e)
    {
        SearchBookingCodeBox.Text = string.Empty;
        LoadBookings();
        StatusBarText.Text = "Журнал бронирований обновлен.";
    }

    private void OnSaveReceiptClick(object? sender, RoutedEventArgs e)
    {
        if (BookingsGrid.SelectedItem is not Booking booking)
        {
            ShowMessage("Внимание", "Выберите бронирование в журнале для формирования квитанции.");
            return;
        }

        string fileName = $"Receipt_{booking.BookingCode}.txt";
        string receiptText =
            "=========================================\n" +
            "   МАРШРУТНАЯ КВИТАНЦИЯ АВИАКАССЫ ПКГХ   \n" +
            "=========================================\n" +
            $"Код бронирования: {booking.BookingCode}\n" +
            $"Номер рейса:      {booking.FlightNumber}\n" +
            $"Класс обслуж.:    {booking.ServiceClass}\n" +
            $"Количество мест:  {booking.TicketsCount}\n" +
            $"Итоговая сумма:   {booking.TotalCost:N2} руб.\n" +
            $"Дата оформления:  {booking.CreatedAt:dd.MM.yyyy HH:mm}\n" +
            $"Оформил:          {_currentUser?.FullName}\n" +
            "=========================================\n";

        File.WriteAllText(fileName, receiptText);
        ShowMessage("Квитанция сформирована", $"Маршрутная квитанция сохранена в файл:\n{Path.GetFullPath(fileName)}");
    }
    private void OnCancelBookingClick(object? sender, RoutedEventArgs e)
    {
        if (BookingsGrid.SelectedItem is not Booking booking)
        {
            ShowMessage("Внимание", "Выберите бронирование в журнале для аннулирования.");
            return;
        }

        ShowMessage(
            "Подтверждение отмены",
            $"Вы уверены, что хотите аннулировать бронь {booking.BookingCode} (рейс {booking.FlightNumber}, мест: {booking.TicketsCount})?",
            () =>
            {
                try
                {
                    _db.CancelBookingTransaction(booking);
                    LoadBookings();
                    LoadFlights(showEmptyAlert: false);
                    StatusBarText.Text = $"Бронирование {booking.BookingCode} аннулировано, места возвращены.";
                }
                catch (Exception ex)
                {
                    ShowMessage("Ошибка", ex.Message);
                }
            });
    }

    private void OnAddFlightClick(object? sender, RoutedEventArgs e)
    {
        string num = NewFlightNumBox.Text?.Trim() ?? string.Empty;
        string ecoText = NewEcoPriceBox.Text?.Trim() ?? string.Empty;
        string busText = NewBusPriceBox.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(num) || NewPlaneCombo.SelectedItem is not Airplane plane || string.IsNullOrEmpty(ecoText) || string.IsNullOrEmpty(busText))
        {
            ShowMessage("Ошибка ввода", "Заполните все обязательные поля!");
            return;
        }

        if (!decimal.TryParse(ecoText, out decimal ecoPrice) || !decimal.TryParse(busText, out decimal busPrice) || ecoPrice <= 0 || busPrice <= 0)
        {
            ShowMessage("Ошибка ввода", "Введите корректное число");
            return;
        }

        string dep = (NewDepCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Санкт-Петербург";
        string arr = (NewArrCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Москва";

        try
        {
            _db.AddFlight(num, plane.AirplaneId, dep, arr, DateTime.Today.AddDays(3), new TimeSpan(12, 0, 0), ecoPrice, busPrice);
            NewFlightNumBox.Text = string.Empty;
            NewEcoPriceBox.Text = string.Empty;
            NewBusPriceBox.Text = string.Empty;
            LoadFlights(showEmptyAlert: false);
            ShowMessage("Успешно", $"Рейс {num} ({dep} → {arr}) добавлен в расписание.");
        }
        catch (Exception ex)
        {
            ShowMessage("Ошибка", ex.Message);
        }
    }

    private void OnUpdatePriceClick(object? sender, RoutedEventArgs e)
    {
        if (FlightsGrid.SelectedItem is not FlightInfo flight)
        {
            ShowMessage("Внимание", "Выберите рейс в таблице, чтобы изменить его тариф.");
            return;
        }

        if (!decimal.TryParse(EditPriceBox.Text?.Trim(), out decimal newPrice) || newPrice <= 0)
        {
            ShowMessage("Ошибка ввода", "Введите корректное число");
            return;
        }

        try
        {
            _db.UpdateFlightPrice(flight.FlightId, flight.ServiceClass, newPrice);
            EditPriceBox.Text = string.Empty;
            LoadFlights(showEmptyAlert: false);
            ShowMessage("Тариф обновлен", $"Новый тариф для рейса {flight.FlightNumber} ({flight.ServiceClass}): {newPrice:N2} ₽.");
        }
        catch (Exception ex)
        {
            ShowMessage("Ошибка", ex.Message);
        }
    }

    private void OnDeleteFlightClick(object? sender, RoutedEventArgs e)
    {
        if (FlightsGrid.SelectedItem is not FlightInfo flight)
        {
            ShowMessage("Внимание", "Выберите рейс в таблице для удаления.");
            return;
        }

        ShowMessage(
            "Подтверждение удаления",
            $"Вы уверены, что хотите удалить рейс {flight.FlightNumber} ({flight.DepartureCity} → {flight.ArrivalCity})?",
            () =>
            {
                try
                {
                    _db.DeleteFlight(flight.FlightId);
                    LoadFlights(showEmptyAlert: false);
                    StatusBarText.Text = $"Рейс {flight.FlightNumber} удален.";
                }
                catch (Exception ex)
                {
                    ShowMessage("Ошибка", ex.Message);
                }
            });
    }
}

