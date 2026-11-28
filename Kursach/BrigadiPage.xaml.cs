using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    public partial class BrigadiPage : Page
    {
        private readonly int? _preferredTrainId;

        public BrigadiPage()
            : this(null)
        {
        }

        public BrigadiPage(int? preferredTrainId)
        {
            InitializeComponent();
            _preferredTrainId = preferredTrainId;
            RefreshBrigades();
        }

        private void RefreshBrigades()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                var brigades = context.Brigadi
                    .OrderBy(brigade => brigade.ID_brigadi)
                    .ToList();
                BrigadesGrid.ItemsSource = brigades
                    .Select(brigade => new BrigadeListItem
                    {
                        Brigade = brigade,
                        TrainsText = "№" + brigade.ID_poezda,
                        EmployeesText = brigade.Rabotniki.Count == 0
                            ? "Сотрудники не назначены"
                            : string.Join(", ", brigade.Rabotniki
                                .OrderBy(worker => worker.Familia)
                                .Select(worker => worker.Familia + " " + worker.Name + " " + worker.Otchestvo))
                    })
                    .ToList();

                var hasFreeTrain = context.Poezda.Any(train =>
                    !context.Brigadi.Any(brigade => brigade.ID_poezda == train.ID_poezda));

                AddBrigadeButton.Visibility = hasFreeTrain
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "список бригад", ex);
            }
        }

        private BrigadeListItem GetSelectedBrigade()
        {
            return BrigadesGrid.SelectedItem as BrigadeListItem;
        }

        private void AddBrigade_Click(object sender, RoutedEventArgs e)
        {
            var window = new BrigadiEditWindow(null, _preferredTrainId)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshBrigades();
            }
        }

        private void EditBrigade_Click(object sender, RoutedEventArgs e)
        {
            var item = GetSelectedBrigade();
            if (item == null)
            {
                MessageBox.Show("Выберите бригаду для редактирования.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var window = new BrigadiEditWindow(item.Brigade)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshBrigades();
            }
        }

        private void DeleteBrigade_Click(object sender, RoutedEventArgs e)
        {
            var item = GetSelectedBrigade();
            if (item == null)
            {
                MessageBox.Show("Выберите бригаду для удаления.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show("Удалить бригаду №" + item.Brigade.ID_brigadi + "?",
                    "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            try
            {
                item.Brigade.Rabotniki.Clear();
                context.Brigadi.Remove(item.Brigade);
                context.SaveChanges();
                RefreshBrigades();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("удалить", "бригаду", ex);
            }
        }
    }

    public class BrigadeListItem
    {
        public Brigadi Brigade { get; set; }
        public string TrainsText { get; set; }
        public string EmployeesText { get; set; }
    }
}
