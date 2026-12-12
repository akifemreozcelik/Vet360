using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Models.Entities;

namespace Vet360.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Clinic> Clinics => Set<Clinic>();

    public DbSet<ClinicWorkingHour> ClinicWorkingHours => Set<ClinicWorkingHour>();

    public DbSet<Service> Services => Set<Service>();

    public DbSet<Veterinarian> Veterinarians => Set<Veterinarian>();

    public DbSet<Specialization> Specializations => Set<Specialization>();

    public DbSet<VeterinarianSpecialization> VeterinarianSpecializations => Set<VeterinarianSpecialization>();

    public DbSet<VeterinarianService> VeterinarianServices => Set<VeterinarianService>();

    public DbSet<VeterinarianAvailability> VeterinarianAvailabilities => Set<VeterinarianAvailability>();

    public DbSet<Pet> Pets => Set<Pet>();

    public DbSet<VaccinationRecord> VaccinationRecords => Set<VaccinationRecord>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<ExaminationNote> ExaminationNotes => Set<ExaminationNote>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureClinic(builder);
        ConfigureService(builder);
        ConfigureVeterinarian(builder);
        ConfigureSpecializationMappings(builder);
        ConfigureAvailability(builder);
        ConfigurePet(builder);
        ConfigureVaccinationRecord(builder);
        ConfigureAppointment(builder);
        ConfigureExaminationNote(builder);
    }

    private static void ConfigureClinic(ModelBuilder builder)
    {
        builder.Entity<Clinic>(entity =>
        {
            entity.ToTable("Clinics");

            entity.HasMany(clinic => clinic.WorkingHours)
                .WithOne(hours => hours.Clinic)
                .HasForeignKey(hours => hours.ClinicId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(clinic => clinic.Services)
                .WithOne(service => service.Clinic)
                .HasForeignKey(service => service.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(clinic => clinic.Veterinarians)
                .WithOne(veterinarian => veterinarian.Clinic)
                .HasForeignKey(veterinarian => veterinarian.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ClinicWorkingHour>(entity =>
        {
            entity.ToTable("ClinicWorkingHours", table =>
            {
                table.HasCheckConstraint(
                    "CK_ClinicWorkingHours_DayOfWeek",
                    "\"DayOfWeek\" BETWEEN 0 AND 6");
                table.HasCheckConstraint(
                    "CK_ClinicWorkingHours_OpenTimeRange",
                    "\"IsClosed\" OR \"EndTime\" > \"StartTime\"");
            });

            entity.Property(hours => hours.StartTime).HasColumnType("time without time zone");
            entity.Property(hours => hours.EndTime).HasColumnType("time without time zone");
            entity.HasIndex(hours => new { hours.ClinicId, hours.DayOfWeek })
                .IsUnique()
                .HasDatabaseName("UX_ClinicWorkingHours_ClinicId_DayOfWeek");
        });
    }

    private static void ConfigureService(ModelBuilder builder)
    {
        builder.Entity<Service>(entity =>
        {
            entity.ToTable("Services", table =>
            {
                table.HasCheckConstraint(
                    "CK_Services_DurationMinutes_Positive",
                    "\"DurationMinutes\" > 0");
                table.HasCheckConstraint(
                    "CK_Services_Price_NonNegative",
                    "\"Price\" >= 0");
            });

            entity.Property(service => service.Price).HasPrecision(10, 2);
        });
    }

    private static void ConfigureVeterinarian(ModelBuilder builder)
    {
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.FirstName).IsRequired().HasMaxLength(50);
            entity.Property(user => user.LastName).IsRequired().HasMaxLength(50);
        });

        builder.Entity<Veterinarian>(entity =>
        {
            entity.ToTable("Veterinarians");

            entity.HasOne(veterinarian => veterinarian.ApplicationUser)
                .WithOne(user => user.Veterinarian)
                .HasForeignKey<Veterinarian>(veterinarian => veterinarian.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(veterinarian => veterinarian.ApplicationUserId)
                .IsUnique()
                .HasDatabaseName("UX_Veterinarians_ApplicationUserId");
        });
    }

    private static void ConfigureSpecializationMappings(ModelBuilder builder)
    {
        builder.Entity<Specialization>().ToTable("Specializations");

        builder.Entity<VeterinarianSpecialization>(entity =>
        {
            entity.ToTable("VeterinarianSpecializations");
            entity.HasKey(mapping => new { mapping.VeterinarianId, mapping.SpecializationId });

            entity.HasOne(mapping => mapping.Veterinarian)
                .WithMany(veterinarian => veterinarian.VeterinarianSpecializations)
                .HasForeignKey(mapping => mapping.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(mapping => mapping.Specialization)
                .WithMany(specialization => specialization.VeterinarianSpecializations)
                .HasForeignKey(mapping => mapping.SpecializationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VeterinarianService>(entity =>
        {
            entity.ToTable("VeterinarianServices");
            entity.HasKey(mapping => new { mapping.VeterinarianId, mapping.ServiceId });

            entity.HasOne(mapping => mapping.Veterinarian)
                .WithMany(veterinarian => veterinarian.VeterinarianServices)
                .HasForeignKey(mapping => mapping.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(mapping => mapping.Service)
                .WithMany(service => service.VeterinarianServices)
                .HasForeignKey(mapping => mapping.ServiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureAvailability(ModelBuilder builder)
    {
        builder.Entity<VeterinarianAvailability>(entity =>
        {
            entity.ToTable("VeterinarianAvailabilities", table =>
            {
                table.HasCheckConstraint(
                    "CK_VeterinarianAvailabilities_DayOfWeek",
                    "\"DayOfWeek\" BETWEEN 0 AND 6");
                table.HasCheckConstraint(
                    "CK_VeterinarianAvailabilities_TimeRange",
                    "\"EndTime\" > \"StartTime\"");
            });

            entity.Property(availability => availability.StartTime).HasColumnType("time without time zone");
            entity.Property(availability => availability.EndTime).HasColumnType("time without time zone");

            entity.HasOne(availability => availability.Veterinarian)
                .WithMany(veterinarian => veterinarian.Availabilities)
                .HasForeignKey(availability => availability.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(availability => new { availability.VeterinarianId, availability.DayOfWeek })
                .HasDatabaseName("IX_VeterinarianAvailabilities_VeterinarianId_DayOfWeek");
        });
    }

    private static void ConfigurePet(ModelBuilder builder)
    {
        builder.Entity<Pet>(entity =>
        {
            entity.ToTable("Pets", table =>
            {
                table.HasCheckConstraint("CK_Pets_Weight_Positive", "\"Weight\" > 0");
            });

            entity.Property(pet => pet.Name).IsRequired();
            entity.Property(pet => pet.Species).IsRequired();
            entity.Property(pet => pet.Breed).IsRequired();
            entity.Property(pet => pet.BirthDate).IsRequired().HasColumnType("date");
            entity.Property(pet => pet.Weight).IsRequired().HasPrecision(7, 2);
            entity.Property(pet => pet.PhotoFileName).HasMaxLength(100);

            entity.HasOne(pet => pet.Owner)
                .WithMany(user => user.Pets)
                .HasForeignKey(pet => pet.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureVaccinationRecord(ModelBuilder builder)
    {
        builder.Entity<VaccinationRecord>(entity =>
        {
            entity.ToTable("VaccinationRecords", table =>
            {
                table.HasCheckConstraint(
                    "CK_VaccinationRecords_NextDoseDate",
                    "\"NextDoseDate\" IS NULL OR \"NextDoseDate\" > \"VaccinationDate\"");
            });

            entity.Property(record => record.VaccinationDate).HasColumnType("date");
            entity.Property(record => record.NextDoseDate).HasColumnType("date");

            entity.HasOne(record => record.Pet)
                .WithMany(pet => pet.VaccinationRecords)
                .HasForeignKey(record => record.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(record => record.Veterinarian)
                .WithMany(veterinarian => veterinarian.VaccinationRecords)
                .HasForeignKey(record => record.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(record => new { record.PetId, record.NextDoseDate })
                .HasDatabaseName("IX_VaccinationRecords_PetId_NextDoseDate");
        });
    }

    private static void ConfigureAppointment(ModelBuilder builder)
    {
        builder.Entity<Appointment>(entity =>
        {
            entity.ToTable("Appointments", table =>
            {
                table.HasCheckConstraint(
                    "CK_Appointments_DurationMinutes_Positive",
                    "\"DurationMinutes\" > 0");
                table.HasCheckConstraint(
                    "CK_Appointments_Price_NonNegative",
                    "\"Price\" >= 0");
                table.HasCheckConstraint(
                    "CK_Appointments_TimeRange",
                    "\"EndDateTime\" > \"StartDateTime\"");
                table.HasCheckConstraint(
                    "CK_Appointments_DurationMatchesTimeRange",
                    "\"EndDateTime\" = \"StartDateTime\" + make_interval(mins => \"DurationMinutes\")");
                table.HasCheckConstraint(
                    "CK_Appointments_Status",
                    "\"Status\" BETWEEN 0 AND 4");
            });

            entity.Property(appointment => appointment.Price).HasPrecision(10, 2);
            entity.Property(appointment => appointment.StartDateTime).HasColumnType("timestamp with time zone");
            entity.Property(appointment => appointment.EndDateTime).HasColumnType("timestamp with time zone");
            entity.Property(appointment => appointment.CreatedAt).HasColumnType("timestamp with time zone");

            entity.HasOne(appointment => appointment.Pet)
                .WithMany(pet => pet.Appointments)
                .HasForeignKey(appointment => appointment.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(appointment => appointment.Veterinarian)
                .WithMany(veterinarian => veterinarian.Appointments)
                .HasForeignKey(appointment => appointment.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(appointment => appointment.Service)
                .WithMany(service => service.Appointments)
                .HasForeignKey(appointment => appointment.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(appointment => new { appointment.VeterinarianId, appointment.StartDateTime })
                .HasDatabaseName("IX_Appointments_VeterinarianId_StartDateTime");
            entity.HasIndex(appointment => new { appointment.PetId, appointment.StartDateTime })
                .HasDatabaseName("IX_Appointments_PetId_StartDateTime");
            entity.HasIndex(appointment => new { appointment.Status, appointment.StartDateTime })
                .HasDatabaseName("IX_Appointments_Status_StartDateTime");
        });
    }

    private static void ConfigureExaminationNote(ModelBuilder builder)
    {
        builder.Entity<ExaminationNote>(entity =>
        {
            entity.ToTable("ExaminationNotes");
            entity.Property(note => note.CreatedAt).HasColumnType("timestamp with time zone");
            entity.Property(note => note.UpdatedAt).HasColumnType("timestamp with time zone");

            entity.HasOne(note => note.Appointment)
                .WithOne(appointment => appointment.ExaminationNote)
                .HasForeignKey<ExaminationNote>(note => note.AppointmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(note => note.AppointmentId)
                .IsUnique()
                .HasDatabaseName("UX_ExaminationNotes_AppointmentId");
        });
    }
}
