using System.ComponentModel.DataAnnotations;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.Enums;
using Xunit;

namespace Vet360.Tests;

public class EntityValidationTests
{
    [Fact]
    public void Service_WithValidValues_PassesValidation()
    {
        var service = new Service
        {
            ClinicId = 1,
            Name = "Genel Muayene",
            DurationMinutes = 30,
            Price = 750m
        };

        Assert.Empty(Validate(service));
    }

    [Fact]
    public void Service_WithNegativePrice_FailsValidation()
    {
        var service = new Service
        {
            Name = "Genel Muayene",
            DurationMinutes = 30,
            Price = -1m
        };

        Assert.Contains(Validate(service), error => error.MemberNames.Contains(nameof(Service.Price)));
    }

    [Fact]
    public void Service_WithZeroDuration_FailsValidation()
    {
        var service = new Service
        {
            Name = "Genel Muayene",
            DurationMinutes = 0,
            Price = 750m
        };

        Assert.Contains(Validate(service), error => error.MemberNames.Contains(nameof(Service.DurationMinutes)));
    }

    [Fact]
    public void Service_WithoutName_FailsValidation()
    {
        var service = new Service
        {
            DurationMinutes = 30,
            Price = 750m
        };

        Assert.Contains(Validate(service), error => error.MemberNames.Contains(nameof(Service.Name)));
    }

