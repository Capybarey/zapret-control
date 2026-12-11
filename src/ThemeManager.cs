using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZapretControlCenter
{
    public sealed class ThemePreset
    {
        public string Key;
        public string Name;
        public string Description;
        public string Background;
        public string Card;
        public string Accent;
        public string Text;

        public bool IsLight
        {
            get { return ThemeManager.Luma(ThemeManager.ParseColor(Background, Colors.Black)) > 0.55; }
        }
    }

    public static class ThemeManager
    {
        public const string CustomKey = "custom";
        public const string SystemKey = "system";

        private sealed class Palette
        {
            public Color WindowBg, CardBg, CardBgAlt, Surface, SurfaceHover, Border, BorderSoft;
            public Color Text, Muted, Dim, Accent, AccentLight, Accent2;
            public Color Success, Warning, Danger;
            public Color AccentSoft, AccentLine, SuccessSoft, SuccessLine, WarningSoft, WarningLine;
            public Color DangerSoft, DangerLine, NeutralSoft, NeutralLine;
            public Color SegmentTrack, Shadow, Hover, Pressed;
            public Color SwitchTrack, SwitchBorder, SwitchBorderHover, SwitchThumb, SwitchThumbHover;
            public Color InputHover, ScrollThumb, ScrollThumbHover, AccentText;
            public Color GlowAccent, GlowAccentFade, GlowBlue, GlowBlueFade;
            public Color GradientStart, GradientMid, GradientEnd, GradientSoftStart, GradientSoftEnd;
        }

        public static readonly ThemePreset[] Presets =
        {
            new ThemePreset { Key = "dark", Name = "Тёмная", Description = "Фиолетовый графит", Background = "#090711", Card = "#12101B", Accent = "#8B5CF6", Text = "#F5F2FF" },
            new ThemePreset { Key = "light", Name = "Светлая", Description = "Чистая и светлая", Background = "#F3F5FA", Card = "#FFFFFF", Accent = "#6C4DFF", Text = "#161B26" },
            new ThemePreset { Key = "midnight", Name = "Полночь", Description = "Глубокий синий", Background = "#070B18", Card = "#0E1526", Accent = "#4F8CFF", Text = "#E8EEFF" },
            new ThemePreset { Key = "ocean", Name = "Океан", Description = "Бирюзовый", Background = "#05141A", Card = "#0A2028", Accent = "#22C3D6", Text = "#E6FAFC" },
            new ThemePreset { Key = "forest", Name = "Лес", Description = "Зелёный", Background = "#07130D", Card = "#0E2118", Accent = "#3FD07A", Text = "#EAF7EF" },
            new ThemePreset { Key = "rose", Name = "Роза", Description = "Розовый", Background = "#160912", Card = "#23101D", Accent = "#FF6FAE", Text = "#FCEBF3" },
            new ThemePreset { Key = "graphite", Name = "Графит", Description = "Нейтральный серый", Background = "#0F1012", Card = "#17191C", Accent = "#9AA4B2", Text = "#ECEEF1" }
        };

        public static ThemePreset GetPreset(string key)
        {
            if (String.IsNullOrEmpty(key))
                return Presets[0];
            foreach (ThemePreset preset in Presets)
            {
                if (String.Equals(preset.Key, key, StringComparison.OrdinalIgnoreCase))
                    return preset;
            }
            return null;
        }

        public static ThemePreset Resolve(AppConfig config)
        {
            string key = config == null ? null : config.Theme;
            if (String.Equals(key, CustomKey, StringComparison.OrdinalIgnoreCase))
            {
                var custom = new ThemePreset();
                custom.Key = CustomKey;
                custom.Name = "Своя";
                custom.Background = ValidOr(config.ThemeBackground, "#0A0C12");
                custom.Card = ValidOr(config.ThemeCard, "#11151E");
                custom.Accent = ValidOr(config.ThemeAccent, "#7C5CFF");
                custom.Text = ValidOr(config.ThemeText, "#F1F4FA");
                return custom;
            }

            if (String.Equals(key, SystemKey, StringComparison.OrdinalIgnoreCase))
                return GetPreset(IsSystemLight() ? "light" : "dark");

            return GetPreset(key) ?? Presets[0];
        }

        public static ResourceDictionary Build(AppConfig config)
        {
            return Build(Resolve(config));
        }

        public static ResourceDictionary Build(ThemePreset preset)
        {
            string template = Program.LoadText("theme.xaml");
            const string startMarker = "<!--PALETTE_START-->";
            const string endMarker = "<!--PALETTE_END-->";
            int start = template.IndexOf(startMarker, StringComparison.Ordinal);
            int end = template.IndexOf(endMarker, StringComparison.Ordinal);
            if (start < 0 || end < 0 || end <= start)
                throw new InvalidOperationException("Theme template is missing palette markers.");

            Palette palette = CreatePalette(preset);
            string xaml = template.Substring(0, start)
                + BuildPaletteXaml(palette)
                + template.Substring(end + endMarker.Length);
            return (ResourceDictionary)XamlReader.Parse(xaml);
        }

        public static void ApplyToApplication(ThemePreset preset)
        {
            if (Application.Current == null || Application.Current.Resources.MergedDictionaries.Count == 0)
                return;
            Apply(Application.Current.Resources.MergedDictionaries[0], preset);
        }

        public static LinearGradientBrush BuildLogoGradient(AppConfig config, ThemePreset preset)
        {
            Color start = ParseColor(preset == null ? null : preset.Text, Colors.White);
            Color end = ParseColor(preset == null ? null : preset.Accent, Color.FromRgb(0x7C, 0x5C, 0xFF));
            if (config != null && !String.IsNullOrWhiteSpace(config.LogoStart))
                start = ParseColor(config.LogoStart, start);
            if (config != null && !String.IsNullOrWhiteSpace(config.LogoEnd))
                end = ParseColor(config.LogoEnd, end);

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(start, 0));
            brush.GradientStops.Add(new GradientStop(end, 1));
            return brush;
        }

        public static void ApplyLogoGradient(AppConfig config, ThemePreset preset)
        {
            if (Application.Current == null)
                return;
            Application.Current.Resources["LogoGradient"] = BuildLogoGradient(config, preset);
        }

        public static void Apply(ResourceDictionary target, ThemePreset preset)
        {
            if (target == null || preset == null)
                return;

            Palette palette = CreatePalette(preset);
            target["WindowBgColor"] = palette.WindowBg;
            target["CardBgColor"] = palette.CardBg;
            target["CardBgAltColor"] = palette.CardBgAlt;
            target["SurfaceColor"] = palette.Surface;
            target["SurfaceHoverColor"] = palette.SurfaceHover;
            target["BorderColor"] = palette.Border;
            target["BorderSoftColor"] = palette.BorderSoft;
            target["TextColor"] = palette.Text;
            target["MutedColor"] = palette.Muted;
            target["DimColor"] = palette.Dim;
            target["AccentColor"] = palette.Accent;
            target["AccentLightColor"] = palette.AccentLight;
            target["Accent2Color"] = palette.Accent2;
            target["SuccessColor"] = palette.Success;
            target["WarningColor"] = palette.Warning;
            target["DangerColor"] = palette.Danger;
            target["GlowAccentColor"] = palette.GlowAccent;
            target["GlowAccentFadeColor"] = palette.GlowAccentFade;
            target["GlowBlueColor"] = palette.GlowBlue;
            target["GlowBlueFadeColor"] = palette.GlowBlueFade;

            target["WindowBgBrush"] = Solid(palette.WindowBg);
            target["CardBgBrush"] = Solid(palette.CardBg);
            target["CardBgAltBrush"] = Solid(palette.CardBgAlt);
            target["SurfaceBrush"] = Solid(palette.Surface);
            target["SurfaceHoverBrush"] = Solid(palette.SurfaceHover);
            target["BorderBrush"] = Solid(palette.Border);
            target["BorderSoftBrush"] = Solid(palette.BorderSoft);
            target["TextBrush"] = Solid(palette.Text);
            target["MutedBrush"] = Solid(palette.Muted);
            target["DimBrush"] = Solid(palette.Dim);
            target["AccentBrush"] = Solid(palette.Accent);
            target["AccentLightBrush"] = Solid(palette.AccentLight);
            target["Accent2Brush"] = Solid(palette.Accent2);
            target["SuccessBrush"] = Solid(palette.Success);
            target["WarningBrush"] = Solid(palette.Warning);
            target["DangerBrush"] = Solid(palette.Danger);
            target["AccentSoftBrush"] = Solid(palette.AccentSoft);
            target["AccentLineBrush"] = Solid(palette.AccentLine);
            target["SuccessSoftBrush"] = Solid(palette.SuccessSoft);
            target["SuccessLineBrush"] = Solid(palette.SuccessLine);
            target["WarningSoftBrush"] = Solid(palette.WarningSoft);
            target["WarningLineBrush"] = Solid(palette.WarningLine);
            target["DangerSoftBrush"] = Solid(palette.DangerSoft);
            target["DangerLineBrush"] = Solid(palette.DangerLine);
            target["NeutralSoftBrush"] = Solid(palette.NeutralSoft);
            target["NeutralLineBrush"] = Solid(palette.NeutralLine);
            target["SegmentTrackBrush"] = Solid(palette.SegmentTrack);
            target["ShadowBrush"] = Solid(palette.Shadow);
            target["HoverBrush"] = Solid(palette.Hover);
            target["PressedBrush"] = Solid(palette.Pressed);
            target["SwitchTrackBrush"] = Solid(palette.SwitchTrack);
            target["SwitchBorderBrush"] = Solid(palette.SwitchBorder);
            target["SwitchBorderHoverBrush"] = Solid(palette.SwitchBorderHover);
            target["SwitchThumbBrush"] = Solid(palette.SwitchThumb);
            target["SwitchThumbHoverBrush"] = Solid(palette.SwitchThumbHover);
            target["InputHoverBorderBrush"] = Solid(palette.InputHover);
            target["ScrollThumbBrush"] = Solid(palette.ScrollThumb);
            target["ScrollThumbHoverBrush"] = Solid(palette.ScrollThumbHover);
            target["AccentTextBrush"] = Solid(palette.AccentText);
            target["AccentGradient"] = Gradient(palette.GradientStart, palette.GradientMid, palette.GradientEnd);
            target["AccentGradientSoft"] = Gradient(palette.GradientSoftStart, palette.GradientSoftEnd);
            target["CardSurfaceBrush"] = Gradient(palette.CardBg, palette.CardBgAlt);
        }

        public static bool IsLight(ThemePreset preset)
        {
            return preset != null && Luma(ParseColor(preset.Background, Colors.Black)) > 0.55;
        }

        public static bool IsSystemLight()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return value != null && Convert.ToInt32(value) != 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool TryParseColor(string text, out Color color)
        {
            color = Colors.Black;
            if (String.IsNullOrWhiteSpace(text))
                return false;
            string value = text.Trim();
            if (!value.StartsWith("#", StringComparison.Ordinal))
                value = "#" + value;
            try
            {
                object parsed = ColorConverter.ConvertFromString(value);
                if (parsed is Color)
                {
                    color = (Color)parsed;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static Color ParseColor(string text, Color fallback)
        {
            Color color;
            return TryParseColor(text, out color) ? color : fallback;
        }

        public static string ToHex(Color color)
        {
            if (color.A == 255)
                return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
            return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}{3:X2}", color.A, color.R, color.G, color.B);
        }

        public static double Luma(Color color)
        {
            return (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
        }

        public static Color Mix(Color a, Color b, double amount)
        {
            if (amount < 0) amount = 0;
            if (amount > 1) amount = 1;
            return Color.FromArgb(
                (byte)Math.Round(a.A + (b.A - a.A) * amount),
                (byte)Math.Round(a.R + (b.R - a.R) * amount),
                (byte)Math.Round(a.G + (b.G - a.G) * amount),
                (byte)Math.Round(a.B + (b.B - a.B) * amount));
        }

        public static Color WithAlpha(Color color, byte alpha)
        {
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        private static string ValidOr(string value, string fallback)
        {
            Color color;
            return TryParseColor(value, out color) ? value : fallback;
        }

        private static SolidColorBrush Solid(Color color)
        {
            return new SolidColorBrush(color);
        }

        private static LinearGradientBrush Gradient(Color start, Color end)
        {
            var brush = new LinearGradientBrush(start, end, new Point(0, 0), new Point(1, 1));
            return brush;
        }

        private static LinearGradientBrush Gradient(Color start, Color mid, Color end)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(start, 0));
            brush.GradientStops.Add(new GradientStop(mid, 0.55));
            brush.GradientStops.Add(new GradientStop(end, 1));
            return brush;
        }

        private static Palette CreatePalette(ThemePreset preset)
        {
            Color bg = ParseColor(preset.Background, Color.FromRgb(0x09, 0x07, 0x11));
            Color card = ParseColor(preset.Card, Color.FromRgb(0x12, 0x10, 0x1B));
            Color accent = ParseColor(preset.Accent, Color.FromRgb(0x8B, 0x5C, 0xF6));
            Color text = ParseColor(preset.Text, Color.FromRgb(0xF5, 0xF2, 0xFF));
            bool light = Luma(bg) > 0.55;

            var palette = new Palette();
            palette.WindowBg = bg;
            palette.CardBg = card;
            palette.CardBgAlt = Mix(card, bg, 0.45);
            palette.Surface = Mix(card, text, light ? 0.05 : 0.07);
            palette.SurfaceHover = Mix(card, text, light ? 0.09 : 0.11);
            palette.Border = Mix(card, text, light ? 0.13 : 0.16);
            palette.BorderSoft = Mix(card, text, light ? 0.08 : 0.10);
            palette.Text = text;
            palette.Muted = Mix(text, bg, 0.42);
            palette.Dim = Mix(text, bg, 0.62);
            palette.Accent = accent;
            palette.AccentLight = light ? Mix(accent, Colors.Black, 0.25) : Mix(accent, Colors.White, 0.38);
            palette.Accent2 = Mix(accent, Color.FromRgb(0x4C, 0xC2, 0xFF), 0.55);

            palette.Success = light ? Color.FromRgb(0x0F, 0x85, 0x5C) : Color.FromRgb(0x3E, 0xD5, 0x98);
            palette.Warning = light ? Color.FromRgb(0xA2, 0x65, 0x00) : Color.FromRgb(0xF6, 0xB7, 0x56);
            palette.Danger = light ? Color.FromRgb(0xCE, 0x31, 0x49) : Color.FromRgb(0xFF, 0x6B, 0x81);

            palette.AccentSoft = Mix(card, accent, light ? 0.12 : 0.16);
            palette.AccentLine = Mix(card, accent, light ? 0.34 : 0.42);
            palette.SuccessSoft = Mix(card, palette.Success, light ? 0.12 : 0.15);
            palette.SuccessLine = Mix(card, palette.Success, light ? 0.34 : 0.38);
            palette.WarningSoft = Mix(card, palette.Warning, light ? 0.12 : 0.15);
            palette.WarningLine = Mix(card, palette.Warning, light ? 0.34 : 0.38);
            palette.DangerSoft = Mix(card, palette.Danger, light ? 0.12 : 0.15);
            palette.DangerLine = Mix(card, palette.Danger, light ? 0.34 : 0.38);

            palette.NeutralSoft = palette.Surface;
            palette.NeutralLine = palette.Border;
            palette.SegmentTrack = Mix(bg, card, 0.35);
            palette.Shadow = light ? Mix(bg, text, 0.16) : Colors.Black;
            palette.Hover = light ? Color.FromArgb(0x12, 0, 0, 0) : Color.FromArgb(0x12, 255, 255, 255);
            palette.Pressed = Color.FromArgb(0x22, 0, 0, 0);
            palette.SwitchTrack = Mix(card, text, light ? 0.06 : 0.08);
            palette.SwitchBorder = Mix(card, text, light ? 0.14 : 0.18);
            palette.SwitchBorderHover = Mix(card, text, light ? 0.24 : 0.28);
            palette.SwitchThumb = Mix(card, text, 0.45);
            palette.SwitchThumbHover = Mix(card, text, light ? 0.32 : 0.30);
            palette.InputHover = Mix(card, text, light ? 0.22 : 0.26);
            palette.ScrollThumb = Mix(card, text, light ? 0.22 : 0.26);
            palette.ScrollThumbHover = Mix(card, text, light ? 0.38 : 0.42);
            palette.AccentText = Luma(accent) > 0.62 ? Color.FromRgb(0x1B, 0x17, 0x0C) : Colors.White;

            palette.GlowAccent = WithAlpha(Mix(accent, bg, 0.35), light ? (byte)0x30 : (byte)0x55);
            palette.GlowAccentFade = WithAlpha(palette.GlowAccent, 0);
            palette.GlowBlue = WithAlpha(palette.Accent2, light ? (byte)0x22 : (byte)0x1C);
            palette.GlowBlueFade = WithAlpha(palette.GlowBlue, 0);

            palette.GradientStart = accent;
            palette.GradientMid = Mix(accent, palette.Accent2, 0.5);
            palette.GradientEnd = palette.Accent2;
            palette.GradientSoftStart = Mix(card, accent, light ? 0.10 : 0.14);
            palette.GradientSoftEnd = Mix(card, palette.Accent2, light ? 0.08 : 0.10);
            return palette;
        }

        private static string BuildPaletteXaml(Palette p)
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("    <Color x:Key=\"WindowBgColor\">" + ToHex(p.WindowBg) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"CardBgColor\">" + ToHex(p.CardBg) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"CardBgAltColor\">" + ToHex(p.CardBgAlt) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"SurfaceColor\">" + ToHex(p.Surface) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"SurfaceHoverColor\">" + ToHex(p.SurfaceHover) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"BorderColor\">" + ToHex(p.Border) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"BorderSoftColor\">" + ToHex(p.BorderSoft) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"TextColor\">" + ToHex(p.Text) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"MutedColor\">" + ToHex(p.Muted) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"DimColor\">" + ToHex(p.Dim) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"AccentColor\">" + ToHex(p.Accent) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"AccentLightColor\">" + ToHex(p.AccentLight) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"Accent2Color\">" + ToHex(p.Accent2) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"SuccessColor\">" + ToHex(p.Success) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"WarningColor\">" + ToHex(p.Warning) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"DangerColor\">" + ToHex(p.Danger) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"GlowAccentColor\">" + ToHex(p.GlowAccent) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"GlowAccentFadeColor\">" + ToHex(p.GlowAccentFade) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"GlowBlueColor\">" + ToHex(p.GlowBlue) + "</Color>");
            sb.AppendLine("    <Color x:Key=\"GlowBlueFadeColor\">" + ToHex(p.GlowBlueFade) + "</Color>");
            sb.AppendLine();
            AppendBrush(sb, "WindowBgBrush", p.WindowBg);
            AppendBrush(sb, "CardBgBrush", p.CardBg);
            AppendBrush(sb, "CardBgAltBrush", p.CardBgAlt);
            AppendBrush(sb, "SurfaceBrush", p.Surface);
            AppendBrush(sb, "SurfaceHoverBrush", p.SurfaceHover);
            AppendBrush(sb, "BorderBrush", p.Border);
            AppendBrush(sb, "BorderSoftBrush", p.BorderSoft);
            AppendBrush(sb, "TextBrush", p.Text);
            AppendBrush(sb, "MutedBrush", p.Muted);
            AppendBrush(sb, "DimBrush", p.Dim);
            AppendBrush(sb, "AccentBrush", p.Accent);
            AppendBrush(sb, "AccentLightBrush", p.AccentLight);
            AppendBrush(sb, "Accent2Brush", p.Accent2);
            AppendBrush(sb, "SuccessBrush", p.Success);
            AppendBrush(sb, "WarningBrush", p.Warning);
            AppendBrush(sb, "DangerBrush", p.Danger);
            sb.AppendLine();
            AppendBrush(sb, "AccentSoftBrush", p.AccentSoft);
            AppendBrush(sb, "AccentLineBrush", p.AccentLine);
            AppendBrush(sb, "SuccessSoftBrush", p.SuccessSoft);
            AppendBrush(sb, "SuccessLineBrush", p.SuccessLine);
            AppendBrush(sb, "WarningSoftBrush", p.WarningSoft);
            AppendBrush(sb, "WarningLineBrush", p.WarningLine);
            AppendBrush(sb, "DangerSoftBrush", p.DangerSoft);
            AppendBrush(sb, "DangerLineBrush", p.DangerLine);
            AppendBrush(sb, "NeutralSoftBrush", p.NeutralSoft);
            AppendBrush(sb, "NeutralLineBrush", p.NeutralLine);
            AppendBrush(sb, "SegmentTrackBrush", p.SegmentTrack);
            AppendBrush(sb, "ShadowBrush", p.Shadow);
            AppendBrush(sb, "HoverBrush", p.Hover);
            AppendBrush(sb, "PressedBrush", p.Pressed);
            AppendBrush(sb, "SwitchTrackBrush", p.SwitchTrack);
            AppendBrush(sb, "SwitchBorderBrush", p.SwitchBorder);
            AppendBrush(sb, "SwitchBorderHoverBrush", p.SwitchBorderHover);
            AppendBrush(sb, "SwitchThumbBrush", p.SwitchThumb);
            AppendBrush(sb, "SwitchThumbHoverBrush", p.SwitchThumbHover);
            AppendBrush(sb, "InputHoverBorderBrush", p.InputHover);
            AppendBrush(sb, "ScrollThumbBrush", p.ScrollThumb);
            AppendBrush(sb, "ScrollThumbHoverBrush", p.ScrollThumbHover);
            AppendBrush(sb, "AccentTextBrush", p.AccentText);
            sb.AppendLine();
            sb.AppendLine("    <LinearGradientBrush x:Key=\"AccentGradient\" StartPoint=\"0,0\" EndPoint=\"1,1\">");
            sb.AppendLine("        <GradientStop Color=\"" + ToHex(p.GradientStart) + "\" Offset=\"0\"/>");
            sb.AppendLine("        <GradientStop Color=\"" + ToHex(p.GradientMid) + "\" Offset=\"0.55\"/>");
            sb.AppendLine("        <GradientStop Color=\"" + ToHex(p.GradientEnd) + "\" Offset=\"1\"/>");
            sb.AppendLine("    </LinearGradientBrush>");
            sb.AppendLine("    <LinearGradientBrush x:Key=\"AccentGradientSoft\" StartPoint=\"0,0\" EndPoint=\"1,1\">");
            sb.AppendLine("        <GradientStop Color=\"" + ToHex(p.GradientSoftStart) + "\" Offset=\"0\"/>");
            sb.AppendLine("        <GradientStop Color=\"" + ToHex(p.GradientSoftEnd) + "\" Offset=\"1\"/>");
            sb.AppendLine("    </LinearGradientBrush>");
            sb.AppendLine("    <LinearGradientBrush x:Key=\"CardSurfaceBrush\" StartPoint=\"0,0\" EndPoint=\"1,1\">");
            sb.AppendLine("        <GradientStop Color=\"" + ToHex(p.CardBg) + "\" Offset=\"0\"/>");
            sb.AppendLine("        <GradientStop Color=\"" + ToHex(p.CardBgAlt) + "\" Offset=\"1\"/>");
            sb.AppendLine("    </LinearGradientBrush>");
            return sb.ToString();
        }

        private static void AppendBrush(StringBuilder sb, string key, Color color)
        {
            sb.AppendLine("    <SolidColorBrush x:Key=\"" + key + "\" Color=\"" + ToHex(color) + "\"/>");
        }
    }
}
