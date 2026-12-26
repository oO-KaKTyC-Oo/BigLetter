using System;
using System.Text;
using System.Text.RegularExpressions;

public static class Capitalizer
{
    static readonly Regex ShortForms = new Regex(
        @"(?:^|[^\p{L}])(?:г|ул|д|стр|рис|им|руб|см|напр|т|е|др|тд|тп|mr|mrs|ms|dr|prof|e\.g|i\.e)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string Fix(string text)
    {
        if (String.IsNullOrEmpty(text)) return text;
        var output = new StringBuilder(text);
        bool start = true;
        for (int i = 0; i < text.Length; ++i)
        {
            char c = text[i];
            if (Char.IsLetter(c))
            {
                if (start) output[i] = Char.ToUpperInvariant(c);
                start = false;
            }
            else if (Char.IsDigit(c)) start = false;
            else if ("\r\n!?…".IndexOf(c) >= 0) start = true;
            else if (c == '.')
            {
                // A dot inside an address or number does not end a sentence.
                if (i + 1 < text.Length && Char.IsLetterOrDigit(text[i + 1])) continue;
                int from = Math.Max(0, i - 12);
                start = (i > 0 && text[i - 1] == '.') ||
                        !ShortForms.IsMatch(text.Substring(from, i - from));
            }
        }
        return output.ToString();
    }
}
