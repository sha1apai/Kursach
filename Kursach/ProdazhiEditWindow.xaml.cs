using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace Kursach
{
    public partial class ProdazhiEditWindow : Window
    {
        private const decimal HourlyRate = 250m;
        private readonly Prodazhi _currentSale;
        private bool _initializing;
        private bool _formattingPassport;

        public ProdazhiEditWindow(Prodazhi sale)
        {
            _initializing = true;
            InitializeComponent();
            _currentSale = sale;
            LoadRoutes();
            LoadDiscountOptions();

            if (_currentSale == null)
            {
                PageTitle.Text = "Добавление продажи";
                SaleDatePicker.SelectedDate = DateTime.Today;
                QuantityText.Text = "1";
                DiscountCombo.SelectedIndex = 0;
                RouteCombo.SelectedIndex = RouteCombo.Items.Count > 0 ? 0 : -1;
            }
            else
            {
                PageTitle.Text = "Редактирование продажи №" + _currentSale.ID_bileta;
                TicketIdText.Text = _currentSale.ID_bileta.ToString();
                SaleDatePicker.SelectedDate = _currentSale.Date_prodazhi;
                PassengerText.Text = _currentSale.FIO_passazhira;
                PassportText.Text = _currentSale.Passport_info;
                RouteCombo.SelectedItem = ((System.Collections.Generic.IEnumerable<RouteOption>)RouteCombo.ItemsSource)
                    .FirstOrDefault(option => option.Route.ID_reysa == _currentSale.ID_reysa);
                QuantityText.Text = _currentSale.Kol_billetov.HasValue
                    ? _currentSale.Kol_billetov.Value.ToString()
                    : string.Empty;
                DiscountCombo.SelectedItem = ((System.Collections.Generic.IEnumerable<DiscountOption>)DiscountCombo.ItemsSource)
                    .FirstOrDefault(option => string.Equals(option.Value, _currentSale.Lgoti, StringComparison.Ordinal))
                    ?? (DiscountOption)DiscountCombo.Items[0];
            }

            _initializing = false;
            UpdatePrice();
        }

        private void LoadRoutes()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                var routes = context.Raspisanie
                    .OrderBy(route => route.Data_otprav)
                    .ThenBy(route => route.Otprav_time)
                    .ToList();
                RouteCombo.ItemsSource = routes.Select(route => new RouteOption
                {
                    Route = route,
                    DisplayText = "Рейс №" + route.ID_reysa + ": " + route.Mesto_otprav + " — "
                        + route.Mesto_prib + " (" + route.Data_otprav.ToString("dd.MM.yyyy")
                        + ", " + FormatDuration(GetDuration(route)) + ")"
                }).ToList();

                if (_currentSale == null)
                {
                    TicketIdText.Text = ((context.Prodazhi
                        .Select(item => (int?)item.ID_bileta)
                        .Max() ?? 0) + 1).ToString();
                }
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "рейсы и продажи", ex);
            }
        }

        private void LoadDiscountOptions()
        {
            var options = new System.Collections.Generic.List<DiscountOption>
            {
                new DiscountOption { Value = null, DisplayText = "Без льготы (0%)", Percent = 0 },
                new DiscountOption { Value = "Ветеран", DisplayText = "Ветеран (50%)", Percent = 50 },
                new DiscountOption { Value = "Инвалид", DisplayText = "Инвалид (40%)", Percent = 40 },
                new DiscountOption { Value = "Студент", DisplayText = "Студент (40%)", Percent = 40 },
                new DiscountOption { Value = "Пенсионер", DisplayText = "Пенсионер (30%)", Percent = 30 },
                new DiscountOption { Value = "Дети", DisplayText = "Дети (30%)", Percent = 30 }
            };

            if (_currentSale != null && !string.IsNullOrWhiteSpace(_currentSale.Lgoti)
                && !options.Any(option => string.Equals(option.Value, _currentSale.Lgoti, StringComparison.Ordinal)))
            {
                options.Add(new DiscountOption
                {
                    Value = _currentSale.Lgoti,
                    DisplayText = "Старая льгота: " + _currentSale.Lgoti + " (скидка не задана, 0%)",
                    Percent = 0,
                    IsLegacy = true
                });
            }

            DiscountCombo.ItemsSource = options;
        }

        private void SaleInputs_Changed(
            object sender,
            System.Windows.Controls.SelectionChangedEventArgs e)
        {
            ApplyDiscountQuantityRule();
            UpdatePrice();
        }

        private void Quantity_TextChanged(
            object sender,
            System.Windows.Controls.TextChangedEventArgs e)
        {
            ApplyDiscountQuantityRule();
            UpdatePrice();
        }

        private void ApplyDiscountQuantityRule()
        {
            // Событие может вызваться во время InitializeComponent,
            // пока элементы ещё не созданы.
            if (DiscountCombo == null || QuantityText == null)
            {
                return;
            }

            var discount = DiscountCombo.SelectedItem as DiscountOption;
            var hasDiscount = discount != null
                && !string.IsNullOrWhiteSpace(discount.Value);

            QuantityText.IsEnabled = !hasDiscount;

            if (hasDiscount && QuantityText.Text != "1")
            {
                QuantityText.Text = "1";
            }
        }

        private void Passport_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(character => character >= '0' && character <= '9');
        }

        private void Passport_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_formattingPassport)
            {
                return;
            }

            var text = PassportText.Text;
            var digitsBeforeCaret = text.Take(PassportText.CaretIndex)
                .Count(character => character >= '0' && character <= '9');
            var digits = new string(text
                .Where(character => character >= '0' && character <= '9')
                .Take(10)
                .ToArray());
            var formattedPassport = digits.Length > 4
                ? digits.Insert(4, " ")
                : digits;

            if (text != formattedPassport)
            {
                _formattingPassport = true;
                PassportText.Text = formattedPassport;
                PassportText.CaretIndex = Math.Min(
                    digitsBeforeCaret + (digitsBeforeCaret > 4 ? 1 : 0), formattedPassport.Length);
                _formattingPassport = false;
            }
        }

        private void UpdatePrice()
        {
            if (_initializing)
            {
                return;
            }

            if (!(RouteCombo.SelectedItem is RouteOption routeOption)
                || !int.TryParse(QuantityText.Text, out int quantity)
                || quantity <= 0
                || !(DiscountCombo.SelectedItem is DiscountOption))
            {
                DurationText.Text = "Выберите рейс и льготу, затем укажите положительное количество билетов.";
                UnitPriceText.Text = "—";
                CostText.Text = string.Empty;
                return;
            }

            var duration = GetDuration(routeOption.Route);
            if (duration <= TimeSpan.Zero)
            {
                DurationText.Text = "В рейсе указана некорректная длительность.";
                UnitPriceText.Text = "—";
                CostText.Text = string.Empty;
                return;
            }

            if (!TryCalculatePrice(quantity, out decimal total, out decimal unitPrice))
            {
                DurationText.Text = "Стоимость рейса превышает допустимый предел.";
                UnitPriceText.Text = "—";
                CostText.Text = string.Empty;
                return;
            }

            var discount = (DiscountOption)DiscountCombo.SelectedItem;

            DurationText.Text = "Длительность: " + FormatDuration(duration)
                + ". Тариф: " + HourlyRate.ToString("N2", CultureInfo.CurrentCulture) + " ₽/час на билет.";
            UnitPriceText.Text = unitPrice.ToString("N2", CultureInfo.CurrentCulture) + " ₽";
            CostText.Text = total.ToString("N2", CultureInfo.CurrentCulture);
            DiscountInfoText.Text = discount.IsLegacy
                ? "Для сохраненной ранее льготы размер скидки неизвестен; сейчас применяется 0%. Выберите новую льготу для скидки."
                : "Скидка: " + discount.Percent + "%. Стоимость рассчитана за " + quantity + " билет(а/ов).";
        }

        private static TimeSpan GetDuration(Raspisanie route)
        {
            var departure = route.Data_otprav.Date.Add(route.Otprav_time);
            var arrival = route.Data_prib.Date.Add(route.Prib_time);
            return arrival - departure;
        }

        private static string FormatDuration(TimeSpan duration)
        {
            var totalHours = (int)duration.TotalHours;
            return totalHours + " ч " + duration.Minutes + " мин";
        }

        private void SaveSale_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(PassengerText.Text)
                || string.IsNullOrWhiteSpace(PassportText.Text)
                || !SaleDatePicker.SelectedDate.HasValue
                || !(RouteCombo.SelectedItem is RouteOption)
                || !(DiscountCombo.SelectedItem is DiscountOption))
            {
                MessageBox.Show("Укажите дату продажи, ФИО и паспорт пассажира, рейс и льготу.",
                    "Проверьте данные", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var passportDigits = new string(PassportText.Text
                .Where(character => character >= '0' && character <= '9')
                .ToArray());
            if (passportDigits.Length != 10)
            {
                MessageBox.Show("Паспорт должен содержать 10 цифр: 4 цифры серии и 6 цифр номера.",
                    "Некорректный паспорт", MessageBoxButton.OK, MessageBoxImage.Warning);
                PassportText.Focus();
                return;
            }

            if (!int.TryParse(QuantityText.Text, out int quantity) || quantity <= 0)
            {
                MessageBox.Show("Количество билетов должно быть положительным целым числом.",
                    "Неверное количество", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!TryCalculatePrice(quantity, out decimal cost, out decimal unitPrice))
            {
                MessageBox.Show("Не удалось рассчитать стоимость. Проверьте даты и время выбранного рейса.",
                    "Некорректный рейс", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (PassengerText.Text.Trim().Length > 150
                || PassportText.Text.Trim().Length > 50
                || ((DiscountCombo.SelectedItem as DiscountOption).Value ?? string.Empty).Trim().Length > 50)
            {
                MessageBox.Show("ФИО пассажира не должно превышать 150 символов, паспорт и название льготы — 50 символов.",
                    "Слишком длинное значение", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var sale = _currentSale ?? new Prodazhi();
            try
            {

                if (_currentSale == null)
                {
                    sale.ID_bileta = (context.Prodazhi
                        .Select(item => (int?)item.ID_bileta)
                        .Max() ?? 0) + 1;
                    TicketIdText.Text = sale.ID_bileta.ToString();
                }

                sale.Date_prodazhi = SaleDatePicker.SelectedDate;
                sale.FIO_passazhira = PassengerText.Text.Trim();
                sale.Passport_info = PassportText.Text.Trim();
                sale.ID_reysa = ((RouteOption)RouteCombo.SelectedItem).Route.ID_reysa;
                sale.Kol_billetov = quantity;
                var selectedDiscount = (DiscountOption)DiscountCombo.SelectedItem;

                if (!string.IsNullOrWhiteSpace(selectedDiscount.Value)
                    && quantity != 1)
                {
                    MessageBox.Show(
                        "Для льготного билета количество должно быть равно 1.",
                        "Ограничение льготы",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
                var routeId = ((RouteOption)RouteCombo.SelectedItem).Route.ID_reysa;

                if (!string.IsNullOrWhiteSpace(selectedDiscount.Value))
                {
                    var duplicateDiscountSale = context.Prodazhi
                        .Where(item =>
                            item.ID_reysa == routeId
                            && item.Lgoti != null)
                        .ToList()
                        .FirstOrDefault(item =>
                        {
                            if (_currentSale != null
                                && item.ID_bileta == _currentSale.ID_bileta)
                            {
                                return false;
                            }

                            var existingPassportDigits = new string(
                                (item.Passport_info ?? string.Empty)
                                    .Where(character =>
                                        character >= '0' && character <= '9')
                                    .ToArray());

                            return !string.IsNullOrWhiteSpace(item.Lgoti)
                                && existingPassportDigits == passportDigits;
                        });

                    if (duplicateDiscountSale != null)
                    {
                        MessageBox.Show(
                            "Для этого пассажира уже оформлен льготный билет на данный рейс.",
                            "Льгота уже использована",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }
                }
                sale.Lgoti = selectedDiscount.Value;
                sale.Stoimost = cost;

                if (_currentSale == null)
                {
                    context.Prodazhi.Add(sale);
                }

                context.SaveChanges();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                if (_currentSale == null)
                {
                    context.Entry(sale).State = System.Data.Entity.EntityState.Detached;
                }

                Manager.ShowPersistenceError("сохранить", "продажу билета", ex);
            }
        }

        private bool TryCalculatePrice(int quantity, out decimal total, out decimal unitPrice)
        {
            total = 0;
            unitPrice = 0;
            if (!(RouteCombo.SelectedItem is RouteOption routeOption)
                || !(DiscountCombo.SelectedItem is DiscountOption discount))
            {
                return false;
            }

            var duration = GetDuration(routeOption.Route);
            if (duration <= TimeSpan.Zero)
            {
                return false;
            }

            unitPrice = decimal.Round(HourlyRate * (decimal)duration.TotalHours, 2,
                MidpointRounding.AwayFromZero);
            total = decimal.Round(unitPrice * quantity * (100 - discount.Percent) / 100m, 2,
                MidpointRounding.AwayFromZero);
            return total <= 99999999.99m;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    public class DiscountOption
    {
        public string Value { get; set; }
        public string DisplayText { get; set; }
        public int Percent { get; set; }
        public bool IsLegacy { get; set; }
    }
}
