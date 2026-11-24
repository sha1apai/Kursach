using System;
using System.Collections.Generic;
using System.Data.Entity;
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
            var employeeOptions = EmployeesList.ItemsSource as IEnumerable<BrigadeEmployeeOption>;
            if (employeeOptions == null)
            {
                return;
            }

            foreach (var worker in _currentBrigade.Rabotniki)
            {
                var option = employeeOptions.FirstOrDefault(item =>
                    item.Employee.ID_Rabotnika == worker.ID_Rabotnika);
                if (option != null)
                {
                    EmployeesList.SelectedItems.Add(option);
                }
            }
        }

        private void LoadChoices()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                var trains = context.Poezda.OrderBy(train => train.ID_poezda).ToList();
                var brigadeAssignments = context.Brigadi
                    .Select(brigade => new { brigade.ID_brigadi, brigade.ID_poezda })
                    .ToList();
                TrainCombo.ItemsSource = trains.Select(train =>
                {
                    var assignment = brigadeAssignments.FirstOrDefault(brigade =>
                        brigade.ID_poezda == train.ID_poezda);
                    var isCurrentBrigadeTrain = _currentBrigade != null
                        && train.ID_poezda == _currentBrigade.ID_poezda;
                    var isAvailable = assignment == null || isCurrentBrigadeTrain;

                    return new BrigadeTrainOption
                    {
                        ID_poezda = train.ID_poezda,
                        IsAvailable = isAvailable,
                        DisplayText = "Поезд №" + train.ID_poezda + (assignment == null
                            ? " (свободен)"
                            : isCurrentBrigadeTrain
                                ? " (текущая бригада №" + assignment.ID_brigadi + ")"
                                : " (назначена бригада №" + assignment.ID_brigadi + ")")
                    };
                })
                    .OrderByDescending(train => train.IsAvailable)
                    .ThenBy(train => train.ID_poezda)
                    .ToList();
                var employees = context.Rabotniki
                    .Include(worker => worker.Brigadi)
                    .OrderBy(worker => worker.Familia)
                    .ThenBy(worker => worker.Name)
                    .ToList();
                EmployeesList.ItemsSource = employees.Select(worker => new BrigadeEmployeeOption
                {
                    Employee = worker,
                    DisplayText = worker.Familia + " " + worker.Name + " " + worker.Otchestvo
                        + " — " + worker.Dolzhnost
                        + (worker.Brigadi.Any()
                            ? " (бригада: " + string.Join(", ", worker.Brigadi
                                .OrderBy(brigade => brigade.ID_brigadi)
                                .Select(brigade => "№" + brigade.ID_brigadi)) + ")"
                            : " (не состоит в бригаде)")
                }).ToList();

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
                var existingBrigadeQuery = context.Brigadi
                    .Where(item => item.ID_poezda == trainId);
                if (_currentBrigade != null)
                {
                    var currentBrigadeId = _currentBrigade.ID_brigadi;
                    existingBrigadeQuery = existingBrigadeQuery
                        .Where(item => item.ID_brigadi != currentBrigadeId);
                }

                var existingBrigade = existingBrigadeQuery.FirstOrDefault();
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
                    foreach (BrigadeEmployeeOption option in EmployeesList.SelectedItems)
                    {
                        brigade.Rabotniki.Add(option.Employee);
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

    public class BrigadeEmployeeOption
    {
        public Rabotniki Employee { get; set; }
        public string DisplayText { get; set; }
    }

    public class BrigadeTrainOption
    {
        public int ID_poezda { get; set; }
        public bool IsAvailable { get; set; }
        public string DisplayText { get; set; }
    }
}
