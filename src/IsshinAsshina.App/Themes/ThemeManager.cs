namespace IsshinAsshina.App.Themes;

using System.Windows;

public static class ThemeManager
{
  public static void ApplyTheme(Application app)
  {
    var dict = new ResourceDictionary
    {
      Source = new Uri("Themes/AppTheme.xaml", UriKind.Relative)
    };

    app.Resources.MergedDictionaries.Clear();
    app.Resources.MergedDictionaries.Add(dict);
  }
}
