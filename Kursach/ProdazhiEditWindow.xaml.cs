using System;
using System.Globalization;
using System.Linq;
using System.Windows;

namespace Kursach
{
    public partial class ProdazhiEditWindow : Window
    {
        private readonly Prodazhi _currentSale;

        public ProdazhiEditWindow(Prodazhi sale)
        {
            InitializeComponent();
            _currentSale = sale;
            LoadRoutes();

            if (_currentSale == null)
            {
                PageTitle.Text = "Добавление продажи";
                SaleDatePicker.SelectedDate = DateTime.Today;
                QuantityText.Text = "1";
                return;
            }

            PageTitle.Text = "Редактирование продажи №" + _currentSale.ID_bileta;
            TicketIdText.Text = _currentSale.ID_bileta.ToString();
            SaleDatePicker.SelectedDate = _currentSale.Date_prodazhi;
            PassengerText.Text = _currentSale.FIO_passazhira;
            PassportText.Text = _currentSale.Passport_info;
            RouteCombo.SelectedValue = _currentSale.ID_reysa;
            QuantityText.Text = _currentSale.Kol_billetov.HasValue
                ? _currentSale.Kol_billetov.Value.ToString()
                : string.Empty;
            DiscountText.Text = _currentSale.Lgoti;
            CostText.Text = _currentSale.Stoimost.ToString("0.00", CultureInfo.CurrentCulture);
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
                        + route.Mesto_prib + " (" + route.Data_otprav.ToString("dd.MM.yyyy") + ")"
                }).ToList();

                if (_currentSale == null)
                {
                    TicketIdText.Text = ((context.Prodazhi
                        .Select(item => (int?)item.ID_bileta)
                        .Max() ?? 0) + 1).ToString();
                    RouteCombo.SelectedIndex = RouteCombo.Items.Count > 0 ? 0 : -1;
                }
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "рейсы и продажи", ex);
            }
        }

        private void SaveSale_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(PassengerText.Text)
                || string.IsNullOrWhiteSpace(PassportText.Text)
                || RouteCombo.SelectedValue == null)
            {
                MessageBox.Show("Заполните ФИО пассажира и паспорт, затем выберите рейс.",
                    "Проверьте данные", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int? quantity = null;
            if (!string.IsNullOrWhiteSpace(QuantityText.Text))
            {
                if (!int.TryParse(QuantityText.Text, out int parsedQuantity) || parsedQuantity <= 0)
                {
                    MessageBox.Show("Количество билетов должно быть положительным целым числом.",
                        "Неверное количество", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                quantity = parsedQuantity;
            }

            if (!decimal.TryParse(CostText.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal cost)
                || cost < 0)
            {
                MessageBox.Show("Укажите стоимость как неотрицательное число.",
                    "Неверная стоимость", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (PassengerText.Text.Trim().Length > 150
                || PassportText.Text.Trim().Length > 50
                || (DiscountText.Text ?? string.Empty).Trim().Length > 50)
            {
                MessageBox.Show("ФИО пассажира не должно превышать 150 символов, паспорт и льготы — 50 символов.",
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
                sale.ID_reysa = Convert.ToInt32(RouteCombo.SelectedValue);
                sale.Kol_billetov = quantity;
                sale.Lgoti = string.IsNullOrWhiteSpace(DiscountText.Text) ? null : DiscountText.Text.Trim();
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

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
