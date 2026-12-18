using System.Text.RegularExpressions;
using SmartUniversity.DocumentImport.Api.Models;
using SmartUniversity.DocumentImport.Api.Services.ScheduleParsers;

namespace SmartUniversity.DocumentImport.Api.Services.Validation;

public sealed class TeacherCard
{
    public string UserId { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string? MiddleName { get; init; }
    public IReadOnlyList<string> Aliases { get; init; } = [];
}

public sealed class TeacherMatchResult
{
    public string Level { get; init; } = MatchLevels.None;
    public string? UserId { get; init; }
    public string? Normalized { get; init; }
}

public static class TeacherMatcher
{
    private static readonly string[] Phrases = ["ст преп", "к т н", "к п н", "д т н", "д п н"];
    private static readonly string[] Titles = ["доцент", "доц", "профессор", "проф", "преподаватель", "преп", "ассистент", "асс", "старший", "ст", "phd"];

    public static TeacherMatchResult Match(string? raw, TeacherCard teacher, IReadOnlyList<TeacherCard> namesakes)
    {
        if (string.IsNullOrWhiteSpace(raw) || string.IsNullOrWhiteSpace(teacher.LastName))
        {
            return new TeacherMatchResult { Level = MatchLevels.None, Normalized = ScheduleText.Norm(raw) };
        }

        var teacherKey = KeyFromPerson(teacher.LastName, teacher.FirstName, teacher.MiddleName);
        var namesakeKeys = namesakes
            .Select(x => KeyFromPerson(x.LastName, x.FirstName, x.MiddleName))
            .Where(x => x.Surname.Length > 0)
            .ToList();
        var best = MatchLevels.None;
        string? normalized = null;
        var exactOnSharedKey = false;
        foreach (var part in Split(raw))
        {
            var fragment = KeyFromFragment(part);
            if (fragment is null)
            {
                continue;
            }

            normalized ??= fragment.Value.Surname;
            var level = Compare(fragment.Value, teacherKey);
            if (level == MatchLevels.None)
            {
                foreach (var alias in teacher.Aliases)
                {
                    var aliasKey = KeyFromFragment(alias);
                    if (aliasKey is not null && SameKey(fragment.Value, aliasKey.Value))
                    {
                        level = MatchLevels.Exact;
                        break;
                    }
                }
            }

            if (level == MatchLevels.Exact && namesakeKeys.Any(x => SameKey(x, teacherKey) && SameKey(fragment.Value, x)))
            {
                exactOnSharedKey = true;
            }

            if (Rank(level) > Rank(best))
            {
                best = level;
            }
        }

        if (exactOnSharedKey)
        {
            return new TeacherMatchResult { Level = MatchLevels.Ambiguous, Normalized = normalized };
        }

        return new TeacherMatchResult
        {
            Level = best,
            UserId = best == MatchLevels.Exact ? teacher.UserId : null,
            Normalized = normalized
        };
    }

    private static IEnumerable<string> Split(string raw) =>
        Regex.Split(raw, @"[,;/|\n]+").Select(Strip).Where(x => x.Length > 0);

    private static string Strip(string value)
    {
        var text = ScheduleText.Norm(value);
        foreach (var phrase in Phrases)
        {
            text = Regex.Replace(text, $@"(?<!\p{{L}}){Regex.Escape(phrase)}(?!\p{{L}})", " ");
        }

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(x => !Titles.Contains(x));
        return string.Join(' ', words);
    }

    private static NameKey KeyFromPerson(string last, string first, string? middle) =>
        new(ScheduleText.Norm(last).Replace(" ", string.Empty), Initial(first), Initial(middle));

    private static NameKey? KeyFromFragment(string fragment)
    {
        var parts = fragment.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts[0].Length < 2)
        {
            return null;
        }

        var surname = parts[0];
        char? first = null;
        char? middle = null;
        if (parts.Length >= 2)
        {
            first = parts[1].Length == 1 ? parts[1][0] : Initial(parts[1]);
        }

        if (parts.Length >= 3)
        {
            middle = parts[2].Length == 1 ? parts[2][0] : Initial(parts[2]);
        }

        return new NameKey(surname, first, middle);
    }

    private static string Compare(NameKey fragment, NameKey person)
    {
        var surnameDistance = Distance(fragment.Surname, person.Surname);
        if (surnameDistance > 1)
        {
            return MatchLevels.None;
        }

        var surnameExact = surnameDistance == 0;
        if (fragment.First is null)
        {
            return surnameExact ? MatchLevels.Probable : MatchLevels.None;
        }

        if (person.First is null || fragment.First != person.First)
        {
            return MatchLevels.None;
        }

        if (fragment.Middle is not null && person.Middle is not null && fragment.Middle != person.Middle)
        {
            return MatchLevels.None;
        }

        if (!surnameExact)
        {
            return MatchLevels.Probable;
        }

        return MatchLevels.Exact;
    }

    private static bool SameKey(NameKey left, NameKey right) =>
        left.Surname == right.Surname && left.First == right.First && left.Middle == right.Middle;

    private static char? Initial(string? word)
    {
        var norm = ScheduleText.Norm(word).Replace(" ", string.Empty);
        return norm.Length == 0 ? null : norm[0];
    }

    private static int Rank(string level) => level switch
    {
        MatchLevels.Exact => 3,
        MatchLevels.Probable => 2,
        MatchLevels.Ambiguous => 2,
        _ => 0
    };

    private static int Distance(string left, string right)
    {
        if (Math.Abs(left.Length - right.Length) > 1)
        {
            return 2;
        }

        var matrix = new int[left.Length + 1, right.Length + 1];
        for (var i = 0; i <= left.Length; i++) matrix[i, 0] = i;
        for (var j = 0; j <= right.Length; j++) matrix[0, j] = j;
        for (var i = 1; i <= left.Length; i++)
        {
            for (var j = 1; j <= right.Length; j++)
            {
                var cost = left[i - 1] == right[j - 1] ? 0 : 1;
                matrix[i, j] = Math.Min(Math.Min(matrix[i - 1, j] + 1, matrix[i, j - 1] + 1), matrix[i - 1, j - 1] + cost);
            }
        }

        return matrix[left.Length, right.Length];
    }

    private readonly record struct NameKey(string Surname, char? First, char? Middle);
}
