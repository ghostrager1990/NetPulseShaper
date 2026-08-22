using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace NetPulseShaper.UI.Controls
{
    public class SparklineControl : FrameworkElement
    {
        public static readonly DependencyProperty PointsProperty =
            DependencyProperty.Register(
                nameof(Points),
                typeof(IReadOnlyList<double>),
                typeof(SparklineControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty StrokeBrushProperty =
            DependencyProperty.Register(
                nameof(StrokeBrush),
                typeof(Brush),
                typeof(SparklineControl),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0, 210, 255)), FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty FillBrushProperty =
            DependencyProperty.Register(
                nameof(FillBrush),
                typeof(Brush),
                typeof(SparklineControl),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(40, 0, 210, 255)), FrameworkPropertyMetadataOptions.AffectsRender));

        public IReadOnlyList<double>? Points
        {
            get => (IReadOnlyList<double>?)GetValue(PointsProperty);
            set => SetValue(PointsProperty, value);
        }

        public Brush StrokeBrush
        {
            get => (Brush)GetValue(StrokeBrushProperty);
            set => SetValue(StrokeBrushProperty, value);
        }

        public Brush FillBrush
        {
            get => (Brush)GetValue(FillBrushProperty);
            set => SetValue(FillBrushProperty, value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            var pts = Points?.ToArray() ?? Array.Empty<double>();

            // Fallback: If empty, draw a faint baseline directly
            if (pts.Length < 2)
            {
                var faintPen = new Pen(new SolidColorBrush(Color.FromArgb(30, 0x00, 0xD2, 0xFF)), 1.0);
                faintPen.Freeze();
                dc.DrawLine(faintPen, new Point(0, h - 2), new Point(w, h - 2));
                return;
            }

            double maxVal = Math.Max(5.0, pts.Max());
            double stepX = w / (pts.Length - 1);

            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                double startY = Math.Clamp(h - (pts[0] / maxVal) * (h - 4) - 2, 2, h - 2);
                ctx.BeginFigure(new Point(0, startY), FillBrush != null, false);

                for (int i = 1; i < pts.Length; i++)
                {
                    double x = i * stepX;
                    double y = Math.Clamp(h - (pts[i] / maxVal) * (h - 4) - 2, 2, h - 2);
                    ctx.LineTo(new Point(x, y), true, false);
                }

                if (FillBrush != null)
                {
                    ctx.LineTo(new Point(w, h), true, false);
                    ctx.LineTo(new Point(0, h), true, false);
                }
            }

            geom.Freeze();

            var stroke = StrokeBrush ?? new SolidColorBrush(Color.FromRgb(0x00, 0xD2, 0xFF));
            var pen = new Pen(stroke, 1.4);
            pen.Freeze();

            dc.DrawGeometry(FillBrush, pen, geom);
        }
    }
}