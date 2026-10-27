using System.Text;
using System.Text.RegularExpressions;

namespace WardlineAI.Api.Services.Chat;

// Best-effort Latin-to-Cyrillic for Bulgarian written in Latin letters
// ("шльокавица": "iskam da umrq", "pla4e mi se"), for detection only. The
// crisis check and the emotion classifier read the result; the message is
// stored, shown and sent to the model exactly as the user wrote it.
//
// A message is transliterated only when its Latin words look Bulgarian (more
// common Bulgarian words than English ones). English stays as it is, so the
// English crisis phrases still match and no English word turns into a
// spurious Bulgarian one ("to" would become "то").
public static partial class BulgarianTransliteration
{
    // Longest first: "sht" before "sh", "ya" before "y". "6t" is "sht" with
    // the digit for "sh" ("6te" is "ще").
    private static readonly (string Latin, string Cyrillic)[] Sequences =
    [
        ("sht", "щ"), ("6t", "щ"),
        ("sh", "ш"), ("ch", "ч"), ("zh", "ж"),
        ("ya", "я"), ("ia", "я"), ("yu", "ю"), ("iu", "ю"),
    ];

    private static readonly Dictionary<char, string> Letters = new()
    {
        ['a'] = "а", ['b'] = "б", ['c'] = "ц", ['d'] = "д", ['e'] = "е", ['f'] = "ф", ['g'] = "г",
        ['h'] = "х", ['i'] = "и", ['j'] = "ж", ['k'] = "к", ['l'] = "л", ['m'] = "м", ['n'] = "н",
        ['o'] = "о", ['p'] = "п", ['q'] = "я", ['r'] = "р", ['s'] = "с", ['t'] = "т", ['u'] = "у",
        ['v'] = "в", ['w'] = "щ", ['x'] = "х", ['y'] = "ъ", ['z'] = "з",
    };

    // Digits stand for letters only inside a word ("pla4e", "6te"); "2018" and
    // "6 часа" keep theirs.
    private static readonly Dictionary<char, string> DigitLetters = new() { ['4'] = "ч", ['6'] = "ш" };

    // Frequent words that, written in Latin letters, are Bulgarian and not
    // English. Single letters ("i", "e", "a", "s") and words shared with
    // English ("no", "me", "to") count for neither side.
    private static readonly HashSet<string> BulgarianWords =
    [
        "da", "ne", "se", "na", "za", "ot", "po", "sum", "sam", "si", "mi", "mu", "ti", "te", "ni", "vi",
        "az", "toi", "toy", "tq", "tya", "tia", "nie", "vie", "tova", "tuk", "tam", "che", "4e", "li",
        "ili", "ako", "kato", "kogato", "ama", "samo", "bez", "pak", "veche", "ve4e", "sega", "oshte",
        "o6te", "shte", "6te", "kak", "kakvo", "kade", "kude", "kyde", "koga", "zashto", "za6to", "nqma",
        "nyama", "niama", "imam", "ima", "iskam", "iska", "moga", "mozhe", "moje", "trqbva", "tryabva",
        "triabva", "mnogo", "malko", "vsichko", "vsi4ko", "nishto", "ni6to", "dobre", "losho", "lo6o",
        "zdravei", "zdrasti", "blagodarq", "blagodarya", "molq", "molya", "mersi",
    ];

    private static readonly HashSet<string> EnglishWords =
    [
        "the", "and", "you", "your", "is", "are", "am", "was", "were", "be", "been", "im", "i'm", "want",
        "wanna", "my", "it", "its", "it's", "this", "that", "what", "how", "do", "does", "did", "don't",
        "dont", "have", "has", "not", "of", "for", "with", "in", "on", "at", "so", "but", "just", "can",
        "will", "would", "feel", "kill", "die", "myself", "life", "live", "about", "if", "or", "all",
        "he", "she", "we", "they", "there", "here", "who", "why", "when", "where", "please", "thanks",
        "hello", "really", "very", "much", "good", "bad", "to",
    ];

    public static string ForDetection(string text)
    {
        if (string.IsNullOrEmpty(text) || !LatinWord().IsMatch(text))
        {
            return text;
        }

        var words = LatinWord().Matches(text).Select(match => match.Value.ToLowerInvariant()).ToList();
        var bulgarian = words.Count(BulgarianWords.Contains);
        var english = words.Count(EnglishWords.Contains);

        if (bulgarian <= english)
        {
            return text;
        }

        return LatinWord().Replace(text, match => Transliterate(match.Value.ToLowerInvariant()));
    }

    private static string Transliterate(string word)
    {
        var hasLetter = word.Any(char.IsAsciiLetter);
        var result = new StringBuilder(word.Length);

        for (var i = 0; i < word.Length;)
        {
            var sequence = Sequences.FirstOrDefault(pair => string.CompareOrdinal(word, i, pair.Latin, 0, pair.Latin.Length) == 0);

            if (sequence.Latin is not null)
            {
                result.Append(sequence.Cyrillic);
                i += sequence.Latin.Length;
                continue;
            }

            var c = word[i];

            if (Letters.TryGetValue(c, out var letter) || (hasLetter && DigitLetters.TryGetValue(c, out letter)))
            {
                result.Append(letter);
            }
            else
            {
                result.Append(c);
            }

            i++;
        }

        return result.ToString();
    }

    // A run of Latin letters, digits and apostrophes containing at least one
    // Latin letter: a word as someone typing in Latin letters writes it.
    [GeneratedRegex(@"[A-Za-z0-9']*[A-Za-z][A-Za-z0-9']*")]
    private static partial Regex LatinWord();
}
