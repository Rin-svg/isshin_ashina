using System;
using System.Collections.Generic;
using System.Text;

namespace IsshinAsshina.App.Controls;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

public partial class SeatMapControl : UserControl
{
    private const int Lanes = 4; // 2 + allée + 2
    private readonly HashSet<int> _occupied = new();
    private readonly List<int> _selected = new();
    private readonly Dictionary<int, ToggleButton> _buttons = new();
    private bool _busy;

    private int _totalSeats = 40;

    // Nombre max de sièges sélectionnables (ex. NombrePlaces de la réservation)
    public int MaxSelectable { get; set; } = 1;
    public IReadOnlyList<int> SelectedSeats => _selected;
    public event EventHandler? SelectionChanged;

    public SeatMapControl() { InitializeComponent(); Build(10, 40); }

    // Recharge le plan : nombre de rangées + numéros de sièges déjà pris
    public void Load(int rows, IEnumerable<int> occupiedSeats, int? totalSeats = null)
    {
        _occupied.Clear();
        foreach (var s in occupiedSeats) _occupied.Add(s);
        _selected.Clear();
        _totalSeats = totalSeats ?? rows * Lanes;
        Build(rows, _totalSeats);
        Refresh();
    }

    public void SelectSeat(int? seatNumber)
    {
        _busy = true;
        _selected.Clear();

        foreach (var (number, button) in _buttons)
        {
            var isSelected = seatNumber == number && button.IsEnabled;
            button.IsChecked = isSelected;
            if (isSelected)
            {
                _selected.Add(number);
            }
        }

        _busy = false;
        Refresh();
    }

    // Construit la grille : rangée r, couloir l -> numéro = r*4 + l + 1
    private void Build(int rows, int totalSeats)
    {
        SeatGrid.Children.Clear();
        SeatGrid.RowDefinitions.Clear();
        SeatGrid.ColumnDefinitions.Clear();
        _buttons.Clear();

        foreach (var h in new[] { 50, 50, 26, 50, 50 }) // 2 sièges, allée, 2 sièges
            SeatGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(h) });
        for (int c = 0; c < rows; c++)
            SeatGrid.ColumnDefinitions.Add(new ColumnDefinition());

        for (int r = 0; r < rows; r++)
            for (int l = 0; l < Lanes; l++)
            {
                int number = r * Lanes + l + 1;
                if (number > totalSeats)
                {
                    continue;
                }

                var btn = new ToggleButton
                {
                    Style = (Style)Resources["SeatToggle"],
                    Content = number.ToString(),
                    Tag = number,
                    IsEnabled = !_occupied.Contains(number),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                btn.Checked += OnSeatChecked;
                btn.Unchecked += OnSeatUnchecked;

                Grid.SetColumn(btn, r);
                Grid.SetRow(btn, l < 2 ? l : l + 1); // saute la ligne d'allée
                SeatGrid.Children.Add(btn);
                _buttons[number] = btn;
            }
    }

    private void OnSeatChecked(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var button = (ToggleButton)sender;
        if (MaxSelectable <= 0)
        {
            _busy = true;
            button.IsChecked = false;
            _busy = false;
            return;
        }

        int number = (int)button.Tag;

        _busy = true;
        // Limite atteinte : on décoche le plus ancien siège choisi
        while (_selected.Count >= MaxSelectable)
        {
            int oldest = _selected[0];
            _selected.RemoveAt(0);
            _buttons[oldest].IsChecked = false;
        }
        _selected.Add(number);
        _busy = false;

        Refresh();
    }

    private void OnSeatUnchecked(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _selected.Remove((int)((ToggleButton)sender).Tag);
        Refresh();
    }

    // Met à jour le résumé et prévient l'extérieur
    private void Refresh()
    {
        SummaryText.Text = _selected.Count == 0
            ? "Aucun siège sélectionné"
            : $"Siège(s) : {string.Join(", ", _selected.OrderBy(n => n))}";
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }
}
