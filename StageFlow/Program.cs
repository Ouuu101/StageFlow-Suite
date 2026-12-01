using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace StageFlow
{
    public class StageSettings
    {
        public bool OverlayPopupMode = true;
        public bool FocusMode = false;
        public bool AutoHideWhenCovered = true;
        public double DwellSeconds = 3.0;
        public double TiltAngle = 20.0;
        public double CardScale = 1.0;
        public int MaxCards = 5;
        public bool WhitelistMode = false;

        public HashSet<string> PinnedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> HiddenProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> WhitelistProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
        }

        public static StageSettings Load()
        {
            var s = new StageSettings();
            try
            {
                if (!File.Exists(ConfigPath)) return s;
                foreach (var raw in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || !line.Contains("=")) continue;
                    var parts = line.Split(new[] { '=' }, 2);
                    var k = parts[0].Trim();
                    var v = parts[1].Trim();
                    bool b;
                    double d;
                    int n;
                    switch (k)
                    {
                        case "OverlayPopupMode": if (bool.TryParse(v, out b)) s.OverlayPopupMode = b; break;
                        case "FocusMode": if (bool.TryParse(v, out b)) s.FocusMode = b; break;
                        case "AutoHideWhenCovered": if (bool.TryParse(v, out b)) s.AutoHideWhenCovered = b; break;
                        case "DwellSeconds": if (double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) s.DwellSeconds = Math.Max(0.0, Math.Min(60.0, d)); break;
                        case "TiltAngle": if (double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) s.TiltAngle = d; break;
                        case "CardScale": if (double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) s.CardScale = Math.Max(0.7, Math.Min(1.5, d)); break;
                        case "MaxCards": if (int.TryParse(v, out n)) s.MaxCards = Math.Max(2, Math.Min(10, n)); break;
                        case "WhitelistMode": if (bool.TryParse(v, out b)) s.WhitelistMode = b; break;
                        case "PinnedProcesses": ParseList(v, s.PinnedProcesses); break;
                        case "HiddenProcesses": ParseList(v, s.HiddenProcesses); break;
                        case "WhitelistProcesses": ParseList(v, s.WhitelistProcesses); break;
                    }
                }
            }
            catch { }
            return s;
        }

        private static void ParseList(string raw, HashSet<string> target)
        {
            target.Clear();
            if (string.IsNullOrWhiteSpace(raw)) return;
            foreach (var item in raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = item.Trim();
                if (!string.IsNullOrEmpty(trimmed)) target.Add(trimmed);
            }
        }

        public void Save()
        {
            try
            {
                File.WriteAllLines(ConfigPath, new[]
                {
                    "OverlayPopupMode=" + OverlayPopupMode,
                    "FocusMode=" + FocusMode,
                    "AutoHideWhenCovered=" + AutoHideWhenCovered,
                    "DwellSeconds=" + DwellSeconds.ToString(CultureInfo.InvariantCulture),
                    "TiltAngle=" + TiltAngle.ToString(CultureInfo.InvariantCulture),
                    "CardScale=" + CardScale.ToString(CultureInfo.InvariantCulture),
                    "MaxCards=" + MaxCards,
                    "WhitelistMode=" + WhitelistMode,
                    "PinnedProcesses=" + string.Join("|", PinnedProcesses.OrderBy(x => x)),
                    "HiddenProcesses=" + string.Join("|", HiddenProcesses.OrderBy(x => x)),
                    "WhitelistProcesses=" + string.Join("|", WhitelistProcesses.OrderBy(x => x))
                }, Encoding.UTF8);
            }
            catch { }
        }
    }

    internal static class NativeMethods
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_APPWINDOW = 0x00040000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int DWMWA_CLOAKED = 14;
        public const uint PW_RENDERFULLCONTENT = 0x00000002;
        public const int SW_SHOWNORMAL = 1;
        public const int SW_SHOWMAXIMIZED = 3;
        public const int SW_MINIMIZE = 6;
        public const int SW_RESTORE = 9;
        public const uint GW_OWNER = 4;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const int WM_GETICON = 0x007F;
        public const int ICON_BIG = 1;
        public const int GCLP_HICON = -14;
        public const uint SHGFI_ICON = 0x100;
        public const uint SHGFI_LARGEICON = 0x0;

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtr")]
        private static extern IntPtr GetClassLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetClassLong")]
        private static extern uint GetClassLong32(IntPtr hWnd, int nIndex);

        public static IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex)
        {
            return IntPtr.Size == 8 ? GetClassLongPtr64(hWnd, nIndex) : new IntPtr(GetClassLong32(hWnd, nIndex));
        }

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);
    }

    public class WindowItemInfo
    {
        public IntPtr Hwnd;
        public string Title;
        public string ProcessName;
        public double AspectRatio;
        public BitmapSource Thumbnail;
        public BitmapSource AppIcon;
        public bool IsMinimized;
        public DateTime LastCaptured;
    }

    public class AppCandidate
    {
        public string ProcessName;
        public string SampleTitle;
        public BitmapSource Icon;
        public bool IsRunning;
    }

    public class AppSelectorWindow : Window
    {
        private readonly StageSettings _settings;
        private readonly Action _onApplied;
        private readonly RadioButton _rbAuto;
        private readonly RadioButton _rbWhitelist;
        private readonly Slider _dwellSlider;
        private readonly TextBlock _dwellLabel;
        private readonly Slider _maxCardsSlider;
        private readonly TextBlock _maxCardsLabel;
        private readonly CheckBox _autoHideCheck;
        private readonly List<Tuple<AppCandidate, CheckBox, CheckBox>> _rows = new List<Tuple<AppCandidate, CheckBox, CheckBox>>();

        public AppSelectorWindow(StageSettings settings, List<AppCandidate> candidates, Action onApplied)
        {
            _settings = settings;
            _onApplied = onApplied;

            Title = "台前调度 - 应用选择与停留设置";
            Width = 520;
            Height = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 246, 250));
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Display, Microsoft YaHei UI");

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var dwellBorder = CreateCardBorder();
            var dwellPanel = new StackPanel();
            dwellPanel.Children.Add(new TextBlock
            {
                Text = "浮窗停留与显示设置",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 30, 36)),
                Margin = new Thickness(0, 0, 0, 8)
            });

            _autoHideCheck = new CheckBox
            {
                Content = "窗口遮挡左边缘时自动收起（鼠标贴靠最左侧呼出）",
                IsChecked = _settings.AutoHideWhenCovered,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 10)
            };
            dwellPanel.Children.Add(_autoHideCheck);

            var dwellRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            dwellRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            dwellRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dwellRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });

            dwellRow.Children.Add(new TextBlock
            {
                Text = "浮窗停留时长：",
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12.5
            });

            _dwellSlider = new Slider
            {
                Minimum = 0,
                Maximum = 30,
                TickFrequency = 0.5,
                IsSnapToTickEnabled = true,
                Value = _settings.DwellSeconds,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0)
            };
            Grid.SetColumn(_dwellSlider, 1);
            dwellRow.Children.Add(_dwellSlider);

            _dwellLabel = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 112, 243)),
                FontSize = 12.5
            };
            Grid.SetColumn(_dwellLabel, 2);
            dwellRow.Children.Add(_dwellLabel);
            _dwellSlider.ValueChanged += (s, e) => UpdateDwellLabel();
            UpdateDwellLabel();
            dwellPanel.Children.Add(dwellRow);

            var countRow = new Grid();
            countRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            countRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            countRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });

            countRow.Children.Add(new TextBlock
            {
                Text = "最多显示卡片数：",
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12.5
            });

            _maxCardsSlider = new Slider
            {
                Minimum = 2,
                Maximum = 8,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Value = _settings.MaxCards,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0)
            };
            Grid.SetColumn(_maxCardsSlider, 1);
            countRow.Children.Add(_maxCardsSlider);

            _maxCardsLabel = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5
            };
            Grid.SetColumn(_maxCardsLabel, 2);
            countRow.Children.Add(_maxCardsLabel);
            _maxCardsSlider.ValueChanged += (s, e) => _maxCardsLabel.Text = ((int)_maxCardsSlider.Value) + " 个";
            _maxCardsLabel.Text = ((int)_maxCardsSlider.Value) + " 个";
            dwellPanel.Children.Add(countRow);

            dwellBorder.Child = dwellPanel;
            Grid.SetRow(dwellBorder, 0);
            root.Children.Add(dwellBorder);

            var modeBorder = CreateCardBorder();
            modeBorder.Margin = new Thickness(0, 10, 0, 10);
            var modePanel = new StackPanel();
            modePanel.Children.Add(new TextBlock
            {
                Text = "左侧应用筛选模式",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 30, 36)),
                Margin = new Thickness(0, 0, 0, 6)
            });

            _rbAuto = new RadioButton
            {
                Content = "自动模式：显示所有打开的应用（排除勾选隐藏的应用）",
                IsChecked = !_settings.WhitelistMode,
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 4)
            };
            _rbWhitelist = new RadioButton
            {
                Content = "自选模式：只显示下方勾选「显示」的应用",
                IsChecked = _settings.WhitelistMode,
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 0)
            };
            modePanel.Children.Add(_rbAuto);
            modePanel.Children.Add(_rbWhitelist);
            modeBorder.Child = modePanel;
            Grid.SetRow(modeBorder, 1);
            root.Children.Add(modeBorder);

            var listBorder = CreateCardBorder();
            var listGrid = new Grid();
            listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            listGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
            headerGrid.Children.Add(new TextBlock { Text = "应用列表（当前运行中及已记录应用）", FontWeight = FontWeights.SemiBold, FontSize = 13 });
            var hShow = new TextBlock { Text = "显示", FontWeight = FontWeights.SemiBold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetColumn(hShow, 1);
            headerGrid.Children.Add(hShow);
            var hPin = new TextBlock { Text = "置顶", FontWeight = FontWeights.SemiBold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetColumn(hPin, 2);
            headerGrid.Children.Add(hPin);
            listGrid.Children.Add(headerGrid);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var rowsPanel = new StackPanel();

            foreach (var app in candidates)
            {
                var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });

                if (app.Icon != null)
                {
                    var img = new System.Windows.Controls.Image { Source = app.Icon, Width = 20, Height = 20, VerticalAlignment = VerticalAlignment.Center };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    row.Children.Add(img);
                }

                var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 6, 0) };
                titleStack.Children.Add(new TextBlock
                {
                    Text = app.ProcessName + (app.IsRunning ? "" : "（未运行）"),
                    FontSize = 12.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = app.IsRunning ? System.Windows.Media.Brushes.Black : System.Windows.Media.Brushes.Gray
                });
                if (!string.IsNullOrEmpty(app.SampleTitle))
                {
                    titleStack.Children.Add(new TextBlock
                    {
                        Text = app.SampleTitle,
                        FontSize = 11,
                        Foreground = System.Windows.Media.Brushes.DimGray,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                Grid.SetColumn(titleStack, 1);
                row.Children.Add(titleStack);

                bool isShown = _settings.WhitelistMode
                    ? _settings.WhitelistProcesses.Contains(app.ProcessName)
                    : !_settings.HiddenProcesses.Contains(app.ProcessName);

                var cbShow = new CheckBox
                {
                    IsChecked = isShown,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(cbShow, 2);
                row.Children.Add(cbShow);

                var cbPin = new CheckBox
                {
                    IsChecked = _settings.PinnedProcesses.Contains(app.ProcessName),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(cbPin, 3);
                row.Children.Add(cbPin);

                _rows.Add(Tuple.Create(app, cbShow, cbPin));
                rowsPanel.Children.Add(row);
            }

            scroll.Content = rowsPanel;
            Grid.SetRow(scroll, 1);
            listGrid.Children.Add(scroll);
            listBorder.Child = listGrid;
            Grid.SetRow(listBorder, 2);
            root.Children.Add(listBorder);

            var btnBar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var btnSelectAll = new Button { Content = "全部勾选显示", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
            btnSelectAll.Click += (s, e) => { foreach (var r in _rows) r.Item2.IsChecked = true; };

            var btnCancel = new Button { Content = "取消", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            btnCancel.Click += (s, e) => Close();

            var btnSave = new Button
            {
                Content = "保存并应用",
                Padding = new Thickness(16, 6, 16, 6),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 112, 243)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold
            };
            btnSave.Click += OnSaveClick;

            btnBar.Children.Add(btnSelectAll);
            btnBar.Children.Add(btnCancel);
            btnBar.Children.Add(btnSave);
            Grid.SetRow(btnBar, 3);
            root.Children.Add(btnBar);

            Content = root;
        }

        private static Border CreateCardBorder()
        {
            return new Border
            {
                Background = System.Windows.Media.Brushes.White,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(225, 228, 236)),
                BorderThickness = new Thickness(1)
            };
        }

        private void UpdateDwellLabel()
        {
            double val = _dwellSlider.Value;
            if (val <= 0.05) _dwellLabel.Text = "离开立刻收起";
            else _dwellLabel.Text = val.ToString("0.#", CultureInfo.InvariantCulture) + " 秒";
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            _settings.AutoHideWhenCovered = _autoHideCheck.IsChecked == true;
            _settings.DwellSeconds = _dwellSlider.Value;
            _settings.MaxCards = (int)_maxCardsSlider.Value;
            bool newWhitelistMode = _rbWhitelist.IsChecked == true;
            _settings.WhitelistMode = newWhitelistMode;

            foreach (var r in _rows)
            {
                string proc = r.Item1.ProcessName;
                bool show = r.Item2.IsChecked == true;
                bool pin = r.Item3.IsChecked == true;

                if (pin) _settings.PinnedProcesses.Add(proc);
                else _settings.PinnedProcesses.Remove(proc);

                if (newWhitelistMode)
                {
                    if (show) _settings.WhitelistProcesses.Add(proc);
                    else _settings.WhitelistProcesses.Remove(proc);
                }
                else
                {
                    if (!show) _settings.HiddenProcesses.Add(proc);
                    else _settings.HiddenProcesses.Remove(proc);
                }
            }

            _settings.Save();
            if (_onApplied != null) _onApplied();
            Close();
        }
    }

    /// <summary>
    /// Click-through full-screen transparent overlay to animate smooth A <-> B window flight transitions.
    /// </summary>
    public class TransitionOverlayWindow : Window
    {
        public TransitionOverlayWindow(
            Rect bounds,
            BitmapSource thumbA, Rect fromA, Rect toA, double toATilt,
            BitmapSource thumbB, Rect fromB, double fromBTilt, Rect toB,
            Action onRevealTarget,
            Action onCompleted)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            IsHitTestVisible = false;
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;

            var canvas = new Canvas { Width = bounds.Width, Height = bounds.Height };
            Content = canvas;

            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
                    ex | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE);
            };

            // Add Ghost A (shrinking and drifting from main screen toward shelf)
            Border cardA = null;
            if (thumbA != null && fromA.Width > 20 && toA.Width > 10)
            {
                cardA = CreateFlyingCard(thumbA, fromA.Width, fromA.Height, 8);
                Canvas.SetLeft(cardA, fromA.Left - bounds.Left);
                Canvas.SetTop(cardA, fromA.Top - bounds.Top);
                canvas.Children.Add(cardA);
            }

            // Add Ghost B (expanding and drifting from shelf out into main position)
            Border cardB = null;
            if (thumbB != null && fromB.Width > 10 && toB.Width > 20)
            {
                cardB = CreateFlyingCard(thumbB, fromB.Width, fromB.Height, 10);
                Canvas.SetLeft(cardB, fromB.Left - bounds.Left);
                Canvas.SetTop(cardB, fromB.Top - bounds.Top);
                canvas.Children.Add(cardB);
            }

            Loaded += (s, e) =>
            {
                var dur = TimeSpan.FromMilliseconds(260);
                var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };

                if (cardA != null)
                {
                    AnimateCard(cardA, bounds, fromA, toA, 0.0, toATilt, 1.0, 0.92, dur, ease);
                }

                if (cardB != null)
                {
                    AnimateCard(cardB, bounds, fromB, toB, fromBTilt, 0.0, 0.96, 1.0, dur, ease);
                }

                // Reveal the real destination window slightly before animation finishes, then fade out overlay smoothly
                var revealTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(225) };
                revealTimer.Tick += (rs, re) =>
                {
                    revealTimer.Stop();
                    if (onRevealTarget != null) onRevealTarget();

                    var fadeOut = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(95))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    fadeOut.Completed += (fs, fe) =>
                    {
                        Close();
                        if (onCompleted != null) onCompleted();
                    };
                    BeginAnimation(OpacityProperty, fadeOut);
                };
                revealTimer.Start();
            };
        }

        private static Border CreateFlyingCard(BitmapSource thumb, double w, double h, double radius)
        {
            var img = new System.Windows.Controls.Image
            {
                Source = thumb,
                Stretch = Stretch.Fill,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

            var border = new Border
            {
                Width = w,
                Height = h,
                CornerRadius = new CornerRadius(radius),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Child = img,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 22,
                    ShadowDepth = 6,
                    Direction = 270,
                    Opacity = 0.40
                }
            };
            border.SizeChanged += (s, e) =>
            {
                img.Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(0, e.NewSize.Width), Math.Max(0, e.NewSize.Height)), radius, radius);
            };
            return border;
        }

        private static void AnimateCard(Border card, Rect bounds, Rect from, Rect to, double fromSkewDeg, double toSkewDeg, double fromAlpha, double toAlpha, Duration dur, IEasingFunction ease)
        {
            var animLeft = new DoubleAnimation(from.Left - bounds.Left, to.Left - bounds.Left, dur) { EasingFunction = ease };
            var animTop = new DoubleAnimation(from.Top - bounds.Top, to.Top - bounds.Top, dur) { EasingFunction = ease };
            var animW = new DoubleAnimation(from.Width, to.Width, dur) { EasingFunction = ease };
            var animH = new DoubleAnimation(from.Height, to.Height, dur) { EasingFunction = ease };
            var animAlpha = new DoubleAnimation(fromAlpha, toAlpha, dur) { EasingFunction = ease };

            Timeline.SetDesiredFrameRate(animLeft, 60);
            Timeline.SetDesiredFrameRate(animTop, 60);
            Timeline.SetDesiredFrameRate(animW, 60);
            Timeline.SetDesiredFrameRate(animH, 60);

            // Subtle vertical shear to visually bridge tilted 3D shelf card <-> flat window
            var skew = new SkewTransform(0, fromSkewDeg * 0.25);
            card.RenderTransformOrigin = new System.Windows.Point(0, 0.5);
            card.RenderTransform = skew;
            var animSkew = new DoubleAnimation(fromSkewDeg * 0.25, toSkewDeg * 0.25, dur) { EasingFunction = ease };
            skew.BeginAnimation(SkewTransform.AngleYProperty, animSkew);

            card.BeginAnimation(Canvas.LeftProperty, animLeft);
            card.BeginAnimation(Canvas.TopProperty, animTop);
            card.BeginAnimation(FrameworkElement.WidthProperty, animW);
            card.BeginAnimation(FrameworkElement.HeightProperty, animH);
            card.BeginAnimation(UIElement.OpacityProperty, animAlpha);
        }
    }

    /// <summary>
    /// Represents a single 3D card inside the UNIFIED Viewport3D (shared vanishing point) + aligned 2D icon badge.
    /// </summary>
    internal class UnifiedCardEntry
    {
        public IntPtr Hwnd;
        public string ProcessName;
        public string Title;
        public double CardW;
        public double CardH;
        public double CardTopDip;
        public double MeshLeft;
        public double MeshCenterY;
        public double MeshW;
        public double MeshH;
        public AxisAngleRotation3D Rotation;
        public ScaleTransform3D Scale3D;
        public Border InnerCard;
        public System.Windows.Controls.Image ThumbImg;
        public Border IconBadge;
        public Grid HitOverlay;
        public bool IsHovered;
    }

    public class StageManagerWindow : Window
    {
        private readonly StageSettings _settings;
        private readonly Grid _rootGrid;
        private readonly Viewport3D _unifiedViewport;
        private readonly Canvas _overlayCanvas;
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _edgeTimer;
        private readonly Dictionary<IntPtr, WindowItemInfo> _cache = new Dictionary<IntPtr, WindowItemInfo>();
        private readonly Dictionary<string, BitmapSource> _iconCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
        private readonly List<UnifiedCardEntry> _entries = new List<UnifiedCardEntry>();
        private readonly uint _selfPid;

        private WinForms.NotifyIcon _trayIcon;
        private IntPtr _selfHwnd = IntPtr.Zero;
        private IntPtr _lastForegroundHwnd = IntPtr.Zero;
        private List<IntPtr> _lastOrder = new List<IntPtr>();
        private bool _isSlidOut = false;
        private double _visibleLeft = 14;
        private DateTime _lastActiveShelfInteraction = DateTime.UtcNow;
        private string _rightClickedProcess = null;
        private AppSelectorWindow _selectorWindow = null;
        private TransitionOverlayWindow _activeTransition = null;

        // Unified 3D projection parameters so ALL cards share ONE common vanishing point
        private const double CamZ = 5.6;
        private const double CamFov = 24.0;
        private const double ShelfPaddingTop = 16.0;
        private const double ShelfPaddingBottom = 16.0;
        private const double CardGapDip = 18.0;
        private const double LeftEdgePadDip = 20.0;

        private static readonly HashSet<string> IgnoredClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland"
        };

        private static readonly HashSet<string> IgnoredProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "TopClock", "StageFlow", "TopClock", "StageFlow", "SearchHost", "StartMenuExperienceHost",
            "ShellExperienceHost", "TextInputHost", "LockApp"
        };

        public StageManagerWindow()
        {
            _settings = StageSettings.Load();
            _selfPid = (uint)Process.GetCurrentProcess().Id;

            Title = "StageFlow";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;

            _rootGrid = new Grid
            {
                Background = System.Windows.Media.Brushes.Transparent,
                UseLayoutRounding = true
            };

            _unifiedViewport = new Viewport3D
            {
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 18,
                    ShadowDepth = 4,
                    Direction = 300,
                    Opacity = 0.42
                }
            };

            _overlayCanvas = new Canvas
            {
                Background = System.Windows.Media.Brushes.Transparent
            };

            _rootGrid.Children.Add(_unifiedViewport);
            _rootGrid.Children.Add(_overlayCanvas);
            Content = _rootGrid;
            ContextMenu = new ContextMenu();

            PreviewMouseRightButtonDown += (s, e) =>
            {
                if (e.OriginalSource == _overlayCanvas || e.OriginalSource == _rootGrid || e.OriginalSource == this)
                {
                    _rightClickedProcess = null;
                }
            };
            ContextMenuOpening += (s, e) =>
            {
                ContextMenu = BuildContextMenu(_rightClickedProcess);
            };

            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) => { RefreshStage(true); };
            Closed += OnClosed;

            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) };
            _refreshTimer.Tick += (s, e) => RefreshStage(false);
            _refreshTimer.Start();

            _edgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _edgeTimer.Tick += CheckAutoHideAndFocus;
            _edgeTimer.Start();

            SetupTrayIcon();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _selfHwnd = new WindowInteropHelper(this).Handle;
            int exStyle = NativeMethods.GetWindowLong(_selfHwnd, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(_selfHwnd, NativeMethods.GWL_EXSTYLE,
                exStyle | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE);
        }

        private System.Windows.Media.Matrix GetTransformFromDevice()
        {
            var src = PresentationSource.FromVisual(this);
            return src != null && src.CompositionTarget != null
                ? src.CompositionTarget.TransformFromDevice
                : System.Windows.Media.Matrix.Identity;
        }

        private System.Windows.Media.Matrix GetTransformToDevice()
        {
            var src = PresentationSource.FromVisual(this);
            return src != null && src.CompositionTarget != null
                ? src.CompositionTarget.TransformToDevice
                : System.Windows.Media.Matrix.Identity;
        }

        private Rect DeviceRectToDipRect(NativeMethods.RECT r)
        {
            var m = GetTransformFromDevice();
            var tl = m.Transform(new System.Windows.Point(r.Left, r.Top));
            var br = m.Transform(new System.Windows.Point(r.Right, r.Bottom));
            return new Rect(tl, br);
        }

        private void CheckAutoHideAndFocus(object sender, EventArgs e)
        {
            var fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero && fg != _selfHwnd && fg != _lastForegroundHwnd)
            {
                if (IsEligibleWindow(fg))
                {
                    _lastForegroundHwnd = fg;
                    CaptureAndCache(fg);
                    RefreshStage(false);
                }
            }

            if (!_settings.AutoHideWhenCovered)
            {
                if (_isSlidOut) SlideShelf(false);
                return;
            }

            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            var ptDip = GetTransformFromDevice().Transform(new System.Windows.Point(pt.X, pt.Y));
            var area = SystemParameters.WorkArea;

            bool mouseAtLeftEdge = ptDip.X <= area.Left + 8;
            bool mouseOverShelf = !_isSlidOut &&
                                  ptDip.X >= Left && ptDip.X <= Left + Width + 10 &&
                                  ptDip.Y >= Top && ptDip.Y <= Top + Height;
            bool menuOpen = ContextMenu != null && ContextMenu.IsOpen;

            if (mouseAtLeftEdge || mouseOverShelf || menuOpen)
            {
                _lastActiveShelfInteraction = DateTime.UtcNow;
            }

            bool fgOverlapsShelf = false;
            if (fg != IntPtr.Zero && fg != _selfHwnd && IsEligibleWindow(fg))
            {
                if (NativeMethods.IsZoomed(fg))
                {
                    fgOverlapsShelf = true;
                }
                else
                {
                    NativeMethods.RECT r;
                    if (NativeMethods.GetWindowRect(fg, out r))
                    {
                        var rDip = DeviceRectToDipRect(r);
                        if (rDip.Left < area.Left + 185 && rDip.Right > area.Left + 20)
                            fgOverlapsShelf = true;
                    }
                }
            }

            if (mouseAtLeftEdge || mouseOverShelf || menuOpen || !fgOverlapsShelf)
            {
                if (_isSlidOut) SlideShelf(false);
            }
            else
            {
                double elapsed = (DateTime.UtcNow - _lastActiveShelfInteraction).TotalSeconds;
                if (elapsed >= _settings.DwellSeconds)
                {
                    if (!_isSlidOut) SlideShelf(true);
                }
            }
        }

        private void SlideShelf(bool hide)
        {
            _isSlidOut = hide;
            var area = SystemParameters.WorkArea;
            double targetLeft = hide ? area.Left - Math.Max(220, Width + 20) : area.Left + _visibleLeft;
            double targetOpacity = hide ? 0.0 : 1.0;

            var dur = TimeSpan.FromMilliseconds(220);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(LeftProperty, new DoubleAnimation(targetLeft, dur) { EasingFunction = ease });
            BeginAnimation(OpacityProperty, new DoubleAnimation(targetOpacity, dur) { EasingFunction = ease });
        }

        private bool IsEligibleWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || hwnd == _selfHwnd) return false;
            if (!NativeMethods.IsWindowVisible(hwnd)) return false;

            int len = NativeMethods.GetWindowTextLength(hwnd);
            if (len == 0) return false;

            int cloaked = 0;
            NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out cloaked, Marshal.SizeOf(typeof(int)));
            if (cloaked != 0) return false;

            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0 && (exStyle & NativeMethods.WS_EX_APPWINDOW) == 0)
                return false;

            IntPtr owner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER);
            if (owner != IntPtr.Zero && (exStyle & NativeMethods.WS_EX_APPWINDOW) == 0)
                return false;

            var sbClass = new StringBuilder(128);
            NativeMethods.GetClassName(hwnd, sbClass, sbClass.Capacity);
            if (IgnoredClasses.Contains(sbClass.ToString())) return false;

            uint pid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == _selfPid) return false;

            if (NativeMethods.IsIconic(hwnd))
            {
                var wp = new NativeMethods.WINDOWPLACEMENT();
                wp.length = Marshal.SizeOf(typeof(NativeMethods.WINDOWPLACEMENT));
                if (!NativeMethods.GetWindowPlacement(hwnd, ref wp)) return false;
                return wp.rcNormalPosition.Width >= 120 && wp.rcNormalPosition.Height >= 90;
            }

            NativeMethods.RECT r;
            if (!NativeMethods.GetWindowRect(hwnd, out r)) return false;
            if (r.Width < 120 || r.Height < 90) return false;

            return true;
        }

        private string GetProcessNameSafe(IntPtr hwnd, out string exePath)
        {
            exePath = null;
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                using (var proc = Process.GetProcessById((int)pid))
                {
                    try { exePath = proc.MainModule != null ? proc.MainModule.FileName : null; }
                    catch { }
                    return proc.ProcessName;
                }
            }
            catch { return ""; }
        }

        private List<Tuple<IntPtr, string>> EnumerateEligibleWindows()
        {
            var found = new List<Tuple<IntPtr, string>>();
            NativeMethods.EnumWindows((hwnd, lParam) =>
            {
                if (IsEligibleWindow(hwnd))
                {
                    string exePath;
                    string procName = GetProcessNameSafe(hwnd, out exePath);
                    if (!string.IsNullOrEmpty(procName) && !IgnoredProcesses.Contains(procName))
                    {
                        found.Add(Tuple.Create(hwnd, procName));
                    }
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private void RefreshStage(bool forceRebuild)
        {
            var allFound = EnumerateEligibleWindows();
            var rawFg = NativeMethods.GetForegroundWindow();
            var fg = (rawFg != IntPtr.Zero && rawFg != _selfHwnd && IsEligibleWindow(rawFg)) ? rawFg : _lastForegroundHwnd;

            var activeSet = new HashSet<IntPtr>(allFound.Select(x => x.Item1));
            foreach (var stale in _cache.Keys.Where(k => !activeSet.Contains(k)).ToList())
            {
                _cache.Remove(stale);
            }

            var filtered = allFound.Where(x =>
            {
                if (_settings.WhitelistMode)
                    return _settings.WhitelistProcesses.Contains(x.Item2);
                return !_settings.HiddenProcesses.Contains(x.Item2);
            }).ToList();

            var bgList = filtered.Where(x => x.Item1 != fg).ToList();
            if (bgList.Count == 0 && filtered.Count > 0)
            {
                bgList = filtered;
            }

            var shelfHwnds = bgList
                .OrderByDescending(x => _settings.PinnedProcesses.Contains(x.Item2))
                .Select(x => x.Item1)
                .Take(_settings.MaxCards)
                .ToList();

            foreach (var hwnd in shelfHwnds)
            {
                CaptureAndCache(hwnd);
            }

            bool orderChanged = forceRebuild || !shelfHwnds.SequenceEqual(_lastOrder);
            if (orderChanged)
            {
                _lastOrder = shelfHwnds;
                RebuildUnifiedStage(shelfHwnds);
            }
            else
            {
                foreach (var entry in _entries)
                {
                    WindowItemInfo info;
                    if (_cache.TryGetValue(entry.Hwnd, out info) && info.Thumbnail != null)
                    {
                        if (!ReferenceEquals(entry.ThumbImg.Source, info.Thumbnail))
                        {
                            entry.ThumbImg.Source = info.Thumbnail;
                        }
                        if (!string.IsNullOrEmpty(info.Title))
                        {
                            entry.Title = info.Title;
                            entry.HitOverlay.ToolTip = info.Title;
                        }
                    }
                }
            }
        }

        private void CaptureAndCache(IntPtr hwnd)
        {
            WindowItemInfo info;
            if (!_cache.TryGetValue(hwnd, out info))
            {
                info = new WindowItemInfo { Hwnd = hwnd };
                _cache[hwnd] = info;
            }

            int len = NativeMethods.GetWindowTextLength(hwnd);
            var sb = new StringBuilder(len + 1);
            NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
            info.Title = sb.ToString();

            bool minimized = NativeMethods.IsIconic(hwnd);
            info.IsMinimized = minimized;

            if (info.AppIcon == null)
            {
                string exePath;
                info.ProcessName = GetProcessNameSafe(hwnd, out exePath);
                info.AppIcon = ExtractAppIcon(hwnd, exePath, info.ProcessName);
            }

            if (!minimized || info.Thumbnail == null)
            {
                if ((DateTime.UtcNow - info.LastCaptured).TotalMilliseconds >= 1100 || info.Thumbnail == null)
                {
                    if (!minimized)
                    {
                        NativeMethods.RECT r;
                        if (NativeMethods.GetWindowRect(hwnd, out r) && r.Width > 50 && r.Height > 50)
                        {
                            info.AspectRatio = (double)r.Width / r.Height;
                            var bmp = CaptureWindowThumbnail(hwnd, r.Width, r.Height);
                            if (bmp != null)
                            {
                                info.Thumbnail = bmp;
                                info.LastCaptured = DateTime.UtcNow;
                            }
                        }
                    }
                    else
                    {
                        var wp = new NativeMethods.WINDOWPLACEMENT();
                        wp.length = Marshal.SizeOf(typeof(NativeMethods.WINDOWPLACEMENT));
                        if (NativeMethods.GetWindowPlacement(hwnd, ref wp) && wp.rcNormalPosition.Width > 50 && wp.rcNormalPosition.Height > 50)
                        {
                            info.AspectRatio = (double)wp.rcNormalPosition.Width / wp.rcNormalPosition.Height;
                        }
                    }
                    if (info.Thumbnail == null)
                    {
                        info.AspectRatio = info.AspectRatio > 0 ? info.AspectRatio : 1.45;
                        info.Thumbnail = CreateFallbackThumbnail(info.AppIcon, info.Title);
                        info.LastCaptured = DateTime.UtcNow;
                    }
                }
            }
        }

        private BitmapSource CaptureWindowThumbnail(IntPtr hwnd, int winW, int winH)
        {
            try
            {
                using (var fullBmp = new Bitmap(winW, winH, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(fullBmp))
                    {
                        IntPtr hdc = g.GetHdc();
                        bool ok = NativeMethods.PrintWindow(hwnd, hdc, NativeMethods.PW_RENDERFULLCONTENT);
                        g.ReleaseHdc(hdc);
                        if (!ok) return null;
                    }

                    // 760px high-DPI supersampled thumbnail for razor-sharp UI & text clarity
                    const int maxDim = 760;
                    double scale = Math.Min((double)maxDim / winW, (double)maxDim / winH);
                    if (scale > 1.0) scale = 1.0;
                    int tw = Math.Max(64, (int)(winW * scale));
                    int th = Math.Max(64, (int)(winH * scale));

                    using (var thumb = new Bitmap(tw, th, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                    {
                        using (var g = Graphics.FromImage(thumb))
                        {
                            g.CompositingQuality = CompositingQuality.HighQuality;
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(fullBmp, 0, 0, tw, th);
                        }
                        return ToFrozenBitmapSource(thumb);
                    }
                }
            }
            catch { return null; }
        }

        private BitmapSource CreateFallbackThumbnail(BitmapSource icon, string title)
        {
            using (var bmp = new Bitmap(520, 340, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var grad = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new RectangleF(0, 0, 520, 340),
                    System.Drawing.Color.FromArgb(46, 52, 66),
                    System.Drawing.Color.FromArgb(28, 32, 42),
                    45f))
                {
                    g.FillRectangle(grad, 0, 0, 520, 340);
                }
                using (var font = new Font("Microsoft YaHei UI", 18f, System.Drawing.FontStyle.Regular))
                using (var brush = new SolidBrush(System.Drawing.Color.FromArgb(220, 255, 255, 255)))
                {
                    var rect = new RectangleF(32, 130, 456, 100);
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(string.IsNullOrEmpty(title) ? "Window" : title, font, brush, rect, sf);
                }
                return ToFrozenBitmapSource(bmp);
            }
        }

        private BitmapSource ExtractAppIcon(IntPtr hwnd, string exePath, string procName)
        {
            string key = !string.IsNullOrEmpty(exePath) ? exePath : procName;
            BitmapSource cached;
            if (!string.IsNullOrEmpty(key) && _iconCache.TryGetValue(key, out cached))
                return cached;

            BitmapSource result = null;
            try
            {
                IntPtr hIcon = IntPtr.Zero;
                NativeMethods.SendMessageTimeout(hwnd, NativeMethods.WM_GETICON, new IntPtr(NativeMethods.ICON_BIG), IntPtr.Zero, 2, 80, out hIcon);
                if (hIcon == IntPtr.Zero)
                    hIcon = NativeMethods.GetClassLongPtr(hwnd, NativeMethods.GCLP_HICON);

                if (hIcon != IntPtr.Zero)
                {
                    using (var ico = System.Drawing.Icon.FromHandle(hIcon))
                    using (var bmp = ico.ToBitmap())
                    {
                        result = ToFrozenBitmapSource(bmp);
                    }
                }
                else if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    var shinfo = new NativeMethods.SHFILEINFO();
                    NativeMethods.SHGetFileInfo(exePath, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo),
                        NativeMethods.SHGFI_ICON | NativeMethods.SHGFI_LARGEICON);
                    if (shinfo.hIcon != IntPtr.Zero)
                    {
                        using (var ico = System.Drawing.Icon.FromHandle(shinfo.hIcon))
                        using (var bmp = ico.ToBitmap())
                        {
                            result = ToFrozenBitmapSource(bmp);
                        }
                        NativeMethods.DestroyIcon(shinfo.hIcon);
                    }
                }
            }
            catch { }

            if (result != null && !string.IsNullOrEmpty(key))
            {
                _iconCache[key] = result;
            }
            return result;
        }

        private static BitmapSource ToFrozenBitmapSource(Bitmap bmp)
        {
            IntPtr hBitmap = bmp.GetHbitmap();
            try
            {
                var bs = Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bs.Freeze();
                return bs;
            }
            finally
            {
                NativeMethods.DeleteObject(hBitmap);
            }
        }

        /// <summary>
        /// Rebuilds ALL cards inside ONE unified Viewport3D so they share ONE camera & vanishing point
        /// (adjacent top/bottom edges stay parallel) and align left edges & icons identically.
        /// </summary>
        private void RebuildUnifiedStage(List<IntPtr> shelfHwnds)
        {
            _unifiedViewport.Children.Clear();
            _overlayCanvas.Children.Clear();
            _entries.Clear();

            if (shelfHwnds.Count == 0)
            {
                Width = 10;
                Height = 10;
                return;
            }

            double scale = _settings.CardScale;
            var cardSizes = new List<Tuple<IntPtr, WindowItemInfo, double, double>>();
            double maxCardW = 0;
            double totalStackH = 0;

            foreach (var hwnd in shelfHwnds)
            {
                WindowItemInfo info;
                if (!_cache.TryGetValue(hwnd, out info)) continue;

                double ratio = Math.Max(0.58, Math.Min(1.9, info.AspectRatio));
                double baseArea = 152.0 * 98.0 * scale * scale;
                double cardW = Math.Sqrt(baseArea * ratio);
                double cardH = cardW / ratio;
                cardW = Math.Max(86 * scale, Math.Min(178 * scale, cardW));
                cardH = Math.Max(82 * scale, Math.Min(138 * scale, cardH));

                maxCardW = Math.Max(maxCardW, cardW);
                totalStackH += cardH;
                cardSizes.Add(Tuple.Create(hwnd, info, cardW, cardH));
            }

            if (cardSizes.Count == 0) return;

            totalStackH += (cardSizes.Count - 1) * CardGapDip;

            // Generous canvas so hover scale (1.13x) never clips
            double shelfW = LeftEdgePadDip + maxCardW * 1.15 + 32 * scale;
            double shelfH = ShelfPaddingTop + totalStackH + ShelfPaddingBottom + 20;

            Width = shelfW;
            Height = shelfH;
            _rootGrid.Width = shelfW;
            _rootGrid.Height = shelfH;
            _unifiedViewport.Width = shelfW;
            _unifiedViewport.Height = shelfH;
            _overlayCanvas.Width = shelfW;
            _overlayCanvas.Height = shelfH;

            var area = SystemParameters.WorkArea;
            if (!_isSlidOut)
            {
                Left = area.Left + _visibleLeft;
            }
            Top = area.Top + Math.Max(16, (area.Height - shelfH) / 2.0);

            // Unified PerspectiveCamera centered horizontally & vertically on the shelf
            double fovRad = CamFov * Math.PI / 180.0;
            double viewWorldW = 2.0 * CamZ * Math.Tan(fovRad / 2.0);
            double viewWorldH = viewWorldW * (shelfH / shelfW);
            double dipToWorld = viewWorldW / shelfW;

            _unifiedViewport.Camera = new PerspectiveCamera
            {
                Position = new Point3D(0, 0, CamZ),
                LookDirection = new Vector3D(0, 0, -1),
                UpDirection = new Vector3D(0, 1, 0),
                FieldOfView = CamFov
            };

            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Colors.White));
            _unifiedViewport.Children.Add(new ModelVisual3D { Content = lights });

            // Every card's left edge starts at this EXACT X coordinate in both 2D DIPs and 3D world space!
            double leftXWorld = (LeftEdgePadDip - shelfW / 2.0) * dipToWorld;
            double curTopDip = ShelfPaddingTop + 10;

            foreach (var item in cardSizes)
            {
                var hwnd = item.Item1;
                var info = item.Item2;
                double cardW = item.Item3;
                double cardH = item.Item4;
                bool isPinned = !string.IsNullOrEmpty(info.ProcessName) && _settings.PinnedProcesses.Contains(info.ProcessName);

                double centerYDip = curTopDip + cardH / 2.0;
                double centerYWorld = (shelfH / 2.0 - centerYDip) * dipToWorld;
                double meshW = cardW * dipToWorld;
                double meshH = cardH * dipToWorld;

                var thumbImg = new System.Windows.Controls.Image
                {
                    Source = info.Thumbnail,
                    Stretch = Stretch.UniformToFill,
                    SnapsToDevicePixels = true
                };
                RenderOptions.SetBitmapScalingMode(thumbImg, BitmapScalingMode.HighQuality);

                var clippedContent = new Grid();
                clippedContent.Children.Add(thumbImg);
                clippedContent.Clip = new RectangleGeometry(new Rect(0, 0, cardW, cardH), 10, 10);

                var innerCard = new Border
                {
                    Width = cardW,
                    Height = cardH,
                    CornerRadius = new CornerRadius(10),
                    BorderBrush = new SolidColorBrush(isPinned
                        ? System.Windows.Media.Color.FromArgb(220, 110, 190, 255)
                        : System.Windows.Media.Color.FromArgb(150, 255, 255, 255)),
                    BorderThickness = new Thickness(isPinned ? 1.5 : 1.0),
                    Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(245, 30, 32, 40)),
                    ClipToBounds = true,
                    Child = clippedContent
                };

                // Build mesh anchored at (leftXWorld, centerYWorld) so ALL left edges align on a straight vertical line!
                double x0 = leftXWorld;
                double x1 = leftXWorld + meshW;
                double y0 = centerYWorld - meshH / 2.0;
                double y1 = centerYWorld + meshH / 2.0;

                var mesh = new MeshGeometry3D
                {
                    Positions = new Point3DCollection
                    {
                        new Point3D(x0, y0, 0),
                        new Point3D(x1, y0, 0),
                        new Point3D(x1, y1, 0),
                        new Point3D(x0, y1, 0)
                    },
                    TriangleIndices = new Int32Collection { 0, 1, 2, 0, 2, 3 },
                    TextureCoordinates = new PointCollection
                    {
                        new System.Windows.Point(0, 1),
                        new System.Windows.Point(1, 1),
                        new System.Windows.Point(1, 0),
                        new System.Windows.Point(0, 0)
                    }
                };

                // Rotate & scale around each card's LEFT edge (leftXWorld, centerYWorld, 0)
                var rotation = new AxisAngleRotation3D(new Vector3D(0, 1, 0), _settings.TiltAngle);
                var scale3D = new ScaleTransform3D(1.0, 1.0, 1.0, leftXWorld, centerYWorld, 0);
                var transformGroup = new Transform3DGroup();
                transformGroup.Children.Add(new RotateTransform3D(rotation, leftXWorld, centerYWorld, 0));
                transformGroup.Children.Add(scale3D);

                var mat = new DiffuseMaterial(System.Windows.Media.Brushes.White);
                Viewport2DVisual3D.SetIsVisualHostMaterial(mat, true);

                var visual3D = new Viewport2DVisual3D
                {
                    Geometry = mesh,
                    Material = mat,
                    Visual = innerCard,
                    Transform = transformGroup
                };

                _unifiedViewport.Children.Add(visual3D);

                // Transparent interactive hit-target aligned over the card in 2D space
                var hitOverlay = new Grid
                {
                    Width = cardW + 24,
                    Height = cardH + 10,
                    Background = System.Windows.Media.Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = (isPinned ? "[已置顶] " : "") + info.Title
                };
                Canvas.SetLeft(hitOverlay, LeftEdgePadDip - 8);
                Canvas.SetTop(hitOverlay, curTopDip - 4);
                _overlayCanvas.Children.Add(hitOverlay);

                // Vertically aligned App Icon Badge at bottom-left corner (same X for every card regardless of window size!)
                Border iconBadge = null;
                if (info.AppIcon != null)
                {
                    double iconSize = Math.Round(34 * scale);
                    iconBadge = new Border
                    {
                        Width = iconSize,
                        Height = iconSize,
                        CornerRadius = new CornerRadius(Math.Round(8 * scale)),
                        Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(240, 252, 252, 255)),
                        BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(150, 255, 255, 255)),
                        BorderThickness = new Thickness(0.8),
                        Padding = new Thickness(3),
                        IsHitTestVisible = false,
                        Effect = new DropShadowEffect
                        {
                            Color = Colors.Black,
                            BlurRadius = 10,
                            ShadowDepth = 2,
                            Direction = 270,
                            Opacity = 0.48
                        }
                    };
                    var iconImg = new System.Windows.Controls.Image
                    {
                        Source = info.AppIcon,
                        Stretch = Stretch.Uniform
                    };
                    RenderOptions.SetBitmapScalingMode(iconImg, BitmapScalingMode.HighQuality);
                    iconBadge.Child = iconImg;

                    // Exact same X position (LeftEdgePadDip - 4) for ALL cards!
                    Canvas.SetLeft(iconBadge, LeftEdgePadDip - 4);
                    Canvas.SetTop(iconBadge, curTopDip + cardH - iconSize + 5);
                    _overlayCanvas.Children.Add(iconBadge);
                }

                var entry = new UnifiedCardEntry
                {
                    Hwnd = hwnd,
                    ProcessName = info.ProcessName ?? "",
                    Title = info.Title,
                    CardW = cardW,
                    CardH = cardH,
                    CardTopDip = curTopDip,
                    MeshLeft = leftXWorld,
                    MeshCenterY = centerYWorld,
                    MeshW = meshW,
                    MeshH = meshH,
                    Rotation = rotation,
                    Scale3D = scale3D,
                    InnerCard = innerCard,
                    ThumbImg = thumbImg,
                    IconBadge = iconBadge,
                    HitOverlay = hitOverlay
                };

                hitOverlay.MouseEnter += (s, e) => AnimateEntryHover(entry, true);
                hitOverlay.MouseLeave += (s, e) => AnimateEntryHover(entry, false);
                hitOverlay.PreviewMouseRightButtonDown += (s, e) => { _rightClickedProcess = entry.ProcessName; };
                hitOverlay.MouseLeftButtonUp += (s, e) => OnCardClicked(entry);

                _entries.Add(entry);
                curTopDip += cardH + CardGapDip;
            }
        }

        private void AnimateEntryHover(UnifiedCardEntry entry, bool hover)
        {
            entry.IsHovered = hover;
            double restAngle = _settings.TiltAngle;
            double hoverAngle = Math.Max(4.0, restAngle * 0.25);
            double targetAngle = hover ? hoverAngle : restAngle;
            double targetScale = hover ? 1.11 : 1.0;

            var dur = TimeSpan.FromMilliseconds(180);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            entry.Rotation.BeginAnimation(AxisAngleRotation3D.AngleProperty,
                new DoubleAnimation(targetAngle, dur) { EasingFunction = ease });
            entry.Scale3D.BeginAnimation(ScaleTransform3D.ScaleXProperty,
                new DoubleAnimation(targetScale, dur) { EasingFunction = ease });
            entry.Scale3D.BeginAnimation(ScaleTransform3D.ScaleYProperty,
                new DoubleAnimation(targetScale, dur) { EasingFunction = ease });

            if (entry.IconBadge != null)
            {
                var badgeScale = entry.IconBadge.RenderTransform as ScaleTransform;
                if (badgeScale == null)
                {
                    badgeScale = new ScaleTransform(1, 1);
                    entry.IconBadge.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
                    entry.IconBadge.RenderTransform = badgeScale;
                }
                double bTarget = hover ? 1.08 : 1.0;
                badgeScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(bTarget, dur) { EasingFunction = ease });
                badgeScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(bTarget, dur) { EasingFunction = ease });
            }
        }

        private static bool IsWindowFullscreenOrLarge(IntPtr hwnd)
        {
            if (NativeMethods.IsZoomed(hwnd)) return true;
            NativeMethods.RECT r;
            if (!NativeMethods.GetWindowRect(hwnd, out r)) return false;
            var area = SystemParameters.WorkArea;
            return r.Width >= area.Width * 0.85 && r.Height >= area.Height * 0.85;
        }

        private Rect ComputeOverlayTargetDipRect(IntPtr hwnd)
        {
            var area = SystemParameters.WorkArea;
            Rect curDip = GetTargetNormalOrCurrentDipRect(hwnd);

            double maxW = area.Width * 0.68;
            double maxH = area.Height * 0.78;
            double minW = Math.Min(560, maxW);
            double minH = Math.Min(420, maxH);

            double targetW = curDip.Width;
            double targetH = curDip.Height;

            if (targetW > maxW || targetW < 200) targetW = maxW;
            if (targetH > maxH || targetH < 200) targetH = maxH;
            if (targetW < minW && curDip.Width > maxW) targetW = minW;
            if (targetH < minH && curDip.Height > maxH) targetH = minH;

            double leftMargin = area.Left + 190;
            double availW = area.Width - 190;
            double targetX = leftMargin + Math.Max(0, (availW - targetW) / 2.0);
            if (targetX + targetW > area.Right - 16)
                targetX = area.Left + Math.Max(0, (area.Width - targetW) / 2.0);
            double targetY = area.Top + Math.Max(16, (area.Height - targetH) / 2.0);

            return new Rect(targetX, targetY, targetW, targetH);
        }

        private Rect GetTargetNormalOrCurrentDipRect(IntPtr hwnd)
        {
            var area = SystemParameters.WorkArea;
            if (NativeMethods.IsIconic(hwnd))
            {
                var wp = new NativeMethods.WINDOWPLACEMENT();
                wp.length = Marshal.SizeOf(typeof(NativeMethods.WINDOWPLACEMENT));
                if (NativeMethods.GetWindowPlacement(hwnd, ref wp))
                {
                    // showCmd == SW_SHOWMAXIMIZED or WPF_RESTORETOMAXIMIZED (flags & 2)
                    if ((wp.flags & 2) != 0 || wp.showCmd == NativeMethods.SW_SHOWMAXIMIZED)
                    {
                        return area;
                    }
                    var norm = DeviceRectToDipRect(wp.rcNormalPosition);
                    if (norm.Width > 100 && norm.Height > 80) return norm;
                }
                return area;
            }
            if (NativeMethods.IsZoomed(hwnd)) return area;

            NativeMethods.RECT r;
            if (NativeMethods.GetWindowRect(hwnd, out r))
            {
                return DeviceRectToDipRect(r);
            }
            return area;
        }

        private void ApplyWindowDipRect(IntPtr hwnd, Rect dipRect)
        {
            var m = GetTransformToDevice();
            var tl = m.Transform(new System.Windows.Point(dipRect.Left, dipRect.Top));
            var br = m.Transform(new System.Windows.Point(dipRect.Right, dipRect.Bottom));
            int px = (int)Math.Round(tl.X);
            int py = (int)Math.Round(tl.Y);
            int pw = Math.Max(200, (int)Math.Round(br.X - tl.X));
            int ph = Math.Max(160, (int)Math.Round(br.Y - tl.Y));
            NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, px, py, pw, ph,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        }

        private void OnCardClicked(UnifiedCardEntry clickedEntry)
        {
            IntPtr targetHwnd = clickedEntry.Hwnd;
            _lastActiveShelfInteraction = DateTime.UtcNow;
            var currentFg = NativeMethods.GetForegroundWindow();
            bool hasPrevFg = currentFg != IntPtr.Zero && currentFg != _selfHwnd && currentFg != targetHwnd && IsEligibleWindow(currentFg);

            // Compute exact screen rect of the clicked card on the shelf in DIPs
            Rect shelfSlotRect = new Rect(
                Left + LeftEdgePadDip,
                Top + clickedEntry.CardTopDip,
                clickedEntry.CardW,
                clickedEntry.CardH);

            bool prevWasFullscreenOrLarge = false;
            BitmapSource thumbA = null;
            Rect rectA = Rect.Empty;

            if (hasPrevFg)
            {
                WindowItemInfo fgInfo;
                if (_cache.TryGetValue(currentFg, out fgInfo))
                {
                    fgInfo.LastCaptured = DateTime.MinValue;
                }
                CaptureAndCache(currentFg);
                if (_cache.TryGetValue(currentFg, out fgInfo))
                {
                    thumbA = fgInfo.Thumbnail;
                }
                NativeMethods.RECT rA;
                if (NativeMethods.GetWindowRect(currentFg, out rA))
                {
                    rectA = DeviceRectToDipRect(rA);
                }
                prevWasFullscreenOrLarge = IsWindowFullscreenOrLarge(currentFg);
            }

            BitmapSource thumbB = null;
            WindowItemInfo targetInfo;
            if (_cache.TryGetValue(targetHwnd, out targetInfo))
            {
                thumbB = targetInfo.Thumbnail;
            }

            bool useOverlaySizing = _settings.OverlayPopupMode && prevWasFullscreenOrLarge;
            Rect rectBDest = useOverlaySizing
                ? ComputeOverlayTargetDipRect(targetHwnd)
                : GetTargetNormalOrCurrentDipRect(targetHwnd);

            // Close any previous in-flight transition cleanly
            if (_activeTransition != null)
            {
                try { _activeTransition.Close(); } catch { }
                _activeTransition = null;
            }

            // Compute where A should fly to on the shelf (same slot or first non-pinned slot)
            Rect rectADestOnShelf = shelfSlotRect;
            if (hasPrevFg && !rectA.IsEmpty)
            {
                double ratioA = Math.Max(0.58, Math.Min(1.9, rectA.Width / Math.Max(1.0, rectA.Height)));
                double areaA = 152.0 * 98.0 * _settings.CardScale * _settings.CardScale;
                double wA = Math.Max(86 * _settings.CardScale, Math.Min(178 * _settings.CardScale, Math.Sqrt(areaA * ratioA)));
                double hA = Math.Max(82 * _settings.CardScale, Math.Min(138 * _settings.CardScale, wA / ratioA));
                rectADestOnShelf = new Rect(Left + LeftEdgePadDip, shelfSlotRect.Top, wA, hA);
            }

            var workBounds = SystemParameters.WorkArea;
            clickedEntry.InnerCard.Opacity = 0;
            if (clickedEntry.IconBadge != null) clickedEntry.IconBadge.Opacity = 0;

            _activeTransition = new TransitionOverlayWindow(
                workBounds,
                thumbA, rectA, rectADestOnShelf, _settings.TiltAngle,
                thumbB, shelfSlotRect, _settings.TiltAngle, rectBDest,
                () =>
                {
                    // Reveal real window B right as Ghost B arrives at its destination
                    if (useOverlaySizing)
                    {
                        if (NativeMethods.IsIconic(targetHwnd) || NativeMethods.IsZoomed(targetHwnd))
                        {
                            NativeMethods.ShowWindow(targetHwnd, NativeMethods.SW_SHOWNORMAL);
                        }
                        ApplyWindowDipRect(targetHwnd, rectBDest);
                    }
                    else
                    {
                        if (NativeMethods.IsIconic(targetHwnd))
                        {
                            NativeMethods.ShowWindow(targetHwnd, NativeMethods.SW_RESTORE);
                        }
                    }

                    NativeMethods.BringWindowToTop(targetHwnd);
                    NativeMethods.SetForegroundWindow(targetHwnd);

                    if (hasPrevFg && !_settings.OverlayPopupMode && _settings.FocusMode)
                    {
                        NativeMethods.ShowWindow(currentFg, NativeMethods.SW_MINIMIZE);
                    }

                    var postRefresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
                    postRefresh.Tick += (ps, pe) =>
                    {
                        postRefresh.Stop();
                        RefreshStage(true);
                    };
                    postRefresh.Start();
                },
                () => { _activeTransition = null; });

            _activeTransition.Show();

            // If FocusMode minimizes A, minimize right after overlay draws first frame (~35ms)
            if (hasPrevFg && !_settings.OverlayPopupMode && _settings.FocusMode)
            {
                var minTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
                minTimer.Tick += (ms, me) =>
                {
                    minTimer.Stop();
                    NativeMethods.ShowWindow(currentFg, NativeMethods.SW_MINIMIZE);
                };
                minTimer.Start();
            }
        }

        private void OpenAppSelectorWindow()
        {
            if (_selectorWindow != null && _selectorWindow.IsVisible)
            {
                _selectorWindow.Activate();
                return;
            }

            var map = new Dictionary<string, AppCandidate>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in EnumerateEligibleWindows())
            {
                string proc = item.Item2;
                if (!map.ContainsKey(proc))
                {
                    CaptureAndCache(item.Item1);
                    WindowItemInfo info;
                    _cache.TryGetValue(item.Item1, out info);
                    map[proc] = new AppCandidate
                    {
                        ProcessName = proc,
                        SampleTitle = info != null ? info.Title : "",
                        Icon = info != null ? info.AppIcon : null,
                        IsRunning = true
                    };
                }
            }

            foreach (var proc in _settings.PinnedProcesses.Concat(_settings.HiddenProcesses).Concat(_settings.WhitelistProcesses))
            {
                if (!map.ContainsKey(proc))
                {
                    BitmapSource icon;
                    _iconCache.TryGetValue(proc, out icon);
                    map[proc] = new AppCandidate
                    {
                        ProcessName = proc,
                        SampleTitle = "",
                        Icon = icon,
                        IsRunning = false
                    };
                }
            }

            var list = map.Values
                .OrderByDescending(x => x.IsRunning)
                .ThenByDescending(x => _settings.PinnedProcesses.Contains(x.ProcessName))
                .ThenBy(x => x.ProcessName)
                .ToList();

            _selectorWindow = new AppSelectorWindow(_settings, list, () =>
            {
                _lastActiveShelfInteraction = DateTime.UtcNow;
                RefreshStage(true);
            });
            _selectorWindow.Closed += (s, e) => { _selectorWindow = null; };
            _selectorWindow.Show();
            _selectorWindow.Activate();
        }

        private ContextMenu BuildContextMenu(string cardProcess)
        {
            var menu = new ContextMenu();

            if (!string.IsNullOrEmpty(cardProcess))
            {
                bool isPinned = _settings.PinnedProcesses.Contains(cardProcess);
                var pinItem = new MenuItem { Header = (isPinned ? "取消置顶：" : "置顶到顶部：") + cardProcess };
                pinItem.Click += (s, e) =>
                {
                    if (isPinned) _settings.PinnedProcesses.Remove(cardProcess);
                    else _settings.PinnedProcesses.Add(cardProcess);
                    _settings.Save();
                    RefreshStage(true);
                };

                var hideAppItem = new MenuItem { Header = "从左侧移除/隐藏：" + cardProcess };
                hideAppItem.Click += (s, e) =>
                {
                    if (_settings.WhitelistMode) _settings.WhitelistProcesses.Remove(cardProcess);
                    else _settings.HiddenProcesses.Add(cardProcess);
                    _settings.PinnedProcesses.Remove(cardProcess);
                    _settings.Save();
                    RefreshStage(true);
                };

                menu.Items.Add(pinItem);
                menu.Items.Add(hideAppItem);
                menu.Items.Add(new Separator());
            }

            var selectAppsItem = new MenuItem { Header = "选择左侧显示的应用与停留时长..." };
            selectAppsItem.Click += (s, e) => OpenAppSelectorWindow();
            menu.Items.Add(selectAppsItem);

            var dwellMenu = new MenuItem { Header = "浮窗停留时长（当前：" + (_settings.DwellSeconds <= 0.05 ? "立刻收起" : _settings.DwellSeconds.ToString("0.#", CultureInfo.InvariantCulture) + "秒") + "）" };
            foreach (double sec in new[] { 0.0, 2.0, 3.0, 5.0, 10.0, 15.0 })
            {
                double val = sec;
                var dItem = new MenuItem
                {
                    Header = val <= 0.05 ? "鼠标离开立刻收起 (0 秒)" : val.ToString("0", CultureInfo.InvariantCulture) + " 秒",
                    IsCheckable = true,
                    IsChecked = Math.Abs(_settings.DwellSeconds - val) < 0.1
                };
                dItem.Click += (s, e) =>
                {
                    _settings.DwellSeconds = val;
                    _settings.AutoHideWhenCovered = true;
                    _settings.Save();
                };
                dwellMenu.Items.Add(dItem);
            }
            dwellMenu.Items.Add(new Separator());
            var alwaysShowItem = new MenuItem
            {
                Header = "一直保持显示（不自动隐藏）",
                IsCheckable = true,
                IsChecked = !_settings.AutoHideWhenCovered
            };
            alwaysShowItem.Click += (s, e) =>
            {
                _settings.AutoHideWhenCovered = !alwaysShowItem.IsChecked;
                _settings.Save();
            };
            dwellMenu.Items.Add(alwaysShowItem);

            var customDwellItem = new MenuItem { Header = "自定义精确时长 (0~30秒)..." };
            customDwellItem.Click += (s, e) => OpenAppSelectorWindow();
            dwellMenu.Items.Add(customDwellItem);
            menu.Items.Add(dwellMenu);

            menu.Items.Add(new Separator());

            var overlayItem = new MenuItem { Header = "叠加小窗模式（保留原全屏应用在下方）", IsCheckable = true, IsChecked = _settings.OverlayPopupMode };
            overlayItem.Click += (s, e) =>
            {
                _settings.OverlayPopupMode = overlayItem.IsChecked;
                if (_settings.OverlayPopupMode) _settings.FocusMode = false;
                _settings.Save();
            };
            menu.Items.Add(overlayItem);

            var focusItem = new MenuItem { Header = "台前专注模式（切换时自动最小化其他窗口）", IsCheckable = true, IsChecked = !_settings.OverlayPopupMode && _settings.FocusMode };
            focusItem.Click += (s, e) =>
            {
                _settings.FocusMode = focusItem.IsChecked;
                if (_settings.FocusMode) _settings.OverlayPopupMode = false;
                _settings.Save();
            };
            menu.Items.Add(focusItem);

            var angleMenu = new MenuItem { Header = "3D 倾斜与尺寸" };
            var angle20 = new MenuItem { Header = "倾斜角度：标准 (20°)", IsCheckable = true, IsChecked = Math.Abs(_settings.TiltAngle - 20) < 2 };
            var angle12 = new MenuItem { Header = "倾斜角度：轻微 (12°)", IsCheckable = true, IsChecked = Math.Abs(_settings.TiltAngle - 12) < 2 };
            angle20.Click += (s, e) => { _settings.TiltAngle = 20; _settings.Save(); RefreshStage(true); };
            angle12.Click += (s, e) => { _settings.TiltAngle = 12; _settings.Save(); RefreshStage(true); };
            angleMenu.Items.Add(angle20);
            angleMenu.Items.Add(angle12);
            angleMenu.Items.Add(new Separator());
            foreach (var sz in new[] { Tuple.Create("卡片尺寸：小", 0.85), Tuple.Create("卡片尺寸：标准", 1.0), Tuple.Create("卡片尺寸：大", 1.18) })
            {
                var cur = sz;
                var szItem = new MenuItem { Header = cur.Item1, IsCheckable = true, IsChecked = Math.Abs(_settings.CardScale - cur.Item2) < 0.05 };
                szItem.Click += (s, e) => { _settings.CardScale = cur.Item2; _settings.Save(); RefreshStage(true); };
                angleMenu.Items.Add(szItem);
            }
            menu.Items.Add(angleMenu);

            var refreshItem = new MenuItem { Header = "立即刷新窗口列表" };
            refreshItem.Click += (s, e) => RefreshStage(true);
            menu.Items.Add(refreshItem);

            menu.Items.Add(new Separator());

            var startupItem = new MenuItem { Header = "开机自启动", IsCheckable = true, IsChecked = IsStartupEnabled() };
            startupItem.Click += (s, e) => SetStartup(startupItem.IsChecked);
            menu.Items.Add(startupItem);

            var exitItem = new MenuItem { Header = "退出台前调度" };
            exitItem.Click += (s, e) => Close();
            menu.Items.Add(exitItem);

            return menu;
        }

        private void SetupTrayIcon()
        {
            var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                using (var pen = new System.Drawing.Pen(System.Drawing.Color.White, 2.2f))
                using (var brush = new SolidBrush(System.Drawing.Color.FromArgb(220, 255, 255, 255)))
                {
                    g.FillRectangle(brush, 5, 7, 5, 5);
                    g.FillRectangle(brush, 5, 14, 5, 5);
                    g.FillRectangle(brush, 5, 21, 5, 5);
                    g.DrawRectangle(pen, 13, 8, 14, 17);
                }
            }

            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = System.Drawing.Icon.FromHandle(bmp.GetHicon()),
                Text = "StageFlow (桌面 3D 窗口栏)",
                Visible = true
            };

            var tm = new WinForms.ContextMenuStrip();
            tm.Items.Add("选择左侧应用与停留时长...", null, (s, e) => Dispatcher.Invoke(new Action(OpenAppSelectorWindow)));
            tm.Items.Add("立即刷新窗口", null, (s, e) => Dispatcher.Invoke(new Action(() => RefreshStage(true))));
            tm.Items.Add("恢复所有已隐藏应用", null, (s, e) => Dispatcher.Invoke(new Action(() =>
            {
                _settings.HiddenProcesses.Clear();
                _settings.WhitelistMode = false;
                _settings.Save();
                RefreshStage(true);
            })));
            tm.Items.Add(new WinForms.ToolStripSeparator());
            tm.Items.Add("退出", null, (s, e) => Dispatcher.Invoke(new Action(Close)));
            _trayIcon.ContextMenuStrip = tm;
            _trayIcon.DoubleClick += (s, e) => Dispatcher.Invoke(new Action(OpenAppSelectorWindow));
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    return key != null && key.GetValue("StageFlow") != null;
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
                        key.SetValue("StageFlow", "\"" + exe + "\"");
                    }
                    else
                    {
                        key.DeleteValue("StageFlow", false);
                    }
                }
            }
            catch { }
        }

        private void OnClosed(object sender, EventArgs e)
        {
            if (_refreshTimer != null) _refreshTimer.Stop();
            if (_edgeTimer != null) _edgeTimer.Stop();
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
            using (var mutex = new System.Threading.Mutex(true, "Local\\StageFlow_SingleInstance", out createdNew))
            {
                if (!createdNew) return;
                var app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                var win = new StageManagerWindow();
                app.MainWindow = win;
                app.Run(win);
            }
        }
    }
}
