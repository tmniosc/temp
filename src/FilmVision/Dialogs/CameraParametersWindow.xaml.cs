using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using FilmVision.Devices;

namespace FilmVision.Dialogs;

/// <summary>The Device page's Camera Parameters: what the camera has, read once, searched and grouped here.</summary>
public partial class CameraParametersWindow : Window
{
    private readonly List<CameraParameter> _all;
    private readonly ICollectionView _view;

    public CameraParametersWindow(List<CameraParameter> parameters, string camera)
    {
        InitializeComponent();
        _all = parameters;
        Title = $"Camera Parameters - {camera}";
        _view = CollectionViewSource.GetDefaultView(_all);
        _view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(CameraParameter.Category)));
        _view.Filter = Shows;
        Grid.ItemsSource = _view;
        Count();
    }

    private bool Shows(object item)
    {
        if (item is not CameraParameter p) return false;
        if (ExpertCheck.IsChecked != true && p.Level != "Beginner") return false;
        string q = SearchBox.Text.Trim();
        return q.Length == 0
            || p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || p.Value.Contains(q, StringComparison.OrdinalIgnoreCase)
            || p.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
            || p.Category.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void Search_TextChanged(object sender, RoutedEventArgs e)
    {
        if (_view == null) return;                                  // the check box fires once while the window is built
        _view.Refresh();
        Count();
    }

    private void Count() => CountText.Text = $"{_view.Cast<object>().Count()} of {_all.Count} parameters";

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
