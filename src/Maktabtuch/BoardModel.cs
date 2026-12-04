using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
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
        public List<MktPage> Pages { get; set; } = new List<MktPage>();
    }

    public class MktPage
    {
        public string Background { get; set; } = "White";
        public string Ink { get; set; } = "";
        public List<MktText> Texts { get; set; } = new List<MktText>();
        public List<MktImage> Images { get; set; } = new List<MktImage>();
        public List<Maktabtuch.ThreeD.MktModel> Models { get; set; } = new();
        public string? Pdf { get; set; }
        public int PdfPage { get; set; }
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

        public static void Save(string path, IList<BoardPage> pages)
        {
            var file = new MktFile();
            foreach (var p in pages)
            {
                var mp = new MktPage { Background = p.Background.ToString(), Pdf = p.PdfPath, PdfPage = p.PdfPage };
                if (p.Strokes.Count > 0)
                using (var ms = new MemoryStream())
                {
                    p.Strokes.Save(ms, true);
                    mp.Ink = Convert.ToBase64String(ms.ToArray());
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
            var pages = new List<BoardPage>();
            foreach (var mp in file.Pages)
            {
                var page = new BoardPage();
                if (Enum.TryParse<BoardBackground>(mp.Background, out var bg)) page.Background = bg;
                page.PdfPath = mp.Pdf;
                page.PdfPage = mp.PdfPage;
                if (!string.IsNullOrEmpty(mp.Ink))
                {
                    using var ms = new MemoryStream(Convert.FromBase64String(mp.Ink));
                    page.Strokes = new StrokeCollection(ms);
                }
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
