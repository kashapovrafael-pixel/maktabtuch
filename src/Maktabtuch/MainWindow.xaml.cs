using System;
using System.Collections.Generic;
using System.IO;
using Path = System.Windows.Shapes.Path;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace Maktabtuch
{
    public enum Tool { Select, Pen, Highlighter, Eraser, Shape, Text, Recognize, AreaErase, Pencil }

    public partial class MainWindow : Window
    {
        // ---------- Состояние ----------
        private readonly List<BoardPage> _pages = new() { new BoardPage() };
        private int _current;
        private Tool _tool = Tool.Pen;
        private ShapeKind _shape = ShapeKind.Rectangle;

        private Color _penColor = Colors.Black;
        private Color _hlColor = Color.FromRgb(0xFF, 0xEB, 0x3B);
        private double _penWidth = 4;
        private double _pencilWidth = 1.5;
        private Color _pencilColor = Color.FromRgb(0x3A, 0x3D, 0x42);
        /// <summary>Вид линии ручки и карандаша: solid, dash, dot.</summary>
        private string _lineStyle = "solid";
        private static readonly double[] PencilWidths = { 1, 1.5, 2.5, 4 };
        private double _hlWidth = 24;
        private double _eraserSize = 40;
        private bool _eraseWholeStroke;

        private string? _filePath;
        private bool _dirty;
        private bool _suppressUndo;
        private CompositeAction? _batch;
        private bool _fullscreen;
        private WindowState _prevState = WindowState.Maximized;

        private Point _shapeStart;
        private bool _shapeDrawing;

        private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(1.6) };

        // ---------- Кнопки ----------
        private readonly Dictionary<Button, string> _labelKeys = new();
        private readonly Dictionary<Tool, Button> _toolButtons = new();
        private Button _menuBtn = null!, _toolsBtn = null!, _dupBtn = null!;
        private Popup? _lastMenu;
        private Button _undoBtn = null!, _redoBtn = null!, _deleteBtn = null!, _colorBtn = null!, _fullBtn = null!, _shapeBtn = null!;
        private TextBlock _pageLabel = null!;
        private Ellipse _colorSwatch = null!;

        private static readonly Color[] PenColors =
        {
            Colors.Black, Colors.White, Color.FromRgb(0xE5, 0x39, 0x35), Color.FromRgb(0xFB, 0x8C, 0x00),
            Color.FromRgb(0xFD, 0xD8, 0x35), Color.FromRgb(0x43, 0xA0, 0x47), Color.FromRgb(0x03, 0x9B, 0xE5),
            Color.FromRgb(0x1E, 0x3A, 0xA8), Color.FromRgb(0x8E, 0x24, 0xAA), Color.FromRgb(0x6D, 0x4C, 0x41)
        };

        private static readonly Color[] HighlighterColors =
        {
            Color.FromRgb(0xFF, 0xEB, 0x3B), Color.FromRgb(0x76, 0xFF, 0x03), Color.FromRgb(0xFF, 0x40, 0x81),
            Color.FromRgb(0x40, 0xC4, 0xFF), Color.FromRgb(0xFF, 0x91, 0x00)
        };

        private static readonly double[] PenWidths = { 2, 4, 8, 14 };
        private static readonly double[] HighlighterWidths = { 16, 24, 36 };
        private static readonly double[] EraserSizes = { 20, 40, 80 };

        public MainWindow()
        {
            InitializeComponent();
            BuildToolbar();

            Ink.EditingModeInverted = InkCanvasEditingMode.EraseByStroke;
            Ink.PreviewMouseLeftButtonDown += Ink_PreviewDown;
            Ink.PreviewMouseMove += Ink_PreviewMove;
            Ink.PreviewMouseLeftButtonUp += Ink_PreviewUp;
            Ink.PreviewStylusUp += (_, _) => EndGesture();
            Ink.PreviewTouchUp += (_, _) => EndGesture();
            Ink.SelectionChanged += (_, _) => UpdateButtons();
            Ink.StrokeCollected += (_, e) => SnapStrokeToTools(e.Stroke);
            Ink.StrokeCollected += (_, e) => ApplyLineStyle(e.Stroke);
            InitRecognition();
            Ink.SelectionMoved += (_, _) => MarkDirty();
            Ink.SelectionResized += (_, _) => MarkDirty();

            ApplyDock(Settings.Current.Dock);
            RebuildFavorites();
            ApplyIconSize();
            InitCurtain();
            InitTimer();
            InitAutosave();

            _toastTimer.Tick += (_, _) => { Toast.Visibility = Visibility.Collapsed; _toastTimer.Stop(); };

            KeyDown += OnKeyDown;
            BoardHost.SizeChanged += (_, e) =>
            {
                if (Math.Abs(e.NewSize.Height - e.PreviousSize.Height) > 80 && _pages[_current].PdfPath != null)
                    RenderPageImage(_pages[_current]);
            };
            Closing += OnClosing;

            LoadPage(0);
            SetTool(Tool.Pen);
            ApplyLanguage();
        }

        // =====================================================================
        //  Панель инструментов
        // =====================================================================

        private Button MakeButton(string glyph, string key, Action onClick, UIElement? customIcon = null)
        {
            var panel = new StackPanel { Orientation = Orientation.Vertical };
            if (customIcon != null)
            {
                panel.Children.Add(customIcon);
            }
            else
            {
                panel.Children.Add(new TextBlock
                {
                    Text = glyph,
                    FontFamily = (FontFamily)FindResource("IconFont"),
                    FontSize = 28,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            panel.Children.Add(new TextBlock
            {
                FontSize = 14,
                Margin = new Thickness(0, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center
            });
            var b = new Button { Style = (Style)FindResource("ToolButton"), Content = panel };
            b.Click += (_, _) => onClick();
            _labelKeys[b] = key;
            return b;
        }

        private static TextBlock LabelOf(Button b) => (TextBlock)((StackPanel)b.Content).Children[1];

        private readonly List<Border> _separators = new();

        private Border Separator()
        {
            var b = new Border { Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x50)) };
            _separators.Add(b);
            SizeSeparator(b);
            return b;
        }

        private void SizeSeparator(Border b)
        {
            bool vertical = Bar.Orientation == Orientation.Vertical;
            b.Width = vertical ? 60 : 1;
            b.Height = vertical ? 1 : 56;
            b.Margin = vertical ? new Thickness(10, 6, 10, 6) : new Thickness(6, 10, 6, 10);
        }

        private void BuildToolbar()
        {
            Bar.Children.Add(MakeGrip());
            _menuBtn = MakeButton("\uE700", "menu", ShowMainMenu);
            Bar.Children.Add(_menuBtn);

            var tools = new (Tool tool, string glyph, string key)[]
            {
                (Tool.Select, "", "select"),
                (Tool.Pen, "", "pen"),
                (Tool.Pencil, "\uED63", "pencil"),
                (Tool.Highlighter, "", "highlighter"),
                (Tool.Eraser, "", "eraser"),
            };
            foreach (var (tool, glyph, key) in tools)
            {
                var t = tool;
                var b = MakeButton(glyph, key, () => OnToolClicked(t));
                _toolButtons[t] = b;
                Bar.Children.Add(b);
            }

            var shapeIcon = new Path
            {
                Data = Geometry.Parse("M2,14 L12,14 L12,24 L2,24 Z M20,13 A6,6 0 1 1 20,12.99 M8,2 L14,11 L2,11 Z"),
                Stroke = new SolidColorBrush(Color.FromRgb(0xE8, 0xEC, 0xF2)),
                StrokeThickness = 2,
                Width = 30, Height = 28,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            shapeIcon.SetResourceReference(Shape.StrokeProperty, "ThemeFg");
            _shapeBtn = MakeButton("", "shapes", () => OnToolClicked(Tool.Shape), shapeIcon);
            _toolButtons[Tool.Shape] = _shapeBtn;
            Bar.Children.Add(_shapeBtn);

            var textIcon = new TextBlock
            {
                Text = "T",
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily("Georgia"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, -4, 0, 0)
            };
            var recIcon = new TextBlock
            {
                Text = "Aa✎",
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var textBtn = MakeButton("", "text", () => OnToolClicked(Tool.Text), textIcon);
            _toolButtons[Tool.Text] = textBtn;
            Bar.Children.Add(textBtn);
            var recBtn = MakeButton("", "recognize", () => { OnToolClicked(Tool.Recognize); if (_tool == Tool.Recognize) ShowToast(Loc.T("recHint")); }, recIcon);
            _toolButtons[Tool.Recognize] = recBtn;
            Bar.Children.Add(recBtn);

            Bar.Children.Add(Separator());

            _colorSwatch = new Ellipse
            {
                Width = 30, Height = 30,
                Stroke = new SolidColorBrush(Color.FromRgb(0xE8, 0xEC, 0xF2)),
                StrokeThickness = 2,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _colorBtn = MakeButton("", "color", ShowColorPopup, _colorSwatch);
            Bar.Children.Add(_colorBtn);

            _deleteBtn = MakeButton("", "delete", DeleteSelection);
            Bar.Children.Add(_deleteBtn);
            _dupBtn = MakeButton("\uE8C8", "duplicate", DuplicateSelection);
            Bar.Children.Add(_dupBtn);

            Bar.Children.Add(Separator());

            _undoBtn = MakeButton("", "undo", Undo);
            _redoBtn = MakeButton("", "redo", Redo);
            Bar.Children.Add(_undoBtn);
            Bar.Children.Add(_redoBtn);
            Bar.Children.Add(MakeButton("\uE894", "clear", ClearPage));

            Bar.Children.Add(Separator());
            _toolsBtn = MakeButton("\uE90F", "tools", ShowToolsMenu);
            Bar.Children.Add(_toolsBtn);
            Bar.Children.Add(MakeButton("\uE82D", "books", ShowBooks));
            Bar.Children.Add(MakeButton("\uE9D5", "tests", ShowTests));
            Bar.Children.Add(MakeButton("\uE7FC", "games", () => { if (!RequireFull()) return; CommitTextEditing(); new Games.GamesWindow { Owner = this }.ShowDialog(); }));
            Bar.Children.Add(MakeButton("", "models3d", Show3D, new TextBlock { Text = "3D", FontSize = 24, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center }));

            // Страницы
            Bar.Children.Add(MakeButton("", "", () => GoToPage(_current - 1)));
            _pageLabel = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 90,
                TextAlignment = TextAlignment.Center
            };
            // Номер страницы — синяя «таблетка», заметная в любой теме
            var pageBtn = new Button
            {
                Style = (Style)FindResource("ToolButton"), MinWidth = 110, Height = 52, Padding = new Thickness(14, 4, 14, 4),
                Background = new SolidColorBrush(Color.FromRgb(0x15, 0x65, 0xC0)),
                Content = _pageLabel, VerticalAlignment = VerticalAlignment.Center
            };
            _pageBtn = pageBtn;
            pageBtn.Click += (_, _) => ShowPagesPanel();
            Bar.Children.Add(pageBtn);
            Bar.Children.Add(MakeButton("", "", () => GoToPage(_current + 1)));
            Bar.Children.Add(MakeButton("", "addPage", AddPage));
            Bar.Children.Add(Separator());
            _fullBtn = MakeButton("", "fullscreen", ToggleFullscreen);
            Bar.Children.Add(_fullBtn);
        }

        private void ApplyLanguage()
        {
            foreach (var kv in _labelKeys)
            {
                var label = LabelOf(kv.Key);
                label.Text = string.IsNullOrEmpty(kv.Value) ? "" : Loc.T(kv.Value);
                label.Visibility = string.IsNullOrEmpty(kv.Value) ? Visibility.Collapsed : Visibility.Visible;
            }
            LabelOf(_fullBtn).Text = Loc.T(_fullscreen ? "window" : "fullscreen");
            UpdatePageLabel();
            UpdateTitle();
        }

        private void UpdateButtons()
        {
            foreach (var kv in _toolButtons) kv.Value.Tag = kv.Key == _tool || (kv.Key == Tool.Eraser && _tool == Tool.AreaErase) ? "on" : null;
            var page = _pages[_current];
            _undoBtn.IsEnabled = page.UndoStack.Count > 0 || _batch != null;
            _redoBtn.IsEnabled = page.RedoStack.Count > 0;
            bool hasSelection = _tool == Tool.Select &&
                                (Ink.GetSelectedStrokes().Count > 0 || Ink.GetSelectedElements().Count > 0);
            _deleteBtn.Visibility = _tool == Tool.Select ? Visibility.Visible : Visibility.Collapsed;
            _dupBtn.Visibility = _deleteBtn.Visibility;
            _dupBtn.IsEnabled = hasSelection;
            _deleteBtn.IsEnabled = hasSelection;
            _colorBtn.Visibility = _tool == Tool.Select ? Visibility.Collapsed : Visibility.Visible;

            if (_tool == Tool.Eraser)
            {
                _colorSwatch.Fill = Brushes.Transparent;
                _colorSwatch.Width = _colorSwatch.Height = 12 + _eraserSize / 4;
            }
            else
            {
                _colorSwatch.Fill = new SolidColorBrush(_tool == Tool.Highlighter ? _hlColor : _tool == Tool.Pencil ? _pencilColor : _penColor);
                _colorSwatch.Width = _colorSwatch.Height = 30;
            }
        }

        private void UpdatePageLabel() =>
            _pageLabel.Text = $"{Loc.T("page")} {_current + 1} / {_pages.Count}";

        private void UpdateTitle()
        {
            var name = _filePath != null ? IOPath.GetFileNameWithoutExtension(_filePath) : Loc.T("untitled");
            Title = $"{name}{(_dirty ? " *" : "")} — Maktabtuch";
        }

        /// <summary>Сообщение об ошибке поверх доски, без блокировки программы.</summary>
        public void ShowError(string message) => ShowToast("⚠ " + Loc.T("errorShort") + ": " + message);

        /// <summary>Игры, 3D и совместная доска — только в полной версии. Иначе предлагаем ввести ключ.</summary>
        private bool RequireFull()
        {
            if (App.ScreenshotMode || Licensing.LicenseManager.IsFull) return true;
            ShowToast(Loc.T("licProOnly"));
            new Licensing.LicenseWindow { Owner = this }.ShowDialog();
            return Licensing.LicenseManager.IsFull;
        }

        private void ShowToast(string text)
        {
            ToastText.Text = text;
            Toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        // =====================================================================
        //  Инструменты
        // =====================================================================

        private void OnToolClicked(Tool t)
        {
            if (t == Tool.Shape) { SetTool(Tool.Shape); ShowShapePopup(); return; }
            if (_tool == t && t is Tool.Pen or Tool.Pencil or Tool.Highlighter or Tool.Eraser or Tool.Recognize) { ShowColorPopup(); return; }
            SetTool(t);
        }

        private void SetTool(Tool t)
        {
            CommitTextEditing();
            FlushBatch();
            if (_tool == Tool.Recognize && t != Tool.Recognize) FlushRecognition();
            _tool = t;
            if (t != Tool.Select) Ink.Select(new StrokeCollection());
            PlaceModelsLayer(t == Tool.Select);

            switch (t)
            {
                case Tool.Select:
                    Ink.EditingMode = InkCanvasEditingMode.Select;
                    break;
                case Tool.Pencil:
                    // Карандаш: тонкая полупрозрачная линия, чувствительная к нажиму, без сглаживания
                    Ink.DefaultDrawingAttributes = new DrawingAttributes
                    {
                        Color = Color.FromArgb(0xC8, _pencilColor.R, _pencilColor.G, _pencilColor.B),
                        Width = _pencilWidth,
                        Height = _pencilWidth,
                        FitToCurve = false,
                        IgnorePressure = false,
                        StylusTip = StylusTip.Ellipse
                    };
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                case Tool.Pen:
                case Tool.Recognize:
                    Ink.DefaultDrawingAttributes = PenAttributes();
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                case Tool.Highlighter:
                    Ink.DefaultDrawingAttributes = new DrawingAttributes
                    {
                        Color = _hlColor,
                        Width = _hlWidth,
                        Height = _hlWidth,
                        IsHighlighter = true,
                        StylusTip = StylusTip.Rectangle,
                        FitToCurve = true,
                        IgnorePressure = true
                    };
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                case Tool.Eraser:
                    Ink.EraserShape = new EllipseStylusShape(_eraserSize, _eraserSize);
                    Ink.EditingMode = _eraseWholeStroke ? InkCanvasEditingMode.EraseByStroke : InkCanvasEditingMode.EraseByPoint;
                    break;
                case Tool.Shape:
                case Tool.Text:
                case Tool.AreaErase:
                    Ink.EditingMode = InkCanvasEditingMode.None;
                    break;
            }
            Ink.Cursor = t == Tool.Text ? Cursors.IBeam : (t is Tool.Shape or Tool.AreaErase ? Cursors.Cross : null);
            UpdateButtons();
        }

        /// <summary>Пунктир и точки: линию ручки или карандаша режем на короткие штрихи (одно действие отмены).</summary>
        private void ApplyLineStyle(Stroke stroke)
        {
            if (_lineStyle == "solid" || _tool is not (Tool.Pen or Tool.Pencil) || !Ink.Strokes.Contains(stroke)) return;
            double w = Math.Max(1.5, stroke.DrawingAttributes.Width);
            double dashLen = _lineStyle == "dot" ? 0.01 : w * 4 + 8, gap = _lineStyle == "dot" ? w * 2 + 6 : w * 2.5 + 6;
            var pts = stroke.StylusPoints;
            if (pts.Count < 2) return;
            var pieces = new StrokeCollection();
            var cur = new StylusPointCollection(pts.Description);
            bool drawing = true;
            double run = 0;
            cur.Add(pts[0]);
            for (int i = 1; i < pts.Count; i++)
            {
                var a = (Point)pts[i - 1];
                var b = (Point)pts[i];
                double seg = (b - a).Length, pos = 0;
                while (seg - pos > 1e-6)
                {
                    double limit = drawing ? dashLen : gap;
                    double step = Math.Min(limit - run, seg - pos);
                    pos += step;
                    run += step;
                    var p = a + (b - a) * (pos / seg);
                    var sp = new StylusPoint(p.X, p.Y, pts[i].PressureFactor);
                    if (drawing) cur.Add(sp);
                    if (run >= limit - 1e-6)
                    {
                        if (drawing) { pieces.Add(Piece(cur, stroke)); cur = new StylusPointCollection(pts.Description); }
                        else cur.Add(sp);
                        drawing = !drawing;
                        run = 0;
                    }
                }
            }
            if (drawing && cur.Count > 0) pieces.Add(Piece(cur, stroke));
            if (pieces.Count < 2) return;
            _suppressUndo = true;
            try
            {
                Ink.Strokes.Remove(stroke);
                Ink.Strokes.Add(pieces);
            }
            finally { _suppressUndo = false; }
            // Заменяем запись «добавлена линия» на «добавлен пунктир»
            var page = _pages[_current];
            if (page.UndoStack.Count > 0 && _batch == null) page.UndoStack.Pop();
            PushUndo(new StrokesAction(Ink.Strokes, pieces, new StrokeCollection()));
        }

        private static Stroke Piece(StylusPointCollection pts, Stroke original)
        {
            var c = new StylusPointCollection(pts.Description);
            foreach (var sp in pts) c.Add(sp);
            if (c.Count == 1) c.Add(new StylusPoint(c[0].X + 0.3, c[0].Y + 0.3, c[0].PressureFactor));
            return new Stroke(c, original.DrawingAttributes.Clone());
        }

        private DrawingAttributes PenAttributes() => new()
        {
            Color = _penColor,
            Width = _penWidth,
            Height = _penWidth,
            FitToCurve = true,
            IgnorePressure = false,
            StylusTip = StylusTip.Ellipse
        };

        // ---------- Всплывающие панели ----------

        private Popup MakePopup(UIElement target, UIElement content)
        {
            var popup = new Popup
            {
                PlacementTarget = target,
                Placement = PopupPlacement,
                StaysOpen = false,
                AllowsTransparency = true,
                PopupAnimation = PopupAnimation.Fade,
                Child = PopupFrame(content, 14)
            };
            popup.IsOpen = true;
            return popup;
        }

        /// <summary>Рамка всплывающей панели: цвета темы и прокрутка, если панель не помещается на экране.</summary>
        private Border PopupFrame(UIElement content, double padding)
        {
            var scroll = new ScrollViewer
            {
                Content = content,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                MaxHeight = Math.Max(300, ActualHeight - 140)
            };
            var border = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(26),
                Padding = new Thickness(padding),
                Child = scroll
            };
            border.SetResourceReference(Border.BackgroundProperty, "ThemePanel");
            border.SetResourceReference(Border.BorderBrushProperty, "ThemeBorder");
            border.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "ThemeFg");
            return border;
        }

        private static TextBlock PopupHeader(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 16, Margin = new Thickness(4, 2, 0, 8) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "ThemeMuted");
            return t;
        }

        /// <summary>Цвет значка в панели: белый на выбранной (синей) кнопке, иначе цвет текста темы.</summary>
        private static void ThemeInk(FrameworkElement e, DependencyProperty prop, bool selected)
        {
            if (selected) e.SetValue(prop, Brushes.White);
            else e.SetResourceReference(prop, "ThemeFg");
        }

        private Button RoundChoice(UIElement content, bool selected, Action onClick)
        {
            var b = new Button
            {
                Style = (Style)FindResource("ToolButton"),
                MinWidth = 64, Width = 64, Height = 64,
                Margin = new Thickness(4),
                Content = content,
                Tag = selected ? "on" : null
            };
            b.Click += (_, _) => onClick();
            return b;
        }

        private void ShowColorPopup()
        {
            var root = new StackPanel();
            Popup? popup = null;

            if (_tool == Tool.Eraser)
            {
                root.Children.Add(PopupHeader(Loc.T("eraserSize")));
                var sizes = new WrapPanel();
                foreach (var s in EraserSizes)
                {
                    var size = s;
                    var dot = new Ellipse
                    {
                        Width = 10 + s / 3, Height = 10 + s / 3,
                        StrokeThickness = 2
                    };
                    ThemeInk(dot, Shape.StrokeProperty, Math.Abs(_eraserSize - s) < 0.1 && _tool == Tool.Eraser);
                    sizes.Children.Add(RoundChoice(dot, Math.Abs(_eraserSize - s) < 0.1, () =>
                    {
                        _eraserSize = size; _eraseWholeStroke = false; SetTool(Tool.Eraser); popup!.IsOpen = false;
                    }));
                }
                root.Children.Add(sizes);
                var whole = new Button { Style = (Style)FindResource("MenuButton"), Tag = _eraseWholeStroke ? "on" : null };
                whole.Content = new TextBlock { Text = Loc.T("eraseStroke"), FontSize = 18, Margin = new Thickness(10, 0, 10, 0) };
                whole.Click += (_, _) => { _eraseWholeStroke = !_eraseWholeStroke; SetTool(Tool.Eraser); popup!.IsOpen = false; };
                root.Children.Add(whole);
                var area = new Button { Style = (Style)FindResource("MenuButton"), Tag = _tool == Tool.AreaErase ? "on" : null };
                var areaContent = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 10, 0) };
                areaContent.Children.Add(new Rectangle { Width = 26, Height = 20, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 2, 1.5 }, Stroke = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35)), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
                areaContent.Children.Add(new TextBlock { Text = Loc.T("areaErase"), FontSize = 18, VerticalAlignment = VerticalAlignment.Center });
                area.Content = areaContent;
                area.Click += (_, _) => { SetTool(Tool.AreaErase); popup!.IsOpen = false; ShowToast(Loc.T("areaEraseHint")); };
                root.Children.Add(area);
                popup = MakePopup(_colorBtn, root);
                return;
            }

            bool hl = _tool == Tool.Highlighter;
            var colors = hl ? HighlighterColors : PenColors;
            root.Children.Add(PopupHeader(Loc.T("color")));
            var grid = new UniformGrid { Columns = 5 };
            foreach (var c in colors)
            {
                var color = c;
                var dot = new Ellipse
                {
                    Width = 40, Height = 40,
                    Fill = new SolidColorBrush(c),
                    Stroke = new SolidColorBrush(Color.FromRgb(0x80, 0x88, 0x96)),
                    StrokeThickness = 1.5
                };
                bool pencil = _tool == Tool.Pencil;
                bool selected = (hl ? _hlColor : pencil ? _pencilColor : _penColor) == c;
                grid.Children.Add(RoundChoice(dot, selected, () =>
                {
                    if (hl) _hlColor = color; else if (pencil) _pencilColor = color; else _penColor = color;
                    SetTool(_tool);
                    ApplyColorToSelectedText(color);
                    popup!.IsOpen = false;
                }));
            }
            root.Children.Add(grid);

            root.Children.Add(PopupHeader(Loc.T("thickness")));
            var widths = new WrapPanel();
            bool isPencil = _tool == Tool.Pencil;
            var widthList = hl ? HighlighterWidths : isPencil ? PencilWidths : PenWidths;
            double current = hl ? _hlWidth : isPencil ? _pencilWidth : _penWidth;
            foreach (var w in widthList)
            {
                var width = w;
                bool selected = Math.Abs(current - w) < 0.1;
                var line = new Rectangle
                {
                    Width = 40, Height = Math.Max(2, w * (hl ? 0.8 : isPencil ? 2 : 1.4)),
                    RadiusX = 2, RadiusY = 2,
                    VerticalAlignment = VerticalAlignment.Center
                };
                ThemeInk(line, Shape.FillProperty, selected);
                var label = new TextBlock { Text = w.ToString("0.#"), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
                if (selected) label.Foreground = Brushes.White;
                var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                box.Children.Add(line);
                box.Children.Add(label);
                widths.Children.Add(RoundChoice(box, selected, () =>
                {
                    if (hl) _hlWidth = width; else if (isPencil) _pencilWidth = width; else _penWidth = width;
                    SetTool(_tool);
                    popup!.IsOpen = false;
                }));
            }
            root.Children.Add(widths);

            if (!hl)
            {
                // Вид линии: сплошная, пунктир, точки
                root.Children.Add(PopupHeader(Loc.T("lineStyle")));
                var styles = new WrapPanel();
                foreach (var (code, dash) in new[] { ("solid", (DoubleCollection?)null), ("dash", new DoubleCollection { 4, 2.5 }), ("dot", new DoubleCollection { 0.1, 2.2 }) })
                {
                    var c = code;
                    bool selected = _lineStyle == c;
                    var sample = new Line { X1 = 2, Y1 = 10, X2 = 46, Y2 = 10, StrokeThickness = 4, StrokeDashArray = dash, StrokeDashCap = PenLineCap.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 48, Height = 20 };
                    ThemeInk(sample, Shape.StrokeProperty, selected);
                    var b = RoundChoice(sample, selected, () => { _lineStyle = c; SetTool(_tool); popup!.IsOpen = false; });
                    b.ToolTip = Loc.T("line_" + c);
                    styles.Children.Add(b);
                }
                root.Children.Add(styles);
            }
            popup = MakePopup(_colorBtn, root);
        }

        private void ShowShapePopup()
        {
            Popup? popup = null;
            var root = new StackPanel();
            root.Children.Add(PopupHeader(Loc.T("shapes")));
            var row = new WrapPanel();
            foreach (ShapeKind kind in Enum.GetValues(typeof(ShapeKind)))
            {
                var k = kind;
                bool sel = k == _shape;
                var icon = new Path
                {
                    Data = ShapeBuilder.Preview(k, new Point(2, 2), new Point(34, 30)),
                    StrokeThickness = 2.5,
                    StrokeLineJoin = PenLineJoin.Round,
                    Width = 36, Height = 32,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                ThemeInk(icon, Shape.StrokeProperty, sel);
                var name = Loc.T(k switch
                {
                    ShapeKind.Line => "line",
                    ShapeKind.Arrow => "arrow",
                    ShapeKind.Rectangle => "rect",
                    ShapeKind.Ellipse => "ellipse",
                    _ => "triangle"
                });
                var label = new TextBlock { Text = name, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 76 };
                if (sel) label.Foreground = Brushes.White;
                var content = new StackPanel();
                content.Children.Add(icon);
                content.Children.Add(label);
                var b = new Button { Style = (Style)FindResource("ToolButton"), Width = 84, Height = 76, Margin = new Thickness(4), Content = content, Tag = sel ? "on" : null };
                b.Click += (_, _) => { _shape = k; SetTool(Tool.Shape); popup!.IsOpen = false; };
                row.Children.Add(b);
            }
            root.Children.Add(row);
            popup = MakePopup(_shapeBtn, root);
        }

        private void ShowMainMenu()
        {
            Popup? popup = null;
            var root = new StackPanel { Width = 330 };

            void Item(string glyph, string key, Action act)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0) };
                sp.Children.Add(new TextBlock
                {
                    Text = glyph,
                    FontFamily = (FontFamily)FindResource("IconFont"),
                    FontSize = 24,
                    Width = 40,
                    VerticalAlignment = VerticalAlignment.Center
                });
                sp.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 19, VerticalAlignment = VerticalAlignment.Center });
                var b = new Button { Style = (Style)FindResource("MenuButton"), Content = sp };
                b.Click += (_, _) => { popup!.IsOpen = false; act(); };
                root.Children.Add(b);
            }

            Item("", "new", NewLesson);
            Item("\uE8A1", "templates", ShowTemplates);
            Item("", "open", OpenWithDialog);
            Item("\uEA90", "openPdf", OpenOwnPdf);
            Item("", "save", () => Save(false));
            Item("", "saveAs", () => Save(true));
            Item("", "export", ExportPng);
            Item("\uEA90", "exportPdf", () => _ = ExportPdfAsync());
            Item("\uE8D7", "license", () => new Licensing.LicenseWindow { Owner = this }.ShowDialog());

            root.Children.Add(PopupHeader(Loc.T("background")));
            var bgRow = new WrapPanel();
            foreach (BoardBackground bg in Enum.GetValues(typeof(BoardBackground)))
            {
                var kind = bg;
                var swatch = new Border
                {
                    Width = 44, Height = 34,
                    CornerRadius = new CornerRadius(6),
                    Background = BackgroundBrush(kind, 8),
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1)
                };
                var b = RoundChoice(swatch, _pages[_current].Background == kind, () => { SetBackground(kind); popup!.IsOpen = false; });
                b.ToolTip = Loc.T("bg" + kind);
                bgRow.Children.Add(b);
            }
            root.Children.Add(bgRow);

            var sep = new Border { Height = 1, Margin = new Thickness(0, 8, 0, 8) };
            sep.SetResourceReference(Border.BackgroundProperty, "ThemeBorder");
            root.Children.Add(sep);
            root.Children.Add(PopupHeader(Loc.T("language")));
            var langRow = new WrapPanel();
            foreach (var (code, name) in Loc.Languages)
            {
                var c = code;
                var lb = new Button { Style = (Style)FindResource("ToolButton"), Height = 52, MinWidth = 96, Margin = new Thickness(0, 0, 6, 6), Tag = Loc.Lang == c ? "on" : null, Content = new TextBlock { Text = name, FontSize = 17 } };
                lb.Click += (_, _) => { popup!.IsOpen = false; SetLanguage(c); };
                langRow.Children.Add(lb);
            }
            root.Children.Add(langRow);

            root.Children.Add(PopupHeader(Loc.T("iconSize")));
            var sizeRow = new WrapPanel();
            foreach (var (code, key) in new[] { ("S", "sizeS"), ("M", "sizeM"), ("L", "sizeL") })
            {
                var c = code;
                var sb = new Button { Style = (Style)FindResource("ToolButton"), Height = 52, MinWidth = 96, Margin = new Thickness(0, 0, 6, 6), Tag = Settings.Current.IconSize == c ? "on" : null, Content = new TextBlock { Text = Loc.T(key), FontSize = 17 } };
                sb.Click += (_, _) =>
                {
                    popup!.IsOpen = false;
                    Settings.Current.IconSize = c;
                    Settings.Current.Save();
                    ApplyIconSize();
                };
                sizeRow.Children.Add(sb);
            }
            root.Children.Add(sizeRow);

            root.Children.Add(PopupHeader(Loc.T("theme")));
            var themeRow = new WrapPanel();
            foreach (var (code, key) in new[] { ("dark", "themeDark"), ("light", "themeLight") })
            {
                var c = code;
                var tb = new Button { Style = (Style)FindResource("ToolButton"), Height = 52, MinWidth = 120, Margin = new Thickness(0, 0, 6, 6), Tag = Settings.Current.Theme == c ? "on" : null, Content = new TextBlock { Text = Loc.T(key), FontSize = 17 } };
                tb.Click += (_, _) =>
                {
                    popup!.IsOpen = false;
                    Settings.Current.Theme = c;
                    Settings.Current.Save();
                    Theme.Apply(c);
                };
                themeRow.Children.Add(tb);
            }
            root.Children.Add(themeRow);
            Item("", "delPage", DeletePage);
            Item("", "about", ShowAbout);
            Item("", "exit", Close);

            popup = new Popup
            {
                PlacementTarget = _menuBtn,
                Placement = PopupPlacement,
                StaysOpen = false,
                AllowsTransparency = true,
                PopupAnimation = PopupAnimation.Fade,
                Child = PopupFrame(root, 12),
                IsOpen = true
            };
            _lastMenu = popup;
        }

        // =====================================================================
        //  Фон
        // =====================================================================

        private static Brush BackgroundBrush(BoardBackground bg, double scale = 1)
        {
            switch (bg)
            {
                case BoardBackground.Grid:
                    return LinedBrush(Colors.White, Color.FromRgb(0xCF, 0xDD, 0xEE), 40 / (scale > 1 ? 4 : 1), true);
                case BoardBackground.Lines:
                    return LinedBrush(Colors.White, Color.FromRgb(0xBF, 0xD0, 0xE6), 48 / (scale > 1 ? 4 : 1), false);
                case BoardBackground.Coord:
                    return LinedBrush(Colors.White, Color.FromRgb(0xDD, 0xE6, 0xF2), 40 / (scale > 1 ? 4 : 1), true);
                case BoardBackground.Dots:
                    return DotsBrush(32 / (scale > 1 ? 3 : 1));
                case BoardBackground.Music:
                    return StaffBrush(scale > 1 ? 0.25 : 1);
                case BoardBackground.Green:
                    return new SolidColorBrush(Color.FromRgb(0x1E, 0x4D, 0x3A));
                case BoardBackground.Black:
                    return new SolidColorBrush(Color.FromRgb(0x14, 0x16, 0x1A));
                default:
                    return Brushes.White;
            }
        }

        private static Brush DotsBrush(double step)
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, step, step))));
            group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0xA8, 0xB8, 0xCC)), null, new EllipseGeometry(new Point(step / 2, step / 2), 1.6, 1.6)));
            var b = new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, step, step), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, step, step), ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
            b.Freeze();
            return b;
        }

        /// <summary>Нотный стан: группы по 5 линий.</summary>
        private static Brush StaffBrush(double k)
        {
            double gap = 16 * k, tile = 180 * k, top = 50 * k;
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 100, tile))));
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(0x70, 0x7C, 0x8C)), Math.Max(0.6, 1.4 * k));
            for (int i = 0; i < 5; i++)
                group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, top + i * gap), new Point(100, top + i * gap))));
            var b = new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 100, tile), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 100, tile), ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
            b.Freeze();
            return b;
        }

        private static Brush LinedBrush(Color back, Color line, double step, bool grid)
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(new SolidColorBrush(back), null, new RectangleGeometry(new Rect(0, 0, step, step))));
            var pen = new Pen(new SolidColorBrush(line), 1);
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, step - 0.5), new Point(step, step - 0.5))));
            if (grid)
                group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(step - 0.5, 0), new Point(step - 0.5, step))));
            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, step, step),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, step, step),
                ViewboxUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.None
            };
            brush.Freeze();
            return brush;
        }

        private static bool IsDark(BoardBackground bg) => bg is BoardBackground.Green or BoardBackground.Black;

        private void SetBackground(BoardBackground bg)
        {
            var page = _pages[_current];
            bool wasDark = IsDark(page.Background);
            page.Background = bg;
            BoardBg.Background = BackgroundBrush(bg);
            Axes.Visibility = bg == BoardBackground.Coord ? Visibility.Visible : Visibility.Collapsed;
            if (IsDark(bg) && !wasDark && _penColor == Colors.Black) _penColor = Colors.White;
            if (!IsDark(bg) && wasDark && _penColor == Colors.White) _penColor = Colors.Black;
            SetTool(_tool);
            MarkDirty();
        }

        // =====================================================================
        //  Фигуры и текст (обработка нажатий на доске)
        // =====================================================================

        private bool _erasing;

        private void Ink_PreviewDown(object sender, MouseButtonEventArgs e)
        {
            if (_tool == Tool.Eraser)
            {
                _erasing = true;
                EraseElementsAt(e.GetPosition(Ink));
            }
            if (_tool == Tool.AreaErase)
            {
                _shapeStart = e.GetPosition(Ink);
                _shapeDrawing = true;
                PreviewPath.Stroke = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));
                PreviewPath.StrokeThickness = 3;
                PreviewPath.StrokeDashArray = new DoubleCollection { 3, 2 };
                PreviewPath.Fill = new SolidColorBrush(Color.FromArgb(0x30, 0xE5, 0x39, 0x35));
                PreviewPath.Data = null;
                Ink.CaptureMouse();
                e.Handled = true;
                return;
            }
            if (_tool == Tool.Shape)
            {
                _shapeStart = e.GetPosition(Ink);
                _shapeDrawing = true;
                PreviewPath.Stroke = new SolidColorBrush(_penColor);
                PreviewPath.StrokeThickness = _penWidth;
                PreviewPath.Data = null;
                Ink.CaptureMouse();
                e.Handled = true;
            }
        }

        private void Ink_PreviewMove(object sender, MouseEventArgs e)
        {
            if (_tool == Tool.Shape && _shapeDrawing)
                PreviewPath.Data = ShapeBuilder.Preview(_shape, _shapeStart, e.GetPosition(Ink));
            if (_tool == Tool.AreaErase && _shapeDrawing)
                PreviewPath.Data = new RectangleGeometry(new Rect(_shapeStart, e.GetPosition(Ink)));
            if (_tool == Tool.Eraser && _erasing && e.LeftButton == MouseButtonState.Pressed)
                EraseElementsAt(e.GetPosition(Ink));
        }

        private void Ink_PreviewUp(object sender, MouseButtonEventArgs e)
        {
            _erasing = false;
            if (_tool == Tool.AreaErase && _shapeDrawing)
            {
                _shapeDrawing = false;
                Ink.ReleaseMouseCapture();
                PreviewPath.Data = null;
                PreviewPath.Fill = null;
                PreviewPath.StrokeDashArray = null;
                var rect = new Rect(_shapeStart, e.GetPosition(Ink));
                if (rect.Width > 8 && rect.Height > 8) EraseArea(rect);
                e.Handled = true;
                return;
            }
            if (_tool == Tool.Shape && _shapeDrawing)
            {
                _shapeDrawing = false;
                Ink.ReleaseMouseCapture();
                PreviewPath.Data = null;
                var end = e.GetPosition(Ink);
                if ((end - _shapeStart).Length > 6)
                    Ink.Strokes.Add(ShapeBuilder.Build(_shape, _shapeStart, end, PenAttributes()));
                e.Handled = true;
                return;
            }

            if (_tool == Tool.Text)
            {
                if (FindParent<TextBox>(e.OriginalSource as DependencyObject) != null) return;
                if (Keyboard.FocusedElement is TextBox)
                {
                    // Первый тап вне текста только завершает редактирование
                    CommitTextEditing();
                    e.Handled = true;
                    return;
                }
                var p = e.GetPosition(Ink);
                var tb = MakeTextBox(new MktText
                {
                    X = p.X,
                    Y = p.Y - FontSizeForPen() * 0.7,
                    Color = _penColor.ToString(),
                    Size = FontSizeForPen()
                });
                tb.Tag = "new";
                Ink.Children.Add(tb);
                Dispatcher.BeginInvoke(new Action(() => { tb.Focus(); Keyboard.Focus(tb); }), DispatcherPriority.Input);
                e.Handled = true;
                return;
            }

            EndGesture();
        }

        /// <summary>Ластик стирает и надписи (в том числе распознанный текст) и картинки, которых касается.</summary>
        private void EraseElementsAt(Point p)
        {
            double r = Math.Max(6, _eraserSize / 2);
            var hit = new Rect(p.X - r, p.Y - r, 2 * r, 2 * r);
            foreach (var el in Ink.Children.OfType<FrameworkElement>().ToList())
            {
                if (!ElementBounds(el).IntersectsWith(hit)) continue;
                if (el is TextBox tb && tb.IsKeyboardFocusWithin) continue;
                Ink.Children.Remove(el);
                _batch ??= new CompositeAction();
                _batch.Actions.Add(new ElementAction(Ink.Children, el, false));
                MarkDirty();
                UpdateButtons();
            }
        }

        private static Rect ElementBounds(FrameworkElement el)
        {
            double x = InkCanvas.GetLeft(el), y = InkCanvas.GetTop(el);
            if (double.IsNaN(x)) x = 0;
            if (double.IsNaN(y)) y = 0;
            return new Rect(x, y, el.ActualWidth, el.ActualHeight);
        }

        /// <summary>Удаляет всё в прямоугольнике: части линий внутри, надписи, картинки и 3D-модели.</summary>
        private void EraseArea(Rect rect)
        {
            FlushBatch();
            _batch = new CompositeAction();
            Ink.Strokes.Erase(rect);
            foreach (var el in Ink.Children.OfType<FrameworkElement>().ToList())
                if (ElementBounds(el).IntersectsWith(rect))
                {
                    Ink.Children.Remove(el);
                    _batch.Actions.Add(new ElementAction(Ink.Children, el, false));
                }
            foreach (var m in ModelsLayer.Children.OfType<FrameworkElement>().ToList())
            {
                var mr = new Rect(Canvas.GetLeft(m), Canvas.GetTop(m), m.ActualWidth, m.ActualHeight);
                if (!mr.IntersectsWith(rect)) continue;
                ModelsLayer.Children.Remove(m);
                _batch.Actions.Add(new ElementAction(ModelsLayer.Children, m, false));
            }
            MarkDirty();
            FlushBatch();
        }

        private double FontSizeForPen() => _penWidth switch
        {
            <= 2 => 24,
            <= 4 => 32,
            <= 8 => 48,
            _ => 64
        };

        public TextBox MakeTextBox(MktText t)
        {
            var color = (Color)ColorConverter.ConvertFromString(t.Color);
            var tb = new TextBox
            {
                Text = t.Text,
                FontSize = t.Size,
                FontFamily = new FontFamily("Segoe UI"),
                Foreground = new SolidColorBrush(color),
                CaretBrush = new SolidColorBrush(color),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x16, 0x65, 0xC0)),
                AcceptsReturn = true,
                MinWidth = 60,
                Padding = new Thickness(4),
                Tag = "committed"
            };
            if (t.Width > 0) { tb.Width = t.Width; tb.TextWrapping = TextWrapping.Wrap; }
            InkCanvas.SetLeft(tb, t.X);
            InkCanvas.SetTop(tb, t.Y);
            tb.GotKeyboardFocus += (_, _) => tb.BorderThickness = new Thickness(2);
            tb.LostKeyboardFocus += (_, _) => OnTextCommitted(tb);
            tb.TextChanged += (_, _) => MarkDirty();
            return tb;
        }

        private void OnTextCommitted(TextBox tb)
        {
            tb.BorderThickness = new Thickness(0);
            if (!Ink.Children.Contains(tb)) return;
            bool empty = string.IsNullOrWhiteSpace(tb.Text);
            if (tb.Tag as string == "new")
            {
                if (empty) { Ink.Children.Remove(tb); return; }
                tb.Tag = "committed";
                PushUndo(new ElementAction(Ink.Children, tb, true));
            }
            else if (empty)
            {
                Ink.Children.Remove(tb);
                PushUndo(new ElementAction(Ink.Children, tb, false));
            }
        }

        private void CommitTextEditing()
        {
            if (Keyboard.FocusedElement is TextBox tb && Ink.Children.Contains(tb))
            {
                Keyboard.ClearFocus();
                FocusManager.SetFocusedElement(this, this);
                OnTextCommitted(tb);
            }
        }

        private void ApplyColorToSelectedText(Color color)
        {
            if (Keyboard.FocusedElement is TextBox tb && Ink.Children.Contains(tb))
            {
                tb.Foreground = new SolidColorBrush(color);
                tb.CaretBrush = new SolidColorBrush(color);
            }
        }

        private static T? FindParent<T>(DependencyObject? d) where T : DependencyObject
        {
            while (d != null)
            {
                if (d is T t) return t;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return null;
        }

        // =====================================================================
        //  Отмена / возврат
        // =====================================================================

        private void Strokes_Changed(object? sender, StrokeCollectionChangedEventArgs e)
        {
            MarkDirty();
            if (_suppressUndo) return;
            var action = new StrokesAction(Ink.Strokes, new StrokeCollection(e.Added), new StrokeCollection(e.Removed));
            if (_tool == Tool.Eraser || _batch != null)
            {
                // Один взмах ластиком = одно действие отмены
                _batch ??= new CompositeAction();
                _batch.Actions.Add(action);
                UpdateButtons();
            }
            else
            {
                PushUndo(action);
            }
        }

        private void PushUndo(IUndoAction action)
        {
            var page = _pages[_current];
            page.UndoStack.Push(action);
            page.RedoStack.Clear();
            MarkDirty();
            UpdateButtons();
        }

        private void EndGesture()
        {
            if (_tool == Tool.Eraser) FlushBatch();
        }

        private void FlushBatch()
        {
            if (_batch == null) return;
            var b = _batch;
            _batch = null;
            if (b.Actions.Count > 0) PushUndo(b);
            else UpdateButtons();
        }

        private void Undo()
        {
            CommitTextEditing();
            FlushBatch();
            var page = _pages[_current];
            if (page.UndoStack.Count == 0) return;
            var a = page.UndoStack.Pop();
            _suppressUndo = true;
            try { a.Undo(); } finally { _suppressUndo = false; }
            page.RedoStack.Push(a);
            MarkDirty();
            UpdateButtons();
        }

        private void Redo()
        {
            CommitTextEditing();
            FlushBatch();
            var page = _pages[_current];
            if (page.RedoStack.Count == 0) return;
            var a = page.RedoStack.Pop();
            _suppressUndo = true;
            try { a.Redo(); } finally { _suppressUndo = false; }
            page.UndoStack.Push(a);
            MarkDirty();
            UpdateButtons();
        }

        private void DeleteSelection()
        {
            var strokes = Ink.GetSelectedStrokes();
            var elements = Ink.GetSelectedElements().ToList();
            if (strokes.Count == 0 && elements.Count == 0) return;
            _batch = new CompositeAction();
            Ink.Select(new StrokeCollection());
            if (strokes.Count > 0) Ink.Strokes.Remove(strokes);
            foreach (var el in elements)
            {
                Ink.Children.Remove(el);
                _batch.Actions.Add(new ElementAction(Ink.Children, el, false));
            }
            FlushBatch();
        }

        private void ClearPage()
        {
            if (Ink.Strokes.Count == 0 && Ink.Children.Count == 0 && ModelsLayer.Children.Count == 0) return;
            if (!Dialog.Confirm(this, Loc.T("askClear"))) return;
            CommitTextEditing();
            FlushBatch();
            _batch = new CompositeAction();
            if (Ink.Strokes.Count > 0) Ink.Strokes.Remove(new StrokeCollection(Ink.Strokes));
            foreach (var el in Ink.Children.Cast<UIElement>().ToList())
            {
                Ink.Children.Remove(el);
                _batch.Actions.Add(new ElementAction(Ink.Children, el, false));
            }
            foreach (var m in ModelsLayer.Children.Cast<UIElement>().ToList())
            {
                ModelsLayer.Children.Remove(m);
                _batch.Actions.Add(new ElementAction(ModelsLayer.Children, m, false));
            }
            FlushBatch();
        }

        private void MarkDirty()
        {
            if (_dirty) return;
            _dirty = true;
            UpdateTitle();
        }

        // =====================================================================
        //  Страницы
        // =====================================================================

        private void StorePage()
        {
            var page = _pages[_current];
            page.Strokes.StrokesChanged -= Strokes_Changed;
            page.Elements.Clear();
            page.Elements.AddRange(Ink.Children.Cast<UIElement>());
            Ink.Children.Clear();
            page.Models.Clear();
            page.Models.AddRange(ModelsLayer.Children.Cast<UIElement>());
            ModelsLayer.Children.Clear();
        }

        private void LoadPage(int index)
        {
            _current = index;
            var page = _pages[index];
            Ink.Strokes = page.Strokes;
            page.Strokes.StrokesChanged += Strokes_Changed;
            foreach (var el in page.Elements) Ink.Children.Add(el);
            foreach (var m in page.Models) ModelsLayer.Children.Add(m);
            BoardBg.Background = BackgroundBrush(page.Background);
            Axes.Visibility = page.Background == BoardBackground.Coord ? Visibility.Visible : Visibility.Collapsed;
            RenderPageImage(page);
            UpdatePageLabel();
            UpdateButtons();
        }

        private void GoToPage(int index)
        {
            if (index < 0 || index >= _pages.Count || index == _current) return;
            CommitTextEditing();
            FlushBatch();
            Ink.Select(new StrokeCollection());
            StorePage();
            LoadPage(index);
        }

        private void AddPage()
        {
            CommitTextEditing();
            FlushBatch();
            var bg = _pages[_current].Background;
            StorePage();
            _pages.Insert(_current + 1, new BoardPage { Background = bg });
            LoadPage(_current + 1);
            MarkDirty();
        }

        private void DeletePage()
        {
            if (!Dialog.Confirm(this, Loc.T("askDelPage"))) return;
            CommitTextEditing();
            FlushBatch();
            StorePage();
            if (_pages.Count == 1)
            {
                _pages[0] = new BoardPage { Background = _pages[0].Background };
                LoadPage(0);
            }
            else
            {
                _pages.RemoveAt(_current);
                LoadPage(Math.Min(_current, _pages.Count - 1));
            }
            MarkDirty();
        }

        // =====================================================================
        //  Файлы
        // =====================================================================

        private bool ConfirmDiscard()
        {
            CommitTextEditing();
            if (!_dirty) return true;
            var answer = Dialog.Ask(this, Loc.T("askSave"), Loc.T("yes"), Loc.T("no"), Loc.T("cancel"));
            if (answer == 0) return Save(false);
            return answer == 1;
        }

        private void ResetDocument(List<BoardPage> pages, string? path)
        {
            StorePage();
            _pages.Clear();
            _pages.AddRange(pages);
            _filePath = path;
            LoadPage(0);
            _dirty = false;
            UpdateTitle();
        }

        private void NewLesson()
        {
            if (!ConfirmDiscard()) return;
            ResetDocument(new List<BoardPage> { new BoardPage() }, null);
        }

        private void OpenWithDialog()
        {
            if (!ConfirmDiscard()) return;
            var dlg = new OpenFileDialog { Filter = Loc.T("fileFilter") };
            if (dlg.ShowDialog(this) == true) OpenFile(dlg.FileName);
        }

        public void OpenFile(string path)
        {
            try
            {
                var pages = BoardFile.Load(path, MakeTextBox, MakeImage, MakeModelItem);
                ResetDocument(pages, path);
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("openError") + "\n" + ex.Message);
            }
        }

        private bool Save(bool saveAs)
        {
            CommitTextEditing();
            FlushBatch();
            var path = _filePath;
            if (saveAs || path == null)
            {
                var dlg = new SaveFileDialog
                {
                    Filter = Loc.T("fileFilter"),
                    FileName = path != null ? IOPath.GetFileName(path) : Loc.T("untitled") + " " + DateTime.Now.ToString("yyyy-MM-dd"),
                    DefaultExt = ".mkt",
                    AddExtension = true
                };
                if (dlg.ShowDialog(this) != true) return false;
                path = dlg.FileName;
            }
            try
            {
                // Текущая страница хранит свои текстовые блоки прямо на доске — собираем их перед записью
                var page = _pages[_current];
                page.Elements.Clear();
                page.Elements.AddRange(Ink.Children.Cast<UIElement>());
                page.Models.Clear();
                page.Models.AddRange(ModelsLayer.Children.Cast<UIElement>());
                BoardFile.Save(path, _pages);
                _filePath = path;
                _dirty = false;
                Autosave.Clear();
                UpdateTitle();
                ShowToast(Loc.T("saved"));
                return true;
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("saveError") + "\n" + ex.Message);
                return false;
            }
        }

        private void ExportPng()
        {
            CommitTextEditing();
            var dlg = new SaveFileDialog
            {
                Filter = Loc.T("pngFilter"),
                FileName = (_filePath != null ? IOPath.GetFileNameWithoutExtension(_filePath) : "Maktabtuch") + $" - {_current + 1}.png",
                DefaultExt = ".png",
                AddExtension = true
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var dpi = VisualTreeHelper.GetDpi(BoardHost);
                int w = (int)Math.Ceiling(BoardHost.ActualWidth * dpi.DpiScaleX);
                int h = (int)Math.Ceiling(BoardHost.ActualHeight * dpi.DpiScaleY);
                var rtb = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                Toast.Visibility = Visibility.Collapsed;
                rtb.Render(BoardHost);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = File.Create(dlg.FileName);
                enc.Save(fs);
                ShowToast(Loc.T("saved"));
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("saveError") + "\n" + ex.Message);
            }
        }

        // =====================================================================
        //  Окно, язык, клавиши
        // =====================================================================

        private void ToggleFullscreen()
        {
            if (!_fullscreen)
            {
                _prevState = WindowState;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Normal; // нужно, чтобы окно перекрыло панель задач
                WindowState = WindowState.Maximized;
                _fullscreen = true;
            }
            else
            {
                WindowStyle = WindowStyle.SingleBorderWindow;
                ResizeMode = ResizeMode.CanResize;
                WindowState = _prevState;
                _fullscreen = false;
            }
            ((TextBlock)((StackPanel)_fullBtn.Content).Children[0]).Text = _fullscreen ? "" : "";
            LabelOf(_fullBtn).Text = Loc.T(_fullscreen ? "window" : "fullscreen");
        }

        /// <summary>Масштаб панели инструментов: мелкие значки остаются достаточно большими для пальца.</summary>
        private void ApplyIconSize()
        {
            double k = Settings.Current.IconSize switch { "S" => 0.62, "L" => 1.0, _ => 0.78 };
            Bar.LayoutTransform = new ScaleTransform(k, k);
            ToolbarBorder.Padding = new Thickness(6 * k);
        }

        private void SetLanguage(string lang)
        {
            Loc.Lang = lang;
            Settings.Current.Lang = Loc.Lang;
            Settings.Current.Save();
            ApplyLanguage();
        }

        private void ShowAbout()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            Dialog.Info(this, Loc.T("aboutText") + $"{v?.Major}.{v?.Minor}.{v?.Build}");
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBox && e.Key != Key.Escape && e.Key != Key.F11) return;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            switch (e.Key)
            {
                case Key.F11: ToggleFullscreen(); e.Handled = true; break;
                case Key.Escape:
                    if (Keyboard.FocusedElement is TextBox) CommitTextEditing();
                    else if (_fullscreen) ToggleFullscreen();
                    e.Handled = true;
                    break;
                case Key.Z when ctrl: Undo(); e.Handled = true; break;
                case Key.Y when ctrl: Redo(); e.Handled = true; break;
                case Key.S when ctrl: Save(false); e.Handled = true; break;
                case Key.O when ctrl: OpenWithDialog(); e.Handled = true; break;
                case Key.N when ctrl: NewLesson(); e.Handled = true; break;
                case Key.Delete when _tool == Tool.Select: DeleteSelection(); e.Handled = true; break;
                case Key.PageDown: case Key.Right when ctrl: GoToPage(_current + 1); e.Handled = true; break;
                case Key.PageUp: case Key.Left when ctrl: GoToPage(_current - 1); e.Handled = true; break;
            }
        }

        private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!ConfirmDiscard()) e.Cancel = true;
            else Autosave.Clear();
        }
    }
}
