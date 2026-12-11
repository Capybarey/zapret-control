using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ZapretControlCenter
{
    public sealed class ThemeSelection
    {
        public string Key;
        public string Background;
        public string Card;
        public string Accent;
        public string Text;
        public string Effect;
        public string LogoStart;
        public string LogoEnd;
    }

    public static class ThemeDialog
    {
        public static ThemeSelection Show(Window owner, AppConfig config)
        {
            string selectedKey = config == null ? "dark" : config.Theme;
            if (String.IsNullOrEmpty(selectedKey))
                selectedKey = "dark";

            TextBox background;
            TextBox card;
            TextBox accent;
            TextBox text;

            ThemePreset themePreset = ThemeManager.Resolve(config);
            if (String.Equals(selectedKey, ThemeManager.CustomKey, StringComparison.OrdinalIgnoreCase))
            {
                background = NewField(config.ThemeBackground ?? "#0A0C12");
                card = NewField(config.ThemeCard ?? "#11151E");
                accent = NewField(config.ThemeAccent ?? "#7C5CFF");
                text = NewField(config.ThemeText ?? "#F1F4FA");
            }
            else
            {
                background = NewField(themePreset.Background);
                card = NewField(themePreset.Card);
                accent = NewField(themePreset.Accent);
                text = NewField(themePreset.Text);
            }

            bool logoCustomized = !String.IsNullOrWhiteSpace(config.LogoStart) || !String.IsNullOrWhiteSpace(config.LogoEnd);
            bool logoUpdating = false;
            TextBox logoStart = NewField(logoCustomized ? config.LogoStart ?? themePreset.Text : themePreset.Text);
            TextBox logoEnd = NewField(logoCustomized ? config.LogoEnd ?? themePreset.Accent : themePreset.Accent);

            double ownerWidth = owner != null && owner.ActualWidth > 100 ? owner.ActualWidth : SystemParameters.WorkArea.Width;
            double ownerHeight = owner != null && owner.ActualHeight > 100 ? owner.ActualHeight : SystemParameters.WorkArea.Height;
            double dialogWidth = Math.Min(820, Math.Max(600, ownerWidth - 48));
            double dialogMaxHeight = Math.Max(460, ownerHeight - 48);

            var window = new Window
            {
                Title = "Оформление",
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                SizeToContent = SizeToContent.Height,
                Width = dialogWidth,
                MaxHeight = dialogMaxHeight,
                WindowStartupLocation = WindowStartupLocation.Manual,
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
                Padding = new Thickness(22),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 30,
                    ShadowDepth = 0,
                    Opacity = 0.5
                }
            };

            var root = new StackPanel();

            var header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = new TextBlock
            {
                Text = "Оформление",
                FontFamily = Ui.Font("DisplayFont"),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Brush("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Children.Add(title);
            var close = new Button
            {
                Style = Ui.Style("IconButton"),
                Content = "\uE711",
                FontFamily = Ui.Font("IconFont"),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            close.Click += delegate { window.DialogResult = false; window.Close(); };
            Grid.SetColumn(close, 1);
            header.Children.Add(close);
            header.MouseLeftButtonDown += delegate
            {
                try { window.DragMove(); }
                catch { }
            };
            root.Children.Add(header);

            root.Children.Add(new TextBlock
            {
                Text = "Готовые темы или свои цвета. Тема применяется сразу, а эффекты можно включать в любое время.",
                FontSize = 12,
                Foreground = Ui.Brush("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = Math.Max(300, ownerHeight - 260),
                Padding = new Thickness(0, 0, 6, 0)
            };
            var content = new StackPanel();
            scroll.Content = content;
            root.Children.Add(scroll);

            content.Children.Add(SectionLabel("ГОТОВЫЕ ТЕМЫ"));
            var grid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var allTiles = new List<ThemePreset>(ThemeManager.Presets);
            allTiles.Add(new ThemePreset
            {
                Key = ThemeManager.SystemKey,
                Name = "Системная",
                Description = "Как в Windows",
                Background = ThemeManager.IsSystemLight() ? "#F3F5FA" : "#0A0C12",
                Card = ThemeManager.IsSystemLight() ? "#FFFFFF" : "#11151E",
                Accent = "#7C5CFF",
                Text = ThemeManager.IsSystemLight() ? "#161B26" : "#F1F4FA"
            });

            var tiles = new Dictionary<string, Border>();
            bool updating = false;

            for (int i = 0; i < allTiles.Count; i++)
            {
                ThemePreset preset = allTiles[i];
                Border tile = BuildTile(preset);
                tiles[preset.Key] = tile;
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(tile, i / 2);
                Grid.SetColumn(tile, (i % 2) * 2);
                tile.Margin = new Thickness(0, 0, 0, 10);
                grid.Children.Add(tile);

                string key = preset.Key;
                tile.MouseLeftButtonDown += delegate
                {
                    selectedKey = key;
                    updating = true;
                    background.Text = preset.Background;
                    card.Text = preset.Card;
                    accent.Text = preset.Accent;
                    text.Text = preset.Text;
                    updating = false;

                    if (!logoCustomized)
                    {
                        logoUpdating = true;
                        logoStart.Text = preset.Text;
                        logoEnd.Text = preset.Accent;
                        logoUpdating = false;
                    }

                    UpdateSelection(tiles, selectedKey);
                };
            }
            content.Children.Add(grid);

            var colorsGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            colorsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            colorsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
            colorsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            colorsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            colorsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            colorsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            colorsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var swatches = new Dictionary<string, Border>();
            AddColorRow(colorsGrid, 0, "Фон окна", background, "background", swatches);
            AddColorRow(colorsGrid, 1, "Карточки", card, "card", swatches);
            AddColorRow(colorsGrid, 2, "Акцент", accent, "accent", swatches);
            AddColorRow(colorsGrid, 3, "Текст", text, "text", swatches);

            var colorsBody = new StackPanel();
            colorsBody.Children.Add(colorsGrid);
            AddCollapsible(content, "СВОИ ЦВЕТА", colorsBody, false);

            var logoGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            logoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
            logoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            logoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            logoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddColorRow(logoGrid, 0, "Начало", logoStart, "logoStart", swatches);
            AddColorRow(logoGrid, 1, "Конец", logoEnd, "logoEnd", swatches);

            Border logoPreview = BuildLogoPreview();

            var logoPresets = new[]
            {
                new { Key = "theme", Name = "Как тема", Start = (string)null, End = (string)null },
                new { Key = "classic", Name = "Классика", Start = "#FFFFFF", End = "#7C5CFF" },
                new { Key = "midnight", Name = "Полночь", Start = "#DCE7FF", End = "#4F8CFF" },
                new { Key = "ocean", Name = "Океан", Start = "#BFF7FA", End = "#22C3D6" },
                new { Key = "forest", Name = "Лес", Start = "#D6F7E2", End = "#3FD07A" },
                new { Key = "rose", Name = "Роза", Start = "#FFD9EC", End = "#FF6FAE" },
                new { Key = "sunset", Name = "Закат", Start = "#FFD166", End = "#FF5A5F" },
                new { Key = "gold", Name = "Золото", Start = "#FFF3C4", End = "#E0A83C" },
                new { Key = "graphite", Name = "Графит", Start = "#FFFFFF", End = "#9AA4B2" }
            };

            string selectedLogoKey = "theme";
            if (logoCustomized)
            {
                selectedLogoKey = "custom";
                foreach (var logoPreset in logoPresets)
                {
                    if (logoPreset.Start == null)
                        continue;
                    if (String.Equals(logoPreset.Start, config.LogoStart, StringComparison.OrdinalIgnoreCase)
                        && String.Equals(logoPreset.End, config.LogoEnd, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedLogoKey = logoPreset.Key;
                        break;
                    }
                }
            }

            var logoPresetGrid = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            logoPresetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logoPresetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            logoPresetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logoPresetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            logoPresetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var logoTiles = new Dictionary<string, Border>();
            for (int i = 0; i < logoPresets.Length; i++)
            {
                var logoPreset = logoPresets[i];
                string presetStart = logoPreset.Start ?? themePreset.Text;
                string presetEnd = logoPreset.End ?? themePreset.Accent;
                Border tile = BuildLogoTile(logoPreset.Name, presetStart, presetEnd);
                logoTiles[logoPreset.Key] = tile;
                logoPresetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(tile, i / 3);
                Grid.SetColumn(tile, (i % 3) * 2);
                tile.Margin = new Thickness(0, 0, 0, 8);
                logoPresetGrid.Children.Add(tile);

                string presetKey = logoPreset.Key;
                tile.MouseLeftButtonDown += delegate
                {
                    logoUpdating = true;
                    logoStart.Text = presetStart;
                    logoEnd.Text = presetEnd;
                    logoUpdating = false;
                    logoCustomized = presetKey != "theme";
                    selectedLogoKey = presetKey;
                    UpdateLogoPresetSelection(logoTiles, selectedLogoKey);
                };
            }

            var logoColorsGrid = new Grid();
            logoColorsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logoColorsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            logoColorsGrid.Children.Add(logoGrid);

            logoPreview.Margin = new Thickness(16, 0, 0, 0);
            logoPreview.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(logoPreview, 1);
            logoColorsGrid.Children.Add(logoPreview);

            var logoBody = new StackPanel();
            logoBody.Children.Add(logoPresetGrid);
            logoBody.Children.Add(logoColorsGrid);
            AddCollapsible(content, "ЛОГОТИП", logoBody, false);

            Action refreshLogo = delegate
            {
                Border swatch;
                Color logoColor;
                if (swatches.TryGetValue("logoStart", out swatch) && ThemeManager.TryParseColor(logoStart.Text, out logoColor))
                    swatch.Background = new SolidColorBrush(logoColor);
                if (swatches.TryGetValue("logoEnd", out swatch) && ThemeManager.TryParseColor(logoEnd.Text, out logoColor))
                    swatch.Background = new SolidColorBrush(logoColor);
                UpdateLogoPreview(logoPreview, logoStart, logoEnd);
            };

            logoStart.TextChanged += delegate
            {
                refreshLogo();
                if (!logoUpdating)
                {
                    logoCustomized = true;
                    selectedLogoKey = "custom";
                    UpdateLogoPresetSelection(logoTiles, selectedLogoKey);
                }
            };
            logoEnd.TextChanged += delegate
            {
                refreshLogo();
                if (!logoUpdating)
                {
                    logoCustomized = true;
                    selectedLogoKey = "custom";
                    UpdateLogoPresetSelection(logoTiles, selectedLogoKey);
                }
            };

            UpdateLogoPresetSelection(logoTiles, selectedLogoKey);
            UpdateLogoPreview(logoPreview, logoStart, logoEnd);

            string selectedEffect = config == null || String.IsNullOrEmpty(config.Effect) ? "none" : config.Effect;
            var effectDefs = new[]
            {
                new { Key = "none", Name = "Без эффекта", Desc = "Чистое окно" },
                new { Key = "snow", Name = "Снег", Desc = "Снежинки с мягким свечением" },
                new { Key = "newyear", Name = "Новый год", Desc = "Тёплая гирлянда и снег" },
                new { Key = "halloween", Name = "Хэллоуин", Desc = "Неоновые листья и тыквы" },
                new { Key = "rain", Name = "Дождь", Desc = "Лёгкие капли с бликом" }
            };

            var effectGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            effectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            effectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            effectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            effectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            effectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var effectTiles = new Dictionary<string, Border>();
            for (int i = 0; i < effectDefs.Length; i++)
            {
                string key = effectDefs[i].Key;
                Border tile = BuildEffectTile(effectDefs[i].Name, effectDefs[i].Desc);
                effectTiles[key] = tile;
                effectGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(tile, i / 3);
                Grid.SetColumn(tile, (i % 3) * 2);
                tile.Margin = new Thickness(0, 0, 0, 8);
                effectGrid.Children.Add(tile);

                tile.MouseLeftButtonDown += delegate
                {
                    selectedEffect = key;
                    UpdateEffectSelection(effectTiles, selectedEffect);
                };
            }
            var effectsBody = new StackPanel();
            effectsBody.Children.Add(effectGrid);
            AddCollapsible(content, "ЭФФЕКТЫ", effectsBody, false);

            var previewFrame = BuildPreview();
            content.Children.Add(previewFrame);

            Action refreshPreview = delegate
            {
                UpdatePreview(previewFrame, background, card, accent, text);
                for (int i = 0; i < 4; i++)
                {
                    TextBox field = i == 0 ? background : i == 1 ? card : i == 2 ? accent : text;
                    Border swatch;
                    string slot = i == 0 ? "background" : i == 1 ? "card" : i == 2 ? "accent" : "text";
                    if (swatches.TryGetValue(slot, out swatch))
                    {
                        Color color;
                        if (ThemeManager.TryParseColor(field.Text, out color))
                            swatch.Background = new SolidColorBrush(color);
                    }
                }
                if (!updating)
                {
                    selectedKey = ThemeManager.CustomKey;
                    UpdateSelection(tiles, selectedKey);
                }
            };

            background.TextChanged += delegate { refreshPreview(); };
            card.TextChanged += delegate { refreshPreview(); };
            accent.TextChanged += delegate { refreshPreview(); };
            text.TextChanged += delegate { refreshPreview(); };

            var error = new TextBlock
            {
                Foreground = Ui.Brush("DangerBrush"),
                FontSize = 11,
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed,
                Text = "Проверьте цвета: нужен формат HEX, например #7C5CFF."
            };
            root.Children.Add(error);

            ThemeSelection result = null;
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };
            var cancel = new Button
            {
                Content = "Отмена",
                Style = Ui.Style("SecondaryButton"),
                MinWidth = 104,
                Height = 36,
                Margin = new Thickness(0, 0, 9, 0),
                IsCancel = true
            };
            cancel.Click += delegate { window.DialogResult = false; window.Close(); };
            buttons.Children.Add(cancel);
            var apply = new Button
            {
                Content = "Применить",
                Style = Ui.Style("PrimaryButton"),
                MinWidth = 118,
                Height = 36,
                IsDefault = true
            };
            buttons.Children.Add(apply);
            root.Children.Add(buttons);
            outer.Child = root;
            window.Content = outer;

            apply.Click += delegate
            {
                Color bgColor = Colors.Black;
                Color cardColor = Colors.Black;
                Color accentColor = Colors.Black;
                Color textColor = Colors.Black;
                Color logoStartColor = Colors.Black;
                Color logoEndColor = Colors.Black;
                bool validBackground = ThemeManager.TryParseColor(background.Text, out bgColor);
                bool validCard = ThemeManager.TryParseColor(card.Text, out cardColor);
                bool validAccent = ThemeManager.TryParseColor(accent.Text, out accentColor);
                bool validText = ThemeManager.TryParseColor(text.Text, out textColor);
                bool validLogoStart = ThemeManager.TryParseColor(logoStart.Text, out logoStartColor);
                bool validLogoEnd = ThemeManager.TryParseColor(logoEnd.Text, out logoEndColor);
                if (!(validBackground && validCard && validAccent && validText && validLogoStart && validLogoEnd))
                {
                    error.Visibility = Visibility.Visible;
                    return;
                }

                string logoStartHex = ThemeManager.ToHex(logoStartColor);
                string logoEndHex = ThemeManager.ToHex(logoEndColor);
                bool followsTheme = String.Equals(logoStartHex, ThemeManager.ToHex(textColor), StringComparison.OrdinalIgnoreCase)
                    && String.Equals(logoEndHex, ThemeManager.ToHex(accentColor), StringComparison.OrdinalIgnoreCase);

                result = new ThemeSelection
                {
                    Key = selectedKey,
                    Background = ThemeManager.ToHex(bgColor),
                    Card = ThemeManager.ToHex(cardColor),
                    Accent = ThemeManager.ToHex(accentColor),
                    Text = ThemeManager.ToHex(textColor),
                    Effect = selectedEffect,
                    LogoStart = followsTheme ? null : logoStartHex,
                    LogoEnd = followsTheme ? null : logoEndHex
                };
                window.DialogResult = true;
                window.Close();
            };

            window.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    window.DialogResult = false;
                    window.Close();
                }
            };

            window.Loaded += delegate { ClampToOwner(window, owner, true); };
            window.SizeChanged += delegate { ClampToOwner(window, owner, false); };

            UpdateSelection(tiles, selectedKey);
            UpdateEffectSelection(effectTiles, selectedEffect);
            UpdatePreview(previewFrame, background, card, accent, text);

            bool? shown = window.ShowDialog();
            return (shown ?? false) ? result : null;
        }

        private static TextBox NewField(string value)
        {
            return new TextBox { Text = value, Style = Ui.Style("DarkTextBox"), Height = 32, FontFamily = Ui.Font("MonoFont"), FontSize = 11.5 };
        }

        private static void AddColorRow(Grid grid, int row, string label, TextBox field, string slot, Dictionary<string, Border> swatches)
        {
            var name = new TextBlock
            {
                Text = label,
                FontSize = 12.5,
                Foreground = Ui.Brush("MutedBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(name, row);
            grid.Children.Add(name);

            field.Style = Ui.Style("DarkTextBox");
            field.Height = 32;
            field.FontFamily = Ui.Font("MonoFont");
            field.FontSize = 11.5;
            field.Margin = new Thickness(0, 4, 10, 4);
            field.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(field, row);
            Grid.SetColumn(field, 1);
            grid.Children.Add(field);

            var swatch = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(8),
                BorderBrush = Ui.Brush("BorderBrush"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            swatches[slot] = swatch;
            Grid.SetRow(swatch, row);
            Grid.SetColumn(swatch, 2);
            grid.Children.Add(swatch);

            Color initial;
            if (ThemeManager.TryParseColor(field.Text, out initial))
                swatch.Background = new SolidColorBrush(initial);

            swatch.MouseLeftButtonDown += delegate
            {
                using (var dialog = new System.Windows.Forms.ColorDialog())
                {
                    dialog.FullOpen = true;
                    Color current;
                    if (ThemeManager.TryParseColor(field.Text, out current))
                        dialog.Color = System.Drawing.Color.FromArgb(current.R, current.G, current.B);
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        Color picked = Color.FromRgb(dialog.Color.R, dialog.Color.G, dialog.Color.B);
                        field.Text = ThemeManager.ToHex(picked);
                    }
                }
            };
        }

        private static void UpdateSelection(Dictionary<string, Border> tiles, string selectedKey)
        {
            foreach (var pair in tiles)
            {
                bool active = String.Equals(pair.Key, selectedKey, StringComparison.OrdinalIgnoreCase);
                pair.Value.BorderBrush = active ? Ui.Brush("AccentBrush") : Ui.Brush("BorderBrush");
                pair.Value.BorderThickness = new Thickness(active ? 2 : 1);
                pair.Value.Background = active ? Ui.Brush("AccentSoftBrush") : Ui.Brush("SurfaceBrush");
            }
        }

        private static void UpdateEffectSelection(Dictionary<string, Border> tiles, string selectedEffect)
        {
            UpdateSelection(tiles, selectedEffect);
        }

        private static Border BuildEffectTile(string name, string description)
        {
            var tile = new Border
            {
                Background = Ui.Brush("SurfaceBrush"),
                BorderBrush = Ui.Brush("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 7, 12, 7),
                Cursor = Cursors.Hand,
                Height = 44
            };

            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = name,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Brush("TextBrush")
            });
            stack.Children.Add(new TextBlock
            {
                Text = description,
                FontSize = 10,
                Foreground = Ui.Brush("DimBrush"),
                Margin = new Thickness(0, 1, 0, 0)
            });
            tile.Child = stack;
            return tile;
        }

        private static Border BuildTile(ThemePreset preset)
        {
            var tile = new Border
            {
                Background = Ui.Brush("SurfaceBrush"),
                BorderBrush = Ui.Brush("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Cursor = Cursors.Hand,
                Height = 56
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = preset.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Brush("TextBrush")
            });
            info.Children.Add(new TextBlock
            {
                Text = preset.Description,
                FontSize = 10.5,
                Foreground = Ui.Brush("DimBrush"),
                Margin = new Thickness(0, 2, 0, 0)
            });
            grid.Children.Add(info);

            var dots = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            dots.Children.Add(Dot(ThemeManager.ParseColor(preset.Background, Colors.Black)));
            dots.Children.Add(Dot(ThemeManager.ParseColor(preset.Card, Colors.Black)));
            dots.Children.Add(Dot(ThemeManager.ParseColor(preset.Accent, Colors.Black)));
            Grid.SetColumn(dots, 1);
            grid.Children.Add(dots);

            tile.Child = grid;
            return tile;
        }

        private static Ellipse Dot(Color color)
        {
            return new Ellipse
            {
                Width = 13,
                Height = 13,
                Fill = new SolidColorBrush(color),
                Stroke = Ui.Brush("BorderBrush"),
                StrokeThickness = 1,
                Margin = new Thickness(2, 0, 0, 0)
            };
        }

        private static Border BuildPreview()
        {
            var frame = new Border
            {
                Height = 86,
                CornerRadius = new CornerRadius(12),
                BorderBrush = Ui.Brush("BorderBrush"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 14, 0, 0),
                Padding = new Thickness(16)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var card = new Border
            {
                BorderBrush = Ui.Brush("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 8, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Left,
                MinWidth = 210
            };
            card.Name = "previewCard";
            var cardText = new StackPanel();
            var previewTitle = new TextBlock
            {
                Text = "Пример карточки",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            previewTitle.Name = "previewTitle";
            var previewSub = new TextBlock
            {
                Text = "Так будет выглядеть текст",
                FontSize = 10.5,
                Margin = new Thickness(0, 3, 0, 0)
            };
            previewSub.Name = "previewSub";
            cardText.Children.Add(previewTitle);
            cardText.Children.Add(previewSub);
            card.Child = cardText;
            grid.Children.Add(card);

            var button = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 8, 16, 8),
                VerticalAlignment = VerticalAlignment.Center,
                Name = "previewButton",
                Child = new TextBlock
                {
                    Text = "Кнопка",
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Ui.Brush("AccentTextBrush")
                }
            };
            Grid.SetColumn(button, 1);
            grid.Children.Add(button);
            frame.Child = grid;
            return frame;
        }

        private static void UpdatePreview(Border frame, TextBox background, TextBox cardField, TextBox accent, TextBox textField)
        {
            Color bg = ThemeManager.ParseColor(background.Text, Colors.Black);
            Color cardColor = ThemeManager.ParseColor(cardField.Text, Colors.White);
            Color accentColor = ThemeManager.ParseColor(accent.Text, Colors.Blue);
            Color textColor = ThemeManager.ParseColor(textField.Text, Colors.White);

            frame.Background = new SolidColorBrush(bg);

            var grid = frame.Child as Grid;
            if (grid == null || grid.Children.Count < 2)
                return;

            var card = grid.Children[0] as Border;
            if (card != null)
            {
                card.Background = new SolidColorBrush(cardColor);
                card.BorderBrush = new SolidColorBrush(ThemeManager.Mix(cardColor, textColor, 0.18));
                var stack = card.Child as StackPanel;
                if (stack != null)
                {
                    foreach (object child in stack.Children)
                    {
                        var block = child as TextBlock;
                        if (block == null)
                            continue;
                        block.Foreground = new SolidColorBrush(block.Name == "previewTitle"
                            ? textColor
                            : ThemeManager.Mix(textColor, bg, 0.42));
                    }
                }
            }

            var button = grid.Children[1] as Border;
            if (button != null)
                button.Background = new SolidColorBrush(accentColor);
        }

        private static void ClampToOwner(Window window, Window owner, bool center)
        {
            Rect work = owner != null && owner.ActualWidth > 100 && owner.ActualHeight > 100
                ? new Rect(owner.Left, owner.Top, owner.ActualWidth, owner.ActualHeight)
                : SystemParameters.WorkArea;
            double width = window.ActualWidth > 10 ? window.ActualWidth : window.Width;
            double height = window.ActualHeight > 10 ? window.ActualHeight : 0;

            double left;
            double top;
            if (center)
            {
                left = owner != null ? owner.Left + (owner.ActualWidth - width) / 2 : work.Left + (work.Width - width) / 2;
                top = owner != null ? owner.Top + (owner.ActualHeight - height) / 2 : work.Top + (work.Height - height) / 2;
            }
            else
            {
                left = window.Left;
                top = window.Top;
            }

            left = Math.Max(work.Left + 8, Math.Min(left, work.Right - width - 8));
            if (height > 0)
                top = Math.Max(work.Top + 8, Math.Min(top, work.Bottom - height - 8));
            else
                top = Math.Max(work.Top + 8, top);

            window.Left = left;
            window.Top = top;
        }

        private const string LogoPath = "M 16,16 L 84,16 L 84,32 L 40,68 L 84,68 L 84,84 L 16,84 L 16,68 L 60,32 L 16,32 Z";

        private static Border BuildLogoTile(string name, string start, string end)
        {
            var tile = new Border
            {
                Height = 50,
                CornerRadius = new CornerRadius(9),
                Background = Ui.Brush("SurfaceBrush"),
                BorderBrush = Ui.Brush("BorderBrush"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0),
                Cursor = Cursors.Hand
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var icon = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(7),
                Background = Ui.Brush("CardBgAltBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(4)
            };
            icon.Child = new Path
            {
                Data = Geometry.Parse(LogoPath),
                Stretch = Stretch.Uniform,
                Fill = LogoBrush(start, end),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(icon);

            var label = new TextBlock
            {
                Text = name,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Brush("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            tile.Child = grid;
            return tile;
        }

        private static LinearGradientBrush LogoBrush(string start, string end)
        {
            Color first = ThemeManager.ParseColor(start, Colors.White);
            Color second = ThemeManager.ParseColor(end, Colors.Blue);
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(first, 0));
            brush.GradientStops.Add(new GradientStop(second, 1));
            return brush;
        }

        private static void UpdateLogoPresetSelection(Dictionary<string, Border> tiles, string selected)
        {
            foreach (var pair in tiles)
            {
                bool active = String.Equals(pair.Key, selected, StringComparison.OrdinalIgnoreCase);
                pair.Value.BorderBrush = active ? Ui.Brush("AccentBrush") : Ui.Brush("BorderBrush");
                pair.Value.BorderThickness = new Thickness(active ? 2 : 1);
                pair.Value.Background = active ? Ui.Brush("AccentSoftBrush") : Ui.Brush("SurfaceBrush");
            }
        }

        private static Border BuildLogoPreview()
        {
            var border = new Border
            {
                Width = 46,
                Height = 46,
                CornerRadius = new CornerRadius(12),
                Background = Ui.Brush("AccentGradientSoft"),
                BorderBrush = Ui.Brush("AccentLineBrush"),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 0),
                Padding = new Thickness(8)
            };
            border.Child = new Path
            {
                Data = Geometry.Parse(LogoPath),
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            return border;
        }

        private static void UpdateLogoPreview(Border border, TextBox start, TextBox end)
        {
            if (border == null)
                return;
            var path = border.Child as Path;
            if (path == null)
                return;

            path.Fill = LogoBrush(start.Text, end.Text);
        }

        private static TextBlock SectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Ui.Brush("MutedBrush"),
                Margin = new Thickness(0, 8, 0, 0)
            };
        }

        private static void AddCollapsible(StackPanel parent, string title, UIElement body, bool expanded)
        {
            var chevron = new TextBlock
            {
                Text = "\uE70D",
                FontFamily = Ui.Font("IconFont"),
                FontSize = 10,
                Foreground = Ui.Brush("MutedBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(expanded ? 180 : 0)
            };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = title,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Ui.Brush("MutedBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            headerGrid.Children.Add(label);
            Grid.SetColumn(chevron, 1);
            headerGrid.Children.Add(chevron);

            var header = new Border
            {
                Padding = new Thickness(0, 9, 0, 9),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = headerGrid
            };

            body.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            header.MouseLeftButtonDown += delegate
            {
                bool show = body.Visibility != Visibility.Visible;
                body.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                chevron.RenderTransform = new RotateTransform(show ? 180 : 0);
            };

            parent.Children.Add(header);
            parent.Children.Add(body);
        }
    }
}
