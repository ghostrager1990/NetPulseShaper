using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace NetPulseShaper.UI.Controls
{
    public class NetworkGraphControl : FrameworkElement
    {
        public static readonly DependencyProperty DownloadPointsProperty =
            DependencyProperty.Register(
                nameof(DownloadPoints),
                typeof(IEnumerable<double>),
                typeof(NetworkGraphControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnPointsChanged));

        public static readonly DependencyProperty UploadPointsProperty =
            DependencyProperty.Register(
                nameof(UploadPoints),
                typeof(IEnumerable<double>),
                typeof(NetworkGraphControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnPointsChanged));

        public static readonly DependencyProperty DownloadBrushProperty =
            DependencyProperty.Register(
                nameof(DownloadBrush),
                typeof(Brush),
                typeof(NetworkGraphControl),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x00, 0xD2, 0xFF)), FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty UploadBrushProperty =
            DependencyProperty.Register(
                nameof(UploadBrush),
                typeof(Brush),
                typeof(NetworkGraphControl),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0xC0, 0x84, 0xFC)), FrameworkPropertyMetadataOptions.AffectsRender));

        public IEnumerable<double>? DownloadPoints
        {
            get => (IEnumerable<double>?)GetValue(DownloadPointsProperty);
            set => SetValue(DownloadPointsProperty, value);
        }

        public IEnumerable<double>? UploadPoints
        {
            get => (IEnumerable<double>?)GetValue(UploadPointsProperty);
            set => SetValue(UploadPointsProperty, value);
        }

        public Brush DownloadBrush
        {
            get => (Brush)GetValue(DownloadBrushProperty);
            set => SetValue(DownloadBrushProperty, value);
        }

        public Brush UploadBrush
        {
            get => (Brush)GetValue(UploadBrushProperty);
            set => SetValue(UploadBrushProperty, value);
        }

        private static void OnPointsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NetworkGraphControl control)
            {
                control.InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(20, 0x35, 0x4B, 0x70)), 1.0);
            gridPen.Freeze();
            dc.DrawLine(gridPen, new Point(0, h * 0.25), new Point(w, h * 0.25));
            dc.DrawLine(gridPen, new Point(0, h * 0.50), new Point(w, h * 0.50));
            dc.DrawLine(gridPen, new Point(0, h * 0.75), new Point(w, h * 0.75));

            var down = DownloadPoints?.ToArray() ?? Array.Empty<double>();
            var up = UploadPoints?.ToArray() ?? Array.Empty<double>();

            if (down.Length < 2 && up.Length < 2) return;

            double peak = 10.0;
            if (down.Length > 0) peak = Math.Max(peak, down.Max());
            if (up.Length > 0) peak = Math.Max(peak, up.Max());
            double maxVal = peak * 1.35;

            if (down.Length >= 2)
            {
                DrawSmoothGraph(dc, down, maxVal, w, h, DownloadBrush, true);
            }

            if (up.Length >= 2)
            {
                DrawSmoothGraph(dc, up, maxVal, w, h, UploadBrush, false);
            }
        }

        private static void DrawSmoothGraph(DrawingContext dc, double[] points, double maxVal, double w, double h, Brush strokeBrush, bool fillArea)
        {
            var pen = new Pen(strokeBrush, 1.6);
            pen.Freeze();

            double stepX = w / (points.Length - 1);
            var streamGeom = new StreamGeometry();

            using (var ctx = streamGeom.Open())
            {
                double firstY = Math.Clamp(h - (points[0] / maxVal) * (h - 6) - 3, 2, h - 2);
                ctx.BeginFigure(new Point(0, firstY), fillArea, false);

                for (int i = 1; i < points.Length; i++)
                {
                    double x = i * stepX;
                    double y = Math.Clamp(h - (points[i] / maxVal) * (h - 6) - 3, 2, h - 2);
                    ctx.LineTo(new Point(x, y), true, false);
                }

                if (fillArea)
                {
                    ctx.LineTo(new Point(w, h), true, false);
                    ctx.LineTo(new Point(0, h), true, false);
                }
            }

            streamGeom.Freeze();

            if (fillArea)
            {
                var fill = strokeBrush.Clone();
                fill.Opacity = 0.22;
                fill.Freeze();
                dc.DrawGeometry(fill, pen, streamGeom);
            }
            else
            {
                dc.DrawGeometry(null, pen, streamGeom);
            }
        }
    }
}