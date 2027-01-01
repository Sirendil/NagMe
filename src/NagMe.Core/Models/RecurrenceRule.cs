namespace NagMe.Core.Models;

public sealed class SubtaskTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public List<SubtaskTemplate> Subtasks { get; set; } = new();

    public SubtaskTemplate Clone()
    {
        return new SubtaskTemplate
        {
            Id = Guid.NewGuid(),
            Title = Title,
            Subtasks = Subtasks.Select(s => s.Clone()).ToList()
        };
    }
}

public sealed class RecurrenceRule
{
    private int _interval = 1;
    private int _dayOfMonth = 1;
    private int _monthOfYear = 1;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public string? ColorTag { get; set; }

    public bool IsPriority { get; set; }

    public bool IsEnabled { get; set; } = true;

    public RecurrencePattern Pattern { get; set; } = RecurrencePattern.Daily;

    public int Interval
    {
        get => _interval;
        set => _interval = Math.Max(1, value);
    }

    public List<DayOfWeek> DaysOfWeek { get; set; } = new();

    public int DayOfMonth
    {
        get => _dayOfMonth;
        set => _dayOfMonth = Math.Clamp(value, 1, 31);
    }

    public int MonthOfYear
    {
        get => _monthOfYear;
        set => _monthOfYear = Math.Clamp(value, 1, 12);
    }

    public DateOnly StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public ReminderConfig ReminderTemplate { get; set; } = new();

    public List<SubtaskTemplate> Subtasks { get; set; } = new();

    public DateOnly? LastGeneratedDate { get; set; }

    public bool MatchesDate(DateOnly date)
    {
        if (!IsEnabled)
            return false;

        if (date < StartDate)
            return false;

        if (EndDate.HasValue && date > EndDate.Value)
            return false;

        return Pattern switch
        {
            RecurrencePattern.Daily => (date.DayNumber - StartDate.DayNumber) % Math.Max(1, Interval) == 0,
            RecurrencePattern.Weekly => DaysOfWeek.Contains(date.DayOfWeek),
            RecurrencePattern.Monthly => date.Day == Math.Min(DayOfMonth, DateTime.DaysInMonth(date.Year, date.Month)),
            RecurrencePattern.Yearly => date.Month == MonthOfYear &&
                                        date.Day == Math.Min(DayOfMonth, DateTime.DaysInMonth(date.Year, date.Month)),
            _ => false
        };
    }

    public string GetLocalizedSummary() => GetSummary(Services.LocalizationCore.IsRussian);

    public string GetRussianSummary() => GetSummary(isRussian: true);

    public string GetSummary(bool isRussian)
    {
        if (isRussian)
        {
            return Pattern switch
            {
                RecurrencePattern.Daily when Interval <= 1 => "Каждый день",
                RecurrencePattern.Daily => $"Каждые {Interval} дн.",
                RecurrencePattern.Weekly => FormatWeeklySummary(isRussian: true),
                RecurrencePattern.Monthly => $"Ежемесячно {DayOfMonth}-го",
                RecurrencePattern.Yearly => $"Ежегодно {DayOfMonth} {GetMonthGenitive(MonthOfYear)}",
                _ => "Повтор"
            };
        }

        return Pattern switch
        {
            RecurrencePattern.Daily when Interval <= 1 => "Every day",
            RecurrencePattern.Daily => $"Every {Interval} d.",
            RecurrencePattern.Weekly => FormatWeeklySummary(isRussian: false),
            RecurrencePattern.Monthly => $"Monthly on day {DayOfMonth}",
            RecurrencePattern.Yearly => $"Yearly on {GetMonthNominative(MonthOfYear, isRussian: false)} {DayOfMonth}",
            _ => "Repeat"
        };
    }

    private string FormatWeeklySummary(bool isRussian)
    {
        if (DaysOfWeek.Count == 0)
            return isRussian ? "По дням недели (не выбрано)" : "Weekly (none selected)";

        var ordered = new[]
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        var selected = ordered.Where(d => DaysOfWeek.Contains(d)).ToList();
        if (selected.Count == 7)
            return isRussian ? "Каждый день" : "Every day";
        if (selected.Count == 5 &&
            !DaysOfWeek.Contains(DayOfWeek.Saturday) &&
            !DaysOfWeek.Contains(DayOfWeek.Sunday))
            return isRussian ? "По будням" : "Weekdays";
        if (selected.Count == 2 &&
            DaysOfWeek.Contains(DayOfWeek.Saturday) &&
            DaysOfWeek.Contains(DayOfWeek.Sunday))
            return isRussian ? "По выходным" : "Weekends";

        return string.Join(", ", selected.Select(d => GetDayShort(d, isRussian)));
    }

    public static string GetDayShort(DayOfWeek day) => GetDayShort(day, isRussian: true);

    public static string GetDayShort(DayOfWeek day, bool isRussian) => isRussian
        ? day switch
        {
            DayOfWeek.Monday => "Пн",
            DayOfWeek.Tuesday => "Вт",
            DayOfWeek.Wednesday => "Ср",
            DayOfWeek.Thursday => "Чт",
            DayOfWeek.Friday => "Пт",
            DayOfWeek.Saturday => "Сб",
            DayOfWeek.Sunday => "Вс",
            _ => ""
        }
        : day switch
        {
            DayOfWeek.Monday => "Mon",
            DayOfWeek.Tuesday => "Tue",
            DayOfWeek.Wednesday => "Wed",
            DayOfWeek.Thursday => "Thu",
            DayOfWeek.Friday => "Fri",
            DayOfWeek.Saturday => "Sat",
            DayOfWeek.Sunday => "Sun",
            _ => ""
        };

    public static string GetMonthGenitive(int month) => month switch
    {
        1 => "января",
        2 => "февраля",
        3 => "марта",
        4 => "апреля",
        5 => "мая",
        6 => "июня",
        7 => "июля",
        8 => "августа",
        9 => "сентября",
        10 => "октября",
        11 => "ноября",
        12 => "декабря",
        _ => ""
    };

    public static string GetMonthNominative(int month) => GetMonthNominative(month, isRussian: true);

    public static string GetMonthNominative(int month, bool isRussian) => isRussian
        ? month switch
        {
            1 => "Январь",
            2 => "Февраль",
            3 => "Март",
            4 => "Апрель",
            5 => "Май",
            6 => "Июнь",
            7 => "Июль",
            8 => "Август",
            9 => "Сентябрь",
            10 => "Октябрь",
            11 => "Ноябрь",
            12 => "Декабрь",
            _ => ""
        }
        : month switch
        {
            1 => "January",
            2 => "February",
            3 => "March",
            4 => "April",
            5 => "May",
            6 => "June",
            7 => "July",
            8 => "August",
            9 => "September",
            10 => "October",
            11 => "November",
            12 => "December",
            _ => ""
        };
}
