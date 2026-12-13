using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;

namespace JAXBase.UI.Dialogs
{
    public class JAXDialogs
    {
        public async Task<int> AssertDialog(string assertMsg)
        {
            var dialog = new CustomMessageBox(
                boxType: 0,
                width: 525,
                height: 350,
                text: assertMsg,
                caption: "Assert Triggered",
                buttonWidth: 100,
                buttonCaptions: new[] { "Debug", "Cancel", "Ignore", "Ignore All" });

            await dialog.ShowDialog(GetOwner()!);

            return dialog.Result switch
            {
                2 => 2, // Ignore
                3 => 3, // Cancel
                4 => 4, // Yes
                5 => 5, // No
                _ => 1  // OK / Debug
            };
        }

        public async Task<string> InputBox(string text, string caption)
        {
            var dialog = new CustomMessageBox(
                boxType: 1,
                width: 525,
                height: 350,
                text: text,
                caption: caption.Length > 0 ? caption : "Input Requested",
                buttonWidth: 100,
                buttonCaptions: new[] { "OK", "Cancel" });

            await dialog.ShowDialog(GetOwner()!);

            return dialog.Result == 1 ? dialog.UserInputText.TrimEnd() : string.Empty;
        }

        private static Window? GetOwner()
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                return desktop.MainWindow;
            return null;
        }

        private class CustomMessageBox : Window
        {
            private readonly int _boxType;
            private readonly TextBlock _message;
            private readonly TextBox _textBox;
            public int Result { get; private set; } = 0;
            public string UserInputText => _textBox.Text ?? string.Empty;

            public CustomMessageBox(int boxType, int width, int height, string text, string caption,
                                     int buttonWidth, string[] buttonCaptions)
            {
                _boxType = boxType;
                Title = caption;
                Width = width;
                Height = height;
                CanResize = false;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                ShowInTaskbar = false;

                _message = new TextBlock
                {
                    Text = text,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(25, 25, 25, 10)
                };

                _textBox = new TextBox
                {
                    IsVisible = boxType == 1,
                    Height = 32,
                    Margin = new Thickness(25, 0, 25, 15)
                };

                var buttonPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Spacing = 15,
                    Margin = new Thickness(0, 0, 0, 20)
                };

                for (int i = 0; i < buttonCaptions.Length && i < 5; i++)
                {
                    int resultValue = i + 1;
                    var btn = new Button
                    {
                        Content = buttonCaptions[i],
                        Width = buttonWidth,
                        IsVisible = true
                    };
                    btn.Click += (_, _) =>
                    {
                        Result = resultValue;
                        Close();
                    };
                    buttonPanel.Children.Add(btn);
                }

                var mainPanel = new StackPanel
                {
                    Children = { _message, _textBox, buttonPanel }
                };

                Content = mainPanel;
            }
        }
    }
}