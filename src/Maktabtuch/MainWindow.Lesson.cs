using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Maktabtuch.Quiz;
using Maktabtuch.ThreeD;

namespace Maktabtuch
{
    /// <summary>Тесты, 3D, шаблоны уроков, инструменты-виджеты, копирование, автосохранение и экспорт в PDF.</summary>
    public partial class MainWindow
    {
        // =====================================================================
        //  Тесты и 3D
        // =====================================================================

        private void ShowTests()
        {
            CommitTextEditing();
            new QuizWindow { Owner = this }.ShowDialog();
        }

        /// <summary>Снимки окна для проверки на сборочном сервере (--screenshot папка): доска с линейкой и моделью, меню, обе темы.</summary>
        public async Task CaptureScreensAsync(string dir)
        {
            Directory.CreateDirectory(dir);
            await Task.Delay(1000);
            AddWidget(WidgetFactory.Ruler(), null, true);
            AddWidget(WidgetFactory.Protractor(), null, true);
            if (MakeModelItem(new MktModel { Key = "mAnimalCell", X = 120, Y = 60, W = 460, H = 420 }) is UIElement item)
            {
                ModelsLayer.Children.Add(item);
                if (item is Model3DItem mi) mi.ShowControls();
            }
            var games = new Games.GamesWindow { Owner = this };
            games.Show();
            await Task.Delay(800);
            SaveVisual((FrameworkElement)games.Content, Path.Combine(dir, "games-setup.png"));
            int gi = 0;
            foreach (var (game, players) in new[] { ("gMath", 2), ("gCount", 3), ("gOdd", 4), ("gLetter", 2), ("gSequence", 3), ("gCompare", 2), ("gAlgebra", 2), ("gPhys", 3), ("gChem", 4) })
            {
                games.StartForPreview(game, players);
                await Task.Delay(500);
                SaveVisual((FrameworkElement)games.Content, Path.Combine(dir, $"game-{++gi}-{game}.png"));
            }
            games.ShowCharactersForPreview(4);
            await Task.Delay(400);
            SaveVisual((FrameworkElement)games.Content, Path.Combine(dir, "game-characters.png"));
            games.SetThemeForPreview("basket");
            games.StartForPreview("gMath", 3);
            await Task.Delay(400);
            SaveVisual((FrameworkElement)games.Content, Path.Combine(dir, "game-basket.png"));
            var custom = new Games.CustomGame { Id = "previewtest", Title = "Столицы", Template = "quiz", Text = Loc.T("gEx_quiz") + "\nСтолица Франции = Париж | Лион" };
            games.StartCustomForPreview(custom, "race", 4);
            await Task.Delay(400);
            SaveVisual((FrameworkElement)games.Content, Path.Combine(dir, "game-race.png"));
            // Маленький экран (ноутбук 1366×768 с панелью задач): вопросы и ответы должны помещаться
            games.Left = 0; games.Top = 0; games.Width = 1366; games.Height = 720;
            games.StartCustomForPreview(custom, "race", 4);
            await Task.Delay(500);
            SaveVisual((FrameworkElement)games.Content, Path.Combine(dir, "game-small-race.png"));
            games.SetThemeForPreview("basket");
            games.StartForPreview("gMath", 4);
            await Task.Delay(500);
            SaveVisual((FrameworkElement)games.Content, Path.Combine(dir, "game-small-basket.png"));
            Games.CustomGames.Delete(custom);
            games.Close();
            var editor = new Games.GameEditorWindow(new Games.CustomGame { Template = "sort", Text = Loc.T("gEx_sort") }) { Owner = this };
            editor.Show();
            await Task.Delay(600);
            SaveVisual((FrameworkElement)editor.Content, Path.Combine(dir, "game-editor.png"));
            editor.Close();
            var mathWidget = WidgetFactory.MathExample(this);
            AddWidget(mathWidget.view, null);
            var calc = WidgetFactory.Calculator();
            AddWidget(calc.view, null);
            ShowCompass();
            if (ToolsLayer.Children.OfType<CompassWidget>().LastOrDefault() is CompassWidget cw)
            {
                cw.PlaceAt(new Point(BoardHost.ActualWidth * 0.7, BoardHost.ActualHeight * 0.55));
                cw.DrawArcForPreview(0, 4.2);
            }
            Theme.Apply("light"); // окна должны читаться и в светлой теме
            {
                var tw = BuildTemplatesWindow(_ => { }, out _);
                tw.Owner = this;
                tw.Show();
                await Task.Delay(700);
                SaveVisual((FrameworkElement)tw.Content, Path.Combine(dir, "templates.png"));
                tw.Close();
                var log = new StringBuilder();
                foreach (var t in Templates())
                {
                    File.AppendAllText(Path.Combine(dir, "trace.txt"), $"template {t.Key}\n");
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    ApplyTemplate(t);
                    await Task.Delay(300);
                    log.AppendLine($"{t.Key}: {sw.ElapsedMilliseconds} ms, pages {_pages.Count}");
                    File.WriteAllText(Path.Combine(dir, "templates.txt"), log.ToString());
                }
                SaveVisual(RootGrid, Path.Combine(dir, "template-last.png"));
                GoToPage(1);
                ShowPagesPanel();
                await Task.Delay(700);
                if (_lastMenu?.Child is FrameworkElement pm) SaveVisual(pm, Path.Combine(dir, "pages-panel.png"));
                if (_lastMenu != null) _lastMenu.IsOpen = false;
                Settings.Current.Favorites = "compass,calculator,ruler";
                RebuildFavorites();
                ShowToolsMenu();
                await Task.Delay(700);
                if (_lastMenu?.Child is FrameworkElement tm) SaveVisual(tm, Path.Combine(dir, "tools-menu.png"));
                if (_lastMenu != null) _lastMenu.IsOpen = false;
            }
            var lic = new Licensing.LicenseWindow();
            lic.Show();
            await Task.Delay(600);
            SaveVisual((FrameworkElement)lic.Content, Path.Combine(dir, "license-window.png"));
            lic.Close();
            ShowCollab();
            Ink.Strokes.Add(new System.Windows.Ink.Stroke(new System.Windows.Input.StylusPointCollection(Enumerable.Range(0, 30).Select(i => new Point(700 + i * 12, 600 + 40 * Math.Sin(i / 4.0))))));
            await Task.Delay(500);
            if (_collab != null)
            {
                using var http = new System.Net.Http.HttpClient();
                try
                {
                    File.WriteAllText(Path.Combine(dir, "collab-page.txt"), (await http.GetStringAsync($"http://127.0.0.1:{_collab.Port}/")).Length + " bytes\n" +
                        await http.GetStringAsync($"http://127.0.0.1:{_collab.Port}/api/board?since=0&cid=test"));
                    await http.PostAsync($"http://127.0.0.1:{_collab.Port}/api/draw", new System.Net.Http.StringContent("{\"p\":[1000,1000,3000,2000,5000,1000],\"c\":\"#E53935\",\"w\":40,\"sid\":\"t1\"}"));
                    await Task.Delay(500);
                    File.AppendAllText(Path.Combine(dir, "collab-page.txt"), "\n---\n" + await http.GetStringAsync($"http://127.0.0.1:{_collab.Port}/api/board?since=0&cid=test"));
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "collab-page.txt"), ex.ToString()); }
            }
            if (_collab != null && Quiz.RemoteTunnel.Available)
            {
                // Проверка доступа из дома: туннель и запрос к доске через интернет
                using var tunnel = new Quiz.RemoteTunnel();
                var (u, err) = await tunnel.StartAsync(_collab.Port);
                string result = $"url={u} err={err}\n";
                if (u != null)
                {
                    using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) };
                    for (int i = 0; i < 4; i++)
                    {
                        try { var body = await http.GetStringAsync(u + "/api/board?since=0&cid=remote"); result += "ok " + body.Length + " bytes\n"; break; }
                        catch (Exception ex) { result += "try " + i + ": " + ex.Message + "\n"; await Task.Delay(3000); }
                    }
                }
                File.WriteAllText(Path.Combine(dir, "remote.txt"), result);
            }
            var quiz = new QuizWindow { Owner = this };
            quiz.Show();
            await Task.Delay(800);
            SaveVisual((FrameworkElement)quiz.Content, Path.Combine(dir, "tests-window.png"));
            File.WriteAllText(Path.Combine(dir, "tests-size.txt"), $"{quiz.ActualWidth}x{quiz.ActualHeight} of {SystemParameters.WorkArea.Width}x{SystemParameters.WorkArea.Height}");
            quiz.Close();

            foreach (var theme in new[] { "dark", "light" })
            {
                Theme.Apply(theme);
                SetTool(Tool.Pen);
                await Task.Delay(600);
                SaveVisual(RootGrid, Path.Combine(dir, $"board-{theme}.png"));
                ShowMainMenu();
                await Task.Delay(800);
                if (_lastMenu?.Child is FrameworkElement menu) SaveVisual(menu, Path.Combine(dir, $"menu-{theme}.png"));
                if (_lastMenu != null) _lastMenu.IsOpen = false;
            }
            // Проверка распознавания: «1» и «0», нарисованные программно
            var test = new List<System.Windows.Ink.Stroke>
            {
                new(new System.Windows.Input.StylusPointCollection(Enumerable.Range(0, 20).Select(i => new Point(100, 100 + i * 5))))
            };
            test.Add(new System.Windows.Ink.Stroke(new System.Windows.Input.StylusPointCollection(Enumerable.Range(0, 41).Select(i =>
                new Point(180 + 30 * Math.Sin(i * Math.PI / 20), 150 - 50 * Math.Cos(i * Math.PI / 20))))));
            string recognized;
            try { recognized = string.Join(" | ", await RecognizeAsync(test) ?? new List<string> { "(no recognizer)" }); }
            catch (Exception ex) { recognized = "error: " + ex.Message; }
            File.WriteAllText(Path.Combine(dir, "recognizers.txt"), RecognizerNames() + "\n---\n" + recognized);
        }

        private static void SaveVisual(FrameworkElement v, string path)
        {
            int w = Math.Max(1, (int)v.ActualWidth), h = Math.Max(1, (int)v.ActualHeight);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var bg = new DrawingVisual();
            using (var dc = bg.RenderOpen()) dc.DrawRectangle(Brushes.Gray, null, new Rect(0, 0, w, h));
            rtb.Render(bg);
            rtb.Render(v);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
        }

        /// <summary>
        /// 3D-модели лежат над рисунком только в режиме выделения (их можно двигать и вращать).
        /// В режимах ручки, маркера и ластика слой моделей уходит под рисунок, чтобы делать пометки поверх модели.
        /// </summary>
        private void PlaceModelsLayer(bool onTop)
        {
            var host = BoardHost.Children;
            int now = host.IndexOf(ModelsLayer);
            if (onTop ? now == host.IndexOf(ToolsLayer) - 1 : now == host.IndexOf(Ink) - 1) return;
            host.Remove(ModelsLayer);
            host.Insert(onTop ? host.IndexOf(ToolsLayer) : host.IndexOf(Ink), ModelsLayer);
        }

        /// <summary>Открыт файл .mktgame (игра учителя): добавляем и показываем окно игр.</summary>
        public void OpenGameFile(string path)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var w = new Games.GamesWindow { Owner = this };
                w.Loaded += (_, _) => w.ImportFile(path);
                w.ShowDialog();
            }), DispatcherPriority.ApplicationIdle);
        }

        /// <summary>Открыт файл .mkttest (с флешки): добавляем тест и показываем окно тестов.</summary>
        public void OpenTestFile(string path)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var w = new QuizWindow { Owner = this };
                w.Loaded += (_, _) => w.ImportFile(path);
                w.ShowDialog();
            }), DispatcherPriority.ApplicationIdle);
        }

        private void Show3D()
        {
            CommitTextEditing();
            var w = new Model3DWindow { Owner = this };
            w.ShowDialog();
            if (w.Snapshot != null) InsertImageBytes(w.Snapshot);
            if (w.Result != null)
            {
                var m = w.Result;
                m.X = Math.Max(10, (BoardHost.ActualWidth - m.W) / 2);
                m.Y = Math.Max(10, (BoardHost.ActualHeight - m.H) / 2);
                if (MakeModelItem(m) is UIElement item)
                {
                    ModelsLayer.Children.Add(item);
                    PushUndo(new ElementAction(ModelsLayer.Children, item, true));
                    SetTool(Tool.Select);
                    ShowToast(Loc.T("modelsDrawHint"));
                }
            }
        }

        /// <summary>Создаёт живую 3D-модель для страницы и подключает удаление и отметку изменений.</summary>
        public UIElement? MakeModelItem(MktModel m)
        {
            var item = Model3DItem.FromMkt(m);
            if (item == null) return null;
            item.DeleteRequested += it =>
            {
                if (!ModelsLayer.Children.Contains(it)) return;
                ModelsLayer.Children.Remove(it);
                PushUndo(new ElementAction(ModelsLayer.Children, it, false));
            };
            item.Changed += MarkDirty;
            return item;
        }

        // =====================================================================
        //  Виджеты: линейка, транспортир, секундомер, случайный ученик, кубики
        // =====================================================================

        private void AddWidget(FrameworkElement body, Action? stop, bool rotatable = false)
        {
            FloatingWidget? w = null;
            w = new FloatingWidget(body, rotatable, () =>
            {
                stop?.Invoke();
                ToolsLayer.Children.Remove(w);
            });
            ToolsLayer.Children.Add(w);
            w.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            // Широкая линейка на небольшом экране: уменьшаем, чтобы помещалась целиком
            if (rotatable && BoardHost.ActualWidth > 0 && w.DesiredSize.Width > BoardHost.ActualWidth * 0.9)
                w.SetScale(BoardHost.ActualWidth * 0.9 / w.DesiredSize.Width);
            double x = Math.Max(10, (BoardHost.ActualWidth - w.DesiredSize.Width) / 2);
            double y = Math.Max(10, (BoardHost.ActualHeight - w.DesiredSize.Height) / 2);
            w.PlaceAt(x + ToolsLayer.Children.Count * 20, y + ToolsLayer.Children.Count * 20);
            if (ToolsLayer.Children.Count == 1) ShowToast(Loc.T("toolsHint"));
        }

        // =====================================================================
        //  Черчение по линейке и транспортиру: линия ручки притягивается к краю
        // =====================================================================

        private void SnapStrokeToTools(System.Windows.Ink.Stroke s)
        {
            var pts = s.StylusPoints.Select(p => (Point)p).ToList();
            if (pts.Count < 2) return;
            foreach (var w in ToolsLayer.Children.OfType<FloatingWidget>())
            {
                var snap = w.Snap;
                if (snap == null) continue;
                GeneralTransform t;
                try { t = w.Body.TransformToVisual(Ink); } catch { continue; }
                double tol = 30;
                foreach (var (a0, b0) in snap.Lines)
                {
                    var line = SnapLine(pts, t.Transform(a0), t.Transform(b0), tol);
                    if (line != null) { s.StylusPoints = new StylusPointCollection(line); return; }
                }
                if (snap.ArcCenter is Point c0)
                {
                    var c = t.Transform(c0);
                    double r = (t.Transform(new Point(c0.X + snap.ArcRadius, c0.Y)) - c).Length;
                    var arc = SnapArc(pts, c, r, tol);
                    if (arc != null) { s.StylusPoints = new StylusPointCollection(arc); return; }
                }
            }
        }

        private static List<Point>? SnapLine(List<Point> pts, Point a, Point b, double tol)
        {
            var d = b - a;
            double len = d.Length;
            if (len < 1) return null;
            d /= len;
            double tMin = double.MaxValue, tMax = double.MinValue;
            foreach (var p in pts)
            {
                var v = p - a;
                double along = v.X * d.X + v.Y * d.Y;
                double perp = Math.Abs(v.X * d.Y - v.Y * d.X);
                if (perp > tol || along < -tol || along > len + tol) return null;
                tMin = Math.Min(tMin, along);
                tMax = Math.Max(tMax, along);
            }
            if (tMax - tMin < 12) return null;
            tMin = Math.Max(0, tMin); tMax = Math.Min(len, tMax);
            // Начало и конец берём в порядке рисования
            var first = pts[0] - a;
            bool forward = first.X * d.X + first.Y * d.Y <= (tMin + tMax) / 2;
            var p1 = a + d * (forward ? tMin : tMax);
            var p2 = a + d * (forward ? tMax : tMin);
            return new List<Point> { p1, p2 };
        }

        private static List<Point>? SnapArc(List<Point> pts, Point c, double r, double tol)
        {
            double prev = 0, total = 0, start = 0, min = 0, max = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var v = pts[i] - c;
                if (Math.Abs(v.Length - r) > tol) return null;
                double a = Math.Atan2(v.Y, v.X);
                if (i == 0) { start = prev = a; continue; }
                double da = a - prev;
                if (da > Math.PI) da -= 2 * Math.PI;
                if (da < -Math.PI) da += 2 * Math.PI;
                total += da;
                prev = a;
                min = Math.Min(min, total);
                max = Math.Max(max, total);
            }
            if ((max - min) * r < 12) return null;
            double from = start, to = start + total;
            int n = Math.Max(8, (int)(Math.Abs(to - from) * r / 4));
            var res = new List<Point>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                double a = from + (to - from) * i / n;
                res.Add(new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)));
            }
            return res;
        }

        // =====================================================================
        //  Копия выделенного
        // =====================================================================

        private void DuplicateSelection()
        {
            var strokes = Ink.GetSelectedStrokes();
            var elements = Ink.GetSelectedElements().ToList();
            if (strokes.Count == 0 && elements.Count == 0) return;
            FlushBatch();
            _batch = new CompositeAction();
            var copies = strokes.Clone();
            var m = Matrix.Identity;
            m.Translate(30, 30);
            copies.Transform(m, false);
            if (copies.Count > 0) Ink.Strokes.Add(copies);
            var newElements = new List<UIElement>();
            foreach (var el in elements)
            {
                UIElement? copy = null;
                double x = InkCanvas.GetLeft(el) + 30, y = InkCanvas.GetTop(el) + 30;
                if (el is TextBox tb)
                    copy = MakeTextBox(new MktText
                    {
                        X = x, Y = y,
                        Width = double.IsNaN(tb.Width) ? 0 : tb.Width,
                        Text = tb.Text,
                        Color = (tb.Foreground as SolidColorBrush)?.Color.ToString() ?? "#FF000000",
                        Size = tb.FontSize
                    });
                else if (el is Image img && img.Tag is byte[] bytes)
                    copy = MakeImage(new MktImage { X = x, Y = y, W = img.Width, H = img.Height }, bytes, img.Source as BitmapSource);
                if (copy == null) continue;
                Ink.Children.Add(copy);
                _batch.Actions.Add(new ElementAction(Ink.Children, copy, true));
                newElements.Add(copy);
            }
            FlushBatch();
            Ink.Select(copies, newElements);
        }

        // =====================================================================
        //  Шаблоны уроков
        // =====================================================================

        private record LessonTemplate(string Key, string DescKey, string Glyph, Func<double, double, List<BoardPage>> Build);

        private List<LessonTemplate> Templates() => new()
        {
            new("tplNewTopic", "tplNewTopicD", "", (w, h) => new()
            {
                TitlePage(w, h, Loc.T("tTitle")),
                ListPage(Loc.T("tGoals"), new[] { Loc.T("tGoal1"), Loc.T("tGoal2"), "3. …" }),
                HeadPage(Loc.T("tTheory"), BoardBackground.Lines),
                HeadPage(Loc.T("tExample"), BoardBackground.Grid),
                ListPage(Loc.T("tQuestions"), new[] { "1. …?", "2. …?", "3. …?" }),
                ListPage(Loc.T("tSummary"), new[] { "• …", "• …" }, Loc.T("tHomework"), h),
            }),
            new("tplRevision", "tplRevisionD", "", (w, h) => new()
            {
                ListPage(Loc.T("tWarmup"), new[] { "1. …", "2. …", "3. …" }),
                CardsPage(w, h),
                ColumnsPage(w, h, Loc.T("tSort"), Loc.T("tGroupA"), Loc.T("tGroupB")),
                MatchPage(w, h),
            }),
            new("tplGame", "tplGameD", "", (w, h) => new()
            {
                ListPage(Loc.T("tGaps"), new[] { "1. ______ …", "2. … ______ …", "3. ______ …" }),
                ColumnsPage(w, h, Loc.T("tTF"), Loc.T("true"), Loc.T("false")),
                ColumnsPage(w, h, Loc.T("tTeams"), Loc.T("tTeam1"), Loc.T("tTeam2")),
            }),
            new("tplMath", "tplMathD", "", (w, h) => new()
            {
                HeadPage(Loc.T("tCoord"), BoardBackground.Coord),
                HeadPage(Loc.T("tGraph"), BoardBackground.Coord),
                ListPage(Loc.T("tProblems"), new[] { "1. …", "2. …" }, bg: BoardBackground.Grid),
            }),
            new("tplMusic", "tplMusicD", "", (w, h) => new()
            {
                HeadPage(Loc.T("tStaff"), BoardBackground.Music),
                HeadPage(Loc.T("tStaff"), BoardBackground.Music),
                HeadPage(Loc.T("tStaff"), BoardBackground.Music),
            }),
            new("tplReflection", "tplReflectionD", "", (w, h) => new()
            {
                ListPage(Loc.T("tProject"), new[] { "1. …", "2. …", "3. …" }),
                HeadPage(Loc.T("tLearned"), BoardBackground.Dots),
                HeadPage(Loc.T("tHard"), BoardBackground.Dots),
            }),
        };

        private static readonly Color TemplateInk = Color.FromRgb(0x1C, 0x2A, 0x3D);
        private static readonly Color TemplateAccent = Color.FromRgb(0x16, 0x65, 0xC0);

        private BoardPage HeadPage(string heading, BoardBackground bg = BoardBackground.White)
        {
            var p = new BoardPage { Background = bg };
            p.Elements.Add(MakeTextBox(new MktText { X = 60, Y = 30, Text = heading, Size = 48, Color = TemplateAccent.ToString() }));
            return p;
        }

        private BoardPage TitlePage(double w, double h, string text)
        {
            var p = new BoardPage();
            p.Elements.Add(MakeTextBox(new MktText { X = w * 0.12, Y = h * 0.36, Text = text, Size = 72, Color = TemplateAccent.ToString() }));
            p.Elements.Add(MakeTextBox(new MktText { X = w * 0.12, Y = h * 0.36 + 110, Text = DateTime.Now.ToString("dd.MM.yyyy"), Size = 32, Color = TemplateInk.ToString() }));
            return p;
        }

        private BoardPage ListPage(string heading, string[] lines, string? second = null, double h = 0, BoardBackground bg = BoardBackground.White)
        {
            var p = HeadPage(heading, bg);
            for (int i = 0; i < lines.Length; i++)
                p.Elements.Add(MakeTextBox(new MktText { X = 90, Y = 140 + i * 80, Text = lines[i], Size = 36, Color = TemplateInk.ToString() }));
            if (second != null)
                p.Elements.Add(MakeTextBox(new MktText { X = 60, Y = Math.Max(400, h * 0.6), Text = second, Size = 44, Color = TemplateAccent.ToString() }));
            return p;
        }

        private static DrawingAttributes FrameInk() => new() { Color = Color.FromRgb(0x8A, 0x9B, 0xB0), Width = 3, Height = 3, FitToCurve = false };

        private BoardPage ColumnsPage(double w, double h, string heading, string left, string right)
        {
            var p = HeadPage(heading);
            p.Strokes.Add(ShapeBuilder.Build(ShapeKind.Line, new Point(w / 2, 130), new Point(w / 2, h - 40), FrameInk()));
            p.Elements.Add(MakeTextBox(new MktText { X = w * 0.2, Y = 130, Text = left, Size = 40, Color = TemplateInk.ToString() }));
            p.Elements.Add(MakeTextBox(new MktText { X = w * 0.7, Y = 130, Text = right, Size = 40, Color = TemplateInk.ToString() }));
            return p;
        }

        private BoardPage CardsPage(double w, double h)
        {
            var p = HeadPage(Loc.T("tCards"));
            double cw = (w - 200) / 3, ch = Math.Min(220, (h - 220) / 2);
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                {
                    var a = new Point(60 + c * (cw + 40), 140 + r * (ch + 40));
                    p.Strokes.Add(ShapeBuilder.Build(ShapeKind.Rectangle, a, new Point(a.X + cw, a.Y + ch), FrameInk()));
                }
            return p;
        }

        private BoardPage MatchPage(double w, double h)
        {
            var p = HeadPage(Loc.T("tMatch"));
            string[] right = Loc.Lang == "ru" ? new[] { "А", "Б", "В", "Г" } : new[] { "A", "B", "C", "D" };
            for (int i = 0; i < 4; i++)
            {
                double y = 150 + i * Math.Min(120, (h - 200) / 4);
                p.Elements.Add(MakeTextBox(new MktText { X = 90, Y = y, Text = $"{i + 1}. …", Size = 36, Color = TemplateInk.ToString() }));
                p.Elements.Add(MakeTextBox(new MktText { X = w * 0.6, Y = y, Text = $"{right[i]}. …", Size = 36, Color = TemplateInk.ToString() }));
            }
            return p;
        }

        private void ShowTemplates()
        {
            var win = BuildTemplatesWindow(t => { }, out var getChosen);
            win.ShowDialog();
            var chosen = getChosen();
            if (chosen == null || !ConfirmDiscard()) return;
            ApplyTemplate(chosen);
        }

        private void ApplyTemplate(LessonTemplate chosen)
        {
            double w = BoardHost.ActualWidth > 0 ? BoardHost.ActualWidth : 1600, h = BoardHost.ActualHeight > 0 ? BoardHost.ActualHeight : 900;
            ResetDocument(chosen.Build(w, h), null);
            SetTool(Tool.Pen);
        }

        private Window BuildTemplatesWindow(Action<LessonTemplate> _, out Func<LessonTemplate?> getChosen)
        {
            var wa = SystemParameters.WorkArea;
            var win = new Window
            {
                Owner = this,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Background = new SolidColorBrush(Color.FromRgb(0x23, 0x28, 0x30)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C)),
                BorderThickness = new Thickness(1),
                // Без SizeToContent: размер окна задан заранее, чтобы разметка не «качалась»
                Width = Math.Min(1100, wa.Width * 0.92),
                Height = Math.Min(820, wa.Height * 0.9),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Topmost = Topmost
            };
            LessonTemplate? chosen = null;
            getChosen = () => chosen;
            var root = new StackPanel { Margin = new Thickness(24) };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var close = QuizWindow.Danger(QuizWindow.Btn("", Loc.T("close"), () => win.Close(), iconOnly: true));
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock { Text = Loc.T("tplTitle"), Foreground = QuizWindow.Fg, FontSize = 30, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(header);
            var grid = new WrapPanel();
            foreach (var t in Templates())
            {
                var tpl = t;
                var sp = new StackPanel { Width = 280 };
                sp.Children.Add(new TextBlock { Text = t.Glyph, FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 34, Foreground = QuizWindow.Fg, Margin = new Thickness(0, 0, 0, 10) });
                sp.Children.Add(new TextBlock { Text = Loc.T(t.Key), FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = QuizWindow.Fg });
                sp.Children.Add(new TextBlock { Text = Loc.T(t.DescKey), FontSize = 16, Foreground = QuizWindow.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
                var b = new Button
                {
                    Style = (Style)FindResource("ToolButton"),
                    Height = double.NaN, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(18),
                    Background = QuizWindow.CardBg, Content = sp, HorizontalContentAlignment = HorizontalAlignment.Left
                };
                b.Click += (_, _) => { chosen = tpl; win.Close(); };
                grid.Children.Add(b);
            }
            root.Children.Add(grid);
            win.Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly };
            return win;
        }

        // =====================================================================
        //  Автосохранение
        // =====================================================================

        private readonly DispatcherTimer _autosaveTimer = new() { Interval = TimeSpan.FromSeconds(30) };

        private void InitAutosave()
        {
            _autosaveTimer.Tick += (_, _) =>
            {
                if (!_dirty) return;
                try
                {
                    var page = _pages[_current];
                    page.Elements.Clear();
                    page.Elements.AddRange(Ink.Children.Cast<UIElement>());
                    page.Models.Clear();
                    page.Models.AddRange(ModelsLayer.Children.Cast<UIElement>());
                    Autosave.Save(_pages, _filePath);
                }
                catch { /* автосохранение не должно мешать уроку */ }
            };
            _autosaveTimer.Start();
        }

        /// <summary>Открывает урок, который не был сохранён из-за сбоя или выключения панели.</summary>
        public void RecoverAutosave()
        {
            try
            {
                var pages = BoardFile.Load(Autosave.FilePath, MakeTextBox, MakeImage, MakeModelItem);
                var original = Autosave.OriginalPath();
                ResetDocument(pages, original != null && File.Exists(original) ? original : null);
                _dirty = true;
                UpdateTitle();
                ShowToast(Loc.T("recovered"));
            }
            catch
            {
                Autosave.Clear();
            }
        }

        // =====================================================================
        //  Экспорт урока в PDF
        // =====================================================================

        private async Task ExportPdfAsync()
        {
            CommitTextEditing();
            FlushBatch();
            var dlg = new SaveFileDialog
            {
                Filter = Loc.T("pdfFilter"),
                FileName = (_filePath != null ? Path.GetFileNameWithoutExtension(_filePath) : Loc.T("untitled")) + ".pdf",
                DefaultExt = ".pdf",
                AddExtension = true
            };
            if (dlg.ShowDialog(this) != true) return;

            int original = _current;
            var hidden = new List<(UIElement el, Visibility v)>();
            foreach (var el in new UIElement[] { Toast, Curtain, ToolsLayer, TimerPanel })
            {
                hidden.Add((el, el.Visibility));
                el.Visibility = Visibility.Collapsed;
            }
            Ink.Select(new StrokeCollection());
            Cursor = Cursors.Wait;
            try
            {
                var images = new List<(byte[] jpeg, int w, int h)>();
                for (int i = 0; i < _pages.Count; i++)
                {
                    if (i != _current) GoToPage(i);
                    if (_pageRenderTask != null) await _pageRenderTask;
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                    BoardHost.UpdateLayout();
                    int w = (int)Math.Ceiling(BoardHost.ActualWidth), h = (int)Math.Ceiling(BoardHost.ActualHeight);
                    var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(BoardHost);
                    var enc = new JpegBitmapEncoder { QualityLevel = 88 };
                    enc.Frames.Add(BitmapFrame.Create(rtb));
                    using var ms = new MemoryStream();
                    enc.Save(ms);
                    images.Add((ms.ToArray(), w, h));
                }
                SimplePdf.Write(dlg.FileName, images);
                ShowToast(Loc.T("saved"));
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("saveError") + "\n" + ex.Message);
            }
            finally
            {
                foreach (var (el, v) in hidden) el.Visibility = v;
                if (_current != original) GoToPage(original);
                Cursor = null;
            }
        }
    }

    public static class Autosave
    {
        public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Maktabtuch");
        public static string FilePath => Path.Combine(Dir, "autosave.mkt");
        private static string PathFile => Path.Combine(Dir, "autosave.path");

        public static bool Exists => File.Exists(FilePath);

        public static void Save(IList<BoardPage> pages, string? originalPath)
        {
            Directory.CreateDirectory(Dir);
            BoardFile.Save(FilePath, pages);
            File.WriteAllText(PathFile, originalPath ?? "");
        }

        public static string? OriginalPath()
        {
            try { var p = File.ReadAllText(PathFile).Trim(); return p.Length > 0 ? p : null; } catch { return null; }
        }

        public static void Clear()
        {
            try { File.Delete(FilePath); File.Delete(PathFile); } catch { }
        }
    }

    /// <summary>Минимальная запись PDF: каждая страница — JPEG-снимок доски.</summary>
    public static class SimplePdf
    {
        public static void Write(string path, IList<(byte[] jpeg, int w, int h)> pages)
        {
            using var fs = File.Create(path);
            var offsets = new List<long>();
            void W(string s) { var b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); }
            void Obj(int n) { while (offsets.Count < n) offsets.Add(0); offsets[n - 1] = fs.Position; W($"{n} 0 obj\n"); }

            W("%PDF-1.4\n%âãÏÓ\n");
            int count = pages.Count;
            // 1 — каталог, 2 — список страниц, далее по 3 объекта на страницу
            Obj(1); W("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            var kids = string.Join(" ", Enumerable.Range(0, count).Select(i => $"{3 + i * 3} 0 R"));
            Obj(2); W($"<< /Type /Pages /Kids [{kids}] /Count {count} >>\nendobj\n");
            for (int i = 0; i < count; i++)
            {
                var (jpeg, w, h) = pages[i];
                double pw = w * 0.75, ph = h * 0.75;
                int pageObj = 3 + i * 3, contentObj = pageObj + 1, imageObj = pageObj + 2;
                string F(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                Obj(pageObj);
                W($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(pw)} {F(ph)}] /Resources << /XObject << /Im0 {imageObj} 0 R >> >> /Contents {contentObj} 0 R >>\nendobj\n");
                var content = $"q {F(pw)} 0 0 {F(ph)} 0 0 cm /Im0 Do Q\n";
                Obj(contentObj);
                W($"<< /Length {content.Length} >>\nstream\n{content}endstream\nendobj\n");
                Obj(imageObj);
                W($"<< /Type /XObject /Subtype /Image /Width {w} /Height {h} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>\nstream\n");
                fs.Write(jpeg, 0, jpeg.Length);
                W("\nendstream\nendobj\n");
            }
            long xref = fs.Position;
            W($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
            foreach (var o in offsets) W($"{o:D10} 00000 n \n");
            W($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        }
    }
}
