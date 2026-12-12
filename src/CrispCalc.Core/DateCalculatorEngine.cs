namespace CrispCalc.Core;

public sealed record DateDifferenceResult(int Years, int Months, int Weeks, int Days, int TotalDays);
public sealed record DateAddResult(DateTime Date);

public static class DateCalculatorEngine
{
    public static DateDifferenceResult Difference(DateTime start, DateTime end)
    {
        if (end.Date < start.Date)
        {
            (start, end) = (end, start);
        }

        DateTime s = start.Date;
        DateTime e = end.Date;
        int totalDays = (e - s).Days;

        int years = e.Year - s.Year;
        int months = e.Month - s.Month;
        int days = e.Day - s.Day;

        if (days < 0)
        {
            months--;
            DateTime prevMonth = e.AddMonths(-1);
            days += DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month);
        }
        if (months < 0)
        {
            years--;
            months += 12;
        }

        int weeks = totalDays / 7;
        int remDays = totalDays % 7;
        return new DateDifferenceResult(years, months, weeks, remDays, totalDays);
    }

    public static DateAddResult Add(DateTime start, int years, int months, int days, bool subtract = false)
    {
        int sign = subtract ? -1 : 1;
        DateTime result = start.Date.AddYears(sign * years).AddMonths(sign * months).AddDays(sign * days);
        return new DateAddResult(result);
    }
}
