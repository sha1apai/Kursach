using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    public partial class AddEditPage : Page
    {
        private readonly Raspisanie _currentReys;

        public AddEditPage(Raspisanie currentReys)
        {
            InitializeComponent();
            InitializeTimePickers();

            _currentReys = currentReys;

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            ComboTrain.ItemsSource = context.Poezda
                .OrderBy(p => p.ID_poezda)
                .ToList();

            if (_currentReys == null)
            {
                PageTitle.Text = "Добавление рейса";
                DPDepartureDate.SelectedDate = DateTime.Today;
                DPAarrivalDate.SelectedDate = DateTime.Today;
                return;
            }

            PageTitle.Text = "Редактирование рейса";
            ComboTrain.SelectedValue = _currentReys.ID_poezda;
            TBDeparturePlace.Text = _currentReys.Mesto_otprav;
            DPDepartureDate.SelectedDate = _currentReys.Data_otprav;
            ComboDepartureHour.SelectedIndex = _currentReys.Otprav_time.Hours;
            ComboDepartureMinute.SelectedIndex = _currentReys.Otprav_time.Minutes;
            TBArrivalPlace.Text = _currentReys.Mesto_prib;
            DPAarrivalDate.SelectedDate = _currentReys.Data_prib;
            ComboArrivalHour.SelectedIndex = _currentReys.Prib_time.Hours;
            ComboArrivalMinute.SelectedIndex = _currentReys.Prib_time.Minutes;
        }

        private void SaveBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ComboTrain.SelectedValue == null)
            {
                MessageBox.Show("Выберите поезд.");
                return;
            }

            if (string.IsNullOrWhiteSpace(TBDeparturePlace.Text)
                || string.IsNullOrWhiteSpace(TBArrivalPlace.Text))
            {
                MessageBox.Show("Укажите места отправления и прибытия.");
                return;
            }

            if (!DPDepartureDate.SelectedDate.HasValue
                || !DPAarrivalDate.SelectedDate.HasValue)
            {
                MessageBox.Show("Укажите даты отправления и прибытия.");
                return;
            }

            if (ComboDepartureHour.SelectedIndex < 0
                || ComboDepartureMinute.SelectedIndex < 0
                || ComboArrivalHour.SelectedIndex < 0
                || ComboArrivalMinute.SelectedIndex < 0)
            {
                MessageBox.Show("Выберите время отправления и прибытия.");
                return;
            }

            var departureTime = new TimeSpan(
                ComboDepartureHour.SelectedIndex,
                ComboDepartureMinute.SelectedIndex,
                0);

            var arrivalTime = new TimeSpan(
                ComboArrivalHour.SelectedIndex,
                ComboArrivalMinute.SelectedIndex,
                0);

            var departureDateTime = DPDepartureDate.SelectedDate.Value.Date.Add(departureTime);
            var arrivalDateTime = DPAarrivalDate.SelectedDate.Value.Date.Add(arrivalTime);

            if (arrivalDateTime <= departureDateTime)
            {
                MessageBox.Show("Прибытие должно быть позже отправления.");
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var reys = _currentReys ?? new Raspisanie();

            reys.ID_poezda = Convert.ToInt32(ComboTrain.SelectedValue);
            reys.Mesto_otprav = TBDeparturePlace.Text.Trim();
            reys.Data_otprav = DPDepartureDate.SelectedDate.Value.Date;
            reys.Otprav_time = departureTime;
            reys.Mesto_prib = TBArrivalPlace.Text.Trim();
            reys.Data_prib = DPAarrivalDate.SelectedDate.Value.Date;
            reys.Prib_time = arrivalTime;

            try
            {
                if (_currentReys == null)
                {
                    context.Raspisanie.Add(reys);
                }

                context.SaveChanges();
                Manager.MainFrame.GoBack();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось сохранить рейс: {ex.Message}");
            }
        }

        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            if (Manager.MainFrame.CanGoBack)
            {
                Manager.MainFrame.GoBack();
            }
        }

        private void InitializeTimePickers()
        {
            var hours = Enumerable.Range(0, 24)
                .Select(value => value.ToString("D2"))
                .ToList();

            var minutes = Enumerable.Range(0, 60)
                .Select(value => value.ToString("D2"))
                .ToList();

            ComboDepartureHour.ItemsSource = hours;
            ComboArrivalHour.ItemsSource = hours;
            ComboDepartureMinute.ItemsSource = minutes;
            ComboArrivalMinute.ItemsSource = minutes;
        }
    }
}
