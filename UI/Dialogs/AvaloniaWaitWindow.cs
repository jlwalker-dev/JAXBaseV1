using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using JAXBase.Core;
using JAXBase.Utilities;

namespace JAXBase.UI.Dialogs
{
    public class AvaloniaWaitWindow : Avalonia.Controls.Window
    {
        private readonly Avalonia.Controls.TextBlock _messageTextBlock;
        private readonly Avalonia.Threading.DispatcherTimer? _timeoutTimer;
        private readonly TaskCompletionSource<string> _tcs = new();
        private string _returnValue = string.Empty;

        private Avalonia.Controls.Canvas? _workspaceCanvas;
        private Avalonia.Controls.Border? _captureOverlay;
        private readonly List<(Avalonia.Controls.Control ctrl, bool wasHitTestVisible)> _savedHitTest = new();

        public AvaloniaWaitWindow(string msgText, int row, int col, int timeoutSeconds)
        {
            this.WindowDecorations = Avalonia.Controls.WindowDecorations.None;
            this.Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromRgb(255, 255, 192));
            this.Topmost = true;
            this.ShowInTaskbar = false;
            this.MinWidth = 180;
            this.MinHeight = 60;
            this.Padding = new Avalonia.Thickness(12);
            this.WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.Manual;
            this.BorderBrush = Avalonia.Media.Brushes.Gray;
            this.BorderThickness = new Avalonia.Thickness(1);
            this.Focusable = true;

            _messageTextBlock = new Avalonia.Controls.TextBlock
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
                this.Position = new Avalonia.PixelPoint((int)(screenWidth - this.Width - 30), 20);

                if (row >= 0 && col >= 0)
                    this.Position = new Avalonia.PixelPoint((int)(40 + col * 8), (int)(40 + row * 24));
            }

            this.KeyDown += OnKeyDownHandler;
            this.PointerPressed += (_, _) => { _returnValue = string.Empty; CloseWindow(); };
            _messageTextBlock.PointerPressed += (_, _) => { _returnValue = string.Empty; CloseWindow(); };

            this.Loaded += (_, _) => this.Focus();

