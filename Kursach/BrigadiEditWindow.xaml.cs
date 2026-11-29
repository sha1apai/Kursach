using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Kursach
{
    public partial class BrigadiEditWindow : Window
    {
        private readonly Brigadi _currentBrigade;
        private readonly int? _preferredTrainId;
        private readonly List<BrigadeEmployeeOption> _employeeOptions =
            new List<BrigadeEmployeeOption>();
        private readonly List<BrigadeEmployeeOption> _additionalEmployeeOptions =
            new List<BrigadeEmployeeOption>();
        private readonly List<string> _additionalEmployeePositions =
            new List<string>();
        private readonly ObservableCollection<BrigadeEmployeeSelection>
            _additionalEmployees =
                new ObservableCollection<BrigadeEmployeeSelection>();
        private bool _loadingEmployees;
        private bool _updatingEmployeeOptions;

        public BrigadiEditWindow(Brigadi brigade, int? preferredTrainId = null)
        {
            InitializeComponent();
            AdditionalEmployeesPanel.ItemsSource = _additionalEmployees;
            _currentBrigade = brigade;
            _preferredTrainId = preferredTrainId;
            LoadChoices();

            if (_currentBrigade == null)
            {
                PageTitle.Text = "Добавление бригады";
                RefreshAvailableEmployees();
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
                            SearchIndex = ((worker.Dolzhnost ?? string.Empty) + " "
                                + worker.Familia + " " + worker.Name + " "
                                + worker.Otchestvo).ToLowerInvariant(),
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

                DriverCombo.ItemsSource = options
                    .Where(option => IsPositionOrStartsWith(
                        option.Employee.Dolzhnost,
                        "Машинист"))
                    .ToList();

                var conductors = options
                    .Where(option => IsPositionOrStartsWith(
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
                _employeeOptions.Clear();
                _employeeOptions.AddRange(options);
                _additionalEmployeeOptions.Clear();
                _additionalEmployeeOptions.AddRange(options
                    .Where(option => !string.IsNullOrWhiteSpace(
                            option.Employee.Dolzhnost)
                        && !IsRequiredSinglePosition(
                            option.Employee.Dolzhnost)));
                _additionalEmployeePositions.Clear();
                _additionalEmployeePositions.AddRange(_additionalEmployeeOptions
                    .Select(option => option.Employee.Dolzhnost.Trim())
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .OrderBy(position => position));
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

            _loadingEmployees = true;
            foreach (var worker in _currentBrigade.Rabotniki)
            {
                if (IsPosition(worker.Dolzhnost, "Начальник поезда"))
                {
                    if (TrainManagerCombo.SelectedItem == null)
                    {
                        TrainManagerCombo.SelectedItem =
                            FindEmployeeOption(TrainManagerCombo, worker.ID_Rabotnika);
                    }
                    else
                    {
                        continue;
                    }
                }
                else if (IsPositionOrStartsWith(worker.Dolzhnost, "Машинист"))
                {
                    if (DriverCombo.SelectedItem == null)
                    {
                        DriverCombo.SelectedItem =
                            FindEmployeeOption(DriverCombo, worker.ID_Rabotnika);
                    }
                    else
                    {
                        continue;
                    }
                }
                else if (IsPositionOrStartsWith(worker.Dolzhnost, "Проводник"))
                {
                    if (ConductorOneCombo.SelectedItem == null)
                    {
                        ConductorOneCombo.SelectedItem =
                            FindEmployeeOption(ConductorOneCombo, worker.ID_Rabotnika);
                    }
                    else
                    {
                        if (ConductorTwoCombo.SelectedItem == null)
                        {
                            ConductorTwoCombo.SelectedItem =
                                FindEmployeeOption(ConductorTwoCombo, worker.ID_Rabotnika);
                        }
                        else
                        {
                            AddAdditionalEmployee(FindEmployeeOption(
                                ConductorOneCombo,
                                worker.ID_Rabotnika));
                        }
                    }
                }
                else if (IsPosition(worker.Dolzhnost, "Механик"))
                {
                    if (MechanicCombo.SelectedItem == null)
                    {
                        MechanicCombo.SelectedItem =
                            FindEmployeeOption(MechanicCombo, worker.ID_Rabotnika);
                    }
                    else
                    {
                        continue;
                    }
                }
                else
                {
                    var additionalEmployee = _additionalEmployeeOptions
                        .FirstOrDefault(option =>
                            option.Employee.ID_Rabotnika == worker.ID_Rabotnika);

                    if (additionalEmployee != null)
                    {
                        AddAdditionalEmployee(additionalEmployee);
                    }
                }
            }

            _loadingEmployees = false;
            RefreshAvailableEmployees();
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
            var additionalSelection = (sender as ComboBox)?.DataContext
                as BrigadeEmployeeSelection;
            if (additionalSelection != null
                && (sender as ComboBox).SelectedItem != null)
            {
                additionalSelection.IsEmployeeDropDownOpen = false;
            }

            if (_loadingEmployees || _updatingEmployeeOptions)
            {
                return;
            }

            var employeeIds = GetSelectedEmployeeOptions()
                .Select(option => option.Employee.ID_Rabotnika)
                .ToList();

            if (employeeIds.Count != employeeIds.Distinct().Count())
            {
                var changedCombo = sender as ComboBox;

                if (changedCombo != null)
                {
                    _updatingEmployeeOptions = true;
                    changedCombo.SelectedItem = null;
                    _updatingEmployeeOptions = false;
                }

                MessageBox.Show(
                    "Одного сотрудника нельзя выбрать несколько раз.",
                    "Повтор сотрудника",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            RefreshAvailableEmployees();
        }

        private List<BrigadeEmployeeOption> GetSelectedEmployeeOptions()
        {
            var selectedOptions = new[]
            {
                TrainManagerCombo.SelectedItem as BrigadeEmployeeOption,
                DriverCombo.SelectedItem as BrigadeEmployeeOption,
                ConductorOneCombo.SelectedItem as BrigadeEmployeeOption,
                ConductorTwoCombo.SelectedItem as BrigadeEmployeeOption,
                MechanicCombo.SelectedItem as BrigadeEmployeeOption
            }.Where(option => option != null)
                .ToList();

            selectedOptions.AddRange(_additionalEmployees
                .Where(selection => selection.SelectedEmployee != null)
                .Select(selection => selection.SelectedEmployee));

            return selectedOptions;
        }

        private void RefreshAvailableEmployees()
        {
            if (_employeeOptions.Count == 0)
            {
                return;
            }

            _updatingEmployeeOptions = true;
            var selectedOptions = GetSelectedEmployeeOptions();

            RefreshComboOptions(TrainManagerCombo, option => IsPosition(
                option.Employee.Dolzhnost,
                "Начальник поезда"), selectedOptions);
            RefreshComboOptions(DriverCombo, option => IsPositionOrStartsWith(
                option.Employee.Dolzhnost,
                "Машинист"), selectedOptions);
            RefreshComboOptions(ConductorOneCombo, option => IsPositionOrStartsWith(
                option.Employee.Dolzhnost,
                "Проводник"), selectedOptions);
            RefreshComboOptions(ConductorTwoCombo, option => IsPositionOrStartsWith(
                option.Employee.Dolzhnost,
                "Проводник"), selectedOptions);
            RefreshComboOptions(MechanicCombo, option => IsPosition(
                option.Employee.Dolzhnost,
                "Механик"), selectedOptions);

            var selectedIds = new HashSet<int>(selectedOptions
                .Select(option => option.Employee.ID_Rabotnika));
            foreach (var selection in _additionalEmployees)
            {
                var excludedIds = new HashSet<int>(selectedIds);
                if (selection.SelectedEmployee != null)
                {
                    excludedIds.Remove(
                        selection.SelectedEmployee.Employee.ID_Rabotnika);
                }

                selection.ExcludedEmployeeIds = excludedIds;
            }

            _updatingEmployeeOptions = false;
        }

        private void RefreshComboOptions(
            ComboBox comboBox,
            System.Func<BrigadeEmployeeOption, bool> positionFilter,
            IEnumerable<BrigadeEmployeeOption> selectedOptions)
        {
            var selected = comboBox.SelectedItem as BrigadeEmployeeOption;
            var selectedIds = new HashSet<int>(selectedOptions
                .Where(option => selected == null
                    || option.Employee.ID_Rabotnika != selected.Employee.ID_Rabotnika)
                .Select(option => option.Employee.ID_Rabotnika));

            comboBox.ItemsSource = _employeeOptions
                .Where(positionFilter)
                .Where(option => !selectedIds.Contains(
                    option.Employee.ID_Rabotnika))
                .OrderByDescending(option => option.Employee.Brigadi.Count == 0)
                .ThenBy(option => option.Employee.Familia)
                .ThenBy(option => option.Employee.Name)
                .ToList();
            comboBox.SelectedItem = selected;
        }

        private void AddAdditionalEmployee(BrigadeEmployeeOption employee = null)
        {
            var selection = new BrigadeEmployeeSelection
            {
                Positions = _additionalEmployeePositions,
                AllEmployees = _additionalEmployeeOptions
            };

            if (employee != null)
            {
                selection.SearchText = employee.Employee.Dolzhnost;
                selection.SelectedEmployee = employee;
                selection.IsEmployeeDropDownOpen = false;
            }

            _additionalEmployees.Add(selection);
            if (!_loadingEmployees)
            {
                RefreshAvailableEmployees();
            }
        }

        private void AddAdditionalEmployee_Click(object sender, RoutedEventArgs e)
        {
            AddAdditionalEmployee();
        }

        private void RemoveAdditionalEmployee_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var selection = button == null
                ? null
                : button.DataContext as BrigadeEmployeeSelection;

            if (selection == null)
            {
                return;
            }

            if (selection.SelectedEmployee != null
                && MessageBox.Show(
                    "Убрать сотрудника "
                        + selection.SelectedEmployee.Employee.Familia + " "
                        + selection.SelectedEmployee.Employee.Name + " "
                        + selection.SelectedEmployee.Employee.Otchestvo
                        + " из состава бригады?",
                    "Подтверждение удаления сотрудника",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            _additionalEmployees.Remove(selection);
            RefreshAvailableEmployees();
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
            var driver =
                DriverCombo.SelectedItem as BrigadeEmployeeOption;
            var conductorOne =
                ConductorOneCombo.SelectedItem as BrigadeEmployeeOption;
            var conductorTwo =
                ConductorTwoCombo.SelectedItem as BrigadeEmployeeOption;
            var mechanic =
                MechanicCombo.SelectedItem as BrigadeEmployeeOption;

            if (trainManager == null
                || driver == null
                || conductorOne == null
                || conductorTwo == null
                || mechanic == null)
            {
                MessageBox.Show(
                    "Выберите начальника поезда, машиниста, механика и двух проводников.",
                    "Неполный состав",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var selectedOptions = new List<BrigadeEmployeeOption>
            {
                trainManager,
                driver,
                conductorOne,
                conductorTwo,
                mechanic
            };

            var additionalOptions = _additionalEmployees
                .Where(selection => selection.SelectedEmployee != null)
                .Select(selection => selection.SelectedEmployee)
                .ToList();

            if (additionalOptions.Any(option => IsRequiredSinglePosition(
                option.Employee.Dolzhnost)))
            {
                MessageBox.Show(
                    "Начальника поезда, машиниста и механика можно назначать только на основные должности.",
                    "Недопустимая дополнительная должность",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            selectedOptions.AddRange(additionalOptions);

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

            var conductorCount = selectedOptions.Count(option =>
                IsPositionOrStartsWith(option.Employee.Dolzhnost, "Проводник"));
            if (conductorCount > 20)
            {
                MessageBox.Show(
                    "В бригаде может быть не более 20 проводников.",
                    "Превышено количество проводников",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var securityCount = selectedOptions.Count(option =>
                IsTransportSecurityPosition(option.Employee.Dolzhnost));
            if (securityCount > 4)
            {
                MessageBox.Show(
                    "В бригаде может быть не более 4 сотрудников транспортной безопасности.",
                    "Превышено количество сотрудников безопасности",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var selectedEmployeeIds = new HashSet<int>(selectedIds);
            var currentEmployeeIds = _currentBrigade == null
                ? new HashSet<int>()
                : new HashSet<int>(_currentBrigade.Rabotniki
                    .Select(worker => worker.ID_Rabotnika));
            var employeesFromOtherBrigades = selectedOptions.Any(option =>
                option.Employee.Brigadi.Any(item =>
                    _currentBrigade == null
                        || item.ID_brigadi != _currentBrigade.ID_brigadi));

            if ((_currentBrigade != null
                    && !selectedEmployeeIds.SetEquals(currentEmployeeIds)
                || employeesFromOtherBrigades)
                && MessageBox.Show(
                    "Вы действительно хотите изменить состав бригады? Сотрудники могут быть переназначены из других бригад.",
                    "Подтверждение изменения состава",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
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
                            "Поезду №" + trainId
                                + " уже назначена бригада №"
                                + brigadeOnSelectedTrain.ID_brigadi
                                + ". Вы действительно хотите поменять поезда местами?",
                            "Обмен назначений",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question) != MessageBoxResult.Yes)
                    {
                        return;
                    }

                    if (brigadeOnSelectedTrain == null
                        && MessageBox.Show(
                            "Вы действительно хотите сменить поезд бригады №"
                                + _currentBrigade.ID_brigadi + " с №"
                                + _currentBrigade.ID_poezda + " на №" + trainId + "?",
                            "Подтверждение смены поезда",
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

        private static bool IsTransportSecurityPosition(string position)
        {
            return !string.IsNullOrWhiteSpace(position)
                && position.IndexOf(
                    "безопас",
                    System.StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private static bool IsRequiredSinglePosition(string position)
        {
            return IsPosition(position, "Начальник поезда")
                || IsPositionOrStartsWith(position, "Машинист")
                || IsPosition(position, "Механик");
        }

        private static bool IsPositionOrStartsWith(
            string position,
            string requiredPosition)
        {
            return !string.IsNullOrWhiteSpace(position)
                && position.Trim().StartsWith(
                    requiredPosition,
                    System.StringComparison.CurrentCultureIgnoreCase);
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
            foreach (var option in _employeeOptions)
            {
                RefreshEmployeeOptionLabel(option);
            }
        }
    }

    public class BrigadeEmployeeOption
        : System.ComponentModel.INotifyPropertyChanged
    {
        private string _displayText;

        public Rabotniki Employee { get; set; }
        public string SearchIndex { get; set; }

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

    public class BrigadeEmployeeSelection
        : System.ComponentModel.INotifyPropertyChanged
    {
        private string _searchText;
        private BrigadeEmployeeOption _selectedEmployee;
        private bool _isEmployeeDropDownOpen;
        private List<BrigadeEmployeeOption> _allEmployees;
        private List<BrigadeEmployeeOption> _employees;
        private HashSet<int> _excludedEmployeeIds = new HashSet<int>();
        private readonly DispatcherTimer _searchTimer;

        public BrigadeEmployeeSelection()
        {
            _searchTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(120)
            };
            _searchTimer.Tick += (sender, args) =>
            {
                _searchTimer.Stop();
                UpdateEmployees();

                if (_selectedEmployee != null
                    && !Employees.Contains(_selectedEmployee))
                {
                    SelectedEmployee = null;
                }
            };
        }

        public List<string> Positions { get; set; }

        public List<BrigadeEmployeeOption> AllEmployees
        {
            get { return _allEmployees; }
            set
            {
                _allEmployees = value;
                UpdateEmployees();
            }
        }

        public HashSet<int> ExcludedEmployeeIds
        {
            get { return _excludedEmployeeIds; }
            set
            {
                _excludedEmployeeIds = value ?? new HashSet<int>();
                UpdateEmployees();
            }
        }

        public List<BrigadeEmployeeOption> Employees
        {
            get { return _employees; }
            private set
            {
                _employees = value;
                OnPropertyChanged(nameof(Employees));
            }
        }

        public string SearchText
        {
            get { return _searchText; }
            set
            {
                if (_searchText == value)
                {
                    return;
                }

                _searchText = value;
                OnPropertyChanged(nameof(SearchText));
                IsEmployeeDropDownOpen = !string.IsNullOrWhiteSpace(value);
                _searchTimer.Stop();
                _searchTimer.Start();
            }
        }

        public bool IsEmployeeDropDownOpen
        {
            get { return _isEmployeeDropDownOpen; }
            set
            {
                if (_isEmployeeDropDownOpen == value)
                {
                    return;
                }

                _isEmployeeDropDownOpen = value;
                OnPropertyChanged(nameof(IsEmployeeDropDownOpen));
            }
        }

        public BrigadeEmployeeOption SelectedEmployee
        {
            get { return _selectedEmployee; }
            set
            {
                if (_selectedEmployee == value)
                {
                    return;
                }

                _selectedEmployee = value;
                OnPropertyChanged(nameof(SelectedEmployee));
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler
            PropertyChanged;

        private void UpdateEmployees()
        {
            if (AllEmployees == null)
            {
                Employees = new List<BrigadeEmployeeOption>();
                return;
            }

            var searchText = string.IsNullOrWhiteSpace(SearchText)
                ? null
                : SearchText.Trim().ToLowerInvariant();
            var employees = searchText == null
                ? AllEmployees
                : AllEmployees
                    .Where(option =>
                        option.SearchIndex.IndexOf(searchText,
                            System.StringComparison.Ordinal) >= 0);

            Employees = employees
                .Where(option => !_excludedEmployeeIds.Contains(
                    option.Employee.ID_Rabotnika))
                .ToList();
        }

        private void OnPropertyChanged(string propertyName)
        {
            var handler = PropertyChanged;
            if (handler != null)
            {
                handler(this,
                    new System.ComponentModel.PropertyChangedEventArgs(
                        propertyName));
            }
        }
    }

    public class BrigadeTrainOption
    {
        public int ID_poezda { get; set; }
        public bool IsAvailable { get; set; }
        public string DisplayText { get; set; }
    }
}
