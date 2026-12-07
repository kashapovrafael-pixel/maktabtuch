using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace Maktabtuch
{
    public enum BoardBackground { White, Grid, Lines, Dots, Coord, Music, Green, Black }

    public interface IUndoAction
    {
        void Undo();
        void Redo();
    }

    /// <summary>Одна страница урока: рукописные линии, текстовые блоки, фон и своя история отмены.</summary>
    public class BoardPage
    {
        public StrokeCollection Strokes { get; set; } = new StrokeCollection();
        public List<UIElement> Elements { get; } = new List<UIElement>();
        /// <summary>Живые 3D-модели страницы.</summary>
        public List<UIElement> Models { get; } = new List<UIElement>();
        public BoardBackground Background { get; set; } = BoardBackground.White;
        /// <summary>Если страница взята из PDF — путь к файлу и номер страницы (с 0).</summary>
        public string? PdfPath { get; set; }
        public int PdfPage { get; set; }
        public Stack<IUndoAction> UndoStack { get; } = new Stack<IUndoAction>();
        public Stack<IUndoAction> RedoStack { get; } = new Stack<IUndoAction>();
    }

    public class StrokesAction : IUndoAction
    {
        private readonly StrokeCollection _target;
        private readonly StrokeCollection _added;
        private readonly StrokeCollection _removed;

        public StrokesAction(StrokeCollection target, StrokeCollection added, StrokeCollection removed)
        {
            _target = target;
            _added = added;
            _removed = removed;
        }

        public void Undo()
        {
            if (_added.Count > 0) _target.Remove(new StrokeCollection(_added.Where(_target.Contains)));
            if (_removed.Count > 0) _target.Add(_removed);
        }

        public void Redo()
        {
            if (_removed.Count > 0) _target.Remove(new StrokeCollection(_removed.Where(_target.Contains)));
            if (_added.Count > 0) _target.Add(_added);
        }
    }

    public class ElementAction : IUndoAction
    {
        private readonly UIElementCollection _target;
        private readonly UIElement _element;
        private readonly bool _added;

        public ElementAction(UIElementCollection target, UIElement element, bool added)
        {
            _target = target;
            _element = element;
            _added = added;
        }

        private void Add() { if (!_target.Contains(_element)) _target.Add(_element); }
        private void Remove() { if (_target.Contains(_element)) _target.Remove(_element); }

        public void Undo() { if (_added) Remove(); else Add(); }
        public void Redo() { if (_added) Add(); else Remove(); }
    }

    public class CompositeAction : IUndoAction
    {
        public List<IUndoAction> Actions { get; } = new List<IUndoAction>();
        public void Undo() { for (int i = Actions.Count - 1; i >= 0; i--) Actions[i].Undo(); }
        public void Redo() { foreach (var a in Actions) a.Redo(); }
    }

    // ---------- Формат файла .mkt (JSON) ----------

    public class MktFile
    {
        public string Format { get; set; } = "maktabtuch";
        public int Version { get; set; } = 1;
        /// <summary>Ширина доски, на которой сохранён урок (Android пишет 1920). 0 — неизвестно, без масштабирования.</summary>
        public double BoardWidth { get; set; }
        public List<MktPage> Pages { get; set; } = new List<MktPage>();
    }

    public class MktPage
    {
        public string Background { get; set; } = "White";
        public string Ink { get; set; } = "";
        /// <summary>Линии в переносимом виде (для Android-версии): цвет, толщина, точки x,y,...</summary>
        public List<MktStroke>? Strokes { get; set; }
        public List<MktText> Texts { get; set; } = new List<MktText>();
        public List<MktImage> Images { get; set; } = new List<MktImage>();
        public List<Maktabtuch.ThreeD.MktModel> Models { get; set; } = new();
        public string? Pdf { get; set; }
        public int PdfPage { get; set; }
    }

    public class MktStroke
    {
        /// <summary>Цвет #AARRGGBB.</summary>
        public string C { get; set; } = "#FF000000";
        public double W { get; set; } = 3;
        /// <summary>Маркер.</summary>
        public bool H { get; set; }
        /// <summary>Карандаш (Android).</summary>
        public bool Pc { get; set; }
        public double[] P { get; set; } = Array.Empty<double>();
    }

    public class MktImage
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        public string Data { get; set; } = "";
    }

    public class MktText
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public string Text { get; set; } = "";
        public string Color { get; set; } = "#FF000000";
        public double Size { get; set; } = 32;
    }

    public static class BoardFile
    {
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = false, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        /// <summary>Текущая ширина доски на экране: пишется в файл и используется для масштабирования при открытии.</summary>
        public static double CanvasWidth { get; set; }

        private static MktStroke ToMkt(Stroke s)
        {
            var pts = s.StylusPoints;
            var p = new double[pts.Count * 2];
            for (int i = 0; i < pts.Count; i++)
            {
                p[i * 2] = Math.Round(pts[i].X, 1);
                p[i * 2 + 1] = Math.Round(pts[i].Y, 1);
            }
            var da = s.DrawingAttributes;
            return new MktStroke { C = da.Color.ToString(), W = Math.Round(Math.Max(da.Width, da.Height), 2), H = da.IsHighlighter, P = p };
        }

        private static Stroke? FromMkt(MktStroke m)
        {
            if (m.P == null || m.P.Length < 2) return null;
            var pts = new StylusPointCollection();
            for (int i = 0; i + 1 < m.P.Length; i += 2) pts.Add(new StylusPoint(m.P[i], m.P[i + 1]));
            Color color;
            try { color = (Color)ColorConverter.ConvertFromString(m.C); } catch { color = Colors.Black; }
            var da = new DrawingAttributes { Color = color, Width = m.W, Height = m.W, IsHighlighter = m.H, FitToCurve = true };
            if (m.H) da.StylusTip = StylusTip.Rectangle;
            return new Stroke(pts, da);
        }

        public static void Save(string path, IList<BoardPage> pages)
        {
            var file = new MktFile { BoardWidth = Math.Round(CanvasWidth) };
            foreach (var p in pages)
            {
                var mp = new MktPage { Background = p.Background.ToString(), Pdf = p.PdfPath, PdfPage = p.PdfPage };
                if (p.Strokes.Count > 0)
                using (var ms = new MemoryStream())
                {
                    p.Strokes.Save(ms, true);
                    mp.Ink = Convert.ToBase64String(ms.ToArray());
                    mp.Strokes = p.Strokes.Select(ToMkt).ToList();
                }
                foreach (var tb in p.Elements.OfType<TextBox>())
                {
                    if (string.IsNullOrWhiteSpace(tb.Text)) continue;
                    mp.Texts.Add(new MktText
                    {
                        X = InkCanvas.GetLeft(tb),
                        Y = InkCanvas.GetTop(tb),
                        Width = double.IsNaN(tb.Width) ? 0 : tb.Width,
                        Text = tb.Text,
                        Color = (tb.Foreground as SolidColorBrush)?.Color.ToString() ?? "#FF000000",
                        Size = tb.FontSize
                    });
                }
                foreach (var img in p.Elements.OfType<Image>())
                {
                    if (img.Tag is not byte[] bytes) continue;
                    mp.Images.Add(new MktImage
                    {
                        X = InkCanvas.GetLeft(img),
                        Y = InkCanvas.GetTop(img),
                        W = img.Width,
                        H = img.Height,
                        Data = Convert.ToBase64String(bytes)
                    });
                }
                foreach (var m in p.Models.OfType<Maktabtuch.ThreeD.Model3DItem>()) mp.Models.Add(m.ToMkt());
                file.Pages.Add(mp);
            }
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(file, Json));
            File.Move(tmp, path, true);
        }

        public static List<BoardPage> Load(string path, Func<MktText, TextBox> makeText, Func<MktImage, Image?> makeImage, Func<Maktabtuch.ThreeD.MktModel, UIElement?> makeModel)
        {
            var file = JsonSerializer.Deserialize<MktFile>(File.ReadAllText(path), Json)
                       ?? throw new InvalidDataException("empty file");
            if (file.Format != "maktabtuch") throw new InvalidDataException("not a Maktabtuch file");
            // Урок с доски другой ширины (например, с Android) приводим к своей
            double k = file.BoardWidth > 0 && CanvasWidth > 0 ? CanvasWidth / file.BoardWidth : 1;
            bool scale = Math.Abs(k - 1) > 0.01;
            var pages = new List<BoardPage>();
            foreach (var mp in file.Pages)
            {
                if (scale)
                {
                    foreach (var t in mp.Texts) { t.X *= k; t.Y *= k; t.Width *= k; t.Size *= k; }
                    foreach (var im in mp.Images) { im.X *= k; im.Y *= k; im.W *= k; im.H *= k; }
                    foreach (var m in mp.Models ?? new()) { m.X *= k; m.Y *= k; m.W *= k; m.H *= k; }
                }
                var page = new BoardPage();
                if (Enum.TryParse<BoardBackground>(mp.Background, out var bg)) page.Background = bg;
                page.PdfPath = mp.Pdf;
                page.PdfPage = mp.PdfPage;
                if (!string.IsNullOrEmpty(mp.Ink))
                {
                    using var ms = new MemoryStream(Convert.FromBase64String(mp.Ink));
                    page.Strokes = new StrokeCollection(ms);
                }
                else if (mp.Strokes is { Count: > 0 })
                {
                    page.Strokes = new StrokeCollection(mp.Strokes.Select(FromMkt).Where(s => s != null).Cast<Stroke>());
                }
                if (scale && page.Strokes.Count > 0) page.Strokes.Transform(new Matrix(k, 0, 0, k, 0, 0), true);
                foreach (var im in mp.Images)
                    if (makeImage(im) is Image image) page.Elements.Add(image);
                foreach (var t in mp.Texts) page.Elements.Add(makeText(t));
                foreach (var m in mp.Models ?? new())
                    if (makeModel(m) is UIElement model) page.Models.Add(model);
                pages.Add(page);
            }
            if (pages.Count == 0) pages.Add(new BoardPage());
            return pages;
        }
    }
}