    [Fact]
    public void Pet_WithValidValues_PassesValidation()
    {
        var pet = new Pet
        {
            OwnerId = "owner-1",
            Name = "Mavi",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2)),
            Weight = 4.25m
        };

        Assert.Empty(Validate(pet));
    }

    [Fact]
    public void Pet_WithNegativeWeight_FailsValidation()
    {
        var pet = new Pet
        {
            OwnerId = "owner-1",
            Name = "Mavi",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2)),
            Weight = -0.01m
        };

        Assert.Contains(Validate(pet), error => error.MemberNames.Contains(nameof(Pet.Weight)));
    }

    [Fact]
    public void Pet_WithoutWeight_FailsValidation()
    {
        var pet = new Pet
        {
            OwnerId = "owner-1",
            Name = "Mavi",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2)),
            Weight = null
        };

        Assert.Contains(Validate(pet), error => error.MemberNames.Contains(nameof(Pet.Weight)));
    }

    [Fact]
    public void Pet_WithZeroWeight_FailsValidation()
    {
        var pet = new Pet
        {
            OwnerId = "owner-1",
            Name = "Mavi",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2)),
            Weight = 0m
        };

        Assert.Contains(Validate(pet), error => error.MemberNames.Contains(nameof(Pet.Weight)));
    }

    [Fact]
    public void Pet_WithoutBreed_FailsValidation()
    {
        var pet = new Pet
        {
            OwnerId = "owner-1",
            Name = "Mavi",
            Species = "Kedi",
            Breed = string.Empty,
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-2)),
            Weight = 4.25m
        };

        Assert.Contains(Validate(pet), error => error.MemberNames.Contains(nameof(Pet.Breed)));
    }

    [Fact]
    public void Pet_WithFutureBirthDate_FailsValidation()
    {
        var pet = new Pet
        {
            OwnerId = "owner-1",
            Name = "Mavi",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            Weight = 4.25m
        };

        Assert.Contains(Validate(pet), error => error.MemberNames.Contains(nameof(Pet.BirthDate)));
    }

    [Fact]
    public void VaccinationRecord_WithValidValues_PassesValidation()
    {
        var record = new VaccinationRecord
        {
            PetId = 1,
            VeterinarianId = 1,
            VaccineName = "Karma aşı",
            VaccinationDate = new DateOnly(2026, 1, 10),
            NextDoseDate = new DateOnly(2026, 2, 10)
        };

        Assert.Empty(Validate(record));
    }

    [Fact]
    public void VaccinationRecord_WithNextDoseBeforeVaccination_FailsValidation()
    {
        var record = new VaccinationRecord
        {
            PetId = 1,
            VeterinarianId = 1,
            VaccineName = "Karma aşı",
            VaccinationDate = new DateOnly(2026, 2, 10),
            NextDoseDate = new DateOnly(2026, 2, 9)
        };

        Assert.Contains(Validate(record), error => error.MemberNames.Contains(nameof(VaccinationRecord.NextDoseDate)));
    }

    [Fact]
    public void VeterinarianAvailability_WithValidRange_PassesValidation()
    {
        var availability = new VeterinarianAvailability
        {
            VeterinarianId = 1,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(17, 0)
        };

        Assert.Empty(Validate(availability));
    }

    [Fact]
    public void VeterinarianAvailability_WithEndBeforeStart_FailsValidation()
    {
        var availability = new VeterinarianAvailability
        {
            VeterinarianId = 1,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(17, 0),
            EndTime = new TimeOnly(9, 0)
        };

        Assert.Contains(Validate(availability), error => error.MemberNames.Contains(nameof(VeterinarianAvailability.EndTime)));
    }

    [Fact]
    public void ClinicWorkingHour_WhenClosed_DoesNotRequireAnOpenTimeRange()
    {
        var workingHour = new ClinicWorkingHour
        {
            ClinicId = 1,
            DayOfWeek = DayOfWeek.Sunday,
            IsClosed = true
        };

        Assert.Empty(Validate(workingHour));
    }

    [Fact]
    public void ClinicWorkingHour_WithValidOpenRange_PassesValidation()
    {
        var workingHour = new ClinicWorkingHour
        {
            ClinicId = 1,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(18, 0)
        };

        Assert.Empty(Validate(workingHour));
    }

    [Fact]
    public void ClinicWorkingHour_WithEndBeforeStart_FailsValidation()
    {
        var workingHour = new ClinicWorkingHour
        {
            ClinicId = 1,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(18, 0),
            EndTime = new TimeOnly(9, 0)
        };

        Assert.Contains(Validate(workingHour), error => error.MemberNames.Contains(nameof(ClinicWorkingHour.EndTime)));
    }

    [Fact]
    public void NewAppointment_HasPendingStatus()
    {
        var appointment = new Appointment();

        Assert.Equal(AppointmentStatus.Pending, appointment.Status);
    }

    [Fact]
    public void Appointment_WithEndBeforeStart_FailsValidation()
    {
        var appointment = new Appointment
        {
            PetId = 1,
            VeterinarianId = 1,
            ServiceId = 1,
            StartDateTime = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
            EndDateTime = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero),
            DurationMinutes = 60,
            Price = 500m
        };

        Assert.Contains(Validate(appointment), error => error.MemberNames.Contains(nameof(Appointment.EndDateTime)));
    }

    [Fact]
    public void Appointment_WithNonUtcTime_FailsValidation()
    {
        var appointment = new Appointment
        {
            PetId = 1,
            VeterinarianId = 1,
            ServiceId = 1,
            StartDateTime = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3)),
            EndDateTime = new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.FromHours(3)),
            DurationMinutes = 60,
            Price = 500m
        };

        Assert.Contains(Validate(appointment), error => error.MemberNames.Contains(nameof(Appointment.StartDateTime)));
    }

    [Fact]
    public void ExaminationNote_WithNonUtcTimestamp_FailsValidation()
    {
        var note = new ExaminationNote
        {
            AppointmentId = 1,
            Notes = "Kontrol notu",
            UpdatedAt = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.FromHours(3))
        };

        Assert.Contains(Validate(note), error => error.MemberNames.Contains(nameof(ExaminationNote.UpdatedAt)));
    }

    [Fact]
    public void Clinic_WithInvalidEmail_FailsValidationForEmail()
    {
        var clinic = new Clinic
        {
            Name = "Vet360 Klinik",
            Address = "Sakarya",
            Email = "gecersiz-eposta"
        };

        Assert.Contains(Validate(clinic), error => error.MemberNames.Contains(nameof(Clinic.Email)));
    }

    [Fact]
    public void Clinic_WithInvalidPhone_FailsValidationForPhone()
    {
        var clinic = new Clinic
        {
            Name = "Vet360 Klinik",
            Address = "Sakarya",
            Phone = "telefon-degil!"
        };

        Assert.Contains(Validate(clinic), error => error.MemberNames.Contains(nameof(Clinic.Phone)));
    }

    [Fact]
    public void Pet_WithoutSpeciesOrBirthDate_FailsValidationForBothProperties()
    {
        var pet = new Pet
        {
            OwnerId = "owner-1",
            Name = "Mavi",
            Breed = "Tekir",
            Weight = 4.25m
        };

        var errors = Validate(pet);

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(Pet.Species)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(Pet.BirthDate)));
    }

    [Fact]
    public void VaccinationRecord_WithDefaultDate_FailsValidationForVaccinationDate()
    {
        var record = new VaccinationRecord
        {
            PetId = 1,
            VeterinarianId = 1,
            VaccineName = "Karma aşı"
        };

        Assert.Contains(
            Validate(record),
            error => error.MemberNames.Contains(nameof(VaccinationRecord.VaccinationDate)));
    }

    [Fact]
    public void Appointment_WithValidValues_PassesAndKeepsSnapshotValues()
    {
        var appointment = new Appointment
        {
            PetId = 1,
            VeterinarianId = 2,
            ServiceId = 3,
            StartDateTime = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero),
            EndDateTime = new DateTimeOffset(2026, 12, 1, 9, 45, 0, TimeSpan.Zero),
            DurationMinutes = 45,
            Price = 875.50m,
            CreatedAt = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero)
        };

        Assert.Empty(Validate(appointment));
        Assert.Equal(45, appointment.DurationMinutes);
        Assert.Equal(875.50m, appointment.Price);
    }

    [Fact]
    public void Appointment_WhenDurationDoesNotMatchEnd_FailsForDurationAndEnd()
    {
        var appointment = new Appointment
        {
            PetId = 1,
            VeterinarianId = 2,
            ServiceId = 3,
            StartDateTime = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero),
            EndDateTime = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
            DurationMinutes = 30,
            Price = 500m
        };

        var errors = Validate(appointment);

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(Appointment.DurationMinutes)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(Appointment.EndDateTime)));
    }

    [Fact]
    public void Appointment_WithInvalidStatus_FailsValidationForStatus()
    {
        var appointment = new Appointment
        {
            Status = (AppointmentStatus)999
        };

        Assert.Contains(Validate(appointment), error => error.MemberNames.Contains(nameof(Appointment.Status)));
    }

    [Fact]
    public void Entities_WithDefaultNumericForeignKeys_FailForEachForeignKey()
    {
        (object Model, string MemberName)[] cases =
        [
            (new ClinicWorkingHour(), nameof(ClinicWorkingHour.ClinicId)),
            (new Service(), nameof(Service.ClinicId)),
            (new Veterinarian(), nameof(Veterinarian.ClinicId)),
            (new VeterinarianAvailability(), nameof(VeterinarianAvailability.VeterinarianId)),
            (new VaccinationRecord(), nameof(VaccinationRecord.PetId)),
            (new VaccinationRecord(), nameof(VaccinationRecord.VeterinarianId)),
            (new Appointment(), nameof(Appointment.PetId)),
            (new Appointment(), nameof(Appointment.VeterinarianId)),
            (new Appointment(), nameof(Appointment.ServiceId)),
            (new ExaminationNote(), nameof(ExaminationNote.AppointmentId)),
            (new VeterinarianService(), nameof(VeterinarianService.VeterinarianId)),
            (new VeterinarianService(), nameof(VeterinarianService.ServiceId)),
            (new VeterinarianSpecialization(), nameof(VeterinarianSpecialization.VeterinarianId)),
            (new VeterinarianSpecialization(), nameof(VeterinarianSpecialization.SpecializationId))
        ];

        foreach (var (model, memberName) in cases)
        {
            Assert.Contains(Validate(model), error => error.MemberNames.Contains(memberName));
        }
    }

    [Fact]
    public void TimestampedEntities_WithDefaultCreatedAt_FailForCreatedAt()
    {
        var appointment = new Appointment
        {
            PetId = 1,
            VeterinarianId = 1,
            ServiceId = 1,
            StartDateTime = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero),
            EndDateTime = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero),
            DurationMinutes = 30,
            Price = 500m,
            CreatedAt = default
        };
        var note = new ExaminationNote
        {
            AppointmentId = 1,
            Notes = "Kontrol notu",
            CreatedAt = default
        };

        Assert.Contains(
            Validate(appointment),
            error => error.MemberNames.Contains(nameof(Appointment.CreatedAt)));
        Assert.Contains(
            Validate(note),
            error => error.MemberNames.Contains(nameof(ExaminationNote.CreatedAt)));
    }

    [Fact]
    public void EntityNavigationCollections_AreInitialized()
    {
        Assert.NotNull(new ApplicationUser().Pets);
        Assert.NotNull(new Clinic().WorkingHours);
        Assert.NotNull(new Clinic().Services);
        Assert.NotNull(new Clinic().Veterinarians);
        Assert.NotNull(new Service().VeterinarianServices);
        Assert.NotNull(new Service().Appointments);
        Assert.NotNull(new Veterinarian().VeterinarianSpecializations);
        Assert.NotNull(new Veterinarian().VeterinarianServices);
        Assert.NotNull(new Veterinarian().Availabilities);
        Assert.NotNull(new Veterinarian().Appointments);
        Assert.NotNull(new Veterinarian().VaccinationRecords);
        Assert.NotNull(new Specialization().VeterinarianSpecializations);
        Assert.NotNull(new Pet().VaccinationRecords);
        Assert.NotNull(new Pet().Appointments);
    }

    private static IReadOnlyCollection<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }
}
