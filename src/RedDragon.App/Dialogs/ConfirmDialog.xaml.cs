using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RedDragon.App.Dialogs
{
    public partial class ConfirmDialog : Window
    {
        public ConfirmDialog(string title, string heading, string message, string confirmLabel = "Confirm")
        {
            InitializeComponent();
            Title = title;
            TitleText.Text = heading;
            MessageText.Text = message;
            ConfirmBtn.Content = confirmLabel;
            Loaded += (_, _) => ApplyDarkTitleBar();
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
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
                int caption = 0x0014110F;
                DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    }
}
