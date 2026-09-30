using System.Windows;

namespace NotesApp;

public partial class ConfirmationDialog : Window
{
    public bool IsConfirmed { get; private set; }

    public ConfirmationDialog(string title = "Delete?", string message = "This action cannot be undone.")
    {
        InitializeComponent();

        // Inherit theme from app
        foreach (var dict in Application.Current.Resources.MergedDictionaries)
        {
            Resources.MergedDictionaries.Add(dict);
        }

        TitleText.Text = title;
        MessageText.Text = message;
        IsConfirmed = false;
    }

    private void Yes_Click(object sender, RoutedEventArgs e)
    {
        IsConfirmed = true;
        Close();
    }

    private void No_Click(object sender, RoutedEventArgs e)
    {
        IsConfirmed = false;
        Close();
    }
}
