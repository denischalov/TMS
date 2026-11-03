using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TournamentApp.Core;
using TournamentApp.Data;
using TournamentApp.ViewModels;

namespace TournamentApp;

public partial class MainWindow : Window
{
    private MainViewModel Vm => (MainViewModel)DataContext;
    private BoardView? _board;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel(new Db());
        Vm.VisualizationChanged += RebuildVisualization;
        Vm.PropertyChanged += OnVmPropertyChanged;
        RebuildVisualization();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedMatch)) ApplyHighlight();
    }

    private void RebuildVisualization()
    {
        _board = TournamentBoardRenderer.Build(Vm, row => Vm.SelectMatch(row));
        VisualizationHost.Content = _board.Root;
        ApplyHighlight();
    }

    /// <summary>Подсвечивает выбранный матч на доске.</summary>
    private void ApplyHighlight()
    {
        if (_board is null) return;
        var selected = Vm.SelectedMatch?.Id;
        foreach (var (id, border) in _board.MatchBorders)
        {
            if (id == selected)
            {
                border.BorderBrush = Brushes.OrangeRed;
                border.BorderThickness = new Thickness(3);
            }
            else if (border.Tag is (Brush brush, Thickness thickness))
            {
                border.BorderBrush = brush;
                border.BorderThickness = thickness;
            }
        }
    }

    private void AvailablePlayersList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (AvailablePlayersList.SelectedItem is Player player)
            Vm.ToggleTeamMember(player.Id);
    }

    private void TeamsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TeamsList.SelectedItem is Team team)
            Vm.SelectTeamForEditing(team.Id);
    }
}using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TournamentApp.Core;
using TournamentApp.Data;
using TournamentApp.ViewModels;

namespace TournamentApp;

public partial class MainWindow : Window
{
    private MainViewModel Vm => (MainViewModel)DataContext;
    private BoardView? _board;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel(new Db());
        Vm.VisualizationChanged += RebuildVisualization;
        Vm.PropertyChanged += OnVmPropertyChanged;
        RebuildVisualization();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedMatch)) ApplyHighlight();
    }

    private void RebuildVisualization()
    {
        _board = TournamentBoardRenderer.Build(Vm, row => Vm.SelectMatch(row));
        VisualizationHost.Content = _board.Root;
        ApplyHighlight();
    }

    /// <summary>Подсвечивает выбранный матч на доске.</summary>
    private void ApplyHighlight()
    {
        if (_board is null) return;
        var selected = Vm.SelectedMatch?.Id;
        foreach (var (id, border) in _board.MatchBorders)
        {
            if (id == selected)
            {
                border.BorderBrush = Brushes.OrangeRed;
                border.BorderThickness = new Thickness(3);
            }
            else if (border.Tag is (Brush brush, Thickness thickness))
            {
                border.BorderBrush = brush;
                border.BorderThickness = thickness;
            }
        }
    }

    private void AvailablePlayersList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (AvailablePlayersList.SelectedItem is Player player)
            Vm.ToggleTeamMember(player.Id);
    }

    private void TeamsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TeamsList.SelectedItem is Team team)
            Vm.SelectTeamForEditing(team.Id);
    }
}