            if (timeoutSeconds > 0)
            {
                _timeoutTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(timeoutSeconds) };
                _timeoutTimer.Tick += (_, _) => { _returnValue = string.Empty; CloseWindow(); };
                _timeoutTimer.Start();
            }
        }

        private void AttachCaptureOverlay()
        {
            Avalonia.Controls.Window? main = null;
            if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                main = desktop.MainWindow;
            if (main == null && JAXApp.MainWindowInstance != null)
                main = JAXApp.MainWindowInstance;

            if (main is not MainWindow mw)
            {
                AppIO.DebugLog("Wait overlay: MainWindow not found");
                return;
            }

            _workspaceCanvas = mw._workspaceCanvas;
            if (_workspaceCanvas == null)
            {
                AppIO.DebugLog("Wait overlay: canvas is null");
                return;
            }

            // Disable hit-testing on everything else so the overlay is guaranteed to receive the click
            _savedHitTest.Clear();
            foreach (var child in _workspaceCanvas.Children)
            {
                if (child is Avalonia.Controls.Control c)
                {
                    _savedHitTest.Add((c, c.IsHitTestVisible));
                    c.IsHitTestVisible = false;
                }
            }

            _captureOverlay = new Avalonia.Controls.Border
            {
                Background = Avalonia.Media.Brushes.Transparent,
                IsHitTestVisible = true,
                ZIndex = 1000000,
                Width = _workspaceCanvas.Bounds.Width,
                Height = _workspaceCanvas.Bounds.Height
            };

            _captureOverlay.PointerPressed += (_, e) =>
            {
                AppIO.DebugLog("Wait overlay: PointerPressed received");
                _returnValue = string.Empty;
                CloseWindow();
                e.Handled = true;
            };

            _captureOverlay.KeyDown += (_, e) =>
            {
                if (e.Key is Avalonia.Input.Key.LeftShift or Avalonia.Input.Key.RightShift or
                               Avalonia.Input.Key.LeftCtrl or Avalonia.Input.Key.RightCtrl or
                               Avalonia.Input.Key.LeftAlt or Avalonia.Input.Key.RightAlt or
                               Avalonia.Input.Key.CapsLock or Avalonia.Input.Key.NumLock)
                    return;

                char ch = GetCharFromKey(e.Key, e.KeyModifiers);
                _returnValue = ch != '\0' ? ch.ToString() : string.Empty;
                CloseWindow();
                e.Handled = true;
            };

            _workspaceCanvas.Children.Add(_captureOverlay);
            Avalonia.Controls.Canvas.SetLeft(_captureOverlay, 0);
            Avalonia.Controls.Canvas.SetTop(_captureOverlay, 0);

            AppIO.DebugLog($"Wait overlay attached. Canvas size={_workspaceCanvas.Bounds.Width}x{_workspaceCanvas.Bounds.Height}, children={_workspaceCanvas.Children.Count}");
        }

        private void DetachCaptureOverlay()
        {
            if (_workspaceCanvas != null && _captureOverlay != null)
                _workspaceCanvas.Children.Remove(_captureOverlay);

            // Restore hit-testing
            foreach (var (ctrl, was) in _savedHitTest)
                ctrl.IsHitTestVisible = was;

            _savedHitTest.Clear();
            _captureOverlay = null;
            _workspaceCanvas = null;
            AppIO.DebugLog("Wait overlay detached");
        }

        private void OnKeyDownHandler(object? sender, Avalonia.Input.KeyEventArgs e)
        {
            if (e.Key is Avalonia.Input.Key.LeftShift or Avalonia.Input.Key.RightShift or
                         Avalonia.Input.Key.LeftCtrl or Avalonia.Input.Key.RightCtrl or
                         Avalonia.Input.Key.LeftAlt or Avalonia.Input.Key.RightAlt or
                         Avalonia.Input.Key.CapsLock or Avalonia.Input.Key.NumLock)
                return;

            char ch = GetCharFromKey(e.Key, e.KeyModifiers);
            _returnValue = ch != '\0' ? ch.ToString() : string.Empty;
            CloseWindow();
        }

        private static char GetCharFromKey(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers modifiers)
        {
            if (key >= Avalonia.Input.Key.A && key <= Avalonia.Input.Key.Z)
            {
                char c = (char)('a' + (key - Avalonia.Input.Key.A));
                if ((modifiers & Avalonia.Input.KeyModifiers.Shift) != 0) c = char.ToUpper(c);
                return c;
            }
            if (key >= Avalonia.Input.Key.D0 && key <= Avalonia.Input.Key.D9)
                return (char)('0' + (key - Avalonia.Input.Key.D0));

            return key switch
            {
                Avalonia.Input.Key.Enter => '\r',
                Avalonia.Input.Key.Space => ' ',
                Avalonia.Input.Key.Escape => '\x1B',
                _ => '\0'
            };
        }

        private void CloseWindow()
        {
            _timeoutTimer?.Stop();
            DetachCaptureOverlay();
            _tcs.TrySetResult(_returnValue);
            Close();
        }

        public void ShowNonBlocking() => Show();

        public Task<string> ShowAndWaitAsync()
        {
            this.Show();
            // Attach after Show so canvas Bounds are valid
            AttachCaptureOverlay();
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
            WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner;
            Background = Avalonia.Media.Brushes.White;
            MinWidth = 280;
            MinHeight = 130;
            MaxWidth = 600;
            Width = 420;
            Height = 160;

            var root = new Avalonia.Controls.StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Vertical,
                Margin = new Avalonia.Thickness(16),
                Spacing = 12
            };

            var contentPanel = new Avalonia.Controls.StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };

            if (icon != MessageBoxIcon.None)
            {
                var iconBlock = new Avalonia.Controls.TextBlock
                {
                    Text = GetIconSymbol(icon),
                    FontSize = 28,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Foreground = Avalonia.Media.Brushes.Black
                };
                contentPanel.Children.Add(iconBlock);
            }

            var textBlock = new Avalonia.Controls.TextBlock
            {
                Text = text,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                MaxWidth = 420,
                Foreground = Avalonia.Media.Brushes.Black,
                FontSize = 14
            };
            contentPanel.Children.Add(textBlock);
            root.Children.Add(contentPanel);

            var buttonPanel = new Avalonia.Controls.StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                Spacing = 8,
                Margin = new Avalonia.Thickness(0, 8, 0, 0)
            };
            CreateButtons(buttonPanel, buttons, defaultButton);
            root.Children.Add(buttonPanel);

            Content = root;

            this.Loaded += (_, _) =>
            {
                this.InvalidateMeasure();
                this.InvalidateArrange();
                if (this.Content is Avalonia.Controls.Control c)
                {
                    c.InvalidateMeasure();
                    c.InvalidateArrange();
                }
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    this.SizeToContent = Avalonia.Controls.SizeToContent.WidthAndHeight;
                    this.InvalidateMeasure();
                }, Avalonia.Threading.DispatcherPriority.Loaded);
            };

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
                    MinWidth = 80,
                    MinHeight = 28,
                    Margin = new Avalonia.Thickness(4, 0),
                    Padding = new Avalonia.Thickness(12, 4),
                    HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                    VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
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