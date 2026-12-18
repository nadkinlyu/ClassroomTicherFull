namespace SmartUniversity.SchedulePlanning.Api.Services;

public static class SemesterCalendar
{
    public const int OddWeeks = 17;
    public const int EvenWeeks = 18;
    public const decimal HoursPerPair = 2m;

    public static int Weeks(int semester)
    {
        if (semester < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(semester));
        }

        return semester % 2 == 0 ? EvenWeeks : OddWeeks;
    }

    public static string Describe(int semester)
    {
        var weeks = Weeks(semester);
        var parity = semester % 2 == 0 ? "Чётный" : "Нечётный";
        return $"{parity} семестр {semester}: {weeks} недель.";
    }

    public static string DayName(int dayOfWeek) => dayOfWeek switch
    {
        1 => "понедельник",
        2 => "вторник",
        3 => "среда",
        4 => "четверг",
        5 => "пятница",
        6 => "суббота",
        _ => dayOfWeek.ToString()
    };
}
