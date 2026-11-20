using System;
using System.Linq;
using System.Windows;

namespace Kursach
{
    public partial class BrigadiEditWindow : Window
    {
        private readonly Brigadi _currentBrigade;
        private readonly int? _preferredTrainId;

        public BrigadiEditWindow(Brigadi brigade, int? preferredTrainId = null)
        {
            InitializeComponent();
            _currentBrigade = brigade;
            _preferredTrainId = preferredTrainId;
            LoadChoices();

            if (_currentBrigade == null)
            {
                PageTitle.Text = "Добавление бригады";
                return;
            }

            PageTitle.Text = "Редактирование бригады №" + _currentBrigade.ID_brigadi;
            BrigadeIdText.Text = _currentBrigade.ID_brigadi.ToString();
            TrainCombo.SelectedValue = _currentBrigade.ID_poezda;
            foreach (var worker in _currentBrigade.Rabotniki)
            {
                EmployeesList.SelectedItems.Add(worker);
            }
        }

        private void LoadChoices()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                var trains = context.Poezda.OrderBy(train => train.ID_poezda).ToList();
                TrainCombo.ItemsSource = trains;
                EmployeesList.ItemsSource = context.Rabotniki
                    .OrderBy(worker => worker.Familia)
                    .ThenBy(worker => worker.Name)
                    .ToList();

                if (_currentBrigade == null)
                {
                    BrigadeIdText.Text = ((context.Brigadi
                        .Select(brigade => (int?)brigade.ID_brigadi)
                        .Max() ?? 0) + 1).ToString();
                    TrainCombo.SelectedValue = _preferredTrainId;
                    if (TrainCombo.SelectedIndex < 0 && TrainCombo.Items.Count > 0)
                    {
                        TrainCombo.SelectedIndex = 0;
                    }
                }
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "данные для бригады", ex);
            }
        }

        private void SaveBrigade_Click(object sender, RoutedEventArgs e)
        {
            if (TrainCombo.SelectedValue == null)
            {
                MessageBox.Show("Выберите поезд для бригады. Если поездов еще нет, сначала добавьте поезд.",
                    "Не выбран поезд", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var brigade = _currentBrigade ?? new Brigadi();
            try
            {
                var trainId = Convert.ToInt32(TrainCombo.SelectedValue);
                var existingBrigade = context.Brigadi.FirstOrDefault(item =>
                    item.ID_poezda == trainId
                    && (_currentBrigade == null || item.ID_brigadi != _currentBrigade.ID_brigadi));
                if (existingBrigade != null)
                {
                    MessageBox.Show("Поезду №" + trainId + " уже назначена бригада №"
                        + existingBrigade.ID_brigadi + ". Выберите другой поезд или измените его бригаду.",
                        "У поезда уже есть бригада", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using (var transaction = context.Database.BeginTransaction())
                {
                    if (_currentBrigade == null)
                    {
                        brigade.ID_brigadi = (context.Brigadi
                            .Select(item => (int?)item.ID_brigadi)
                            .Max() ?? 0) + 1;
                        BrigadeIdText.Text = brigade.ID_brigadi.ToString();
                    }

                    brigade.ID_poezda = trainId;
                    brigade.Rabotniki.Clear();
                    foreach (Rabotniki worker in EmployeesList.SelectedItems)
                    {
                        brigade.Rabotniki.Add(worker);
                    }

                    if (_currentBrigade == null)
                    {
                        context.Brigadi.Add(brigade);
                        context.SaveChanges();
                    }

                    context.SaveChanges();
                    transaction.Commit();
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                if (_currentBrigade == null)
                {
                    context.Entry(brigade).State = System.Data.Entity.EntityState.Detached;
                }

                Manager.ShowPersistenceError("сохранить", "бригаду", ex);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
