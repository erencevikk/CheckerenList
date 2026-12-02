using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CheckerenList.App;

/// <summary>Colour tokens and logo from design/gemini (tokens.json, logo.svg).</summary>
public static class Theme
{
    private static readonly string[] Keys = ["Bg", "Surface", "SurfaceAlt", "Border", "Text", "TextDim", "Accent", "Ok", "Warn", "Danger", "ActiveRow"];
    private static readonly string[] Night = ["#0B0F17", "#131B28", "#1B273A", "#283952", "#F1F5F9", "#94A3B8", "#00D2FF", "#00E676", "#FFB300", "#FF3838", "#16334A"];
    // Day accent darkened from Gemini's #0284C7 so that text and buttons stay above 4.5:1 on light backgrounds.
    private static readonly string[] Day = ["#F8FAFC", "#FFFFFF", "#EEF2F6", "#CBD5E1", "#0F172A", "#475569", "#0369A1", "#15803D", "#F59E0B", "#B91C1C", "#E0F2FE"];

    public static void Apply(bool day)
    {
        var colours = day ? Day : Night;
        for (int i = 0; i < Keys.Length; i++)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colours[i]));
            brush.Freeze();
            Application.Current.Resources[Keys[i]] = brush;
        }
    }

    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    public static ImageSource Logo()
    {
        var group = new DrawingGroup();
        using (var d = group.Open())
        {
            static SolidColorBrush B(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
            static Pen P(string hex, double width) => new(B(hex), width)
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            d.DrawRoundedRectangle(B("#0A0E17"), null, new Rect(0, 0, 256, 256), 56, 56);
            d.DrawLine(P("#334155", 16), new(52, 78), new(128, 78));
            d.DrawLine(P("#334155", 16), new(52, 118), new(102, 118));
            d.DrawGeometry(null, P("#00E5FF", 26), Geometry.Parse("M56,150 L102,196 L208,76"));
            d.DrawGeometry(B("#00E5FF"), null, Geometry.Parse("M212,50 L230,86 L196,74 Z"));
        }
        group.Freeze();
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
