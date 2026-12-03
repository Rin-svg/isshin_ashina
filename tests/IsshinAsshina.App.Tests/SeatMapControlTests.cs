using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using IsshinAsshina.App.Controls;

namespace IsshinAsshina.App.Tests;

public sealed class SeatMapControlTests
{
    [Fact]
    public void SeatMap_DisablesOccupiedSeatsLimitsSelectionAndHonorsSeatCount()
    {
        RunOnSta(() =>
        {
            var control = new SeatMapControl { MaxSelectable = 1 };
            control.Load(2, [1], 8);
            var seatGrid = Assert.IsType<Grid>(control.FindName("SeatGrid"));
            var occupiedSeat = FindSeat(seatGrid, 1);
            var firstFreeSeat = FindSeat(seatGrid, 2);
            var secondFreeSeat = FindSeat(seatGrid, 3);

            Assert.False(occupiedSeat.IsEnabled);
            control.SelectSeat(1);
            Assert.Empty(control.SelectedSeats);

            firstFreeSeat.IsChecked = true;
            Assert.Equal([2], control.SelectedSeats);

            secondFreeSeat.IsChecked = true;
            Assert.Equal([3], control.SelectedSeats);
            Assert.False(firstFreeSeat.IsChecked);

            var limitedControl = new SeatMapControl();
            limitedControl.Load(3, [], 9);
            var limitedSeatGrid = Assert.IsType<Grid>(limitedControl.FindName("SeatGrid"));

            Assert.Equal(9, limitedSeatGrid.Children.OfType<ToggleButton>().Count());
            Assert.DoesNotContain(
                limitedSeatGrid.Children.OfType<ToggleButton>(),
                button => (int)button.Tag > 9);
        });
    }

    private static ToggleButton FindSeat(Grid seatGrid, int seatNumber) =>
        Assert.Single(seatGrid.Children.OfType<ToggleButton>(), button => (int)button.Tag == seatNumber);

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var application = new Application();
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "/IsshinAsshina.App;component/Themes/AppTheme.xaml",
                        UriKind.Relative)
                });
                action();
                application.Shutdown();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            throw new AggregateException(failure);
        }
    }
}
