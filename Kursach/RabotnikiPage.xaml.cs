using System;
using System;
using System.ComponentModel;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Kursach
{
    public partial class RabotnikiPage : Page
    {
        private ICollectionView _employeesView;

        public RabotnikiPage()
        {
            InitializeComponent();
            RefreshEmployees();
        }

        private void RefreshEmployees()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                var employees = context.Rabotniki
                    .OrderBy(worker => worker.Dolzhnost)
                    .ThenBy(worker => worker.Familia)
                    .ThenBy(worker => worker.Name)
                    .ToList();
                var selectedPosition = PositionFilterCombo.SelectedItem as string;
                _employeesView = CollectionViewSource.GetDefaultView(employees);
                _employeesView.Filter = FilterEmployee;
                _employeesView.SortDescriptions.Add(
                    new SortDescription(nameof(Rabotniki.Dolzhnost), ListSortDirection.Ascending));
                _employeesView.SortDescriptions.Add(
                    new SortDescription(nameof(Rabotniki.Familia), ListSortDirection.Ascending));
                _employeesView.SortDescriptions.Add(
                    new SortDescription(nameof(Rabotniki.Name), ListSortDirection.Ascending));
                EmployeesGrid.ItemsSource = _employeesView;

                var positions = employees
                    .Where(worker => !string.IsNullOrWhiteSpace(worker.Dolzhnost))
                    .Select(worker => worker.Dolzhnost.Trim())
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .OrderBy(position => position)
                    .ToList();
                positions.Insert(0, "Все должности");
                PositionFilterCombo.ItemsSource = positions;
                PositionFilterCombo.SelectedItem = positions.Contains(selectedPosition)
                    ? selectedPosition
                    : positions[0];
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "список сотрудников", ex);
            }
        }

        private bool FilterEmployee(object item)
        {
            var employee = item as Rabotniki;
            var query = SearchTextBox.Text.Trim();
            if (employee == null)
            {
                return false;
            }

            var selectedPosition = PositionFilterCombo.SelectedItem as string;
            if (!string.IsNullOrEmpty(selectedPosition)
                && selectedPosition != "Все должности"
                && !string.Equals((employee.Dolzhnost ?? string.Empty).Trim(),
                    selectedPosition, StringComparison.CurrentCultureIgnoreCase))
            {
                return false;
            }

            if (query.Length == 0)
            {
                return true;
            }

            var fullName = (employee.Familia ?? string.Empty) + " "
                + (employee.Name ?? string.Empty) + " "
                + (employee.Otchestvo ?? string.Empty);
            return fullName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshEmployeeFilter();
        }

        private void PositionFilterCombo_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            RefreshEmployeeFilter();
        }

        private void RefreshEmployeeFilter()
        {
            if (_employeesView != null)
            {
                _employeesView.Refresh();
            }
        }

        private void AddEmployee_Click(object sender, RoutedEventArgs e)
        {
            var window = new RabotnikiEditWindow(null)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshEmployees();
            }
        }

        private void EditEmployee_Click(object sender, RoutedEventArgs e)
        {
            var employee = EmployeesGrid.SelectedItem as Rabotniki;
            if (employee == null)
            {
                MessageBox.Show("Выберите сотрудника для редактирования.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var window = new RabotnikiEditWindow(employee)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshEmployees();
            }
        }

        private void DeleteEmployee_Click(object sender, RoutedEventArgs e)
        {
            var employee = EmployeesGrid.SelectedItem as Rabotniki;
            if (employee == null)
            {
                MessageBox.Show("Выберите сотрудника для удаления.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var employeeToDelete = context.Rabotniki
                .Include(worker => worker.Brigadi)
                .FirstOrDefault(worker => worker.ID_Rabotnika == employee.ID_Rabotnika);

            if (employeeToDelete == null)
            {
                RefreshEmployees();
                return;
            }

            var assignedBrigadeIds = employeeToDelete.Brigadi
                .OrderBy(brigade => brigade.ID_brigadi)
                .Select(brigade => brigade.ID_brigadi)
                .ToList();
            if (IsMainBrigadePosition(employeeToDelete.Dolzhnost)
                && assignedBrigadeIds.Count > 0)
            {
                MessageBox.Show(
                    "Нельзя удалить сотрудника, пока он состоит на основной должности в бригаде "
                        + string.Join(", ", assignedBrigadeIds.Select(id => "№" + id))
                        + ". Сначала переназначьте его или удалите из бригады.",
                    "Сотрудник состоит в бригаде",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show("Удалить сотрудника " + employee.Familia + " " + employee.Name + "?",
                    "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                context.Rabotniki.Remove(employeeToDelete);
                context.SaveChanges();
                RefreshEmployees();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("удалить", "сотрудника", ex);
            }
        }

        private static bool IsMainBrigadePosition(string position)
        {
            if (string.IsNullOrWhiteSpace(position))
            {
                return false;
            }

            var normalizedPosition = position.Trim();
            return string.Equals(normalizedPosition, "Начальник поезда",
                       StringComparison.CurrentCultureIgnoreCase)
                || normalizedPosition.StartsWith("Машинист",
                       StringComparison.CurrentCultureIgnoreCase)
                || normalizedPosition.StartsWith("Проводник",
                       StringComparison.CurrentCultureIgnoreCase)
                || string.Equals(normalizedPosition, "Механик",
                       StringComparison.CurrentCultureIgnoreCase);
        }
    }
}
