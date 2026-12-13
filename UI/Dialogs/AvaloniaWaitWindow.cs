using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace JAXBase.UI.Dialogs
{
    public class AvaloniaWaitWindow : Window
    {
        private readonly TextBlock _messageTextBlock;
        private readonly DispatcherTimer? _timeoutTimer;
        private readonly TaskCompletionSource<string> _tcs = new();
        private string _returnValue = string.Empty;

        public AvaloniaWaitWindow(string msgText, int row, int col, int timeoutSeconds)
        {
            this.WindowDecorations = WindowDecorations.None;
            this.Background = new SolidColorBrush(Avalonia.Media.Color.FromRgb(255, 255, 192));
            this.Topmost = true;
            this.ShowInTaskbar = false;
            this.MinWidth = 180;
            this.MinHeight = 60;
            this.Padding = new Thickness(12);
            this.WindowStartupLocation = WindowStartupLocation.Manual;
            this.BorderBrush = Avalonia.Media.Brushes.Gray;
            this.BorderThickness = new Thickness(1);
            this.Focusable = true;

            _messageTextBlock = new TextBlock
            {
                Text = msgText,
                TextAlignment = Avalonia.Media.TextAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                FontSize = 14,
                Foreground = Avalonia.Media.Brushes.Black
            };

            this.Content = _messageTextBlock;

            this.Width = System.Math.Max(200, msgText.Length * 8 + 60);
            this.Height = 60;

            var primary = Screens.Primary;
            if (primary != null)
            {
                double screenWidth = primary.WorkingArea.Width;
                this.Position = new PixelPoint((int)(screenWidth - this.Width - 30), 20);

                if (row >= 0 && col >= 0)
                {
                    this.Position = new PixelPoint((int)(40 + col * 8), (int)(40 + row * 24));
                }
            }

            this.KeyDown += OnKeyDownHandler;
            this.PointerPressed += (_, _) => { _returnValue = string.Empty; CloseWindow(); };
            _messageTextBlock.PointerPressed += (_, _) => { _returnValue = string.Empty; CloseWindow(); };

            this.Loaded += (_, _) => this.Focus();

            if (timeoutSeconds > 0)
            {
                _timeoutTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(timeoutSeconds) };
                _timeoutTimer.Tick += (_, _) => { _returnValue = string.Empty; CloseWindow(); };
                _timeoutTimer.Start();
            }
        }

        private void OnKeyDownHandler(object? sender, Avalonia.Input.KeyEventArgs e)
        {
            if (e.Key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or
                         Key.LeftAlt or Key.RightAlt or Key.CapsLock or Key.NumLock)
                return;

            char ch = GetCharFromKey(e.Key, e.KeyModifiers);
            _returnValue = ch != '\0' ? ch.ToString() : string.Empty;
            CloseWindow();
        }

        private static char GetCharFromKey(Key key, KeyModifiers modifiers)
        {
            if (key >= Key.A && key <= Key.Z)
            {
                char c = (char)('a' + (key - Key.A));
                if ((modifiers & KeyModifiers.Shift) != 0) c = char.ToUpper(c);
                return c;
            }
            if (key >= Key.D0 && key <= Key.D9) return (char)('0' + (key - Key.D0));

            return key switch
            {
                Key.Enter => '\r',
                Key.Space => ' ',
                Key.Escape => '\x1B',
                _ => '\0'
            };
        }

        private void CloseWindow()
        {
            _timeoutTimer?.Stop();
            _tcs.TrySetResult(_returnValue);
            Close();
        }

        public void ShowNonBlocking() => Show();

        public Task<string> ShowAndWaitAsync()
        {
            this.Show();
            return _tcs.Task;
        }
    }


    // =================================================================================
    public enum MessageBoxButtons
    {
        OK = 0,
        OKCancel = 1,
        AbortRetryIgnore = 2,
        YesNoCancel = 3,
        YesNo = 4,
        RetryCancel = 5
    }

    public enum MessageBoxIcon
    {
        None = 0,
        Error = 16,
        Hand = 16,
        Stop = 16,
        Question = 32,
        Exclamation = 48,
        Warning = 48,
        Information = 64,
        Asterisk = 64
    }

    public enum MessageBoxResult
    {
        None = 0,
        OK = 1,
        Cancel = 2,
        Abort = 3,
        Retry = 4,
        Ignore = 5,
        Yes = 6,
        No = 7
    }

    public enum MessageBoxDefaultButton
    {
        Button1 = 0,
        Button2 = 256,
        Button3 = 512
    }

    public static class MessageBox
    {
        public static Task<MessageBoxResult> Show(string text)
            => Show(null, text, string.Empty, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);

        public static Task<MessageBoxResult> Show(string text, string caption)
            => Show(null, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);

        public static Task<MessageBoxResult> Show(string text, string caption, MessageBoxButtons buttons)
            => Show(null, text, caption, buttons, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);

        public static Task<MessageBoxResult> Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
            => Show(null, text, caption, buttons, icon, MessageBoxDefaultButton.Button1);

        public static Task<MessageBoxResult> Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
            => Show(null, text, caption, buttons, icon, defaultButton);

        public static Task<MessageBoxResult> Show(Avalonia.Controls.Window? owner, string text)
            => Show(owner, text, string.Empty, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);

        public static Task<MessageBoxResult> Show(Avalonia.Controls.Window? owner, string text, string caption)
            => Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);

        public static Task<MessageBoxResult> Show(Avalonia.Controls.Window? owner, string text, string caption, MessageBoxButtons buttons)
            => Show(owner, text, caption, buttons, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);

        public static Task<MessageBoxResult> Show(Avalonia.Controls.Window? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
            => Show(owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1);

        public static async Task<MessageBoxResult> Show(
            Avalonia.Controls.Window? owner,
            string text,
            string caption,
            MessageBoxButtons buttons,
            MessageBoxIcon icon,
            MessageBoxDefaultButton defaultButton)
        {
            if (!Dispatcher.UIThread.CheckAccess())
                return await Dispatcher.UIThread.InvokeAsync(() => Show(owner, text, caption, buttons, icon, defaultButton));

            var dialog = new MessageBoxWindow(text ?? string.Empty, caption ?? string.Empty, buttons, icon, defaultButton);
            Avalonia.Controls.Window? effectiveOwner = owner ?? GetMainWindow();

            if (effectiveOwner != null)
                return await dialog.ShowDialog<MessageBoxResult>(effectiveOwner);

            dialog.Show();
            var tcs = new TaskCompletionSource<MessageBoxResult>();
            dialog.Closed += (_, _) => tcs.TrySetResult(dialog.Result);
            return await tcs.Task;
        }

        private static Avalonia.Controls.Window? GetMainWindow()
        {
            if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                return desktop.MainWindow;
            return null;
        }
    }

    internal sealed class MessageBoxWindow : Avalonia.Controls.Window
    {
        public MessageBoxResult Result { get; private set; } = MessageBoxResult.None;

        public MessageBoxWindow(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        {
            Title = caption;
            CanResize = false;
            SizeToContent = Avalonia.Controls.SizeToContent.WidthAndHeight;
            WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner;
            MinWidth = 280;
            MinHeight = 120;
            MaxWidth = 600;

            var root = new Avalonia.Controls.DockPanel();

            var buttonPanel = new Avalonia.Controls.StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                Margin = new Avalonia.Thickness(8),
                Spacing = 8
            };
            Avalonia.Controls.DockPanel.SetDock(buttonPanel, Avalonia.Controls.Dock.Bottom);
            root.Children.Add(buttonPanel);

            var contentPanel = new Avalonia.Controls.StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                Margin = new Avalonia.Thickness(16, 16, 16, 8),
                Spacing = 12
            };

            if (icon != MessageBoxIcon.None)
            {
                var iconBlock = new Avalonia.Controls.TextBlock
                {
                    Text = GetIconSymbol(icon),
                    FontSize = 28,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Margin = new Avalonia.Thickness(0, 0, 4, 0)
                };
                contentPanel.Children.Add(iconBlock);
            }

            var textBlock = new Avalonia.Controls.TextBlock
            {
                Text = text,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                MaxWidth = 420
            };
            contentPanel.Children.Add(textBlock);
            root.Children.Add(contentPanel);

            CreateButtons(buttonPanel, buttons, defaultButton);

            Content = root;

            Closing += (_, e) =>
            {
                if (Result == MessageBoxResult.None)
                {
                    Result = buttons is MessageBoxButtons.OKCancel or MessageBoxButtons.YesNoCancel or MessageBoxButtons.RetryCancel
                        ? MessageBoxResult.Cancel
                        : MessageBoxResult.None;
                }
            };
        }

        private void CreateButtons(Avalonia.Controls.StackPanel panel, MessageBoxButtons buttons, MessageBoxDefaultButton defaultButton)
        {
            int index = 0;
            void Add(string label, MessageBoxResult value, bool isCancel = false)
            {
                var btn = new Avalonia.Controls.Button
                {
                    Content = label,
                    MinWidth = 75,
                    Margin = new Avalonia.Thickness(4, 0),
                    IsDefault = index == (int)defaultButton / 256,
                    IsCancel = isCancel
                };
                btn.Click += (_, _) =>
                {
                    Result = value;
                    Close(value);
                };
                panel.Children.Add(btn);
                index++;
            }

            switch (buttons)
            {
                case MessageBoxButtons.OK:
                    Add("OK", MessageBoxResult.OK);
                    break;
                case MessageBoxButtons.OKCancel:
                    Add("OK", MessageBoxResult.OK);
                    Add("Cancel", MessageBoxResult.Cancel, isCancel: true);
                    break;
                case MessageBoxButtons.YesNo:
                    Add("Yes", MessageBoxResult.Yes);
                    Add("No", MessageBoxResult.No);
                    break;
                case MessageBoxButtons.YesNoCancel:
                    Add("Yes", MessageBoxResult.Yes);
                    Add("No", MessageBoxResult.No);
                    Add("Cancel", MessageBoxResult.Cancel, isCancel: true);
                    break;
                case MessageBoxButtons.AbortRetryIgnore:
                    Add("Abort", MessageBoxResult.Abort);
                    Add("Retry", MessageBoxResult.Retry);
                    Add("Ignore", MessageBoxResult.Ignore);
                    break;
                case MessageBoxButtons.RetryCancel:
                    Add("Retry", MessageBoxResult.Retry);
                    Add("Cancel", MessageBoxResult.Cancel, isCancel: true);
                    break;
            }
        }

        private static string GetIconSymbol(MessageBoxIcon icon) => icon switch
        {
            MessageBoxIcon.Error or MessageBoxIcon.Hand or MessageBoxIcon.Stop => "❌",
            MessageBoxIcon.Question => "❓",
            MessageBoxIcon.Warning or MessageBoxIcon.Exclamation => "⚠️",
            MessageBoxIcon.Information or MessageBoxIcon.Asterisk => "ℹ️",
            _ => string.Empty
        };
    }

}

