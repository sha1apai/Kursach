using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;

namespace Kursach
{
    public partial class RabotnikiEditWindow : Window
    {
        private readonly Rabotniki _currentEmployee;
        private bool _formattingPhone;

        public RabotnikiEditWindow(Rabotniki employee)
        {
            InitializeComponent();
            _currentEmployee = employee;
            LoadOptions();

            if (_currentEmployee == null)
            {
                PageTitle.Text = "Добавление сотрудника";
                BirthDatePicker.SelectedDate = DateTime.Today;
                HireDatePicker.SelectedDate = DateTime.Today;
                PhoneText.Text = "+7";
                return;
            }

            PageTitle.Text = "Редактирование сотрудника №" + _currentEmployee.ID_Rabotnika;
            EmployeeIdText.Text = _currentEmployee.ID_Rabotnika.ToString();
            SurnameText.Text = _currentEmployee.Familia;
            NameText.Text = _currentEmployee.Name;
            PatronymicText.Text = _currentEmployee.Otchestvo;
            BirthDatePicker.SelectedDate = _currentEmployee.Data_rozhdenia;
            HireDatePicker.SelectedDate = _currentEmployee.Data_postuplenia;
            PositionCombo.SelectedItem = _currentEmployee.Dolzhnost;
            GenderCombo.SelectedItem = NormalizeGender(_currentEmployee.Gender);
            AddressText.Text = _currentEmployee.Address;
            CityText.Text = _currentEmployee.Gorod;
            PhoneText.Text = string.IsNullOrWhiteSpace(_currentEmployee.Telefon)
                ? "+7"
                : _currentEmployee.Telefon;
        }

