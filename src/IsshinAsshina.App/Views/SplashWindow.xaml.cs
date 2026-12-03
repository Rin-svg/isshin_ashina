using System;
using System.Collections.Generic;
using System.Text;


    namespace IsshinAsshina.App.Views;

    using System.Windows;
    using System.Windows.Media.Animation;

    public partial class SplashWindow : Window
    {
        // Levé quand l'animation et le fondu de sortie sont terminés
        public event Action? Finished;

        public SplashWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }

    private void InitializeComponent()
    {
        throw new NotImplementedException();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var intro = (Storyboard)FindResource("Intro");
            intro.Completed += (_, _) => FadeOut();
            intro.Begin(this, true);
            ((Storyboard)FindResource("Float")).Begin(this, true);
        }

        // Fondu de sortie 350 ms puis signal de fin
        private void FadeOut()
        {
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(350));
            fade.Completed += (_, _) => Finished?.Invoke();
            BeginAnimation(OpacityProperty, fade);
        }
    }

