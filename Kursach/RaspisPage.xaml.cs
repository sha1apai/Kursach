using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Kursach
{
    /// <summary>
    /// Логика взаимодействия для RaspisPage.xaml
    /// </summary>
    public partial class RaspisPage : Page
    {
        public RaspisPage()
        {
            InitializeComponent();
            var currentRaspis = ZheleznodorozhniyVokzalEntities.GetContext().Raspisanie.ToList();
            RaspisListView.ItemsSource = currentRaspis;
            Update();
            ComboType.SelectedIndex = 0;
            ComboSort.SelectedIndex = 0;
        }
        private void Update()
        {
            var currentRaspis = ZheleznodorozhniyVokzalEntities.GetContext().Raspisanie.ToList();
            if (ComboType.SelectedIndex == 1)
            {
                currentRaspis = currentRaspis.Where(p => p.Poezda.Tip_poezda == "Общий").ToList();
            }
            if (ComboType.SelectedIndex == 2)
            {
                currentRaspis = currentRaspis.Where(p => p.Poezda.Tip_poezda == "Скоростной").ToList();
            }
            if (ComboType.SelectedIndex == 3)
            {
                currentRaspis = currentRaspis.Where(p => p.Poezda.Tip_poezda == "Высокоскоростной").ToList();
            }

            currentRaspis = currentRaspis.Where(p => p.Mesto_otprav.ToLower().Contains(TBSearch.Text.ToLower())
            || p.Mesto_prib.ToLower().Contains(TBSearch.Text.ToLower())).ToList();
            if (ComboSort.SelectedIndex == 1)
            {
                currentRaspis = currentRaspis
                    .OrderBy(p => p.Data_otprav.Date.Add(p.Otprav_time))
                    .ToList();
            }
            else if (ComboSort.SelectedIndex == 2)
            {
                currentRaspis = currentRaspis
                    .OrderByDescending(p => p.Data_otprav.Date.Add(p.Otprav_time))
                    .ToList();
            }
            RaspisListView.ItemsSource = currentRaspis;
            int TotalItems = currentRaspis.Count();
            if (TBCount != null)
                TBCount.Text = $"{TotalItems} из {ZheleznodorozhniyVokzalEntities.GetContext().Raspisanie.Count()}";
        }

        private void ComboSort_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            Update();
        }

        private void ComboType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            Update();
        }

        private void TBSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            Update();
        }

        private void AddBtn_Click(object sender, RoutedEventArgs e)
        {
            Manager.MainFrame.Navigate(new AddEditPage(null));
        }

        private void EditBbtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is Raspisanie currentReys)
            {
                Manager.MainFrame.Navigate(new AddEditPage(currentReys));
            }
        }

        private void DelBbtn_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.DataContext is Raspisanie currentReys))
            {
                return;
            }
            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            if(context.Prodazhi.Any(p=>p.ID_reysa == currentReys.ID_reysa))
            {
                MessageBox.Show
                    (
                    "Нельзя удалить рейс: с ним связаны продажи билетов.",
                    "Удаление невозможно",
                    MessageBoxButton.OK,
                    MessageBoxImage.Question);
                return;
                    
            }
            if (MessageBox.Show(
            "Вы точно хотите удалить этот рейс?",
            "Подтверждение удаления",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }
            try
            {
                context.Raspisanie.Remove(currentReys);
                context.SaveChanges();
                Update();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось удалить рейс: {ex.Message}");
            }
        }
    }
}
