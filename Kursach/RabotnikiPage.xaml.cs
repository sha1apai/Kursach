using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    public partial class RabotnikiPage : Page
    {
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
                EmployeesGrid.ItemsSource = context.Rabotniki
                    .OrderBy(worker => worker.Familia)
                    .ThenBy(worker => worker.Name)
                    .ToList();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "список сотрудников", ex);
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

            if (MessageBox.Show("Удалить сотрудника " + employee.Familia + " " + employee.Name + "?",
                    "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                context.Rabotniki.Remove(employee);
                context.SaveChanges();
                RefreshEmployees();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("удалить", "сотрудника", ex);
            }
        }
    }
}
