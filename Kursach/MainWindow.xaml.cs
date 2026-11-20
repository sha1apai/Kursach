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
    /// Логика взаимодействия для MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            Manager.MainFrame = MainFrame;
            MainFrame.Navigate(new RaspisPage());
        }

        private void MainFrame_ContentRendered(object sender, EventArgs e)
        {
            if (MainFrame.CanGoBack)
            {
                Btn_Back.Visibility = Visibility.Visible;
            }
            else
            {
                Btn_Back.Visibility= Visibility.Hidden;
            }
        }

        private void Btn_Back_Click(object sender, RoutedEventArgs e)
        {
            if (Manager.MainFrame.CanGoBack)
            {
                Manager.MainFrame.GoBack();
            }
        }

        private void Routes_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new RaspisPage());
        }

        private void Trains_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new PoezdaPage());
        }

        private void Brigades_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new BrigadiPage());
        }

        private void Employees_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new RabotnikiPage());
        }

        private void Sales_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(new ProdazhiPage());
        }
    }
}
