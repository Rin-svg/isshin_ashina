using System;
using System.Collections.Generic;
using System.Text;

namespace IsshinAsshina.App.Controls;

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

public static class PageTransition
{
    // Affiche la page avec un fondu + glissement de 24 px vers la gauche (280 ms)
    public static void Show(ContentControl host, FrameworkElement page)
    {
        var slide = new TranslateTransform(24, 0);
        page.RenderTransform = slide;
        page.Opacity = 0;
        host.Content = page;

        var duration = TimeSpan.FromMilliseconds(280);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        page.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        slide.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(24, 0, duration) { EasingFunction = ease });
    }

    internal static void Show(object pageHost, FrameworkElement page)
    {
        throw new NotImplementedException();
    }
}
