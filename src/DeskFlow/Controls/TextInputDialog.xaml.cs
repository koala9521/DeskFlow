using System.Windows;
using System.Windows.Input;

namespace DeskFlow.Controls;

/// <summary>简单的文本输入对话框</summary>
public partial class TextInputDialog : Window
{
    public string InputText { get; private set; } = "";

    public TextInputDialog(string title, string label, string defaultValue = "")
    {
        InitializeComponent();
        TitleText.Text = title;
        InputBox.Text = defaultValue;
        InputBox.Focus();
        InputBox.SelectAll();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        InputText = InputBox.Text.Trim();
        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            OnOk(sender, e);
        else if (e.Key == Key.Escape)
            OnCancel(sender, e);
    }
}
