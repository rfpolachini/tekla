using System;
using System.Windows.Media;

namespace Tekla
{
    public class ThemePalette
    {
        public string Name { get; private set; }
        public SolidColorBrush WindowBackground { get; private set; }
        public SolidColorBrush CardBackground { get; private set; }
        public SolidColorBrush ResultCardBackground { get; private set; }
        public SolidColorBrush RecessedBackground { get; private set; }
        public SolidColorBrush BorderBrush { get; private set; }
        public SolidColorBrush ActiveBorderBrush { get; private set; }
        public SolidColorBrush InkPrimary { get; private set; }
        public SolidColorBrush InkSecondary { get; private set; }
        public SolidColorBrush InkMuted { get; private set; }
        public SolidColorBrush ActiveChipBg { get; private set; }
        public SolidColorBrush ActiveChipFg { get; private set; }
        public SolidColorBrush ChipBg { get; private set; }
        public SolidColorBrush ChipHoverBg { get; private set; }
        public SolidColorBrush Accent { get; private set; }
        public SolidColorBrush AccentHover { get; private set; }
        public SolidColorBrush AccentFg { get; private set; }
        public SolidColorBrush StatusReady { get; private set; }
        public SolidColorBrush StatusError { get; private set; }
        public SolidColorBrush BannerBg { get; private set; }
        public SolidColorBrush SelectionBg { get; private set; }

        private static SolidColorBrush Brush(string hex)
        {
            Color c = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static ThemePalette ForName(string themeName)
        {
            if (themeName == "graphite")
            {
                return Graphite();
            }
            return Paper();
        }

        public static ThemePalette Paper()
        {
            ThemePalette t = new ThemePalette();
            t.Name = "paper";
            t.WindowBackground = Brush("#F6F3EC");
            t.CardBackground = Brush("#FCFBF8");
            t.ResultCardBackground = Brush("#EFEBE2");
            t.RecessedBackground = Brush("#EAE5DB");
            t.BorderBrush = Brush("#DFD9CE");
            t.ActiveBorderBrush = Brush("#9E9585");
            t.InkPrimary = Brush("#1C1B18");
            t.InkSecondary = Brush("#5E594F");
            t.InkMuted = Brush("#8C867B");
            t.ActiveChipBg = Brush("#1C1B18");
            t.ActiveChipFg = Brush("#FAF8F3");
            t.ChipBg = Brush("#FCFBF8");
            t.ChipHoverBg = Brush("#EFEAE0");
            t.Accent = Brush("#C8553D");
            t.AccentHover = Brush("#B14630");
            t.AccentFg = Brush("#FFFFFF");
            t.StatusReady = Brush("#4E7E5D");
            t.StatusError = Brush("#B53D2A");
            t.BannerBg = Brush("#F2E5DF");
            t.SelectionBg = Brush("#E3D9CA");
            return t;
        }

        public static ThemePalette Graphite()
        {
            ThemePalette t = new ThemePalette();
            t.Name = "graphite";
            t.WindowBackground = Brush("#1A1917");
            t.CardBackground = Brush("#262522");
            t.ResultCardBackground = Brush("#1F1E1B");
            t.RecessedBackground = Brush("#131210");
            t.BorderBrush = Brush("#34322D");
            t.ActiveBorderBrush = Brush("#666157");
            t.InkPrimary = Brush("#F3EFE6");
            t.InkSecondary = Brush("#ACA598");
            t.InkMuted = Brush("#777166");
            t.ActiveChipBg = Brush("#F3EFE6");
            t.ActiveChipFg = Brush("#1A1917");
            t.ChipBg = Brush("#242320");
            t.ChipHoverBg = Brush("#2F2D29");
            t.Accent = Brush("#D4624A");
            t.AccentHover = Brush("#C15139");
            t.AccentFg = Brush("#FFFFFF");
            t.StatusReady = Brush("#6BA37C");
            t.StatusError = Brush("#E06652");
            t.BannerBg = Brush("#33231E");
            t.SelectionBg = Brush("#47433B");
            return t;
        }
    }
}
