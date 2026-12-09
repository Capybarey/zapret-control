using System;
using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ZapretControlCenter
{
    public enum DialogKind
    {
        Info,
        Warning,
        Error,
        Question,
        Success
    }

    public static class DarkDialog
    {
        public static bool Show(
            Window owner,
            string title,
            string message,
            DialogKind kind,
            string confirmText = "Понятно",
            string cancelText = null,
            bool danger = false)
        {
            return ShowCustom(owner, title, message, null, confirmText, cancelText, kind, danger);
        }

        public static bool ShowCustom(
            Window owner,
            string title,
            string message,
            FrameworkElement content,
            string confirmText,
            string cancelText,
            DialogKind kind,
            bool danger = false,
            double width = 540)
        {
            var window = new Window
            {
                Title = title,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                SizeToContent = SizeToContent.Height,
                Width = width,
                MaxHeight = Math.Max(400, SystemParameters.WorkArea.Height - 80),
                WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
                Owner = owner,
                FontFamily = Ui.Font("UiFont"),
                Foreground = Ui.Brush("TextBrush"),
                UseLayoutRounding = true,
                SnapsToDevicePixels = true
            };

            var outer = new Border
            {
                Margin = new Thickness(18),
                Background = Ui.Brush("CardBgBrush"),
                BorderBrush = Ui.Brush("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(24),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 30,
                    ShadowDepth = 0,
                    Opacity = 0.55
                }
            };

            var root = new StackPanel();

            var header = new Grid { Margin = new Thickness(0, 0, 0, 14), Background = Brushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var headerLeft = new StackPanel { Orientation = Orientation.Horizontal };
            var iconTile = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(10),
                Background = KindBackground(kind),
                VerticalAlignment = VerticalAlignment.Center
            };
            iconTile.Child = new TextBlock
            {
                Text = KindGlyph(kind),
                Foreground = KindForeground(kind),
                FontFamily = Ui.Font("UiFont"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            headerLeft.Children.Add(iconTile);
            headerLeft.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = Ui.Font("DisplayFont"),
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Brush("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(11, 0, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 380
            });
            header.Children.Add(headerLeft);

            var close = new Button
            {
                Style = Ui.Style("IconButton"),
                Content = "\uE711",
                FontFamily = Ui.Font("IconFont"),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            close.Click += delegate
            {
                window.DialogResult = false;
                window.Close();
            };
            Grid.SetColumn(close, 1);
            header.Children.Add(close);
            header.MouseLeftButtonDown += delegate
            {
                try { window.DragMove(); }
                catch { }
            };
            root.Children.Add(header);

            if (!String.IsNullOrWhiteSpace(message))
            {
                root.Children.Add(new TextBlock
                {
                    Text = message,
                    FontSize = 12.5,
                    Foreground = Ui.Brush("MutedBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 19,
                    Margin = new Thickness(0, 0, 0, 14)
                });
            }

            if (content != null)
            {
                content.Margin = new Thickness(0, 0, 0, 4);
                root.Children.Add(content);
            }

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };

            bool confirmed = false;
            if (cancelText != null)
            {
                var cancel = new Button
                {
                    Content = cancelText,
                    Style = Ui.Style("SecondaryButton"),
                    MinWidth = 104,
                    Height = 36,
                    Margin = new Thickness(0, 0, 9, 0),
                    IsCancel = true
                };
                cancel.Click += delegate
                {
                    window.DialogResult = false;
                    window.Close();
                };
                buttons.Children.Add(cancel);
            }

            if (confirmText != null)
            {
                var confirm = new Button
                {
                    Content = confirmText,
                    Style = Ui.Style(danger ? "DangerButton" : "PrimaryButton"),
                    MinWidth = 118,
                    Height = 36,
                    IsDefault = true
                };
                confirm.Click += delegate
                {
                    confirmed = true;
                    window.DialogResult = true;
                    window.Close();
                };
                buttons.Children.Add(confirm);
            }

            root.Children.Add(buttons);
            outer.Child = root;
            window.Content = outer;
            window.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    window.DialogResult = false;
                    window.Close();
                }
            };

            bool? result = window.ShowDialog();
            return confirmed && (result ?? false);
        }

        private static Brush KindBackground(DialogKind kind)
        {
            switch (kind)
            {
                case DialogKind.Warning: return Ui.Brush("WarningSoftBrush");
                case DialogKind.Error: return Ui.Brush("DangerSoftBrush");
                case DialogKind.Success: return Ui.Brush("SuccessSoftBrush");
                default: return Ui.Brush("AccentSoftBrush");
            }
        }

        private static Brush KindForeground(DialogKind kind)
        {
            switch (kind)
            {
                case DialogKind.Warning: return Ui.Brush("WarningBrush");
                case DialogKind.Error: return Ui.Brush("DangerBrush");
                case DialogKind.Success: return Ui.Brush("SuccessBrush");
                default: return Ui.Brush("AccentLightBrush");
            }
        }

        private static string KindGlyph(DialogKind kind)
        {
            switch (kind)
            {
                case DialogKind.Warning: return "!";
                case DialogKind.Error: return "×";
                case DialogKind.Success: return "✓";
                case DialogKind.Question: return "?";
                default: return "i";
            }
        }
    }

    public static class Ui
    {
        public static T Resource<T>(string key) where T : class
        {
            return (T)Application.Current.FindResource(key);
        }

        public static Brush Brush(string key)
        {
            return Resource<Brush>(key);
        }

        public static Style Style(string key)
        {
            return Resource<Style>(key);
        }

        public static FontFamily Font(string key)
        {
            return Resource<FontFamily>(key);
        }

        public static TextBlock Label(string text, double size, Brush brush, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = brush,
                FontWeight = weight,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static TextBlock Muted(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                Foreground = Brush("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17
            };
        }

        public static ComboBox Combo(IEnumerable items, object selected, double width)
        {
            var combo = new ComboBox
            {
                Style = Style("DarkComboBox"),
                ItemsSource = items,
                SelectedItem = selected,
                Width = width,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            return combo;
        }

        public static Border Tile(string glyph, Brush foreground, Brush background)
        {
            var tile = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(10),
                Background = background
            };
            tile.Child = new TextBlock
            {
                Text = glyph,
                FontFamily = Font("IconFont"),
                FontSize = 13,
                Foreground = foreground,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            return tile;
        }

        public static Border DiagnosticRow(DiagnosticResult result)
        {
            Brush severityBrush;
            switch (result.Severity)
            {
                case DiagnosticSeverity.Ok: severityBrush = Brush("SuccessBrush"); break;
                case DiagnosticSeverity.Warning: severityBrush = Brush("WarningBrush"); break;
                case DiagnosticSeverity.Error: severityBrush = Brush("DangerBrush"); break;
                default: severityBrush = Brush("Accent2Brush"); break;
            }

            var border = new Border
            {
                Background = Brush("CardBgAltBrush"),
                BorderBrush = Brush("BorderSoftBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 7)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dot = new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = severityBrush,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 5, 10, 0)
            };
            grid.Children.Add(dot);

            var text = new StackPanel();
            text.Children.Add(new TextBlock
            {
                Text = result.Title,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush("TextBrush"),
                TextWrapping = TextWrapping.Wrap
            });
            text.Children.Add(new TextBlock
            {
                Text = result.Detail,
                FontSize = 11.5,
                Foreground = Brush("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0),
                LineHeight = 16
            });
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);
            border.Child = grid;
            return border;
        }
    }
}
