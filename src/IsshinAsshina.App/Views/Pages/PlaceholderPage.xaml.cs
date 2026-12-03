using System;
using System.Collections.Generic;
using System.Text;


namespace IsshinAsshina.App.Views.Pages;

using System.Windows.Controls;

public partial class PlaceholderPage : UserControl
{
    public PlaceholderPage(string title)
    {
        InitializeComponent();
        TitleText.Text = title;
    }
}
