namespace Vet360.Web.Services;

public static class PetAgeFormatter
{
    public static string Format(DateOnly birthDate, DateOnly today)
    {
        var years = today.Year - birthDate.Year;
        if (birthDate.AddYears(years) > today)
        {
            years--;
        }

        if (years > 0)
        {
            return $"{years} yaşında";
        }

        var months = (today.Year - birthDate.Year) * 12 + today.Month - birthDate.Month;
        if (birthDate.Day > today.Day)
        {
            months--;
        }

        return months <= 0 ? "1 aydan küçük" : $"{months} aylık";
    }
}
