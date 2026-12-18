using SmartUniversity.DocumentImport.Api.Models;

namespace SmartUniversity.DocumentImport.Api.Services.Validation;

public static class LessonValidator
{
    public static void Apply(ExtractedLesson lesson)
    {
        var problems = Collect(lesson);
        lesson.RecognitionStatus = problems.Any(x => x.Severity == "Error")
            ? RecognitionStatuses.Error
            : problems.Count > 0 ? RecognitionStatuses.NeedsReview : RecognitionStatuses.Recognized;
    }

    public static List<(string Code, string Message, string Severity)> Collect(ExtractedLesson lesson)
    {
        var list = new List<(string, string, string)>();
        if (string.IsNullOrWhiteSpace(lesson.Subject)) list.Add(("Subject", "Не указана дисциплина.", "Error"));
        if (lesson.LessonDate is null) list.Add(("Date", "Не указана дата занятия.", "Warning"));
        if (lesson.DayOfWeek is int day && lesson.LessonDate is DateOnly date && (int)date.DayOfWeek != day)
        {
            list.Add(("Weekday", "День недели не совпадает с датой.", "Error"));
        }

        if (lesson.StartTime is TimeOnly start && lesson.EndTime is TimeOnly end && end <= start)
        {
            list.Add(("Time", "Время окончания должно быть позже начала.", "Error"));
        }
        else if ((lesson.StartTime is null || lesson.EndTime is null) && lesson.PairNumber is null)
        {
            list.Add(("Time", "Не указаны время занятия и номер пары.", "Warning"));
        }

        if (string.IsNullOrWhiteSpace(lesson.Groups)) list.Add(("Group", "Не указана учебная группа.", "Warning"));
        if (string.IsNullOrWhiteSpace(lesson.Classroom) && lesson.PairNumber is null)
        {
            list.Add(("Room", "Не указаны аудитория и номер пары.", "Warning"));
        }

        if (string.IsNullOrWhiteSpace(lesson.LessonType)) list.Add(("Type", "Не указан вид занятия.", "Warning"));
        if (lesson.TeacherMatch == MatchLevels.None) list.Add(("Teacher", "Преподаватель в строке не сопоставлен с профилем.", "Warning"));
        if (lesson.TeacherMatch == MatchLevels.Probable) list.Add(("Teacher", "Совпадение ФИО вероятное, строку нужно проверить.", "Warning"));
        if (lesson.TeacherMatch == MatchLevels.Ambiguous) list.Add(("Teacher", "Есть однофамилец с теми же инициалами. Строка не назначена автоматически.", "Warning"));
        if (lesson.OcrConfidence is double confidence && confidence < 60)
        {
            list.Add(("Ocr", "Низкая уверенность OCR: " + confidence.ToString("0") + ".", "Warning"));
        }

        return list;
    }
}
