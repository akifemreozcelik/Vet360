using Vet360.Web.Models.ViewModels;

namespace Vet360.Web.Services;

public static class VaccinationSchedule
{
    public static IReadOnlyList<VaccinationListItemViewModel> ApplyStatuses(
        IEnumerable<VaccinationListItemViewModel> source,
        DateOnly today)
    {
        var records = source.ToList();
        var currentRecordIds = records
            .GroupBy(record => record.PetId)
            .SelectMany(petRecords => petRecords
                .GroupBy(record => record.VaccineName.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(group => group
                    .OrderByDescending(record => record.VaccinationDate)
                    .ThenByDescending(record => record.Id)
                    .First()
                    .Id))
            .ToHashSet();
        var lastUpcomingDate = today.AddDays(30);

        foreach (var record in records)
        {
            if (!currentRecordIds.Contains(record.Id))
            {
                record.Status = "Önceki doz";
            }
            else if (!record.NextDoseDate.HasValue)
            {
                record.Status = "Sonraki doz planlanmamış";
            }
            else if (record.NextDoseDate.Value < today)
            {
                record.Status = "Gecikmiş";
            }
            else if (record.NextDoseDate.Value == today)
            {
                record.Status = "Bugün";
            }
            else if (record.NextDoseDate.Value <= lastUpcomingDate)
            {
                record.Status = "Yaklaşan";
            }
            else
            {
                record.Status = "İleri tarihli";
            }
        }

        return records;
    }
}
