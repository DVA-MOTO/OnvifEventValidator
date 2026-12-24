using System.Windows;
using OnvifEventValidator.UI.ViewModels;

namespace OnvifEventValidator.UI
{
    public partial class MainWindow : Window
    {
        public MainWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
