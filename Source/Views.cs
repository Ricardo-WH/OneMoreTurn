using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace OneMoreTurn
{
    internal abstract class Overlay : Window
    {
        protected static readonly Brush White = ColorBrush("#F5F7FF");
        protected static readonly Brush Muted = ColorBrush("#AFB9CE");
        protected static readonly Brush Coral = ColorBrush("#FF6E78");
        protected static readonly Brush Accent = ColorBrush("#B4BCFF");
        protected static readonly Brush Ink = ColorBrush("#131932");
        protected static Brush ColorBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        protected static TextBlock Text(string value, double size, Brush brush, FontWeight weight, string face = "Microsoft YaHei UI, Microsoft YaHei, Segoe UI")
        {
            return new TextBlock
            {
                Text = value, FontSize = size, Foreground = brush, FontWeight = weight,
                FontFamily = new FontFamily(face), VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center
            };
        }

        protected Overlay(int width, int height, bool passthrough)
        {
            Title = "One More Turn";
            Width = width;
            Height = height;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 0;
            Top = 0;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = !passthrough;
            Focusable = !passthrough;
            IsHitTestVisible = !passthrough;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            SourceInitialized += delegate { Desktop.Prepare(this, passthrough); };
        }
    }

    internal sealed class ClockWindow : Overlay
    {
        private readonly TextBlock digits = Text("", Layout.ClockFont, White, FontWeights.Bold, "Consolas");
        private readonly Ellipse dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 10, 0) };
        public ClockWindow() : base(Layout.ClockWidth, Layout.ClockHeight, true)
        {
            var content = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(dot);
            content.Children.Add(digits);
            Content = new Border
            {
                Child = content, CornerRadius = new CornerRadius(10), Background = ColorBrush("#E4090B13"),
                BorderBrush = ColorBrush("#70FFFFFF"), BorderThickness = new Thickness(1)
            };
        }

        public void Display(DateTime local, bool preview)
        {
            bool overdue = Night.Overdue(local);
            digits.Text = local.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            digits.Foreground = overdue ? Coral : White;
            dot.Fill = overdue ? Coral : Accent;
            Title = preview ? "One More Turn · 模拟时钟" : "One More Turn · 时钟";
        }
    }

    internal sealed class ReminderWindow : Overlay
    {
        public readonly Border Pad;
        private readonly TextBlock time = Text("", 66, White, FontWeights.SemiBold, "Segoe UI");
        private readonly TextBlock message = Text("", 17, White, FontWeights.Medium);
        private readonly TextBlock hint = Text("", 13, Muted, FontWeights.Normal);
        private readonly TextBlock action = Text("", 17, Ink, FontWeights.SemiBold);
        private readonly TextBlock badge;
        private readonly Border progress;
        private readonly bool demo;
        private readonly Brush rest = ColorBrush("#B4BCFF"), hover = ColorBrush("#C9D0FF");
        public bool WasPressed { get; private set; }

        public ReminderWindow(bool preview) : base(450, 314, false)
        {
            demo = preview;
            Title = preview ? "One More Turn · 体验" : "One More Turn · 游戏提醒";
            var grid = new Grid { Margin = new Thickness(28, 21, 28, 18) };
            foreach (int height in new[] { 28, 89, 32, 21, 56, 8, 36 })
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
            var head = new Grid();
            var moon = new Path
            {
                Data = Geometry.Parse("M 14,1 A 11.5,11.5 0 1 0 24,16 A 10,10 0 0 1 14,1 Z M 20,1 L 21.2,4.2 L 24.5,5.5 L 21.2,6.8 L 20,10 L 18.8,6.8 L 15.5,5.5 L 18.8,4.2 Z"),
                Fill = Accent, Width = 23, Height = 23, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
            };
            head.Children.Add(moon);
            var brand = Text("One More Turn", 15, White, FontWeights.SemiBold, "Segoe UI");
            brand.HorizontalAlignment = HorizontalAlignment.Left;
            brand.Margin = new Thickness(32, 0, 0, 0);
            head.Children.Add(brand);
            badge = Text("", 12, demo ? Accent : ColorBrush("#FF9CA5"), FontWeights.Medium);
            head.Children.Add(new Border
            {
                Child = badge, CornerRadius = new CornerRadius(12), Padding = new Thickness(11, 3, 11, 3),
                Background = ColorBrush(demo ? "#262F51" : "#392430"),
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right
            });
            Add(grid, head, 0);
            Add(grid, time, 1);
            Add(grid, message, 2);

            var bar = new Grid();
            progress = new Border { Background = ColorBrush("#7ADEC5"), Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
            bar.Children.Add(progress);
            bar.Children.Add(action);
            Pad = new Border
            {
                Background = rest, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand, Child = bar
            };
            Pad.SizeChanged += delegate
            {
                Pad.Clip = new RectangleGeometry(new Rect(0, 0, Pad.ActualWidth, Pad.ActualHeight), 12, 12);
            };
            Pad.MouseEnter += delegate { Pad.Background = hover; };
            Pad.MouseLeave += delegate { Pad.Background = rest; };
            Add(grid, Pad, 4);
            Add(grid, hint, 6);
            Content = new Border
            {
                Child = grid, CornerRadius = new CornerRadius(21), BorderThickness = new Thickness(1),
                BorderBrush = ColorBrush("#505A78"),
                Background = new LinearGradientBrush(Color.FromRgb(31, 38, 60), Color.FromRgb(16, 20, 33), 80)
            };
        }

        private static void Add(Grid g, UIElement child, int row)
        {
            Grid.SetRow(child, row);
            g.Children.Add(child);
        }
        public bool PointerInside()
        {
            return Pad.InputHitTest(Mouse.GetPosition(Pad)) != null;
        }

        public void DrawStatus(DateTime now, Night state, long ticks)
        {
            int minutes = (int)now.TimeOfDay.TotalMinutes;
            int seconds = state.Seconds;
            long left = state.Remaining(ticks);
            WasPressed = state.Pressed;
            badge.Text = demo ? "体验模式  ·  Esc 退出" : "夜间提醒";
            time.Text = now.ToString("HH:mm", CultureInfo.InvariantCulture);
            message.Text = minutes == 0 ? "零点了，记得存档。" : "已过零点 " + minutes + " 分钟，该存档了。";
            if (seconds == 0) action.Text = "确定";
            else if (!state.Pressed) action.Text = "长按 " + seconds + " 秒确认";
            else action.Text = "还需按住 " + (left / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " 秒";
            progress.Width = seconds == 0 ? 0 : Pad.ActualWidth * (1 - left / (seconds * 1000.0));
            if (demo)
                hint.Text = seconds == 0 ? "点击后体验长按 5 秒" :
                            seconds == 5 ? "松开会重置进度，完成后体验长按 10 秒" : "完成本次长按后，体验将自动结束";
            else
            {
                DateTime next = state.CurrentSlot.AddMinutes(Night.Step);
                string text = next.Hour == Night.End ? "06:00 自动退出" :
                    "下次提醒 " + next.ToString("HH:mm", CultureInfo.InvariantCulture);
                hint.Text = seconds == 0 ? text : "松开会重置进度    ·    " + text;
            }
        }
    }
}
