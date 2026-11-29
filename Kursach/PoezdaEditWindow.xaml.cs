using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    public partial class PoezdaEditWindow : Window
    {
        private readonly Poezda _currentTrain;
        public int? SavedTrainId { get; private set; }

        public PoezdaEditWindow(Poezda train)
        {
            InitializeComponent();
            _currentTrain = train;
            LoadEditorOptions();

            TrainTypeCombo.AddHandler(
                TextBox.TextChangedEvent,
                new TextChangedEventHandler(TrainTypeCombo_TextChanged));

            if (_currentTrain == null)
            {
                ReleaseDatePicker.SelectedDate = DateTime.Today;
                TrainTypeCombo.SelectedIndex = 0;
                UpdateCarsForTrainType();
                AssignedBrigadesText.Text = "Бригаду можно назначить из списка ниже.";
            }
            else
            {
                ReleaseDatePicker.SelectedDate = _currentTrain.Data_vipuska;
                CarsText.Text = _currentTrain.Kol_vagonov.HasValue
                    ? _currentTrain.Kol_vagonov.Value.ToString()
                    : string.Empty;
                TrainTypeCombo.Text = _currentTrain.Tip_poezda;

                if (_currentTrain.Tip_poezda == "Высокоскоростной")
                {
                    HighSpeedCarsCombo.SelectedIndex =
                        _currentTrain.Kol_vagonov == 16 ? 1 : 0;
                }

                UpdateCarsControls();

                var currentBrigades = ZheleznodorozhniyVokzalEntities.GetContext().Brigadi
                    .Where(brigade => brigade.ID_poezda == _currentTrain.ID_poezda)
                    .ToList();

                CreateBrigadeButton.IsEnabled = currentBrigades.Count == 0;
                DeleteBrigadeButton.Visibility = currentBrigades.Count == 0
                    ? Visibility.Collapsed
                    : Visibility.Visible;

                AssignedBrigadesText.Text = currentBrigades.Count == 0
                    ? "Сейчас бригада не назначена."
                    : currentBrigades.Count == 1
                        ? "Сейчас назначена бригада №" + currentBrigades[0].ID_brigadi
                        : "К поезду привязано несколько бригад.";

                if (currentBrigades.Count == 1)
                {
                    BrigadeCombo.SelectedValue = currentBrigades[0].ID_brigadi;
                }
            }
        }

        private void LoadEditorOptions()
        {
            var types = new[] { "Общий", "Скоростной", "Высокоскоростной" };
            TrainTypeCombo.ItemsSource = types;
            BrigadeCombo.ItemsSource = new BrigadeOption[0];

            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                TrainTypeCombo.ItemsSource = types
                    .Concat(context.Poezda
                        .Select(train => train.Tip_poezda)
                        .ToList())
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .ToList();

                var options = context.Brigadi
                    .ToList()
                    .Select(brigade =>
                    {
                        var isCurrentTrainBrigade = _currentTrain != null
                            && brigade.ID_poezda == _currentTrain.ID_poezda;
                        return new BrigadeOption
                        {
                            Brigade = brigade,
                            IsCurrentTrainBrigade = isCurrentTrainBrigade,
                            DisplayText = "Бригада №" + brigade.ID_brigadi
                                + (isCurrentTrainBrigade
                                    ? " (назначена этому поезду)"
                                    : " (закреплена за поездом №" + brigade.ID_poezda + ")")
                        };
                    })
                    .OrderByDescending(option => option.IsCurrentTrainBrigade)
                    .ThenBy(option => option.Brigade.ID_brigadi)
                    .ToList();
                var hasCurrentTrainBrigade = options.Any(option => option.IsCurrentTrainBrigade);
                if (_currentTrain == null || !hasCurrentTrainBrigade)
                {
                    options.Insert(0, new BrigadeOption
                    {
                        DisplayText = _currentTrain == null
                            ? "Не назначать бригаду"
                            : "Не менять назначение"
                    });
                }

                BrigadeCombo.ItemsSource = options;
                if (_currentTrain == null || !hasCurrentTrainBrigade)
                {
                    BrigadeCombo.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "типы поездов и бригады", ex);
            }
        }

        private bool TryGetTrainDetails(out DateTime releaseDate, out int? carCount)
        {
            releaseDate = default(DateTime);
            carCount = null;
            if (!ReleaseDatePicker.SelectedDate.HasValue
                || string.IsNullOrWhiteSpace(TrainTypeCombo.Text))
            {
                MessageBox.Show("Укажите дату выпуска и тип поезда.",
                    "Проверьте данные", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (TrainTypeCombo.Text.Trim().Length > 50)
            {
                MessageBox.Show("Тип поезда не должен превышать 50 символов.",
                    "Слишком длинное значение", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            var trainType = TrainTypeCombo.Text.Trim();
            var minimumReleaseYear = trainType == "Высокоскоростной"
                ? 2009
                : trainType == "Скоростной"
                    ? 2013
                    : 0;

            if (minimumReleaseYear > 0
                && ReleaseDatePicker.SelectedDate.Value.Year < minimumReleaseYear)
            {
                MessageBox.Show(
                    "Для поезда типа «" + trainType
                        + "» дата выпуска не может быть раньше 01.01."
                        + minimumReleaseYear + ".",
                    "Недопустимая дата выпуска",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            int parsedCount;

            if (trainType == "Высокоскоростной")
            {
                if (!(HighSpeedCarsCombo.SelectedItem
                    is System.Windows.Controls.ComboBoxItem selectedCars)
                    || !int.TryParse(selectedCars.Tag.ToString(), out parsedCount))
                {
                    MessageBox.Show(
                        "Выберите количество вагонов.",
                        "Неверное количество",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return false;
                }
            }
            else if (!int.TryParse(CarsText.Text, out parsedCount)
                || parsedCount < 0)
            {
                MessageBox.Show(
                    "Количество вагонов должно быть целым неотрицательным числом.",
                    "Неверное количество",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            if (trainType == "Высокоскоростной"
                && parsedCount != 8
                && parsedCount != 16)
            {
                MessageBox.Show(
                    "Для высокоскоростного поезда допустимо только 8 или 16 вагонов.",
                    "Неверное количество вагонов",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            if (trainType == "Скоростной"
                && (parsedCount < 6 || parsedCount > 20))
            {
                MessageBox.Show(
                    "Для скоростного поезда количество вагонов должно быть от 6 до 20.",
                    "Неверное количество вагонов",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            if (trainType == "Общий"
                && (parsedCount < 10 || parsedCount > 24))
            {
                MessageBox.Show(
                    "Для общего поезда количество вагонов должно быть от 10 до 24.",
                    "Неверное количество вагонов",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            carCount = parsedCount;
            releaseDate = ReleaseDatePicker.SelectedDate.Value.Date;
            return true;
        }

        private void ApplyTrainDetails(Poezda train, DateTime releaseDate, int? carCount)
        {
            train.Data_vipuska = releaseDate;
            train.Kol_vagonov = carCount;
            train.Tip_poezda = TrainTypeCombo.Text.Trim();
        }

        private void CreateBrigade_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTrain != null
                || !TryGetTrainDetails(out DateTime releaseDate, out int? carCount))
            {
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var train = new Poezda();
            ApplyTrainDetails(train, releaseDate, carCount);

            try
            {
                context.Poezda.Add(train);
                context.SaveChanges();
            }
            catch (Exception ex)
            {
                context.Entry(train).State = System.Data.Entity.EntityState.Detached;
                Manager.ShowPersistenceError("сохранить", "поезд", ex);
                return;
            }

            var brigadeWindow = new BrigadiEditWindow(null, train.ID_poezda)
            {
                Owner = this
            };
            if (brigadeWindow.ShowDialog() != true)
            {
                MessageBox.Show("Поезд сохранен. Бригаду можно создать позже в разделе «Бригады».",
                    "Бригада не создана", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            SavedTrainId = train.ID_poezda;
            DialogResult = true;
            Close();
        }

        private void SaveTrain_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetTrainDetails(out DateTime releaseDate, out int? carCount))
            {
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var train = _currentTrain ?? new Poezda();
            var selectedOption = BrigadeCombo.SelectedItem as BrigadeOption;
            var selectedBrigade = selectedOption == null ? null : selectedOption.Brigade;
            var assignedBrigades = _currentTrain == null
                ? new System.Collections.Generic.List<Brigadi>()
                : context.Brigadi.Where(brigade => brigade.ID_poezda == _currentTrain.ID_poezda).ToList();

            if (assignedBrigades.Count > 1)
            {
                MessageBox.Show(
                    "У поезда уже привязано больше одной бригады.",
                    "Нужно исправить назначения",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (_currentTrain == null
                && selectedBrigade == null
                && MessageBox.Show(
                    "Точно сохранить новый поезд без бригады?",
                    "Поезд без бригады",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            if (_currentTrain != null
                && assignedBrigades.Count == 0
                && selectedBrigade == null
                && MessageBox.Show(
                    "У поезда №" + _currentTrain.ID_poezda
                        + " не назначена бригада. Точно сохранить поезд без бригады?",
                    "Подтверждение сохранения без бригады",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            var shouldSwap = _currentTrain != null
                && selectedBrigade != null
                && assignedBrigades.Count == 1
                && assignedBrigades[0].ID_brigadi != selectedBrigade.ID_brigadi
                && selectedBrigade.ID_poezda != _currentTrain.ID_poezda;

            if (shouldSwap
                && MessageBox.Show(
                    "Поменять поезда местами у бригад №"
                        + assignedBrigades[0].ID_brigadi
                        + " и №" + selectedBrigade.ID_brigadi + "?",
                    "Замена бригады",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            ApplyTrainDetails(train, releaseDate, carCount);

            try
            {
                using (var transaction = context.Database.BeginTransaction())
                {
                    if (_currentTrain == null)
                    {
                        context.Poezda.Add(train);
                    }

                    context.SaveChanges();
                    var trainId = train.ID_poezda;

                    if (selectedBrigade != null)
                    {
                        if (shouldSwap)
                        {
                            assignedBrigades[0].ID_poezda = selectedBrigade.ID_poezda;
                        }

                        selectedBrigade.ID_poezda = trainId;
                    }

                    context.SaveChanges();
                    transaction.Commit();
                }

                SavedTrainId = train.ID_poezda;
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                if (_currentTrain == null)
                {
                    context.Entry(train).State = System.Data.Entity.EntityState.Detached;
                }
                else
                {
                    context.Entry(train).Reload();
                }

                Manager.ShowPersistenceError("сохранить", "поезд", ex);
            }
        }

        private void DeleteBrigade_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTrain == null)
            {
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var assignedBrigades = context.Brigadi
                .Where(brigade => brigade.ID_poezda == _currentTrain.ID_poezda)
                .ToList();

            if (assignedBrigades.Count == 0)
            {
                DeleteBrigadeButton.Visibility = Visibility.Collapsed;
                return;
            }

            var confirmation = assignedBrigades.Count == 1
                ? "Удалить бригаду №" + assignedBrigades[0].ID_brigadi
                    + "? Поезд останется без бригады."
                : "Удалить все бригады этого поезда? Поезд останется без бригад.";
            if (MessageBox.Show(confirmation, "Удаление бригады",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                using (var transaction = context.Database.BeginTransaction())
                {
                    foreach (var brigade in assignedBrigades)
                    {
                        brigade.Rabotniki.Clear();
                        context.Brigadi.Remove(brigade);
                    }

                    context.SaveChanges();
                    transaction.Commit();
                }

                var options = BrigadeCombo.ItemsSource
                    .Cast<BrigadeOption>()
                    .Where(option => option.Brigade == null
                        || option.Brigade.ID_poezda != _currentTrain.ID_poezda)
                    .ToList();
                options.Insert(0, new BrigadeOption
                {
                    DisplayText = "Не менять назначение"
                });
                BrigadeCombo.ItemsSource = options;
                BrigadeCombo.SelectedIndex = 0;
                AssignedBrigadesText.Text = "Сейчас бригада не назначена.";
                CreateBrigadeButton.IsEnabled = true;
                DeleteBrigadeButton.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("удалить", "бригаду", ex);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void TrainTypeCombo_SelectionChanged(
            object sender,
            System.Windows.Controls.SelectionChangedEventArgs e)
        {
            UpdateCarsControls();
        }

        private void TrainTypeCombo_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCarsControls();
        }

        private void HighSpeedCarsCombo_SelectionChanged(
            object sender,
            System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (HighSpeedCarsCombo.SelectedItem
                is System.Windows.Controls.ComboBoxItem item)
            {
                CarsText.Text = item.Tag.ToString();
            }
        }

        private void UpdateCarsControls()
        {
            var trainType = TrainTypeCombo.Text.Trim();
            UpdateReleaseDateHint(trainType);

            if (trainType == "Высокоскоростной")
            {
                CarsText.Visibility = Visibility.Collapsed;
                HighSpeedCarsCombo.Visibility = Visibility.Visible;

                if (HighSpeedCarsCombo.SelectedItem == null)
                {
                    HighSpeedCarsCombo.SelectedIndex = 0;
                }

                CarsHintText.Text = "Допустимо только 8 или 16 вагонов";
                return;
            }

            CarsText.Visibility = Visibility.Visible;
            HighSpeedCarsCombo.Visibility = Visibility.Collapsed;

            if (_currentTrain == null)
            {
                if (trainType == "Скоростной")
                {
                    CarsText.Text = "6";
                }
                else if (trainType == "Общий")
                {
                    CarsText.Text = "10";
                }
            }

            if (trainType == "Скоростной")
            {
                CarsHintText.Text = "Допустимо: минимум 6, максимум 20 вагонов";
            }
            else if (trainType == "Общий")
            {
                CarsHintText.Text = "Допустимо: минимум 10, максимум 24 вагона";
            }
            else
            {
                CarsHintText.Text = string.Empty;
            }
        }

        private void UpdateCarsForTrainType()
        {
            var trainType = TrainTypeCombo.Text.Trim();

            if (trainType == "Скоростной")
            {
                CarsText.Text = "6";
            }
            else if (trainType == "Высокоскоростной")
            {
                CarsText.Text = "8";
            }
            else if (trainType == "Общий")
            {
                CarsText.Text = "10";
            }

            UpdateCarsHint();
        }

        private void UpdateCarsHint()
        {
            var trainType = TrainTypeCombo.Text.Trim();
            UpdateReleaseDateHint(trainType);

            if (trainType == "Высокоскоростной")
            {
                CarsHintText.Text = "Допустимо: минимум 8, максимум 16 вагонов";
            }
            else if (trainType == "Скоростной")
            {
                CarsHintText.Text = "Допустимо: минимум 6, максимум 20 вагонов";
            }
            else if (trainType == "Общий")
            {
                CarsHintText.Text = "Допустимо: минимум 10, максимум 24 вагона";
            }
            else
            {
                CarsHintText.Text = string.Empty;
            }
        }

        private void UpdateReleaseDateHint(string trainType)
        {
            if (trainType == "Скоростной")
            {
                ReleaseDateHintText.Text =
                    "Для скоростного поезда дата выпуска — не ранее 2013 года.";
                ReleaseDateHintText.Visibility = Visibility.Visible;
            }
            else if (trainType == "Высокоскоростной")
            {
                ReleaseDateHintText.Text =
                    "Для высокоскоростного поезда дата выпуска — не ранее 2009 года.";
                ReleaseDateHintText.Visibility = Visibility.Visible;
            }
            else
            {
                ReleaseDateHintText.Visibility = Visibility.Collapsed;
            }
        }
    }

    public class BrigadeOption
    {
        public Brigadi Brigade { get; set; }
        public bool IsCurrentTrainBrigade { get; set; }
        public string DisplayText { get; set; }
    }
}
