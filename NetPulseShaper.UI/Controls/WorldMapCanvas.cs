using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NetPulseShaper.UI.Models;

namespace NetPulseShaper.UI.Controls
{
    public class WorldMapCanvas : Canvas
    {
        private static readonly List<List<Point>> LandPolygons = new();
        private static readonly SolidColorBrush BgBrush = CreateFrozenBrush(0xFF, 0x0A, 0x0E, 0x18);
        private static readonly Pen GridPen = CreateFrozenPen(0x14, 0x35, 0x4B, 0x70, 1.0);
        private static readonly SolidColorBrush LandBrush = CreateFrozenBrush(0x37, 0x24, 0x33, 0x4A);
        private static readonly Pen LandPen = CreateFrozenPen(0x78, 0x3B, 0x52, 0x78, 1.0);
        private static readonly Pen GlowPen = CreateFrozenPen(0x28, 0x00, 0xD2, 0xFF, 4.5);
        private static readonly SolidColorBrush LabelBgBrush = CreateFrozenBrush(0xDC, 0x0F, 0x14, 0x22);
        private static readonly Typeface LabelTypeface = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Pen CreateFrozenPen(byte a, byte r, byte g, byte b, double thickness)
        {
            var pen = new Pen(CreateFrozenBrush(a, r, g, b), thickness);
            pen.Freeze();
            return pen;
        }

        static WorldMapCanvas()
        {
            LoadGeoJsonLandmass();
        }

