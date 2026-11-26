using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    public partial class PoezdaPage : Page
    {
        public PoezdaPage()
        {
            InitializeComponent();
            RefreshTrains();
        }

        private void RefreshTrains()
        {
            try
            {
                var context = ZheleznodorozhniyVokzalEntities.GetContext();
                TrainsGrid.ItemsSource = context.Poezda
                    .OrderBy(train => train.ID_poezda)
                    .ToList()
                    .Select(train => new TrainListItem
                    {
                        Train = train,
                        BrigadesText = FormatBrigades(train)
                    })
                    .ToList();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "список поездов", ex);
            }
        }

        private static string FormatBrigades(Poezda train)
        {
            var descriptions = new System.Collections.Generic.List<string>();
            foreach (var brigade in train.Brigadi.OrderBy(crew => crew.ID_brigadi))
            {
                var employees = brigade.Rabotniki
                    .Select(worker => worker.Familia + " " + worker.Name)
                    .ToList();
                descriptions.Add("Бригада №" + brigade.ID_brigadi + ": "
                    + (employees.Count == 0 ? "состав не указан" : string.Join(", ", employees)));
            }

            return descriptions.Count == 0 ? "Бригады не назначены" : string.Join("; ", descriptions);
        }

        private Poezda GetSelectedTrain()
        {
            var item = TrainsGrid.SelectedItem as TrainListItem;
            return item == null ? null : item.Train;
        }

        private void AddTrain_Click(object sender, RoutedEventArgs e)
        {
            var window = new PoezdaEditWindow(null)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshTrains();
                SelectTrain(window.SavedTrainId);
            }
        }

        private void EditTrain_Click(object sender, RoutedEventArgs e)
        {
            var train = GetSelectedTrain();
            if (train == null)
            {
                MessageBox.Show("Выберите поезд для редактирования.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var window = new PoezdaEditWindow(train)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                RefreshTrains();
                SelectTrain(window.SavedTrainId);
            }
        }

        private void SelectTrain(int? trainId)
        {
            if (!trainId.HasValue || TrainsGrid.ItemsSource == null)
            {
                return;
            }

            TrainsGrid.SelectedItem = ((System.Collections.Generic.IEnumerable<TrainListItem>)TrainsGrid.ItemsSource)
                .FirstOrDefault(item => item.Train.ID_poezda == trainId.Value);
        }

        private void DeleteTrain_Click(object sender, RoutedEventArgs e)
        {
            var train = GetSelectedTrain();
            if (train == null)
            {
                MessageBox.Show("Выберите поезд для удаления.", "Нет выбора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var context = ZheleznodorozhniyVokzalEntities.GetContext();
            try
            {
                if (context.Raspisanie.Any(route => route.ID_poezda == train.ID_poezda))
                {
                    MessageBox.Show("Нельзя удалить поезд, пока к нему привязаны рейсы.");
                    return;
                }

                if (train.Brigadi.Any())
                {
                    MessageBox.Show("Сначала удалите или переназначьте бригаду этого поезда.");
                    return;
                }
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("проверить связи", "поезда", ex);
                return;
            }

            if (MessageBox.Show("Удалить поезд №" + train.ID_poezda + "?", "Подтверждение",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                context.Poezda.Remove(train);
                context.SaveChanges();
                RefreshTrains();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("удалить", "поезд", ex);
            }
        }

        private void OpenBrigades_Click(object sender, RoutedEventArgs e)
        {
            var train = GetSelectedTrain();
            Manager.MainFrame.Navigate(new BrigadiPage(
                train == null ? (int?)null : train.ID_poezda));
        }
    }

    public class TrainListItem
    {
        public Poezda Train { get; set; }
        public string BrigadesText { get; set; }
    }
}
