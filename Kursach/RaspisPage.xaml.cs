using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    public partial class RaspisPage : Page
    {
        public RaspisPage()
        {
            InitializeComponent();
            Update();
            ComboType.SelectedIndex = 0;
            ComboSort.SelectedIndex = 0;
        }

        private void Update()
        {
            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            var currentRaspis = context.Raspisanie.ToList();

            if (ComboType.SelectedIndex == 1)
            {
                currentRaspis = currentRaspis
                    .Where(p => p.Poezda.Tip_poezda == "Общий")
                    .ToList();
            }
            else if (ComboType.SelectedIndex == 2)
            {
                currentRaspis = currentRaspis
                    .Where(p => p.Poezda.Tip_poezda == "Скоростной")
                    .ToList();
            }
            else if (ComboType.SelectedIndex == 3)
            {
                currentRaspis = currentRaspis
                    .Where(p => p.Poezda.Tip_poezda == "Высокоскоростной")
                    .ToList();
            }

            var searchText = TBSearch.Text.ToLower();
            currentRaspis = currentRaspis
                .Where(p => (p.Mesto_otprav ?? string.Empty).ToLower().Contains(searchText)
                    || (p.Mesto_prib ?? string.Empty).ToLower().Contains(searchText))
                .ToList();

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

            var salesByRoute = context.Prodazhi
                .ToList()
                .GroupBy(sale => sale.ID_reysa)
                .ToDictionary(group => group.Key, group => group.Sum(sale => sale.Stoimost));

            var listItems = currentRaspis
                .Select(reys =>
                {
                    decimal salesTotal;
                    var hasSales = salesByRoute.TryGetValue(reys.ID_reysa, out salesTotal);

                    return new RaspisanieListItem
                    {
                        Reys = reys,
                        SalesText = hasSales
                            ? $"Продажи: {salesTotal:N2} ₽"
                            : "Пока нет продаж"
                    };
                })
                .ToList();

            RaspisListView.ItemsSource = listItems;

            if (TBCount != null)
            {
                TBCount.Text =
                    $"{currentRaspis.Count} из {context.Raspisanie.Count()}";
            }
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
            var window = new AddEditPage(null)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                Update();
            }
        }

        private void EditBbtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button
                && button.DataContext is RaspisanieListItem item)
            {
                var window = new AddEditPage(item.Reys)
                {
                    Owner = Window.GetWindow(this)
                };

                if (window.ShowDialog() == true)
                {
                    Update();
                }
            }
        }

        private void DelBbtn_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button)
                || !(button.DataContext is RaspisanieListItem item))
            {
                return;
            }

            var currentReys = item.Reys;
            var context = ZheleznodorozhniyVokzalEntities.GetContext();

            if (context.Prodazhi.Any(sale => sale.ID_reysa == currentReys.ID_reysa))
            {
                MessageBox.Show(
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

    public class RaspisanieListItem
    {
        public Raspisanie Reys { get; set; }
        public string SalesText { get; set; }
    }
}