        private static void LoadGeoJsonLandmass()
        {
            try
            {
                var uri = new Uri("pack://application:,,,/NetPulseShaper;component/Assets/world_map_dark.json", UriKind.Absolute);
                var streamInfo = Application.GetResourceStream(uri);
                if (streamInfo == null) return;

                using var reader = new StreamReader(streamInfo.Stream);
                string json = reader.ReadToEnd();

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (!root.TryGetProperty("features", out var features)) return;

                foreach (var feature in features.EnumerateArray())
                {
                    if (!feature.TryGetProperty("geometry", out var geometry)) continue;
                    string type = geometry.GetProperty("type").GetString() ?? "";
                    var coords = geometry.GetProperty("coordinates");

                    if (type == "Polygon")
                    {
                        foreach (var ring in coords.EnumerateArray())
                        {
                            AddRing(ring);
                        }
                    }
                    else if (type == "MultiPolygon")
                    {
                        foreach (var poly in coords.EnumerateArray())
                        {
                            foreach (var ring in poly.EnumerateArray())
                            {
                                AddRing(ring);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static void AddRing(JsonElement ring)
        {
            var polyPoints = new List<Point>();
            foreach (var pt in ring.EnumerateArray())
            {
                double lon = pt[0].GetDouble();
                double lat = pt[1].GetDouble();
                polyPoints.Add(new Point(lon, lat));
            }
            if (polyPoints.Count > 2)
            {
                LandPolygons.Add(polyPoints);
            }
        }

        public static readonly DependencyProperty RouteDataProperty =
            DependencyProperty.Register(
                nameof(RouteData),
                typeof(NetworkRouteInfo),
                typeof(WorldMapCanvas),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty AccentBrushProperty =
            DependencyProperty.Register(
                nameof(AccentBrush),
                typeof(Brush),
                typeof(WorldMapCanvas),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x00, 0xD2, 0xFF)), FrameworkPropertyMetadataOptions.AffectsRender));

        public NetworkRouteInfo? RouteData
        {
            get => (NetworkRouteInfo?)GetValue(RouteDataProperty);
            set => SetValue(RouteDataProperty, value);
        }

        public Brush AccentBrush
        {
            get => (Brush)GetValue(AccentBrushProperty);
            set => SetValue(AccentBrushProperty, value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            dc.DrawRectangle(BgBrush, null, new Rect(0, 0, w, h));

            for (int lon = -180; lon <= 180; lon += 60)
            {
                double x = GeoToCanvas(0, lon, w, h).X;
                dc.DrawLine(GridPen, new Point(x, 0), new Point(x, h));
            }
            for (int lat = -60; lat <= 60; lat += 30)
            {
                double y = GeoToCanvas(lat, 0, w, h).Y;
                dc.DrawLine(GridPen, new Point(0, y), new Point(w, y));
            }

            foreach (var ring in LandPolygons)
            {
                var geom = new StreamGeometry();
                using (var ctx = geom.Open())
                {
                    var startPt = GeoToCanvas(ring[0].Y, ring[0].X, w, h);
                    ctx.BeginFigure(startPt, true, true);

                    for (int i = 1; i < ring.Count; i++)
                    {
                        ctx.LineTo(GeoToCanvas(ring[i].Y, ring[i].X, w, h), true, false);
                    }
                }
                geom.Freeze();
                dc.DrawGeometry(LandBrush, LandPen, geom);
            }

            if (RouteData?.Hops == null || RouteData.Hops.Count < 2) return;

            var points = new List<Point>();
            foreach (var hop in RouteData.Hops)
            {
                points.Add(GeoToCanvas(hop.Latitude, hop.Longitude, w, h));
            }

            var penRoute = new Pen(AccentBrush, 1.8) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) };
            penRoute.Freeze();

            for (int i = 0; i < points.Count - 1; i++)
            {
                var p1 = points[i];
                var p2 = points[i + 1];

                double midX = (p1.X + p2.X) / 2.0;
                double arcHeight = Math.Max(20.0, Math.Abs(p1.X - p2.X) * 0.12);
                double midY = Math.Min(p1.Y, p2.Y) - arcHeight;

                var geom = new PathGeometry();
                var fig = new PathFigure { StartPoint = p1, IsClosed = false };
                fig.Segments.Add(new QuadraticBezierSegment(new Point(midX, midY), p2, true));
                geom.Figures.Add(fig);
                geom.Freeze();

                dc.DrawGeometry(null, GlowPen, geom);
                dc.DrawGeometry(null, penRoute, geom);
            }

            for (int i = 0; i < points.Count; i++)
            {
                var pt = points[i];
                bool isTarget = (i == points.Count - 1);
                var pinColor = isTarget
                    ? Color.FromRgb(0xEF, 0x44, 0x44)
                    : (i == 0 ? Color.FromRgb(0x22, 0xC5, 0x5E) : Color.FromRgb(0x00, 0xD2, 0xFF));

                var pinBrush = new SolidColorBrush(pinColor);
                var glowBrush = new SolidColorBrush(Color.FromArgb(60, pinColor.R, pinColor.G, pinColor.B));
                pinBrush.Freeze();
                glowBrush.Freeze();

                dc.DrawEllipse(glowBrush, null, pt, 8.0, 8.0);
                dc.DrawEllipse(pinBrush, null, pt, 3.5, 3.5);

                string labelText = i == 0 ? "Local Host" : (isTarget ? (RouteData.Organization ?? "Target AS") : $"Hop {i + 1}");

                var formattedText = new FormattedText(
                    labelText,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    LabelTypeface,
                    10.0,
                    Brushes.White,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);

                var labelRect = new Rect(pt.X - (formattedText.Width / 2) - 5, pt.Y - 22, formattedText.Width + 10, formattedText.Height + 2);
                dc.DrawRoundedRectangle(LabelBgBrush, new Pen(pinBrush, 0.8), labelRect, 3, 3);
                dc.DrawText(formattedText, new Point(pt.X - (formattedText.Width / 2), pt.Y - 21));
            }
        }

        private static Point GeoToCanvas(double lat, double lon, double w, double h)
        {
            double x = (lon + 180.0) * (w / 360.0);
            double y = (90.0 - lat) * (h / 180.0);
            return new Point(Math.Clamp(x, 10, w - 10), Math.Clamp(y, 15, h - 15));
        }
    }
}