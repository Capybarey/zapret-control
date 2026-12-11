using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ZapretControlCenter
{
    public sealed class EffectsOverlay
    {
        private sealed class Particle
        {
            public FrameworkElement Element;
            public double BaseX;
            public double Y;
            public double Speed;
            public double Sway;
            public double Phase;
            public double Rotation;
            public double RotationSpeed;
            public double Drift;
            public double Margin;
        }

        private sealed class Lamp
        {
            public FrameworkElement Element;
            public Ellipse Halo;
            public Ellipse Bulb;
            public ScaleTransform HaloScale;
            public RotateTransform Sway;
            public double Phase;
            public double BaseAngle;
        }

        private sealed class GarlandPumpkin
        {
            public FrameworkElement Element;
            public double Phase;
            public double BaseAngle;
        }

        private readonly Canvas _canvas;
        private readonly Window _window;
        private readonly Random _random = new Random();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly List<Lamp> _lamps = new List<Lamp>();
        private readonly List<GarlandPumpkin> _pumpkins = new List<GarlandPumpkin>();
        private static readonly Dictionary<string, BitmapImage> _images = new Dictionary<string, BitmapImage>();
        private DispatcherTimer _frameTimer;
        private string _effect = "none";
        private double _time;
        private double _width;
        private double _height;
        private double _lastSeconds;
        private bool _hooked;

        public EffectsOverlay(Canvas canvas)
        {
            _canvas = canvas;
            _window = Window.GetWindow(canvas);
            _canvas.SizeChanged += delegate { OnSizeChanged(); };
            if (_window != null)
            {
                _window.StateChanged += delegate { UpdateRenderingState(); };
                _window.IsVisibleChanged += delegate { UpdateRenderingState(); };
            }
        }

        public string CurrentEffect
        {
            get { return _effect; }
        }

        public void SetEffect(string effect)
        {
            string key = String.IsNullOrEmpty(effect) ? "none" : effect.ToLowerInvariant();
            _effect = key;
            Unhook();

            _particles.Clear();
            _lamps.Clear();
            _pumpkins.Clear();
            _canvas.Children.Clear();
            _time = 0;
            _width = _canvas.ActualWidth > 1 ? _canvas.ActualWidth : 1200;
            _height = _canvas.ActualHeight > 1 ? _canvas.ActualHeight : 800;

            switch (key)
            {
                case "snow":
                    BuildSnow(24);
                    break;
                case "newyear":
                    BuildSnow(18);
                    BuildGarland();
                    break;
                case "halloween":
                    BuildLeaves(12);
                    BuildPumpkinGarland();
                    break;
                case "rain":
                    BuildRain(28);
                    break;
            }

            if (key == "none")
                return;
            if (Program.SuppressAnimations || !SystemParameters.ClientAreaAnimation)
            {
                PlaceParticles();
                return;
            }

            SeedAbove();
            UpdateRenderingState();
        }

        private void SeedAbove()
        {
            foreach (Particle particle in _particles)
            {
                particle.Y = -_random.NextDouble() * _height;
                Canvas.SetTop(particle.Element, particle.Y);
            }
        }

        private void Unhook()
        {
            if (_frameTimer != null)
                _frameTimer.Stop();
            _hooked = false;
        }

        private void UpdateRenderingState()
        {
            bool visible = _window == null || (_window.IsVisible && _window.WindowState != WindowState.Minimized);
            bool animate = visible && !Program.SuppressAnimations && SystemParameters.ClientAreaAnimation
                && !String.Equals(_effect, "none", StringComparison.OrdinalIgnoreCase);

            if (!animate)
            {
                Unhook();
                return;
            }

            if (_hooked)
            {
                if (_frameTimer != null)
                    _frameTimer.Interval = FrameInterval();
                return;
            }

            if (_frameTimer == null)
            {
                _frameTimer = new DispatcherTimer(DispatcherPriority.Render);
                _frameTimer.Tick += OnFrameTick;
            }
            _frameTimer.Interval = FrameInterval();
            _lastSeconds = _clock.Elapsed.TotalSeconds;
            _frameTimer.Start();
            _hooked = true;
        }

        private TimeSpan FrameInterval()
        {
            return _effect == "rain" || _effect == "halloween"
                ? TimeSpan.FromMilliseconds(1000.0 / 60.0)
                : TimeSpan.FromMilliseconds(1000.0 / 30.0);
        }

        private void OnFrameTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double delta = now - _lastSeconds;
            _lastSeconds = now;
            if (delta <= 0)
                return;
            if (delta > 0.1)
                delta = 0.1;
            Update(delta);
        }

        private void OnSizeChanged()
        {
            double width = _canvas.ActualWidth;
            double height = _canvas.ActualHeight;
            if (width < 1 || height < 1)
                return;
            _width = width;
            _height = height;

            if (_effect == "newyear")
            {
                foreach (Lamp lamp in _lamps)
                    _canvas.Children.Remove(lamp.Element);
                _lamps.Clear();
                BuildGarland();
            }
            else if (_effect == "halloween")
            {
                foreach (GarlandPumpkin pumpkin in _pumpkins)
                    _canvas.Children.Remove(pumpkin.Element);
                _pumpkins.Clear();
                BuildPumpkinGarland();
            }

            foreach (Particle particle in _particles)
            {
                if (particle.BaseX > _width)
                    particle.BaseX = _random.NextDouble() * _width;
            }
        }

        private void Update(double delta)
        {
            _time += delta;

            foreach (Particle particle in _particles)
            {
                particle.Y += particle.Speed * delta;
                particle.Rotation += particle.RotationSpeed * delta;

                double x = particle.BaseX + Math.Sin(_time * 1.5 + particle.Phase) * particle.Sway;
                if (particle.Drift != 0)
                    x += particle.Y * particle.Drift;

                if (particle.Y > _height + particle.Margin)
                {
                    particle.Y = -particle.Margin - _random.NextDouble() * 60;
                    double margin = particle.Sway + 44;
                    double max = _width - margin;
                    particle.BaseX = max > margin ? margin + _random.NextDouble() * (max - margin) : _width / 2;
                }

                Canvas.SetLeft(particle.Element, x);
                Canvas.SetTop(particle.Element, particle.Y);

                var rotate = particle.Element.RenderTransform as RotateTransform;
                if (rotate != null)
                    rotate.Angle = particle.Rotation;
            }

            foreach (Lamp lamp in _lamps)
            {
                double pulse = 0.5 + 0.5 * Math.Sin(_time * 2.4 + lamp.Phase);
                lamp.Halo.Opacity = 0.14 + 0.56 * pulse;
                if (lamp.HaloScale != null)
                {
                    double scale = 0.78 + 0.38 * pulse;
                    lamp.HaloScale.ScaleX = scale;
                    lamp.HaloScale.ScaleY = scale;
                }
                lamp.Bulb.Opacity = 0.72 + 0.28 * pulse;
                if (lamp.Sway != null)
                    lamp.Sway.Angle = lamp.BaseAngle + Math.Sin(_time * 1.1 + lamp.Phase) * 3.5;
            }

            foreach (GarlandPumpkin pumpkin in _pumpkins)
            {
                var rotate = pumpkin.Element.RenderTransform as RotateTransform;
                if (rotate != null)
                    rotate.Angle = pumpkin.BaseAngle + Math.Sin(_time * 1.15 + pumpkin.Phase) * 5.0;
            }
        }

        private void PlaceParticles()
        {
            foreach (Particle particle in _particles)
            {
                particle.Y = _random.NextDouble() * _height;
                Canvas.SetLeft(particle.Element, particle.BaseX);
                Canvas.SetTop(particle.Element, particle.Y);
            }
            foreach (Lamp lamp in _lamps)
            {
                lamp.Halo.Opacity = 0.4;
                lamp.Bulb.Opacity = 0.92;
            }
        }

        private void BuildSnow(int count)
        {
            bool light = IsLightBackground();
            for (int i = 0; i < count; i++)
            {
                double size = 7.0 + _random.NextDouble() * 6.0;
                Color flakeColor = light
                    ? Color.FromRgb(0x76, 0x8A, 0xB7)
                    : (i % 3 == 0 ? Color.FromRgb(0xC4, 0xB5, 0xFD) : Color.FromRgb(0xB8, 0xE9, 0xFF));
                Canvas flake = CreateSnowflake(size, flakeColor);
                flake.Opacity = light ? 0.24 + _random.NextDouble() * 0.16 : 0.18 + _random.NextDouble() * 0.22;
                flake.RenderTransform = new RotateTransform(_random.NextDouble() * 360, size / 2, size / 2);
                flake.RenderTransformOrigin = new Point(0.5, 0.5);

                AddParticle(flake, new Particle
                {
                    Element = flake,
                    BaseX = _random.NextDouble() * _width,
                    Y = _random.NextDouble() * _height,
                    Speed = 18 + _random.NextDouble() * 30,
                    Sway = 7 + _random.NextDouble() * 16,
                    Phase = _random.NextDouble() * Math.PI * 2,
                    Rotation = 0,
                    RotationSpeed = -10 + _random.NextDouble() * 20,
                    Drift = 0,
                    Margin = 10
                });
            }
        }

        private static Canvas CreateSnowflake(double size, Color color)
        {
            double center = size / 2;
            double radius = size * 0.39;
            double branchLength = size * 0.14;
            var geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                for (int arm = 0; arm < 6; arm++)
                {
                    double angle = arm * Math.PI / 3 - Math.PI / 2;
                    double dx = Math.Cos(angle);
                    double dy = Math.Sin(angle);
                    context.BeginFigure(new Point(center, center), false, false);
                    context.LineTo(new Point(center + dx * radius, center + dy * radius), true, false);

                    double branchX = center + dx * radius * 0.60;
                    double branchY = center + dy * radius * 0.60;
                    double backAngleA = angle + Math.PI - 0.72;
                    double backAngleB = angle + Math.PI + 0.72;
                    context.BeginFigure(new Point(branchX, branchY), false, false);
                    context.LineTo(new Point(branchX + Math.Cos(backAngleA) * branchLength,
                        branchY + Math.Sin(backAngleA) * branchLength), true, false);
                    context.BeginFigure(new Point(branchX, branchY), false, false);
                    context.LineTo(new Point(branchX + Math.Cos(backAngleB) * branchLength,
                        branchY + Math.Sin(backAngleB) * branchLength), true, false);
                }
            }
            geometry.Freeze();

            var root = new Canvas { Width = size, Height = size, IsHitTestVisible = false };
            var haloBrush = new RadialGradientBrush();
            haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(42, color.R, color.G, color.B), 0));
            haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
            root.Children.Add(new Ellipse { Width = size, Height = size, Fill = haloBrush, IsHitTestVisible = false });

            root.Children.Add(new Path
            {
                Data = geometry,
                Stroke = new SolidColorBrush(Color.FromArgb(230, color.R, color.G, color.B)),
                StrokeThickness = Math.Max(0.65, size * 0.075),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            });
            root.Children.Add(new Ellipse
            {
                Width = Math.Max(1.0, size * 0.12),
                Height = Math.Max(1.0, size * 0.12),
                Fill = new SolidColorBrush(Colors.White),
                Opacity = 0.78,
                IsHitTestVisible = false
            });
            Canvas.SetLeft(root.Children[root.Children.Count - 1], center - size * 0.06);
            Canvas.SetTop(root.Children[root.Children.Count - 1], center - size * 0.06);
            return root;
        }

        private void BuildRain(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var dropBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0.5, 0),
                    EndPoint = new Point(0.5, 1)
                };
                dropBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0xC8, 0xE8, 0xFF), 0));
                dropBrush.GradientStops.Add(new GradientStop(Color.FromArgb(115, 0xC8, 0xE8, 0xFF), 0.32));
                dropBrush.GradientStops.Add(new GradientStop(Color.FromArgb(68, 0x9C, 0xD6, 0xF5), 0.76));
                dropBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0x9C, 0xD6, 0xF5), 1));

                double angle = 10 + _random.NextDouble() * 5;
                var drop = new Rectangle
                {
                    Width = 1.1 + _random.NextDouble() * 0.7,
                    Height = 15 + _random.NextDouble() * 13,
                    RadiusX = 1,
                    RadiusY = 1,
                    Fill = dropBrush,
                    Opacity = 0.62 + _random.NextDouble() * 0.24,
                    RenderTransform = new RotateTransform(angle, 0.5, 0.5),
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
                drop.IsHitTestVisible = false;

                AddParticle(drop, new Particle
                {
                    Element = drop,
                    BaseX = _random.NextDouble() * _width,
                    Y = _random.NextDouble() * _height,
                    Speed = 280 + _random.NextDouble() * 150,
                    Sway = 1 + _random.NextDouble() * 2.5,
                    Phase = _random.NextDouble() * Math.PI * 2,
                    Rotation = 0,
                    RotationSpeed = 0,
                    Drift = 0.065,
                    Margin = 32
                });
            }
        }

        private void BuildLeaves(int count)
        {
            for (int i = 0; i < count; i++)
            {
                double size = 24 + _random.NextDouble() * 14;
                string name = "leaf_" + _random.Next(1, 14).ToString("00") + ".png";
                BitmapImage source = LoadImage(name);
                FrameworkElement leaf;

                if (source != null)
                {
                    var image = new Image
                    {
                        Source = source,
                        Width = size,
                        Height = size,
                        Stretch = Stretch.Uniform,
                        Opacity = 0.72 + _random.NextDouble() * 0.25,
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        IsHitTestVisible = false
                    };
                    image.RenderTransform = new RotateTransform(0, size / 2, size / 2);
                    RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                    leaf = image;
                }
                else
                {
                    var fallback = new Ellipse
                    {
                        Width = size * 0.8,
                        Height = size,
                        Fill = new SolidColorBrush(Color.FromRgb(0xE8, 0x86, 0x2B)),
                        Opacity = 0.8,
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        IsHitTestVisible = false
                    };
                    fallback.RenderTransform = new RotateTransform(0, size * 0.4, size * 0.5);
                    leaf = fallback;
                }

                AddParticle(leaf, new Particle
                {
                    Element = leaf,
                    BaseX = _random.NextDouble() * _width,
                    Y = _random.NextDouble() * _height,
                    Speed = 34 + _random.NextDouble() * 44,
                    Sway = 24 + _random.NextDouble() * 34,
                    Phase = _random.NextDouble() * Math.PI * 2,
                    Rotation = _random.NextDouble() * 360,
                    RotationSpeed = -70 + _random.NextDouble() * 140,
                    Drift = 0,
                    Margin = 40
                });
            }
        }

        private void BuildPumpkinGarland()
        {
            var wire = new Polyline
            {
                Stroke = new SolidColorBrush(Color.FromArgb(110, 0x6B, 0x55, 0x3A)),
                StrokeThickness = 1.4,
                IsHitTestVisible = false
            };

            int count = Math.Max(6, (int)(_width / 118));
            for (int i = 0; i <= count; i++)
            {
                double x = i * (_width / count);
                double y = 2 + Math.Sin(i * 0.55) * 3;
                wire.Points.Add(new Point(x, y));
            }
            _canvas.Children.Add(wire);

            for (int i = 0; i < count; i++)
            {
                double x = (i + 0.5) * (_width / count);
                double y = 2 + Math.Sin((i + 0.5) * 0.55) * 3;
                double size = 19 + _random.NextDouble() * 6;
                BitmapImage source = LoadImage("pumpkin_" + _random.Next(1, 12).ToString("00") + ".png");
                FrameworkElement pumpkin;
                if (source != null)
                {
                    pumpkin = new Image
                    {
                        Source = source,
                        Width = size,
                        Height = size,
                        Stretch = Stretch.Uniform,
                        Opacity = 0.96,
                        IsHitTestVisible = false,
                        RenderTransformOrigin = new Point(0.5, 0.1)
                    };
                    RenderOptions.SetBitmapScalingMode((Image)pumpkin, BitmapScalingMode.HighQuality);
                }
                else
                {
                    pumpkin = CreatePumpkin(size, true);
                    pumpkin.IsHitTestVisible = false;
                    pumpkin.RenderTransformOrigin = new Point(0.5, 0.1);
                }
                double baseAngle = -6 + _random.NextDouble() * 12;
                pumpkin.RenderTransform = new RotateTransform(baseAngle, size / 2, size * 0.1);

                Canvas.SetLeft(pumpkin, x - size / 2);
                Canvas.SetTop(pumpkin, y - 2);
                _canvas.Children.Add(pumpkin);
                _pumpkins.Add(new GarlandPumpkin
                {
                    Element = pumpkin,
                    Phase = i * 0.8 + _random.NextDouble(),
                    BaseAngle = baseAngle
                });
            }
        }

        private static FrameworkElement CreatePumpkin(double size, bool face)
        {
            var canvas = new Canvas { Width = size, Height = size * 0.92 };

            AddPumpkinLobe(canvas, size * 0.02, size * 0.24, size * 0.34, size * 0.58, "#C25A10");
            AddPumpkinLobe(canvas, size * 0.64, size * 0.24, size * 0.34, size * 0.58, "#C25A10");
            AddPumpkinLobe(canvas, size * 0.18, size * 0.16, size * 0.64, size * 0.70, "#F08A24");
            AddPumpkinLobe(canvas, size * 0.38, size * 0.16, size * 0.24, size * 0.70, "#F7A03A");

            var stem = new Rectangle
            {
                Width = size * 0.09,
                Height = size * 0.16,
                Fill = new SolidColorBrush(Color.FromRgb(0x4C, 0x76, 0x2A)),
                RadiusX = 2,
                RadiusY = 2
            };
            Canvas.SetLeft(stem, size * 0.455);
            Canvas.SetTop(stem, size * 0.02);
            canvas.Children.Add(stem);

            if (face)
            {
                double eyeSize = size * 0.10;
                double eyeY = size * 0.42;
                AddEye(canvas, size * 0.34, eyeY, eyeSize, size * 0.11);
                AddEye(canvas, size * 0.56, eyeY, eyeSize, size * 0.11);

                var mouth = new Polyline
                {
                    Stroke = new SolidColorBrush(Color.FromRgb(0x6B, 0x2E, 0x0B)),
                    StrokeThickness = Math.Max(1.2, size * 0.035),
                    StrokeLineJoin = PenLineJoin.Round,
                    IsHitTestVisible = false
                };
                mouth.Points.Add(new Point(size * 0.32, size * 0.66));
                mouth.Points.Add(new Point(size * 0.41, size * 0.72));
                mouth.Points.Add(new Point(size * 0.50, size * 0.66));
                mouth.Points.Add(new Point(size * 0.59, size * 0.72));
                mouth.Points.Add(new Point(size * 0.68, size * 0.66));
                canvas.Children.Add(mouth);
            }

            return canvas;
        }

        private static void AddEye(Canvas canvas, double left, double top, double width, double height)
        {
            var eye = new Polygon
            {
                Fill = new SolidColorBrush(Color.FromRgb(0x4A, 0x1E, 0x06)),
                Points = new PointCollection
                {
                    new Point(left, top + height),
                    new Point(left + width, top + height),
                    new Point(left + width / 2, top)
                },
                IsHitTestVisible = false
            };
            canvas.Children.Add(eye);
        }

        private static void AddPumpkinLobe(Canvas canvas, double left, double top, double width, double height, string color)
        {
            var lobe = new Ellipse
            {
                Width = width,
                Height = height,
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color))
            };
            Canvas.SetLeft(lobe, left);
            Canvas.SetTop(lobe, top);
            canvas.Children.Add(lobe);
        }

        private void BuildGarland()
        {
            double width = _width;
            double waves = 3.0;
            double waveHeight = 5.5;

            var glow = new Polyline
            {
                Stroke = new SolidColorBrush(Color.FromArgb(26, 0x9C, 0xB8, 0xFF)),
                StrokeThickness = 4.5,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            };
            var wire = new Polyline
            {
                Stroke = new SolidColorBrush(Color.FromArgb(150, 0x6A, 0x77, 0x92)),
                StrokeThickness = 1.3,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            };

            for (double x = 0; x <= width + 0.5; x += 4)
            {
                double y = 6 + Math.Sin(x / width * Math.PI * 2 * waves) * waveHeight;
                glow.Points.Add(new Point(x, y));
                wire.Points.Add(new Point(x, y));
            }

            string[] colors = { "#FF4D5A", "#FFC94D", "#4DD88A", "#4DA6FF", "#C77DFF", "#FF8A4D" };
            int count = Math.Max(6, (int)(width / 72));
            for (int i = 0; i < count; i++)
            {
                double x = (i + 0.5) * (width / count);
                double y = 6 + Math.Sin(x / width * Math.PI * 2 * waves) * waveHeight;
                Color color = (Color)ColorConverter.ConvertFromString(colors[i % colors.Length]);
                Lamp lamp = CreateLamp(color, i);
                Canvas.SetLeft(lamp.Element, x - 11);
                Canvas.SetTop(lamp.Element, y + 1);
                _canvas.Children.Add(lamp.Element);
                _lamps.Add(lamp);
            }

            _canvas.Children.Add(glow);
            _canvas.Children.Add(wire);
        }

        private Lamp CreateLamp(Color color, int index)
        {
            var root = new Canvas { Width = 22, Height = 27, IsHitTestVisible = false };

            var haloBrush = new RadialGradientBrush();
            haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(150, color.R, color.G, color.B), 0));
            haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(64, color.R, color.G, color.B), 0.55));
            haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
            var halo = new Ellipse
            {
                Width = 20,
                Height = 20,
                Fill = haloBrush,
                Opacity = 0.4,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(halo, 1);
            Canvas.SetTop(halo, 2);
            var haloScale = new ScaleTransform(1, 1, 11, 12);
            halo.RenderTransform = haloScale;
            root.Children.Add(halo);

            var cap = new Rectangle
            {
                Width = 5,
                Height = 3.2,
                Fill = new SolidColorBrush(Color.FromRgb(0x8C, 0x93, 0xA3)),
                RadiusX = 1,
                RadiusY = 1,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(cap, 8.5);
            Canvas.SetTop(cap, 2);
            root.Children.Add(cap);

            var bulbBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0.25, 0),
                EndPoint = new Point(0.75, 1)
            };
            bulbBrush.GradientStops.Add(new GradientStop(ThemeManager.Mix(color, Colors.White, 0.65), 0));
            bulbBrush.GradientStops.Add(new GradientStop(color, 0.55));
            bulbBrush.GradientStops.Add(new GradientStop(ThemeManager.Mix(color, Colors.Black, 0.35), 1));
            var bulb = new Ellipse
            {
                Width = 9,
                Height = 12,
                Fill = bulbBrush,
                Opacity = 0.92,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(bulb, 6.5);
            Canvas.SetTop(bulb, 4);
            root.Children.Add(bulb);

            var shine = new Ellipse
            {
                Width = 3,
                Height = 4,
                Fill = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(shine, 8);
            Canvas.SetTop(shine, 6);
            root.Children.Add(shine);

            double baseAngle = -4 + _random.NextDouble() * 8;
            var sway = new RotateTransform(baseAngle, 11, 3);
            root.RenderTransform = sway;

            return new Lamp
            {
                Element = root,
                Halo = halo,
                Bulb = bulb,
                HaloScale = haloScale,
                Sway = sway,
                Phase = index * 0.7 + _random.NextDouble() * 0.5,
                BaseAngle = baseAngle
            };
        }

        private void AddParticle(FrameworkElement element, Particle particle)
        {
            double margin = particle.Sway + 44;
            double max = _width - margin;
            if (max > margin)
            {
                if (particle.BaseX < margin)
                    particle.BaseX = margin;
                if (particle.BaseX > max)
                    particle.BaseX = max;
            }
            Canvas.SetLeft(element, particle.BaseX);
            Canvas.SetTop(element, particle.Y);
            _canvas.Children.Add(element);
            _particles.Add(particle);
        }

        private static BitmapImage LoadImage(string name)
        {
            BitmapImage cached;
            if (_images.TryGetValue(name, out cached))
                return cached;
            try
            {
                using (System.IO.Stream stream = Program.Assembly.GetManifestResourceStream("assets/" + name))
                {
                    if (stream == null)
                        return null;
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    _images[name] = image;
                    return image;
                }
            }
            catch
            {
                return null;
            }
        }

        private static bool IsLightBackground()
        {
            try
            {
                if (Application.Current == null)
                    return false;
                var brush = Application.Current.TryFindResource("WindowBgBrush") as SolidColorBrush;
                return brush != null && ThemeManager.Luma(brush.Color) > 0.55;
            }
            catch
            {
                return false;
            }
        }
    }
}
