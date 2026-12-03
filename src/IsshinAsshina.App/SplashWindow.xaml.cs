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

        LoadingLine.BeginAnimation(WidthProperty,
            new DoubleAnimation(128, TimeSpan.FromMilliseconds(1800))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            });

        var glow = new DoubleAnimation(0.28, 0.48, TimeSpan.FromMilliseconds(1000))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        LogoGlow.BeginAnimation(OpacityProperty, glow);
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty,
            new DoubleAnimation(0.98, 1.02, TimeSpan.FromMilliseconds(1000))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty,
            new DoubleAnimation(0.98, 1.02, TimeSpan.FromMilliseconds(1000))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
    }
}
