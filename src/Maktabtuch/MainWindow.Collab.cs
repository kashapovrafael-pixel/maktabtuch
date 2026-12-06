using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Maktabtuch.Quiz;

namespace Maktabtuch
{
    /// <summary>Совместная доска: ученики видят записи учителя на своих устройствах и рисуют вместе с ним.</summary>
    public partial class MainWindow
    {
        private BoardServer? _collab;
        private StrokeCollection? _collabStrokes;
        private readonly ConditionalWeakTable<Stroke, object> _strokeIds = new();
        private int _nextStrokeId;
        private DispatcherTimer? _collabTimer;
        private readonly Dictionary<Stroke, string> _studentSids = new();

        private void ShowCollab()
        {
            if (!RequireFull()) return;
            if (_collab != null) { ShowToast(Loc.T("collab")); return; }
            var server = new BoardServer();
            try { server.Start(); }
            catch (Exception ex) { ShowToast(Loc.T("serverError") + " " + ex.Message); return; }
            _collab = server;
            server.StrokeReceived += s => Dispatcher.BeginInvoke(() => AddStudentStroke(s));
            CollabResync();

            _collabTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _collabTimer.Tick += (_, _) =>
            {
                if (_collab == null) return;
                if (!ReferenceEquals(Ink.Strokes, _collabStrokes)) CollabResync();
                else _collab.SetAspect(BoardAspect());
            };
            _collabTimer.Start();

            // Панель с QR-кодом
            var panel = new StackPanel { Width = 520, Margin = new Thickness(18) };
            panel.Children.Add(new TextBlock { Text = Loc.T("collab"), Foreground = Brushes.White, FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
            panel.Children.Add(new JoinPanel(() => server.Url, 260, Loc.T("collabHint"), server.Port));
            var count = new TextBlock { Foreground = Brushes.White, FontSize = 18, Margin = new Thickness(0, 12, 0, 0) };
            panel.Children.Add(count);
            var allow = new CheckBox { Content = Loc.T("collabAllowDraw"), IsChecked = true, Foreground = Brushes.White, FontSize = 18, Margin = new Thickness(0, 10, 0, 0) };
            allow.Checked += (_, _) => server.AllowDraw = true;
            allow.Unchecked += (_, _) => server.AllowDraw = false;
            panel.Children.Add(allow);
            var countTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            countTimer.Tick += (_, _) => count.Text = string.Format(Loc.T("collabStudents"), server.Connected);
            countTimer.Start();
            count.Text = string.Format(Loc.T("collabStudents"), 0);

            var body = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xF0, 0x20, 0x24, 0x2B)),
                CornerRadius = new CornerRadius(26),
                Child = panel
            };
            AddWidget(body, () => { countTimer.Stop(); StopCollab(); });
        }

        private void StopCollab()
        {
            _collabTimer?.Stop();
            _collabTimer = null;
            if (_collabStrokes != null) _collabStrokes.StrokesChanged -= Collab_StrokesChanged;
            _collabStrokes = null;
            _collab?.Dispose();
            _collab = null;
        }

        private double BoardAspect() =>
            BoardHost.ActualWidth > 10 && BoardHost.ActualHeight > 10 ? BoardHost.ActualWidth / BoardHost.ActualHeight : 16.0 / 9;

        /// <summary>Отправить ученикам всю текущую страницу (после смены страницы).</summary>
        private void CollabResync()
        {
            if (_collab == null) return;
            if (_collabStrokes != null) _collabStrokes.StrokesChanged -= Collab_StrokesChanged;
            _collabStrokes = Ink.Strokes;
            _collabStrokes.StrokesChanged += Collab_StrokesChanged;
            _collab.Reset(BoardAspect(), _collabStrokes.Select(s => ToShared(s)).ToList());
        }

        private void Collab_StrokesChanged(object? sender, StrokeCollectionChangedEventArgs e)
        {
            if (_collab == null) return;
            foreach (var s in e.Removed) if (_strokeIds.TryGetValue(s, out var id)) _collab.Remove((int)id);
            foreach (var s in e.Added)
            {
                var shared = ToShared(s);
                if (_studentSids.Remove(s, out var sid)) shared.Sid = sid;
                _collab.Add(shared);
            }
        }

        private SharedStroke ToShared(Stroke s)
        {
            if (!_strokeIds.TryGetValue(s, out var idObj))
            {
                idObj = ++_nextStrokeId;
                _strokeIds.Add(s, idObj);
            }
            double w = Math.Max(1, BoardHost.ActualWidth), h = Math.Max(1, BoardHost.ActualHeight);
            // Сглаженная линия ручки: берём точки кривой, чтобы на телефоне она выглядела так же
            var pts = s.DrawingAttributes.FitToCurve ? s.GetBezierStylusPoints() : s.StylusPoints;
            var list = new List<int>(pts.Count * 2);
            int lx = -100000, ly = -100000;
            foreach (var p in pts)
            {
                int x = (int)Math.Round(Math.Clamp(p.X / w, -0.2, 1.2) * 10000), y = (int)Math.Round(Math.Clamp(p.Y / h, -0.2, 1.2) * 10000);
                if (Math.Abs(x - lx) + Math.Abs(y - ly) < 6) continue;
                list.Add(x); list.Add(y);
                lx = x; ly = y;
                if (list.Count >= 4000) break;
            }
            var c = s.DrawingAttributes.Color;
            return new SharedStroke
            {
                Id = (int)idObj,
                P = list.ToArray(),
                C = $"#{c.R:X2}{c.G:X2}{c.B:X2}",
                W = s.DrawingAttributes.Width / w * 10000,
                H = s.DrawingAttributes.IsHighlighter || c.A < 200
            };
        }

        private void AddStudentStroke(SharedStroke s)
        {
            if (_collab == null) return;
            double w = BoardHost.ActualWidth, h = BoardHost.ActualHeight;
            var pts = new StylusPointCollection();
            for (int i = 0; i + 1 < s.P.Length; i += 2) pts.Add(new StylusPoint(s.P[i] / 10000.0 * w, s.P[i + 1] / 10000.0 * h));
            if (pts.Count == 0) return;
            if (pts.Count == 1) pts.Add(new StylusPoint(pts[0].X + 0.3, pts[0].Y + 0.3));
            Color color;
            try { color = (Color)ColorConverter.ConvertFromString(s.C); } catch { color = Colors.Black; }
            double width = Math.Max(1, s.W / 10000 * w);
            var stroke = new Stroke(pts, new DrawingAttributes { Color = color, Width = width, Height = width, FitToCurve = true, IgnorePressure = true });
            if (s.Sid != null) _studentSids[stroke] = s.Sid;
            Ink.Strokes.Add(stroke);
        }
    }
}
