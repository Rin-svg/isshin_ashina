

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using IsshinAsshina.App.ViewModels;



namespace IsshinAsshina.App.Views.Pages;

public partial class ManagementPage : UserControl
{
    private const int SeatsPerBus = 40; // hypothèse de la démo

    public ManagementPage()
    {
        InitializeComponent();

        var trips = ManagementDemoData.GetTrips();
        TripsGrid.ItemsSource = trips;
        KpiTrips.Text = trips.Count.ToString();
        KpiOccupancy.Text = $"{trips.Average(t => t.Occupancy):0}%";
        KpiSeats.Text = trips.Sum(t => SeatsPerBus - SeatsPerBus * t.Occupancy / 100).ToString();

        Loaded += (_, _) => PlayEntrance();
    }

    // Apparition échelonnée : fondu + montée de 28 px, 90 ms entre chaque bloc
    private void PlayEntrance()
    {
        var blocks = new FrameworkElement[] { Card1, Card2, Card3, TableCard };
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        for (int i = 0; i < blocks.Length; i++)
        {
            var delay = TimeSpan.FromMilliseconds(i * 90);
            var duration = TimeSpan.FromMilliseconds(450);

            blocks[i].BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, duration) { BeginTime = delay });

            ((TranslateTransform)blocks[i].RenderTransform).BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(28, 0, duration) { BeginTime = delay, EasingFunction = ease });
        }
    }

    private void OnCardEnter(object sender, MouseEventArgs e) => Lift(sender, -5);
    private void OnCardLeave(object sender, MouseEventArgs e) => Lift(sender, 0);

    // Soulève ou repose la carte (150 ms)
    private static void Lift(object sender, double y)
    {
        if (sender is FrameworkElement { RenderTransform: TranslateTransform t })
            t.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(y, TimeSpan.FromMilliseconds(150))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
}
