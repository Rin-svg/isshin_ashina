using System.Windows;
using System.Windows.Media.Animation;

namespace IsshinAsshina.App;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => PlayIntro();
    }

    private void PlayIntro()
    {
        Root.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

        LoadingBar.BeginAnimation(WidthProperty,
            new DoubleAnimation(260, TimeSpan.FromMilliseconds(2600))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            });

        var pulse = new DoubleAnimation(0.82, 1.08, TimeSpan.FromMilliseconds(900))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, pulse);
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty,
            new DoubleAnimation(0.82, 1.08, TimeSpan.FromMilliseconds(900))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
    }
}