        private void LoadOptions()
        {
            GenderCombo.ItemsSource = new[] { "Женский", "Мужской" };

            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                var employees = context.Rabotniki.ToList();
                PositionCombo.ItemsSource = employees
                    .Select(worker => worker.Dolzhnost)
                    .Where(position => !string.IsNullOrWhiteSpace(position))
                    .Select(position => position.Trim())
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .OrderBy(position => position)
                    .ToList();

                if (_currentEmployee == null)
                {
                    EmployeeIdText.Text = (employees
                        .Select(worker => worker.ID_Rabotnika)
                        .DefaultIfEmpty(0)
                        .Max() + 1).ToString();
                    BrigadeMembershipText.Text = "Назначьте сотрудника в карточке бригады после его добавления.";
                }
                else
                {
                    var brigades = context.Brigadi
                        .Where(brigade => brigade.Rabotniki.Any(worker =>
                            worker.ID_Rabotnika == _currentEmployee.ID_Rabotnika))
                        .OrderBy(brigade => brigade.ID_brigadi)
                        .Select(brigade => new { brigade.ID_brigadi, brigade.ID_poezda })
                        .ToList();

                    BrigadeMembershipText.Text = brigades.Count == 0
                        ? "Сотрудник не состоит в бригаде. Назначить можно в карточке бригады."
                        : string.Join(", ", brigades.Select(brigade =>
                            "№" + brigade.ID_brigadi + " (поезд №" + brigade.ID_poezda + ")"));
                }
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "справочники сотрудников", ex);
            }
        }

        private void Phone_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(character => character >= '0' && character <= '9');
        }

        private void Phone_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_formattingPhone)
            {
                return;
            }

            var digits = new string(PhoneText.Text
                .Where(character => character >= '0' && character <= '9')
                .ToArray());

            if (digits.Length == 11 && digits[0] == '8')
            {
                digits = "7" + digits.Substring(1);
            }

            if (digits.StartsWith("7", StringComparison.Ordinal))
            {
                digits = digits.Substring(1);
            }

            digits = new string(digits.Take(10).ToArray());
            var normalizedPhone = "+7" + digits;
            if (PhoneText.Text != normalizedPhone)
            {
                _formattingPhone = true;
                PhoneText.Text = normalizedPhone;
                PhoneText.CaretIndex = normalizedPhone.Length;
                _formattingPhone = false;
            }
        }

        private void SaveEmployee_Click(object sender, RoutedEventArgs e)
        {
            var missingFields = new List<string>();
            if (string.IsNullOrWhiteSpace(SurnameText.Text)) missingFields.Add("фамилию");
            if (string.IsNullOrWhiteSpace(NameText.Text)) missingFields.Add("имя");
            if (string.IsNullOrWhiteSpace(PatronymicText.Text)) missingFields.Add("отчество");
            if (!BirthDatePicker.SelectedDate.HasValue) missingFields.Add("дату рождения");
            if (!HireDatePicker.SelectedDate.HasValue) missingFields.Add("дату приема");
            if (PositionCombo.SelectedItem == null) missingFields.Add("должность");
            if (GenderCombo.SelectedItem == null) missingFields.Add("пол");
            if (string.IsNullOrWhiteSpace(AddressText.Text)) missingFields.Add("адрес");
            if (string.IsNullOrWhiteSpace(CityText.Text)) missingFields.Add("город");
            if (string.IsNullOrWhiteSpace(PhoneText.Text)) missingFields.Add("телефон");

            if (missingFields.Count > 0)
            {
                MessageBox.Show("Заполните обязательные поля: " + string.Join(", ", missingFields) + ".",
                    "Проверьте данные", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!Regex.IsMatch(PhoneText.Text ?? string.Empty, @"^\+7[0-9]{10}$"))
            {
                MessageBox.Show("Телефон должен содержать +7 и ровно 10 цифр, например +79991234567.",
                    "Неверный телефон", MessageBoxButton.OK, MessageBoxImage.Warning);
                PhoneText.Focus();
                return;
            }

            var birthDate = BirthDatePicker.SelectedDate.Value.Date;
            var hireDate = HireDatePicker.SelectedDate.Value.Date;

            if (hireDate == birthDate)
            {
                MessageBox.Show("Дата приема на работу не может совпадать с датой рождения.",
                    "Проверьте даты", MessageBoxButton.OK, MessageBoxImage.Warning);
                HireDatePicker.Focus();
                return;
            }

            if (hireDate < birthDate)
            {
                MessageBox.Show("Дата приема не может быть раньше даты рождения.",
                    "Проверьте даты", MessageBoxButton.OK, MessageBoxImage.Warning);
                HireDatePicker.Focus();
                return;
            }

            if (hireDate < birthDate.AddYears(16))
            {
                MessageBox.Show("На дату приема сотруднику должно исполниться не менее 16 лет.",
                    "Минимальный возраст", MessageBoxButton.OK, MessageBoxImage.Warning);
                HireDatePicker.Focus();
                return;
            }

            if (SurnameText.Text.Trim().Length > 50 || NameText.Text.Trim().Length > 50
                || PatronymicText.Text.Trim().Length > 50
                || (PositionCombo.SelectedItem as string ?? string.Empty).Length > 50
                || (AddressText.Text ?? string.Empty).Trim().Length > 100
                || (CityText.Text ?? string.Empty).Trim().Length > 50)
            {
                MessageBox.Show("Проверьте длину полей: ФИО и должность — до 50 символов, адрес — до 100, город — до 50.",
                    "Слишком длинное значение", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var employee = _currentEmployee ?? new Rabotniki();

            try
            {
                if (_currentEmployee == null)
                {
                    employee.ID_Rabotnika = (context.Rabotniki
                        .Select(worker => (int?)worker.ID_Rabotnika)
                        .Max() ?? 0) + 1;
                    EmployeeIdText.Text = employee.ID_Rabotnika.ToString();
                }

                employee.Familia = SurnameText.Text.Trim();
                employee.Name = NameText.Text.Trim();
                employee.Otchestvo = PatronymicText.Text.Trim();
                employee.Data_rozhdenia = BirthDatePicker.SelectedDate.Value.Date;
                employee.Data_postuplenia = HireDatePicker.SelectedDate.HasValue
                    ? HireDatePicker.SelectedDate.Value.Date
                    : (DateTime?)null;
                employee.Dolzhnost = PositionCombo.SelectedItem as string;
                employee.Gender = ToDatabaseGender(GenderCombo.SelectedItem as string);
                employee.Address = OptionalText(AddressText.Text);
                employee.Gorod = OptionalText(CityText.Text);
                employee.Telefon = PhoneText.Text;

                if (_currentEmployee == null)
                {
                    context.Rabotniki.Add(employee);
                }

                context.SaveChanges();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                if (_currentEmployee == null)
                {
                    context.Entry(employee).State = System.Data.Entity.EntityState.Detached;
                }

                Manager.ShowPersistenceError("сохранить", "сотрудника", ex);
            }
        }

        private static string ToDatabaseGender(string value)
        {
            if (string.Equals(value, "Женский", StringComparison.Ordinal))
            {
                return "Ж";
            }

            if (string.Equals(value, "Мужской", StringComparison.Ordinal))
            {
                return "М";
            }

            return null;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private static string OptionalText(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string NormalizeGender(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            switch (value.Trim().ToLowerInvariant())
            {
                case "ж":
                case "женский":
                case "женмкий":
                    return "Женский";
                case "м":
                case "мужской":
                    return "Мужской";
                default:
                    return null;
            }
        }
    }
}
