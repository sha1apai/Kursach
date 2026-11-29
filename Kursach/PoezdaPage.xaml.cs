using System;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Kursach
{
    public partial class PoezdaPage : Page
    {
        private ICollectionView _trainsView;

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
                var trains = context.Poezda
                    .OrderBy(train => train.ID_poezda)
                    .ToList()
                    .Select(train => new TrainListItem
                    {
                        Train = train,
                        BrigadesText = FormatBrigades(train)
                    })
                    .ToList();
                var selectedType = TrainTypeFilterCombo.SelectedItem as string;
                _trainsView = CollectionViewSource.GetDefaultView(trains);
                _trainsView.Filter = FilterTrain;
                TrainsGrid.ItemsSource = _trainsView;

                var trainTypes = trains
                    .Select(item => item.Train.Tip_poezda)
                    .Where(type => !string.IsNullOrWhiteSpace(type))
                    .Select(type => type.Trim())
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .OrderBy(type => type)
                    .ToList();
                trainTypes.Insert(0, "Все типы");
                TrainTypeFilterCombo.ItemsSource = trainTypes;
                TrainTypeFilterCombo.SelectedItem = trainTypes.Contains(selectedType)
                    ? selectedType
                    : trainTypes[0];
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("загрузить", "список поездов", ex);
            }
        }

        private bool FilterTrain(object item)
        {
            var trainItem = item as TrainListItem;
            var selectedType = TrainTypeFilterCombo.SelectedItem as string;
            return trainItem != null
                && (string.IsNullOrEmpty(selectedType)
                    || selectedType == "Все типы"
                    || string.Equals(
                        (trainItem.Train.Tip_poezda ?? string.Empty).Trim(),
                        selectedType,
                        StringComparison.CurrentCultureIgnoreCase));
        }

        private void TrainTypeFilterCombo_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (_trainsView != null)
            {
                _trainsView.Refresh();
            }
        }

        private static string FormatBrigades(Poezda train)
        {
            var descriptions = train.Brigadi
                .OrderBy(brigade => brigade.ID_brigadi)
                .Select(brigade => "Бригада №" + brigade.ID_brigadi)
                .ToList();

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
            System.Collections.Generic.List<Brigadi> brigades;
            try
            {
                if (context.Raspisanie.Any(route => route.ID_poezda == train.ID_poezda))
                {
                    MessageBox.Show("Нельзя удалить поезд, пока к нему привязаны рейсы.");
                    return;
                }

                brigades = context.Brigadi
                    .Where(brigade => brigade.ID_poezda == train.ID_poezda)
                    .ToList();
            }
            catch (Exception ex)
            {
                Manager.ShowPersistenceError("проверить связи", "поезда", ex);
                return;
            }

            var confirmation = "Удалить поезд №" + train.ID_poezda + "?";
            if (brigades.Count > 0)
            {
                confirmation += " Вместе с поездом будут удалены бригады и их назначения сотрудников.";
            }

            if (MessageBox.Show(confirmation, "Подтверждение",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                using (var transaction = context.Database.BeginTransaction())
                {
                    foreach (var brigade in brigades)
                    {
                        brigade.Rabotniki.Clear();
                        context.Brigadi.Remove(brigade);
                    }

                    context.Poezda.Remove(train);
                    context.SaveChanges();
                    transaction.Commit();
                }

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
