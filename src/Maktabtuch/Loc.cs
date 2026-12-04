using System.Collections.Generic;

namespace Maktabtuch
{
    /// <summary>Простая локализация интерфейса: русский и узбекский (латиница).</summary>
    public static class Loc
    {
        public static string Lang { get; set; } = "ru";

        private static readonly Dictionary<string, (string ru, string uz)> S = new()
        {
            ["tools"] = ("Инструменты", "Asboblar"),
            ["books"] = ("Учебники", "Darsliklar"),
            ["curtain"] = ("Шторка", "Parda"),
            ["timer"] = ("Таймер", "Taymer"),
            ["image"] = ("Картинка", "Rasm"),
            ["openPdf"] = ("Открыть свой PDF", "O'z PDF faylini ochish"),
            ["pdfFilter"] = ("PDF-файлы (*.pdf)|*.pdf", "PDF fayllar (*.pdf)|*.pdf"),
            ["imageFilter"] = ("Картинки|*.png;*.jpg;*.jpeg;*.bmp;*.gif", "Rasmlar|*.png;*.jpg;*.jpeg;*.bmp;*.gif"),
            ["goToPage"] = ("Перейти к странице (1–{0}):", "Sahifaga o'tish (1–{0}):"),
            ["pdfError"] = ("Не удалось открыть PDF:", "PDF faylni ochib bo'lmadi:"),
            ["pdfMissing"] = ("Файл PDF не найден:", "PDF fayl topilmadi:"),
            ["moveBar"] = ("Перетащите, чтобы переместить панель", "Panelni ko'chirish uchun torting"),
            ["catalogTitle"] = ("Учебники", "Darsliklar"),
            ["all"] = ("Все", "Hammasi"),
            ["grade"] = ("класс", "sinf"),
            ["download"] = ("Скачать", "Yuklab olish"),
            ["openBook"] = ("Открыть", "Ochish"),
            ["downloading"] = ("Загрузка…", "Yuklanmoqda…"),
            ["downloaded"] = ("Скачан", "Yuklangan"),
            ["deleteBook"] = ("Удалить с компьютера", "Kompyuterdan o'chirish"),
            ["refresh"] = ("Обновить список", "Ro'yxatni yangilash"),
            ["addByLink"] = ("Добавить по ссылке", "Havola orqali qo'shish"),
            ["linkPrompt"] = ("Ссылка на PDF-файл учебника:", "Darslik PDF fayliga havola:"),
            ["titlePrompt"] = ("Название учебника:", "Darslik nomi:"),
            ["gradePrompt"] = ("Класс (1–11):", "Sinf (1–11):"),
            ["noBooks"] = ("Список учебников пока пуст. Нажмите «Добавить по ссылке» или «Открыть свой PDF».", "Darsliklar ro'yxati hozircha bo'sh. «Havola orqali qo'shish» yoki «O'z PDF faylini ochish» tugmasini bosing."),
            ["downloadError"] = ("Не удалось скачать учебник. Проверьте интернет.", "Darslikni yuklab bo'lmadi. Internetni tekshiring."),
            ["notPdf"] = ("По ссылке не PDF-файл.", "Havolada PDF fayl emas."),
            ["close"] = ("Закрыть", "Yopish"),
            ["ok"] = ("OK", "OK"),
            ["natlib"] = ("Учебники Нацбиблиотеки", "Milliy kutubxona darsliklari"),
            ["menu"] = ("Меню", "Menyu"),
            ["select"] = ("Выбор", "Tanlash"),
            ["pen"] = ("Ручка", "Ruchka"),
            ["highlighter"] = ("Маркер", "Marker"),
            ["eraser"] = ("Ластик", "O'chirg'ich"),
            ["shapes"] = ("Фигуры", "Shakllar"),
            ["text"] = ("Текст", "Matn"),
            ["color"] = ("Цвет", "Rang"),
            ["undo"] = ("Отменить", "Bekor"),
            ["redo"] = ("Вернуть", "Qaytarish"),
            ["clear"] = ("Очистить", "Tozalash"),
            ["delete"] = ("Удалить", "O'chirish"),
            ["page"] = ("Стр.", "Sah."),
            ["addPage"] = ("Новая стр.", "Yangi sah."),
            ["delPage"] = ("Удалить стр.", "Sah. o'chirish"),
            ["fullscreen"] = ("Весь экран", "To'liq ekran"),
            ["window"] = ("Окно", "Oyna"),
            ["new"] = ("Новый урок", "Yangi dars"),
            ["open"] = ("Открыть", "Ochish"),
            ["save"] = ("Сохранить", "Saqlash"),
            ["saveAs"] = ("Сохранить как", "Boshqa nomda saqlash"),
            ["export"] = ("Сохранить картинкой", "Rasm sifatida saqlash"),
            ["background"] = ("Фон", "Fon"),
            ["language"] = ("O'zbekcha", "Русский"),
            ["exit"] = ("Выход", "Chiqish"),
            ["bgWhite"] = ("Белый", "Oq"),
            ["bgGrid"] = ("Клетка", "Katak"),
            ["bgLines"] = ("Линейка", "Chiziq"),
            ["bgGreen"] = ("Зелёная доска", "Yashil doska"),
            ["bgBlack"] = ("Чёрный", "Qora"),
            ["thickness"] = ("Толщина", "Qalinlik"),
            ["eraserSize"] = ("Размер ластика", "O'chirg'ich o'lchami"),
            ["eraseStroke"] = ("Стирать линию целиком", "Chiziqni butunlay o'chirish"),
            ["line"] = ("Линия", "Chiziq"),
            ["arrow"] = ("Стрелка", "Strelka"),
            ["rect"] = ("Прямоугольник", "To'rtburchak"),
            ["ellipse"] = ("Круг / овал", "Doira / oval"),
            ["triangle"] = ("Треугольник", "Uchburchak"),
            ["fileFilter"] = ("Уроки Maktabtuch (*.mkt)|*.mkt", "Maktabtuch darslari (*.mkt)|*.mkt"),
            ["pngFilter"] = ("Картинка PNG (*.png)|*.png", "PNG rasm (*.png)|*.png"),
            ["untitled"] = ("Новый урок", "Yangi dars"),
            ["askSave"] = ("Сохранить изменения в уроке?", "Darsdagi o'zgarishlar saqlansinmi?"),
            ["askClear"] = ("Очистить всю страницу?", "Butun sahifa tozalansinmi?"),
            ["askDelPage"] = ("Удалить эту страницу?", "Bu sahifa o'chirilsinmi?"),
            ["openError"] = ("Не удалось открыть файл:", "Faylni ochib bo'lmadi:"),
            ["saveError"] = ("Не удалось сохранить файл:", "Faylni saqlab bo'lmadi:"),
            ["saved"] = ("Сохранено", "Saqlandi"),
            ["yes"] = ("Да", "Ha"),
            ["no"] = ("Нет", "Yo'q"),
            ["cancel"] = ("Отмена", "Bekor qilish"),
            ["about"] = ("О программе", "Dastur haqida"),
            ["aboutText"] = ("Maktabtuch — интерактивная доска для школ.\nВерсия ", "Maktabtuch — maktablar uchun interaktiv doska.\nVersiya "),
        };

        public static string T(string key)
        {
            if (S.TryGetValue(key, out var v)) return Lang == "uz" ? v.uz : v.ru;
            return key;
        }
    }
}
