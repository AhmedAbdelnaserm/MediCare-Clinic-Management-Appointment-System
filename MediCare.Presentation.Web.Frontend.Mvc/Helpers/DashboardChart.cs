using System.Globalization;
using System.Text;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Dashboard;
using Microsoft.AspNetCore.Html;

namespace MediCare.Presentation.Web.Frontend.Mvc.Helpers;

/// <summary>
/// Dependency free SVG charts for the dashboards (no chart library, no CDN).
/// </summary>
public static class DashboardChart
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Smooth line + gradient area chart.</summary>
    public static IHtmlContent LineChart(
        IReadOnlyList<DashboardSeriesPoint> points,
        string accent = "#7c3aed",
        string accent2 = "#a855f7")
    {
        if (points == null || points.Count == 0)
            return HtmlString.Empty;

        const double width = 640;
        const double height = 230;
        const double padLeft = 34;
        const double padRight = 10;
        const double padTop = 14;
        const double padBottom = 26;

        var plotWidth = width - padLeft - padRight;
        var plotHeight = height - padTop - padBottom;

        var maxValue = points.Max(p => p.Value);
        var step = NiceStep(maxValue <= 0 ? 10 : maxValue);
        var top = Math.Max(step * Math.Ceiling(Math.Max(maxValue, 1) / (double)step), step);

        double X(int index) => points.Count == 1
            ? padLeft + plotWidth / 2
            : padLeft + (plotWidth * index / (points.Count - 1));

        double Y(double value) => padTop + plotHeight - (plotHeight * (value / top));

        var coords = points.Select((p, i) => (X: X(i), Y: Y(p.Value))).ToList();

        var line = new StringBuilder();
        line.Append($"M {Fmt(coords[0].X)} {Fmt(coords[0].Y)}");

        for (var i = 1; i < coords.Count; i++)
        {
            var previous = coords[i - 1];
            var current = coords[i];
            var mid = (previous.X + current.X) / 2;

            line.Append($" C {Fmt(mid)} {Fmt(previous.Y)}, {Fmt(mid)} {Fmt(current.Y)}, {Fmt(current.X)} {Fmt(current.Y)}");
        }

        var linePath = line.ToString();
        var areaPath = $"{linePath} L {Fmt(coords[^1].X)} {Fmt(padTop + plotHeight)} L {Fmt(coords[0].X)} {Fmt(padTop + plotHeight)} Z";

        var grid = new StringBuilder();
        const int gridLines = 4;

        for (var i = 0; i <= gridLines; i++)
        {
            var value = top * i / gridLines;
            var y = Y(value);

            grid.Append($"<line x1=\"{Fmt(padLeft)}\" y1=\"{Fmt(y)}\" x2=\"{Fmt(width - padRight)}\" y2=\"{Fmt(y)}\" stroke=\"#eef2f9\" stroke-width=\"1\"/>");
            grid.Append($"<text x=\"{Fmt(padLeft - 8)}\" y=\"{Fmt(y + 3.5)}\" text-anchor=\"end\" font-size=\"9.5\" fill=\"#94a3b8\">{Fmt(Math.Round(value))}</text>");
        }

        var labelEvery = Math.Max(1, (int)Math.Ceiling(points.Count / 6.0));
        var xLabels = new StringBuilder();

        for (var i = 0; i < points.Count; i++)
        {
            if (i % labelEvery != 0 && i != points.Count - 1)
                continue;

            var anchor = i == 0 ? "start" : i == points.Count - 1 ? "end" : "middle";
            xLabels.Append($"<text x=\"{Fmt(coords[i].X)}\" y=\"{Fmt(height - 8)}\" text-anchor=\"{anchor}\" font-size=\"9.5\" fill=\"#94a3b8\">{Encode(points[i].Label)}</text>");
        }

        var dots = new StringBuilder();

        foreach (var (x, y) in coords)
            dots.Append($"<circle cx=\"{Fmt(x)}\" cy=\"{Fmt(y)}\" r=\"3\" fill=\"#fff\" stroke=\"{accent}\" stroke-width=\"2\"/>");

        var svg = $"""
            <svg viewBox="0 0 {Fmt(width)} {Fmt(height)}" role="img" aria-label="Trend chart" preserveAspectRatio="none">
              <defs>
                <linearGradient id="areaGradient" x1="0" y1="0" x2="0" y2="1">
                  <stop offset="0%" stop-color="{accent2}" stop-opacity="0.28"/>
                  <stop offset="100%" stop-color="{accent2}" stop-opacity="0"/>
                </linearGradient>
              </defs>
              {grid}
              <path d="{areaPath}" fill="url(#areaGradient)"/>
              <path d="{linePath}" fill="none" stroke="{accent}" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"/>
              {dots}
              {xLabels}
            </svg>
            """;

        return new HtmlString(svg);
    }

    /// <summary>Donut chart with the total in the middle.</summary>
    public static IHtmlContent Donut(
        IReadOnlyList<DashboardStatusSlice> slices,
        int total,
        string centerLabel = "Total",
        int size = 168)
    {
        const double thickness = 18;
        var radius = (size - thickness) / 2.0;
        var circumference = 2 * Math.PI * radius;
        var center = size / 2.0;

        var sb = new StringBuilder();
        sb.Append($"<svg width=\"{size}\" height=\"{size}\" viewBox=\"0 0 {size} {size}\" role=\"img\" aria-label=\"Status breakdown\">");
        sb.Append($"<circle cx=\"{Fmt(center)}\" cy=\"{Fmt(center)}\" r=\"{Fmt(radius)}\" fill=\"none\" stroke=\"#eef2f9\" stroke-width=\"{Fmt(thickness)}\"/>");

        var offset = 0.0;

        foreach (var slice in slices.Where(s => s.Count > 0))
        {
            var length = circumference * (slice.Percent / 100.0);
            var gap = circumference - length;

            sb.Append($"<circle cx=\"{Fmt(center)}\" cy=\"{Fmt(center)}\" r=\"{Fmt(radius)}\" fill=\"none\" stroke=\"{slice.Color}\" stroke-width=\"{Fmt(thickness)}\" ");
            sb.Append($"stroke-dasharray=\"{Fmt(length)} {Fmt(gap)}\" stroke-dashoffset=\"{Fmt(-offset)}\" stroke-linecap=\"butt\" ");
            sb.Append($"transform=\"rotate(-90 {Fmt(center)} {Fmt(center)})\"/>");

            offset += length;
        }

        sb.Append($"<text x=\"{Fmt(center)}\" y=\"{Fmt(center - 2)}\" text-anchor=\"middle\" font-size=\"22\" font-weight=\"800\" fill=\"#0f172a\">{total.ToString("N0", Inv)}</text>");
        sb.Append($"<text x=\"{Fmt(center)}\" y=\"{Fmt(center + 15)}\" text-anchor=\"middle\" font-size=\"10\" font-weight=\"600\" fill=\"#94a3b8\">{Encode(centerLabel)}</text>");
        sb.Append("</svg>");

        return new HtmlString(sb.ToString());
    }

    /// <summary>Semi circle gauge used for clinic utilization.</summary>
    public static IHtmlContent Gauge(double percent, string accent = "#0f9d94", int width = 210)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        var height = width / 2.0 + 18;
        var radius = width / 2.0 - 12;
        var centerX = width / 2.0;
        var centerY = width / 2.0;
        const double thickness = 16;

        var arcLength = Math.PI * radius;
        var valueLength = arcLength * (clamped / 100.0);
        var track = $"M {Fmt(centerX - radius)} {Fmt(centerY)} A {Fmt(radius)} {Fmt(radius)} 0 0 1 {Fmt(centerX + radius)} {Fmt(centerY)}";

        var svg = $"""
            <svg width="{width}" height="{Fmt(height)}" viewBox="0 0 {width} {Fmt(height)}" role="img" aria-label="Utilization gauge">
              <path d="{track}" fill="none" stroke="#eef2f9" stroke-width="{Fmt(thickness)}" stroke-linecap="round"/>
              <path d="{track}" fill="none" stroke="{accent}" stroke-width="{Fmt(thickness)}" stroke-linecap="round"
                    stroke-dasharray="{Fmt(valueLength)} {Fmt(arcLength)}"/>
              <text x="{Fmt(centerX)}" y="{Fmt(centerY - 14)}" text-anchor="middle" font-size="26" font-weight="800" fill="#0f172a">{Fmt(Math.Round(clamped))}%</text>
              <text x="{Fmt(centerX)}" y="{Fmt(centerY + 6)}" text-anchor="middle" font-size="10.5" font-weight="600" fill="#94a3b8">Utilization</text>
            </svg>
            """;

        return new HtmlString(svg);
    }

    private static int NiceStep(int max)
    {
        if (max <= 5) return 1;
        if (max <= 20) return 5;
        if (max <= 50) return 10;
        if (max <= 200) return 50;
        if (max <= 500) return 100;
        if (max <= 2000) return 500;
        if (max <= 5000) return 1000;

        return (int)Math.Pow(10, Math.Floor(Math.Log10(max)));
    }

    private static string Fmt(double value) => value.ToString("0.##", Inv);

    private static string Encode(string value) =>
        System.Net.WebUtility.HtmlEncode(value ?? string.Empty);
}
