using System;
using System.IO;
using System.Windows.Forms;

class Tests
{
    static int checks;
    static void Check(string input, string expected)
    {
        string actual = Capitalizer.Fix(input);
        if (actual != expected || Capitalizer.Fix(actual) != expected)
            throw new Exception(input + " => " + actual + " expected " + expected);
        checks++;
    }

    [STAThread]
    static void Main()
    {
        Check(null, null);
        Check("", "");
        Check("  ", "  ");
        Check("привет. как дела? отлично!", "Привет. Как дела? Отлично!");
        Check("«ёлка!» — да… ещё.", "«Ёлка!» — Да… Ещё.");
        Check("hello... world?! ok", "Hello... World?! Ok");
        Check("тЕСТ\r\nновая\nстрока", "ТЕСТ\r\nНовая\nСтрока");
        Check("цена 3.14 руб. за штуку", "Цена 3.14 руб. за штуку");
        Check("почта a.b@mail.ru. готово", "Почта a.b@mail.ru. Готово");
        Check("это т. е. пример", "Это т. е. пример");
        Check("123 слова. ещё", "123 слова. Ещё");
        Check("😊 привет! (мир)", "😊 Привет! (Мир)");
        Check("élève. über", "Élève. Über");
        Check("сайт https://example.com", "Сайт https://example.com");
        using (var form = new Editor(false))
        {
            form.Show();
            form.Input.Text = "привет. мир";
            if (form.Input.Text != "Привет. Мир") throw new Exception("Paste");
            form.Input.Select(8, 3);
            form.Input.SelectedText = "ёж";
            if (form.Input.Text != "Привет. Ёж" || form.Input.SelectionStart != 10)
                throw new Exception("Selection");
            form.Close();
        }
        Console.WriteLine(checks + " text cases + idempotence + UI paste and caret passed");
    }
}
