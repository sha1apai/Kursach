using System;
using System.Linq;
using System.Windows;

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

            if (_currentTrain == null)
            {
                PageTitle.Text = "Добавление поезда";
                TrainIdText.Text = "Назначается автоматически";
                ReleaseDatePicker.SelectedDate = DateTime.Today;
                TrainTypeCombo.SelectedIndex = 0;
                AssignedBrigadesText.Text = "Бригаду можно назначить из списка ниже.";
                return;
            }

            PageTitle.Text = "Редактирование поезда №" + _currentTrain.ID_poezda;
            TrainIdText.Text = _currentTrain.ID_poezda.ToString();
            ReleaseDatePicker.SelectedDate = _currentTrain.Data_vipuska;
            CarsText.Text = _currentTrain.Kol_vagonov.HasValue
                ? _currentTrain.Kol_vagonov.Value.ToString()
                : string.Empty;
            TrainTypeCombo.Text = _currentTrain.Tip_poezda;
            var currentBrigades = ZheleznodorozhniyVokzalEntities.GetContext().Brigadi
                .Where(brigade => brigade.ID_poezda == _currentTrain.ID_poezda)
                .ToList();
            AssignedBrigadesText.Text = currentBrigades.Count == 0
                ? "Сейчас бригада не назначена."
                : currentBrigades.Count == 1
                    ? "Сейчас назначена бригада №" + currentBrigades[0].ID_brigadi
                    : "К поезду привязано несколько бригад. Исправьте назначения в разделе «Бригады».";
            if (currentBrigades.Count == 1)
            {
                BrigadeCombo.SelectedValue = currentBrigades[0].ID_brigadi;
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
                    .OrderBy(brigade => brigade.ID_brigadi)
                    .ToList()
                    .Select(brigade => new BrigadeOption
                    {
                        Brigade = brigade,
                        DisplayText = "Бригада №" + brigade.ID_brigadi
                            + " (сейчас поезд №" + brigade.ID_poezda + ")"
                    })
                    .ToList();
                options.Insert(0, new BrigadeOption
                {
                    DisplayText = _currentTrain == null
                        ? "Не назначать бригаду"
                        : "Не менять назначение"
                });
                BrigadeCombo.ItemsSource = options;
                BrigadeCombo.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "типы поездов и бригады", ex);
            }
        }

        private void SaveTrain_Click(object sender, RoutedEventArgs e)
        {
            if (!ReleaseDatePicker.SelectedDate.HasValue
                || string.IsNullOrWhiteSpace(TrainTypeCombo.Text))
            {
                MessageBox.Show("Укажите дату выпуска и тип поезда.",
                    "Проверьте данные", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (TrainTypeCombo.Text.Trim().Length > 50)
            {
                MessageBox.Show("Тип поезда не должен превышать 50 символов.",
                    "Слишком длинное значение", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int? carCount = null;
            if (!string.IsNullOrWhiteSpace(CarsText.Text))
            {
                if (!int.TryParse(CarsText.Text, out int parsedCount) || parsedCount < 0)
                {
                    MessageBox.Show("Количество вагонов должно быть целым неотрицательным числом.",
                        "Неверное количество", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                carCount = parsedCount;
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
                MessageBox.Show("У поезда уже привязано больше одной бригады. Сначала исправьте назначения в разделе «Бригады».",
                    "Нужно исправить назначения", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (selectedBrigade != null
                && assignedBrigades.Any(brigade => brigade.ID_brigadi != selectedBrigade.ID_brigadi))
            {
                MessageBox.Show("Поезду уже назначена другая бригада. Сначала переназначьте ее в разделе «Бригады».",
                    "У поезда уже есть бригада", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (selectedBrigade != null && selectedBrigade.ID_poezda != train.ID_poezda
                && MessageBox.Show("Бригада №" + selectedBrigade.ID_brigadi
                    + " сейчас назначена поезду №" + selectedBrigade.ID_poezda
                    + ". Переназначить ее этому поезду?", "Подтверждение назначения",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            train.Data_vipuska = ReleaseDatePicker.SelectedDate.Value.Date;
            train.Kol_vagonov = carCount;
            train.Tip_poezda = TrainTypeCombo.Text.Trim();

            try
            {
                using (var transaction = context.Database.BeginTransaction())
                {
                    if (_currentTrain == null)
                    {
                        context.Poezda.Add(train);
                    }

                    if (selectedBrigade != null)
                    {
                        selectedBrigade.Poezda = train;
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

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    public class BrigadeOption
    {
        public Brigadi Brigade { get; set; }
        public string DisplayText { get; set; }
    }
}
