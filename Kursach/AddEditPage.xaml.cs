using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Kursach
{
    public partial class AddEditPage : Window
    {
        private readonly Raspisanie _currentReys;
        private readonly List<string> _places;
        private bool _updatingPlaceChoices;
        private bool _formattingTime;

        public AddEditPage(Raspisanie currentReys)
        {
            InitializeComponent();

            _currentReys = currentReys;

            var context = ZheleznodorozhniyVokzalEntities.GetContext();

            var departurePlaces = context.Raspisanie
                .Select(p => p.Mesto_otprav)
                .ToList();

            var arrivalPlaces = context.Raspisanie
                .Select(p => p.Mesto_prib)
                .ToList();

            _places = departurePlaces
                .Concat(arrivalPlaces)
                .Where(place => !string.IsNullOrWhiteSpace(place))
                .Select(place => place.Trim())
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(place => place)
                .ToList();

            ComboDeparturePlace.ItemsSource = _places;
            ComboArrivalPlace.ItemsSource = _places;

            if (_currentReys == null)
            {
                PageTitle.Text = "Добавление рейса";
                DPDepartureDate.SelectedDate = DateTime.Today;
                DPAarrivalDate.SelectedDate = DateTime.Today;
            }
            else
            {
                PageTitle.Text = "Редактирование рейса";
                DPDepartureDate.SelectedDate = _currentReys.Data_otprav;
                DPAarrivalDate.SelectedDate = _currentReys.Data_prib;

                _updatingPlaceChoices = true;
                ComboDeparturePlace.SelectedItem = _currentReys.Mesto_otprav;
                ComboArrivalPlace.SelectedItem = _currentReys.Mesto_prib;
                _updatingPlaceChoices = false;

                TBDepartureTime.Text = _currentReys.Otprav_time.ToString(@"hh\:mm");
                TBArrivalTime.Text = _currentReys.Prib_time.ToString(@"hh\:mm");

                RefreshPlaceChoices();
            }

            RefreshAvailableTrains();
        }

        private void ScheduleDateOrTimeChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            RefreshAvailableTrains();
        }

        private void RefreshAvailableTrains()
        {
            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var allTrains = context.Poezda
                .OrderBy(train => train.ID_poezda)
                .ToList();

            var previousTrainId = ComboTrain.SelectedValue == null
                ? (_currentReys == null
                    ? (int?)null
                    : _currentReys.ID_poezda)
                : Convert.ToInt32(ComboTrain.SelectedValue);

            TimeSpan departureTime = TimeSpan.Zero;
            TimeSpan arrivalTime = TimeSpan.Zero;

            var hasValidSchedule =
                DPDepartureDate.SelectedDate.HasValue
                && DPAarrivalDate.SelectedDate.HasValue
                && TryCreateTime(TBDepartureTime, out departureTime)
                && TryCreateTime(TBArrivalTime, out arrivalTime);

            if (!hasValidSchedule)
            {
                ComboTrain.ItemsSource = allTrains;
                ComboTrain.SelectedValue = previousTrainId;
                ComboTrain.IsEnabled = false;
                return;
            }

            var departureDateTime =
                DPDepartureDate.SelectedDate.Value.Date.Add(departureTime);
            var arrivalDateTime =
                DPAarrivalDate.SelectedDate.Value.Date.Add(arrivalTime);

            if (arrivalDateTime <= departureDateTime)
            {
                ComboTrain.ItemsSource = allTrains;
                ComboTrain.SelectedValue = previousTrainId;
                ComboTrain.IsEnabled = false;
                return;
            }

            if (arrivalDateTime - departureDateTime < TimeSpan.FromHours(2))
            {
                ComboTrain.ItemsSource = allTrains;
                ComboTrain.SelectedValue = previousTrainId;
                ComboTrain.IsEnabled = false;
                return;
            }

            var departureDate = DPDepartureDate.SelectedDate.Value.Date;
            var arrivalDate = DPAarrivalDate.SelectedDate.Value.Date;

            var occupiedTrainIds = context.Raspisanie
                .ToList()
                .Where(reys =>
                    _currentReys == null
                    || reys.ID_reysa != _currentReys.ID_reysa)
                .Where(reys =>
                    departureDate <= reys.Data_prib.Date
                    && reys.Data_otprav.Date <= arrivalDate)
                .Select(reys => reys.ID_poezda)
                .Distinct()
                .ToList();

            var availableTrains = allTrains
                .Where(train => !occupiedTrainIds.Contains(train.ID_poezda))
                .ToList();

            ComboTrain.ItemsSource = availableTrains;
            ComboTrain.IsEnabled = true;

            if (previousTrainId.HasValue
                && availableTrains.Any(train =>
                    train.ID_poezda == previousTrainId.Value))
            {
                ComboTrain.SelectedValue = previousTrainId.Value;
            }
            else
            {
                ComboTrain.SelectedItem = null;
            }
        }

        private void SaveBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ComboTrain.SelectedValue == null)
            {
                MessageBox.Show("Выберите поезд.");
                return;
            }

            if (ComboDeparturePlace.SelectedItem == null
                || ComboArrivalPlace.SelectedItem == null)
            {
                MessageBox.Show("Выберите места отправления и прибытия.");
                return;
            }

            var departurePlace = ComboDeparturePlace.SelectedItem.ToString();
            var arrivalPlace = ComboArrivalPlace.SelectedItem.ToString();

            if (AreSamePlace(departurePlace, arrivalPlace))
            {
                MessageBox.Show("Места отправления и прибытия должны различаться.");
                return;
            }

            if (!DPDepartureDate.SelectedDate.HasValue
                || !DPAarrivalDate.SelectedDate.HasValue)
            {
                MessageBox.Show("Укажите даты отправления и прибытия.");
                return;
            }

            if (!TryCreateTime(TBDepartureTime, out TimeSpan departureTime)
                || !TryCreateTime(TBArrivalTime, out TimeSpan arrivalTime))
            {
                MessageBox.Show("Введите время в формате ЧЧ:ММ.");
                return;
            }

            var departureDateTime = DPDepartureDate.SelectedDate.Value.Date.Add(departureTime);
            var arrivalDateTime = DPAarrivalDate.SelectedDate.Value.Date.Add(arrivalTime);

            if (arrivalDateTime <= departureDateTime)
            {
                MessageBox.Show("Прибытие должно быть позже отправления.");
                return;
            }
            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var trainId = Convert.ToInt32(ComboTrain.SelectedValue);
            var departureDate = DPDepartureDate.SelectedDate.Value.Date;
            var arrivalDate = DPAarrivalDate.SelectedDate.Value.Date;

            var conflictingReys = context.Raspisanie
                .Where(item => item.ID_poezda == trainId)
                .ToList()
                .FirstOrDefault(item =>
                    (_currentReys == null
                     || item.ID_reysa != _currentReys.ID_reysa)
                    && departureDate <= item.Data_prib.Date
                    && item.Data_otprav.Date <= arrivalDate);

            if (conflictingReys != null)
            {
                MessageBox.Show(
                    "У этого поезда уже есть рейс, даты которого пересекаются "
                        + "с выбранным периодом: "
                        + conflictingReys.Data_otprav.ToShortDateString()
                        + " — "
                        + conflictingReys.Data_prib.ToShortDateString()
                        + ".",
                    "Даты рейсов пересекаются",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var reys = _currentReys ?? new Raspisanie();

            try
            {
                reys.ID_poezda = trainId;
                reys.Mesto_otprav = departurePlace;
                reys.Data_otprav = DPDepartureDate.SelectedDate.Value.Date;
                reys.Otprav_time = departureTime;
                reys.Mesto_prib = arrivalPlace;
                reys.Data_prib = DPAarrivalDate.SelectedDate.Value.Date;
                reys.Prib_time = arrivalTime;

                if (_currentReys == null)
                {
                    context.Raspisanie.Add(reys);
                }

                context.SaveChanges();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                if (_currentReys == null)
                {
                    context.Entry(reys).State = System.Data.Entity.EntityState.Detached;
                }
                else
                {
                    context.Entry(reys).Reload();
                }

                Manager.ShowPersistenceError("сохранить", "рейс", ex);
            }
        }

        private void Place_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_updatingPlaceChoices)
            {
                RefreshPlaceChoices();
            }
        }

        private void RefreshPlaceChoices()
        {
            if (_updatingPlaceChoices)
            {
                return;
            }

            _updatingPlaceChoices = true;

            var departurePlace = ComboDeparturePlace.SelectedItem as string;
            var arrivalPlace = ComboArrivalPlace.SelectedItem as string;

            ComboDeparturePlace.ItemsSource = _places
                .Where(place => !AreSamePlace(place, arrivalPlace))
                .ToList();

            ComboArrivalPlace.ItemsSource = _places
                .Where(place => !AreSamePlace(place, departurePlace))
                .ToList();

            ComboDeparturePlace.SelectedItem = departurePlace;
            ComboArrivalPlace.SelectedItem = arrivalPlace;

            _updatingPlaceChoices = false;
        }

        private void Time_PreviewTextInput(
            object sender,
            TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(character =>
                character >= '0' && character <= '9');
        }

        private void Time_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (_formattingTime || !(sender is TextBox textBox))
            {
                return;
            }

            var caretIndex = Math.Min(textBox.CaretIndex, textBox.Text.Length);
            var digitsBeforeCaret = textBox.Text
                .Substring(0, caretIndex)
                .Count(character => character >= '0' && character <= '9');

            var digits = new string(textBox.Text
                .Where(character => character >= '0' && character <= '9')
                .Take(4)
                .ToArray());

            // Ограничиваем часы и минуты после ввода всех четырёх цифр.
            // Например, 2555 будет преобразовано в 23:59.
            if (digits.Length == 4)
            {
                var hour = int.Parse(digits.Substring(0, 2));
                var minute = int.Parse(digits.Substring(2, 2));

                hour = Math.Min(hour, 23);
                minute = Math.Min(minute, 59);

                digits = hour.ToString("D2") + minute.ToString("D2");
            }

            var formattedText = digits.Length > 2
                ? digits.Substring(0, 2) + ":" + digits.Substring(2)
                : digits;

            _formattingTime = true;

            try
            {
                if (textBox.Text != formattedText)
                {
                    textBox.Text = formattedText;
                }

                var validDigitsBeforeCaret =
                    Math.Min(digitsBeforeCaret, digits.Length);

                var formattedCaretIndex = validDigitsBeforeCaret
                    + (validDigitsBeforeCaret > 2 ? 1 : 0);

                textBox.CaretIndex = Math.Min(
                    formattedCaretIndex,
                    formattedText.Length);
            }
            finally
            {
                _formattingTime = false;
            }

            RefreshAvailableTrains();
        }

        private void Time_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!(sender is TextBox textBox))
            {
                return;
            }

            if (TryCreateTime(textBox, out TimeSpan time))
            {
                textBox.Text = time.ToString(@"hh\:mm");
            }

            RefreshAvailableTrains();
        }

        private static bool TryCreateTime(
            TextBox textBox,
            out TimeSpan time)
        {
            time = TimeSpan.Zero;

            var text = textBox.Text.Trim();

            if (text.Length != 4 && text.Length != 5)
            {
                return false;
            }

            if (text.Length == 5 && text[2] != ':')
            {
                return false;
            }

            var digits = new string(text
                .Where(character => character >= '0' && character <= '9')
                .ToArray());

            if (digits.Length != 4
                || !int.TryParse(digits.Substring(0, 2), out int hour)
                || !int.TryParse(digits.Substring(2, 2), out int minute)
                || hour > 23
                || minute > 59)
            {
                return false;
            }

            time = new TimeSpan(hour, minute, 0);
            return true;
        }

        private static bool AreSamePlace(string first, string second)
        {
            return !string.IsNullOrWhiteSpace(first)
                && !string.IsNullOrWhiteSpace(second)
                && string.Equals(
                    first.Trim(),
                    second.Trim(),
                    StringComparison.CurrentCultureIgnoreCase);
        }

        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
