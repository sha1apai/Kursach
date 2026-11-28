using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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

            SelectCurrentEmployees();
        }

        private void LoadChoices()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();

                var trains = context.Poezda
                    .OrderBy(train => train.ID_poezda)
                    .ToList();

                var brigadeAssignments = context.Brigadi
                    .Select(brigade => new
                    {
                        brigade.ID_brigadi,
                        brigade.ID_poezda
                    })
                    .ToList();

                TrainCombo.ItemsSource = trains
                    .Select(train =>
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
                            DisplayText = "Поезд №" + train.ID_poezda
                                + (assignment == null
                                    ? " (свободен)"
                                    : isCurrentBrigadeTrain
                                        ? " (текущая бригада №" + assignment.ID_brigadi + ")"
                                        : " (назначена бригада №" + assignment.ID_brigadi + ")")
                        };
                    })
                    .OrderByDescending(train => train.IsAvailable)
                    .ThenBy(train => train.ID_poezda)
                    .ToList();

                var currentBrigadeId = _currentBrigade == null
                    ? (int?)null
                    : _currentBrigade.ID_brigadi;

                IQueryable<Rabotniki> employeesQuery = context.Rabotniki
                    .Include(worker => worker.Brigadi);

                var employees = employeesQuery
                    .OrderBy(worker => worker.Familia)
                    .ThenBy(worker => worker.Name)
                    .ToList();

                var options = employees
                    .Select(worker =>
                    {
                        var brigade = worker.Brigadi
                            .OrderBy(item => item.ID_brigadi)
                            .FirstOrDefault();

                        return new BrigadeEmployeeOption
                        {
                            Employee = worker,
                            DisplayText = worker.Familia + " " + worker.Name
                                + " " + worker.Otchestvo
                                + " — " + (worker.Dolzhnost ?? "Должность не указана")
                                + (brigade == null
                                    ? ""
                                    : " (бригада №" + brigade.ID_brigadi + ")")
                        };
                    })
                    .ToList();

                TrainManagerCombo.ItemsSource = options
                    .Where(option => IsPosition(
                        option.Employee.Dolzhnost,
                        "Начальник поезда"))
                    .ToList();

                var conductors = options
                    .Where(option => IsPosition(
                        option.Employee.Dolzhnost,
                        "Проводник"))
                    .ToList();

                ConductorOneCombo.ItemsSource = conductors;
                ConductorTwoCombo.ItemsSource = conductors;

                MechanicCombo.ItemsSource = options
                    .Where(option => IsPosition(
                        option.Employee.Dolzhnost,
                        "Механик"))
                    .ToList();

                var otherPositions = employees
                    .Select(worker => worker.Dolzhnost)
                    .Where(position => !string.IsNullOrWhiteSpace(position))
                    .Select(position => position.Trim())
                    .Where(position =>
                        !IsPosition(position, "Начальник поезда")
                        && !IsPosition(position, "Проводник")
                        && !IsPosition(position, "Механик"))
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .OrderBy(position => position)
                    .ToList();

                OtherPositionsPanel.ItemsSource = otherPositions
                    .Select(position => new BrigadePositionOption
                    {
                        Position = position,
                        Employees = options
                            .Where(option => IsPosition(
                                option.Employee.Dolzhnost,
                                position))
                            .ToList()
                    })
                    .ToList();

                if (_currentBrigade == null)
                {
                    BrigadeIdText.Text = ((context.Brigadi
                        .Select(brigade => (int?)brigade.ID_brigadi)
                        .Max() ?? 0) + 1).ToString();

                    TrainCombo.SelectedValue = _preferredTrainId;

                    if (TrainCombo.SelectedIndex < 0
                        && TrainCombo.Items.Count > 0)
                    {
                        TrainCombo.SelectedIndex = 0;
                    }
                }
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError(
                    "загрузить",
                    "данные для бригады",
                    ex);
            }
        }

        private void SelectCurrentEmployees()
        {
            if (_currentBrigade == null)
            {
                return;
            }

            foreach (var worker in _currentBrigade.Rabotniki)
            {
                if (IsPosition(worker.Dolzhnost, "Начальник поезда"))
                {
                    TrainManagerCombo.SelectedItem =
                        FindEmployeeOption(TrainManagerCombo, worker.ID_Rabotnika);
                }
                else if (IsPosition(worker.Dolzhnost, "Проводник"))
                {
                    if (ConductorOneCombo.SelectedItem == null)
                    {
                        ConductorOneCombo.SelectedItem =
                            FindEmployeeOption(ConductorOneCombo, worker.ID_Rabotnika);
                    }
                    else
                    {
                        ConductorTwoCombo.SelectedItem =
                            FindEmployeeOption(ConductorTwoCombo, worker.ID_Rabotnika);
                    }
                }
                else if (IsPosition(worker.Dolzhnost, "Механик"))
                {
                    MechanicCombo.SelectedItem =
                        FindEmployeeOption(MechanicCombo, worker.ID_Rabotnika);
                }
                else
                {
                    var positionOptions = OtherPositionsPanel.ItemsSource
                        as IEnumerable<BrigadePositionOption>;

                    if (positionOptions == null)
                    {
                        continue;
                    }

                    var positionOption = positionOptions.FirstOrDefault(option =>
                        IsPosition(option.Position, worker.Dolzhnost));

                    if (positionOption != null)
                    {
                        positionOption.SelectedEmployee =
                            positionOption.Employees.FirstOrDefault(option =>
                                option.Employee.ID_Rabotnika == worker.ID_Rabotnika);
                    }
                }
            }
        }

        private static BrigadeEmployeeOption FindEmployeeOption(
            ComboBox comboBox,
            int employeeId)
        {
            var options = comboBox.ItemsSource
                as IEnumerable<BrigadeEmployeeOption>;

            if (options == null)
            {
                return null;
            }

            return options.FirstOrDefault(option =>
                option.Employee.ID_Rabotnika == employeeId);
        }

        private void EmployeeSelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            var selectedOptions = new[]
            {
                TrainManagerCombo.SelectedItem as BrigadeEmployeeOption,
                ConductorOneCombo.SelectedItem as BrigadeEmployeeOption,
                ConductorTwoCombo.SelectedItem as BrigadeEmployeeOption,
                MechanicCombo.SelectedItem as BrigadeEmployeeOption
            }.Where(option => option != null)
                .ToList();

            var positionOptions = OtherPositionsPanel.ItemsSource
                as IEnumerable<BrigadePositionOption>;

            if (positionOptions != null)
            {
                selectedOptions.AddRange(positionOptions
                    .Where(option => option.SelectedEmployee != null)
                    .Select(option => option.SelectedEmployee));
            }

            var employeeIds = selectedOptions
                .Select(option => option.Employee.ID_Rabotnika)
                .ToList();

            if (employeeIds.Count != employeeIds.Distinct().Count())
            {
                var changedCombo = sender as ComboBox;

                if (changedCombo != null)
                {
                    changedCombo.SelectedItem = null;
                }

                MessageBox.Show(
                    "Одного сотрудника нельзя выбрать несколько раз.",
                    "Повтор сотрудника",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void SaveBrigade_Click(object sender, RoutedEventArgs e)
        {
            if (TrainCombo.SelectedValue == null)
            {
                MessageBox.Show(
                    "Выберите поезд для бригады.",
                    "Не выбран поезд",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var trainManager =
                TrainManagerCombo.SelectedItem as BrigadeEmployeeOption;
            var conductorOne =
                ConductorOneCombo.SelectedItem as BrigadeEmployeeOption;
            var conductorTwo =
                ConductorTwoCombo.SelectedItem as BrigadeEmployeeOption;
            var mechanic =
                MechanicCombo.SelectedItem as BrigadeEmployeeOption;

            if (trainManager == null
                || conductorOne == null
                || conductorTwo == null
                || mechanic == null)
            {
                MessageBox.Show(
                    "Выберите начальника поезда, двух проводников и механика.",
                    "Неполный состав",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var selectedOptions = new List<BrigadeEmployeeOption>
            {
                trainManager,
                conductorOne,
                conductorTwo,
                mechanic
            };

            var positionOptions = OtherPositionsPanel.ItemsSource
                as IEnumerable<BrigadePositionOption>;

            if (positionOptions != null)
            {
                selectedOptions.AddRange(positionOptions
                    .Where(option => option.SelectedEmployee != null)
                    .Select(option => option.SelectedEmployee));
            }

            var selectedIds = selectedOptions
                .Select(option => option.Employee.ID_Rabotnika)
                .ToList();

            if (selectedIds.Count != selectedIds.Distinct().Count())
            {
                MessageBox.Show(
                    "Один сотрудник не может занимать несколько должностей.",
                    "Повтор сотрудника",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var brigade = _currentBrigade ?? new Brigadi();

            try
            {
                var trainId = Convert.ToInt32(TrainCombo.SelectedValue);
                Brigadi brigadeOnSelectedTrain = null;

                if (_currentBrigade != null
                    && _currentBrigade.ID_poezda != trainId)
                {
                    brigadeOnSelectedTrain = context.Brigadi.FirstOrDefault(item =>
                        item.ID_poezda == trainId
                        && item.ID_brigadi != _currentBrigade.ID_brigadi);

                    if (brigadeOnSelectedTrain != null
                        && MessageBox.Show(
                            "Поезд №" + trainId
                                + " уже назначен бригада №"
                                + brigadeOnSelectedTrain.ID_brigadi
                                + ". Поменять поезда местами?",
                            "Обмен назначений",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question) != MessageBoxResult.Yes)
                    {
                        return;
                    }
                }

                using (var transaction = context.Database.BeginTransaction())
                {
                    if (_currentBrigade == null)
                    {
                        var occupiedTrain = context.Brigadi.FirstOrDefault(item =>
                            item.ID_poezda == trainId);

                        if (occupiedTrain != null)
                        {
                            MessageBox.Show(
                                "Поезду №" + trainId
                                    + " уже назначена другая бригада.",
                                "У поезда уже есть бригада",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                            return;
                        }

                        brigade.ID_brigadi = (context.Brigadi
                            .Select(item => (int?)item.ID_brigadi)
                            .Max() ?? 0) + 1;

                        BrigadeIdText.Text =
                            brigade.ID_brigadi.ToString();
                    }

                    var currentTrainId = brigade.ID_poezda;

                    if (_currentBrigade != null
                        && brigadeOnSelectedTrain != null)
                    {
                        brigadeOnSelectedTrain.ID_poezda =
                            currentTrainId;
                    }

                    brigade.ID_poezda = trainId;
                    brigade.Rabotniki.Clear();

                    foreach (var option in selectedOptions)
                    {
                        var employee = option.Employee;

                        foreach (var oldBrigade in employee.Brigadi
                            .Where(item => item.ID_brigadi != brigade.ID_brigadi)
                            .ToList())
                        {
                            oldBrigade.Rabotniki.Remove(employee);
                            employee.Brigadi.Remove(oldBrigade);
                        }

                        if (!brigade.Rabotniki.Contains(employee))
                        {
                            brigade.Rabotniki.Add(employee);
                        }

                        if (!employee.Brigadi.Contains(brigade))
                        {
                            employee.Brigadi.Add(brigade);
                        }
                    }

                    RefreshEmployeeOptionLabels(brigade.ID_brigadi);

                    if (_currentBrigade == null)
                    {
                        context.Brigadi.Add(brigade);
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
                    context.Entry(brigade).State =
                        System.Data.Entity.EntityState.Detached;
                }

                Manager.ShowPersistenceError(
                    "сохранить",
                    "бригаду",
                    ex);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private static bool IsPosition(
            string position,
            string requiredPosition)
        {
            return string.Equals(
                position == null
                    ? string.Empty
                    : position.Trim(),
                requiredPosition,
                StringComparison.CurrentCultureIgnoreCase);
        }

        private void OptionalEmployeeCombo_PreviewMouseLeftButtonDown(
            object sender,
            System.Windows.Input.MouseButtonEventArgs e)
        {
            var comboBox = sender as ComboBox;

            if (comboBox == null)
            {
                return;
            }

            var source = e.OriginalSource as DependencyObject;
            var comboBoxItem = FindVisualParent<ComboBoxItem>(source);

            if (comboBoxItem == null)
            {
                return;
            }

            var clickedOption =
                comboBoxItem.DataContext as BrigadeEmployeeOption;
            var selectedOption =
                comboBox.SelectedItem as BrigadeEmployeeOption;

            if (clickedOption == null
                || selectedOption == null
                || clickedOption.Employee.ID_Rabotnika
                    != selectedOption.Employee.ID_Rabotnika)
            {
                return;
            }

            var positionOption =
                comboBox.DataContext as BrigadePositionOption;

            comboBox.SelectedItem = null;

            if (positionOption != null)
            {
                positionOption.SelectedEmployee = null;
            }

            comboBox.IsDropDownOpen = false;
            e.Handled = true;
        }

        private static T FindVisualParent<T>(DependencyObject child)
            where T : DependencyObject
        {
            while (child != null)
            {
                child = VisualTreeHelper.GetParent(child);

                if (child is T)
                {
                    return (T)child;
                }
            }

            return null;
        }

        private void RefreshEmployeeOptionLabels()
        {
            RefreshEmployeeOptions(
                TrainManagerCombo.ItemsSource
                    as IEnumerable<BrigadeEmployeeOption>,
                TrainManagerCombo);

            RefreshEmployeeOptions(
                ConductorOneCombo.ItemsSource
                    as IEnumerable<BrigadeEmployeeOption>,
                ConductorOneCombo);

            RefreshEmployeeOptions(
                ConductorTwoCombo.ItemsSource
                    as IEnumerable<BrigadeEmployeeOption>,
                ConductorTwoCombo);

            RefreshEmployeeOptions(
                MechanicCombo.ItemsSource
                    as IEnumerable<BrigadeEmployeeOption>,
                MechanicCombo);

            var positionOptions = OtherPositionsPanel.ItemsSource
                as IEnumerable<BrigadePositionOption>;

            if (positionOptions == null)
            {
                return;
            }

            foreach (var positionOption in positionOptions)
            {
                foreach (var option in positionOption.Employees)
                {
                    RefreshEmployeeOptionLabel(option);
                }
            }
        }

        private void RefreshEmployeeOptions(
            IEnumerable<BrigadeEmployeeOption> options,
            ComboBox comboBox)
        {
            if (options == null)
            {
                return;
            }

            foreach (var option in options)
            {
                RefreshEmployeeOptionLabel(option);
            }

            var view = System.Windows.Data.CollectionViewSource
                .GetDefaultView(comboBox.ItemsSource);

            if (view != null)
            {
                view.Refresh();
            }
        }

        private void RefreshEmployeeOptionLabel(
            BrigadeEmployeeOption option)
        {
            var brigade = option.Employee.Brigadi.FirstOrDefault();

            var baseText = option.Employee.Familia + " "
                + option.Employee.Name + " "
                + option.Employee.Otchestvo
                + " — "
                + (option.Employee.Dolzhnost ?? "Должность не указана");

            option.DisplayText = baseText
                + (brigade == null
                    ? ""
                    : " (бригада №" + brigade.ID_brigadi + ")");
        }

        private void RefreshEmployeeOptionLabels(int selectedBrigadeId)
        {
            var positionOptions = OtherPositionsPanel.ItemsSource
                as IEnumerable<BrigadePositionOption>;

            if (positionOptions == null)
            {
                return;
            }

            foreach (var positionOption in positionOptions)
            {
                foreach (var option in positionOption.Employees)
                {
                    var employeeBrigade = option.Employee.Brigadi
                        .OrderBy(item => item.ID_brigadi)
                        .FirstOrDefault();

                    option.DisplayText = option.Employee.Familia + " "
                        + option.Employee.Name + " "
                        + option.Employee.Otchestvo
                        + " — "
                        + (option.Employee.Dolzhnost ?? "Должность не указана")
                        + (employeeBrigade == null
                            ? ""
                            : " (бригада №"
                                + employeeBrigade.ID_brigadi
                                + ")");
                }
            }
        }
    }

    public class BrigadeEmployeeOption
        : System.ComponentModel.INotifyPropertyChanged
    {
        private string _displayText;

        public Rabotniki Employee { get; set; }

        public string DisplayText
        {
            get
            {
                return _displayText;
            }

            set
            {
                if (_displayText == value)
                {
                    return;
                }

                _displayText = value;

                var handler = PropertyChanged;
                if (handler != null)
                {
                    handler(this,
                        new System.ComponentModel.PropertyChangedEventArgs(
                            nameof(DisplayText)));
                }
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler
            PropertyChanged;
    }

    public class BrigadePositionOption
        : System.ComponentModel.INotifyPropertyChanged
    {
        private BrigadeEmployeeOption _selectedEmployee;

        public string Position { get; set; }

        public List<BrigadeEmployeeOption> Employees { get; set; }

        public BrigadeEmployeeOption SelectedEmployee
        {
            get
            {
                return _selectedEmployee;
            }

            set
            {
                if (_selectedEmployee == value)
                {
                    return;
                }

                _selectedEmployee = value;

                var handler = PropertyChanged;
                if (handler != null)
                {
                    handler(this,
                        new System.ComponentModel.PropertyChangedEventArgs(
                            nameof(SelectedEmployee)));
                }
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
    }

    public class BrigadeTrainOption
    {
        public int ID_poezda { get; set; }
        public bool IsAvailable { get; set; }
        public string DisplayText { get; set; }
    }
}
