using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    public partial class ProdazhiPage : Page
    {
        public ProdazhiPage()
        {
            InitializeComponent();
            RefreshData();
        }

        private void RefreshData()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                SalesGrid.ItemsSource = context.Prodazhi
                    .OrderByDescending(sale => sale.Date_prodazhi)
                    .ThenBy(sale => sale.ID_bileta)
                    .ToList()
                    .Select(sale => new SaleListItem
                    {
                        Sale = sale,
                        RouteText = sale.Raspisanie == null
                            ? "Рейс №" + sale.ID_reysa
                            : "Рейс №" + sale.ID_reysa + ": " + sale.Raspisanie.Mesto_otprav
                                + " — " + sale.Raspisanie.Mesto_prib
                    })
                    .ToList();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "список продаж", ex);
            }
        }

        private SaleListItem GetSelectedSale()
        {
            return SalesGrid.SelectedItem as SaleListItem;
        }

        private void AddSale_Click(object sender, RoutedEventArgs e)
        {
            var window = new ProdazhiEditWindow(null)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshData();
            }
        }

        private void EditSale_Click(object sender, RoutedEventArgs e)
        {
            var item = GetSelectedSale();
            if (item == null)
            {
                MessageBox.Show("Выберите продажу для редактирования.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var window = new ProdazhiEditWindow(item.Sale)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshData();
            }
        }

        private void DeleteSale_Click(object sender, RoutedEventArgs e)
        {
            var item = GetSelectedSale();
            if (item == null)
            {
                MessageBox.Show("Выберите продажу для удаления.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show("Удалить продажу билета №" + item.Sale.ID_bileta + "?",
                    "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            try
            {
                context.Prodazhi.Remove(item.Sale);
                context.SaveChanges();
                RefreshData();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("удалить", "продажу билета", ex);
            }
        }
    }

    public class RouteOption
    {
        public Raspisanie Route { get; set; }
        public string DisplayText { get; set; }
    }

    public class SaleListItem
    {
        public Prodazhi Sale { get; set; }
        public string RouteText { get; set; }
    }
}
