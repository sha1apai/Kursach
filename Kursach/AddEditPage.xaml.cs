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

            ComboTrain.ItemsSource = context.Poezda
                .OrderBy(p => p.ID_poezda)
                .ToList();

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
                return;
            }

            PageTitle.Text = "Редактирование рейса";
            ComboTrain.SelectedValue = _currentReys.ID_poezda;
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
            var reys = _currentReys ?? new Raspisanie();

            try
            {
                reys.ID_poezda = Convert.ToInt32(ComboTrain.SelectedValue);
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

        private void Time_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(character =>
                (character >= '0' && character <= '9') || character == ':');
        }

        private void Time_TextChanged(object sender, TextChangedEventArgs e)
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

            if (digits.Length == 4
                && int.TryParse(digits.Substring(0, 2), out int hour)
                && int.TryParse(digits.Substring(2, 2), out int minute))
            {
                digits = $"{Math.Min(hour, 23):D2}{Math.Min(minute, 59):D2}";
            }

            string formattedText;

            if (digits.Length < 2)
            {
                formattedText = digits;
            }
            else if (digits.Length == 2)
            {
                formattedText = digits + ":";
            }
            else
            {
                formattedText = digits.Substring(0, 2) + ":" + digits.Substring(2);
            }

            _formattingTime = true;

            try
            {
                if (textBox.Text != formattedText)
                {
                    textBox.Text = formattedText;
                }

                var formattedCaretIndex = digitsBeforeCaret
                    + (digitsBeforeCaret >= 2 && digits.Length >= 2 ? 1 : 0);

                textBox.CaretIndex = Math.Min(formattedCaretIndex, formattedText.Length);
            }
            finally
            {
                _formattingTime = false;
            }
        }

        private void Time_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                TryCreateTime(textBox, out _);
            }
        }

        private static bool TryCreateTime(TextBox textBox, out TimeSpan time)
        {
            var parts = textBox.Text.Split(':').Where(part => part.Length > 0).ToArray();

            if (parts.Length != 2
                || !int.TryParse(parts[0], out int hour)
                || !int.TryParse(parts[1], out int minute)
                || hour < 0
                || minute < 0)
            {
                time = TimeSpan.Zero;
                return false;
            }

            hour = Math.Min(hour, 23);
            minute = Math.Min(minute, 59);

            textBox.Text = $"{hour:D2}:{minute:D2}";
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
