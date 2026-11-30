using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RedDragon.App.Dialogs
{
    public partial class TextPromptDialog : Window
    {
        public string InputText => InputBox.Text.Trim();

        public TextPromptDialog(string title, string prompt, string initialValue = "", string confirmText = "Save")
        {
            InitializeComponent();
            Title = title;
            PromptLabel.Text = prompt;
            InputBox.Text = initialValue;
            ConfirmButton.Content = confirmText;
            Loaded += (_, _) =>
            {
                ApplyDarkTitleBar();
                InputBox.Focus();
                InputBox.SelectAll();
            };
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(InputBox.Text))
            {
                MessageBox.Show(this, "Please enter a non-empty name.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ApplyDarkTitleBar()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                int caption = 0x0014110F; // BGR #0F1114
                DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    }
}
