using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace TopClock
{
    public class ClockSettings
    {
        public double Left = double.NaN;
        public double Top = 48;
        public bool Locked = false;
        public bool Use24Hour = true;
        public bool ShowSeconds = false;
        public bool EnglishDate = false;
        public double Opacity = 0.96;

        private static string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
        }

        public static ClockSettings Load()
        {
            var s = new ClockSettings();
            try
            {
                if (!File.Exists(ConfigPath)) return s;
                foreach (var raw in File.ReadAllLines(ConfigPath))
                {
                    var line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || !line.Contains("=")) continue;
                    var parts = line.Split(new[] { '=' }, 2);
                    var k = parts[0].Trim();
                    var v = parts[1].Trim();
                    double d;
                    bool b;
                    switch (k)
                    {
                        case "Left": if (double.TryParse(v, out d)) s.Left = d; break;
                        case "Top": if (double.TryParse(v, out d)) s.Top = d; break;
                        case "Locked": if (bool.TryParse(v, out b)) s.Locked = b; break;
                        case "Use24Hour": if (bool.TryParse(v, out b)) s.Use24Hour = b; break;
                        case "ShowSeconds": if (bool.TryParse(v, out b)) s.ShowSeconds = b; break;
                        case "EnglishDate": if (bool.TryParse(v, out b)) s.EnglishDate = b; break;
                        case "Opacity": if (double.TryParse(v, out d)) s.Opacity = Math.Max(0.3, Math.Min(1.0, d)); break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                var lines = new[]
                {
                    "Left=" + Left.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "Top=" + Top.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "Locked=" + Locked,
                    "Use24Hour=" + Use24Hour,
                    "ShowSeconds=" + ShowSeconds,
                    "EnglishDate=" + EnglishDate,
                    "Opacity=" + Opacity.ToString(System.Globalization.CultureInfo.InvariantCulture)
                };
                File.WriteAllLines(ConfigPath, lines);
            }
            catch { }
        }
    }

    public class ClockWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private readonly ClockSettings _settings;
        private readonly TextBlock _dateText;
        private readonly TextBlock _timeText;
        private readonly StackPanel _container;
        private readonly DispatcherTimer _timer;
        private WinForms.NotifyIcon _trayIcon;
        private IntPtr _hwnd = IntPtr.Zero;

        private static readonly string[] ChineseDays = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };

        public ClockWindow()
        {
            _settings = ClockSettings.Load();

            Title = "TopClock";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = false;

            var appleFont = new System.Windows.Media.FontFamily(
                "Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI"
            );

            var shadowDate = new DropShadowEffect
            {
                BlurRadius = 12,
                ShadowDepth = 1.5,
                Direction = 270,
                Color = Colors.Black,
                Opacity = 0.48
            };

            var shadowTime = new DropShadowEffect
            {
                BlurRadius = 18,
                ShadowDepth = 2.0,
                Direction = 270,
                Color = Colors.Black,
                Opacity = 0.45
            };

            _dateText = new TextBlock
            {
                FontFamily = appleFont,
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(245, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Effect = shadowDate,
                Margin = new Thickness(0, 0, 0, -6)
            };

            _timeText = new TextBlock
            {
                FontFamily = appleFont,
                FontSize = 112,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(250, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Effect = shadowTime,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                LineHeight = 114
            };

            TextOptions.SetTextFormattingMode(_dateText, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(_dateText, TextRenderingMode.ClearType);
            TextOptions.SetTextFormattingMode(_timeText, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(_timeText, TextRenderingMode.ClearType);

            _container = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(24, 12, 24, 12),
                Opacity = _settings.Opacity
            };
            _container.Children.Add(_dateText);
            _container.Children.Add(_timeText);

            Content = _container;

            MouseLeftButtonDown += OnMouseLeftButtonDown;
            MouseLeftButtonUp += OnMouseLeftButtonUp;
            ContextMenu = BuildWpfContextMenu();

            UpdateClockText();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _timer.Tick += (s, e) => UpdateClockText();
            _timer.Start();

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closed += OnClosed;

            SetupTrayIcon();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);
            SetWindowLong(_hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW);

            var source = HwndSource.FromHwnd(_hwnd);
            if (source != null)
            {
                source.AddHook(WndProc);
            }
            SendToBottom();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_WINDOWPOSCHANGING)
            {
                var wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                wp.hwndInsertAfter = HWND_BOTTOM;
                Marshal.StructureToPtr(wp, lParam, true);
            }
            return IntPtr.Zero;
        }

        private void SendToBottom()
        {
            if (_hwnd != IntPtr.Zero)
            {
                SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (double.IsNaN(_settings.Left))
            {
                ResetPosition();
            }
            else
            {
                Left = _settings.Left;
                Top = _settings.Top;
            }
            SendToBottom();
        }

        private void ResetPosition()
        {
            UpdateLayout();
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - ActualWidth) / 2.0;
            Top = area.Top + 44;
            _settings.Left = Left;
            _settings.Top = Top;
            _settings.Save();
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!_settings.Locked && e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_settings.Locked)
            {
                _settings.Left = Left;
                _settings.Top = Top;
                _settings.Save();
            }
            SendToBottom();
        }

        private void UpdateClockText()
        {
            var now = DateTime.Now;
            if (_settings.EnglishDate)
            {
                _dateText.Text = now.ToString("dddd, MMM d", System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                _dateText.Text = string.Format("{0}月{1}日 {2}", now.Month, now.Day, ChineseDays[(int)now.DayOfWeek]);
            }

            if (_settings.Use24Hour)
            {
                _timeText.Text = _settings.ShowSeconds ? now.ToString("HH:mm:ss") : now.ToString("HH:mm");
            }
            else
            {
                _timeText.Text = _settings.ShowSeconds ? now.ToString("hh:mm:ss") : now.ToString("hh:mm");
            }
        }

        private ContextMenu BuildWpfContextMenu()
        {
            var menu = new ContextMenu();

            var lockItem = new MenuItem { Header = "锁定位置", IsCheckable = true, IsChecked = _settings.Locked };
            lockItem.Click += (s, e) => { _settings.Locked = lockItem.IsChecked; _settings.Save(); };

            var resetItem = new MenuItem { Header = "重置位置（顶部居中）" };
            resetItem.Click += (s, e) => ResetPosition();

            var h24Item = new MenuItem { Header = "24 小时制", IsCheckable = true, IsChecked = _settings.Use24Hour };
            h24Item.Click += (s, e) => { _settings.Use24Hour = h24Item.IsChecked; _settings.Save(); UpdateClockText(); };

            var secItem = new MenuItem { Header = "显示秒数", IsCheckable = true, IsChecked = _settings.ShowSeconds };
            secItem.Click += (s, e) => { _settings.ShowSeconds = secItem.IsChecked; _settings.Save(); UpdateClockText(); ResetPositionIfCentered(); };

            var engItem = new MenuItem { Header = "英文日期格式", IsCheckable = true, IsChecked = _settings.EnglishDate };
            engItem.Click += (s, e) => { _settings.EnglishDate = engItem.IsChecked; _settings.Save(); UpdateClockText(); };

            var startupItem = new MenuItem { Header = "开机自启动", IsCheckable = true, IsChecked = IsStartupEnabled() };
            startupItem.Click += (s, e) => { SetStartup(startupItem.IsChecked); };

            var exitItem = new MenuItem { Header = "退出时钟" };
            exitItem.Click += (s, e) => Close();

            menu.Items.Add(lockItem);
            menu.Items.Add(resetItem);
            menu.Items.Add(new Separator());
            menu.Items.Add(h24Item);
            menu.Items.Add(secItem);
            menu.Items.Add(engItem);
            menu.Items.Add(new Separator());
            menu.Items.Add(startupItem);
            menu.Items.Add(exitItem);
            return menu;
        }

        private void ResetPositionIfCentered()
        {
            UpdateLayout();
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - ActualWidth) / 2.0;
            _settings.Left = Left;
            _settings.Save();
        }

        private void SetupTrayIcon()
        {
            var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                using (var pen = new System.Drawing.Pen(System.Drawing.Color.White, 2.5f))
                {
                    g.DrawEllipse(pen, 4, 4, 24, 24);
                    g.DrawLine(pen, 16, 16, 16, 9);
                    g.DrawLine(pen, 16, 16, 22, 18);
                }
            }

            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = System.Drawing.Icon.FromHandle(bmp.GetHicon()),
                Text = "TopClock",
                Visible = true
            };

            var trayMenu = new WinForms.ContextMenuStrip();
            trayMenu.Items.Add("重置位置（顶部居中）", null, (s, e) => Dispatcher.Invoke(new Action(ResetPosition)));
            trayMenu.Items.Add("切换 24/12 小时制", null, (s, e) => Dispatcher.Invoke(new Action(() => { _settings.Use24Hour = !_settings.Use24Hour; _settings.Save(); UpdateClockText(); })));
            trayMenu.Items.Add("显示/隐藏秒数", null, (s, e) => Dispatcher.Invoke(new Action(() => { _settings.ShowSeconds = !_settings.ShowSeconds; _settings.Save(); UpdateClockText(); })));
            trayMenu.Items.Add(new WinForms.ToolStripSeparator());
            trayMenu.Items.Add("退出", null, (s, e) => Dispatcher.Invoke(new Action(Close)));
            _trayIcon.ContextMenuStrip = trayMenu;
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    return key != null && key.GetValue("TopClock") != null;
                }
            }
            catch { return false; }
        }

        private static void SetStartup(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue("TopClock", "\"" + exe + "\"");
                    }
                    else
                    {
                        key.DeleteValue("TopClock", false);
                    }
                }
            }
            catch { }
        }

        private void OnClosed(object sender, EventArgs e)
        {
            if (_timer != null) _timer.Stop();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool createdNew;
            using (var mutex = new System.Threading.Mutex(true, "Local\\TopClock_SingleInstance", out createdNew))
            {
                if (!createdNew) return;
                var app = new Application();
                app.Run(new ClockWindow());
            }
        }
    }
}
