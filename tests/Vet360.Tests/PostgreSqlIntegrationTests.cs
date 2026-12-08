using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Xunit;

namespace Vet360.Tests;

public class PostgreSqlIntegrationTests
{
    private const string TestDatabaseName = "vet360_test_db";
    private const string TestUserName = "vet360_app";
    [Fact]
    public async Task PostgreSqlConnection_UsesTheExpectedServerAndTestDatabase()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        await using var command = scope.Context.Database.GetDbConnection().CreateCommand();
        command.Transaction = scope.Context.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = "SELECT version() || '|' || current_database()";

        var result = (string)(await command.ExecuteScalarAsync())!;

        Assert.Contains("PostgreSQL 18.6", result);
        Assert.EndsWith($"|{TestDatabaseName}", result);
    }

    [Fact]
    public async Task InitialMigration_IsAppliedToTheTestDatabase()
    {
        await using var scope = await DatabaseScope.OpenAsync();

        var migrations = await scope.Context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(migrations, migration => migration.EndsWith("_InitialCreate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task IdentityUser_CanBeStored()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var user = NewUser();
        scope.Context.Users.Add(user);

        await scope.Context.SaveChangesAsync();

        var stored = await scope.Context.Users.SingleAsync(candidate => candidate.Id == user.Id);
        Assert.Equal(user.FirstName, stored.FirstName);
        Assert.Equal(user.LastName, stored.LastName);
    }

    [Fact]
    public async Task Clinic_CanBeCreatedAndRead()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var clinic = NewClinic();
        scope.Context.Clinics.Add(clinic);

        await scope.Context.SaveChangesAsync();

        var stored = await scope.Context.Clinics.SingleAsync(candidate => candidate.Id == clinic.Id);
        Assert.Equal(clinic.Name, stored.Name);
        Assert.Equal(clinic.Address, stored.Address);
    }

    [Fact]
    public async Task ClinicServiceRelationship_CanBeLoaded()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var clinic = NewClinic();
        scope.Context.Clinics.Add(clinic);
        await scope.Context.SaveChangesAsync();
        var service = NewService(clinic.Id);
        scope.Context.Services.Add(service);
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();

        var stored = await scope.Context.Clinics
            .Include(candidate => candidate.Services)
            .SingleAsync(candidate => candidate.Id == clinic.Id);

        Assert.Contains(stored.Services, candidate => candidate.Id == service.Id);
    }

    [Fact]
    public async Task UserPetRelationship_CanBeLoaded()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var user = NewUser();
        scope.Context.Users.Add(user);
        await scope.Context.SaveChangesAsync();
        var pet = NewPet(user.Id);
        scope.Context.Pets.Add(pet);
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();

        var stored = await scope.Context.Pets
            .Include(candidate => candidate.Owner)
            .SingleAsync(candidate => candidate.Id == pet.Id);

        Assert.Equal(user.Id, stored.Owner.Id);
    }

    [Fact]
    public async Task User_CanHaveMultiplePets()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var user = NewUser();
        scope.Context.Users.Add(user);
        await scope.Context.SaveChangesAsync();
        scope.Context.Pets.AddRange(NewPet(user.Id), NewPet(user.Id));

        await scope.Context.SaveChangesAsync();

        Assert.Equal(2, await scope.Context.Pets.CountAsync(pet => pet.OwnerId == user.Id));
    }

    [Fact]
    public async Task VeterinarianSpecializationRelationship_CanBeLoaded()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var (clinic, user, veterinarian) = await AddVeterinarianAsync(scope.Context);
        var specialization = NewSpecialization();
        scope.Context.Specializations.Add(specialization);
        await scope.Context.SaveChangesAsync();
        scope.Context.VeterinarianSpecializations.Add(new VeterinarianSpecialization
        {
            VeterinarianId = veterinarian.Id,
            SpecializationId = specialization.Id
        });
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();

        var stored = await scope.Context.Veterinarians
            .Include(candidate => candidate.VeterinarianSpecializations)
            .ThenInclude(mapping => mapping.Specialization)
            .SingleAsync(candidate => candidate.Id == veterinarian.Id);

        Assert.Equal(specialization.Id, Assert.Single(stored.VeterinarianSpecializations).Specialization.Id);
    }

    [Fact]
    public async Task VeterinarianServiceRelationship_CanBeLoaded()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var (_, _, veterinarian) = await AddVeterinarianAsync(scope.Context);
        var service = NewService(veterinarian.ClinicId);
        scope.Context.Services.Add(service);
        await scope.Context.SaveChangesAsync();
        scope.Context.VeterinarianServices.Add(new VeterinarianService
        {
            VeterinarianId = veterinarian.Id,
            ServiceId = service.Id
        });
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();

        var stored = await scope.Context.Veterinarians
            .Include(candidate => candidate.VeterinarianServices)
            .ThenInclude(mapping => mapping.Service)
            .SingleAsync(candidate => candidate.Id == veterinarian.Id);

        Assert.Equal(service.Id, Assert.Single(stored.VeterinarianServices).Service.Id);
    }

    [Fact]
    public async Task DuplicateVeterinarianSpecialization_IsRejectedByCompositeKey()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var (_, _, veterinarian) = await AddVeterinarianAsync(scope.Context);
        var specialization = NewSpecialization();
        scope.Context.Specializations.Add(specialization);
        await scope.Context.SaveChangesAsync();
        var mapping = new VeterinarianSpecialization
        {
            VeterinarianId = veterinarian.Id,
            SpecializationId = specialization.Id
        };
        scope.Context.VeterinarianSpecializations.Add(mapping);
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();
        scope.Context.VeterinarianSpecializations.Add(new VeterinarianSpecialization
        {
            VeterinarianId = veterinarian.Id,
            SpecializationId = specialization.Id
        });

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23505",
            "PK_VeterinarianSpecializations");
    }

    [Fact]
    public async Task InvalidClinicForeignKey_IsRejectedByPostgreSql()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        scope.Context.Services.Add(NewService(int.MaxValue));

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23503",
            "FK_Services_Clinics_ClinicId");
    }

    [Fact]
    public async Task User_CannotHaveASecondVeterinarianProfile()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var (clinic, user, _) = await AddVeterinarianAsync(scope.Context);
        scope.Context.ChangeTracker.Clear();
        scope.Context.Veterinarians.Add(NewVeterinarian(clinic.Id, user.Id));

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23505",
            "UX_Veterinarians_ApplicationUserId");
    }

    [Fact]
    public async Task Appointment_CanBeCreatedAndRead()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var appointment = await AddAppointmentAsync(scope.Context);
        scope.Context.ChangeTracker.Clear();

        var stored = await scope.Context.Appointments.SingleAsync(candidate => candidate.Id == appointment.Id);

        Assert.Equal(appointment.PetId, stored.PetId);
        Assert.Equal(appointment.VeterinarianId, stored.VeterinarianId);
        Assert.Equal(appointment.ServiceId, stored.ServiceId);
    }

    [Fact]
    public async Task Appointment_PreservesDurationAndPriceSnapshots()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var appointment = await AddAppointmentAsync(scope.Context);
        scope.Context.ChangeTracker.Clear();

        var stored = await scope.Context.Appointments.SingleAsync(candidate => candidate.Id == appointment.Id);

        Assert.Equal(appointment.DurationMinutes, stored.DurationMinutes);
        Assert.Equal(appointment.Price, stored.Price);
    }

    [Fact]
    public async Task ChangingServicePrice_DoesNotChangeExistingAppointmentPrice()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var appointment = await AddAppointmentAsync(scope.Context);
        var originalPrice = appointment.Price;
        var service = await scope.Context.Services.SingleAsync(candidate => candidate.Id == appointment.ServiceId);
        service.Price += 125m;
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();

        var storedAppointment = await scope.Context.Appointments.SingleAsync(candidate => candidate.Id == appointment.Id);

        Assert.Equal(originalPrice, storedAppointment.Price);
        Assert.Equal(originalPrice + 125m, await scope.Context.Services
            .Where(candidate => candidate.Id == service.Id)
            .Select(candidate => candidate.Price)
            .SingleAsync());
    }

    [Fact]
    public async Task AppointmentWithInvalidTimeRange_IsRejectedByNamedCheckConstraint()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var appointment = await NewAppointmentAsync(scope.Context);
        appointment.EndDateTime = appointment.StartDateTime.AddMinutes(-1);
        scope.Context.Appointments.Add(appointment);

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23514",
            "CK_Appointments_DurationMatchesTimeRange",
            "CK_Appointments_TimeRange");
    }

    [Fact]
    public async Task NegativeServicePrice_IsRejectedByNamedCheckConstraint()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var clinic = NewClinic();
        scope.Context.Clinics.Add(clinic);
        await scope.Context.SaveChangesAsync();
        var service = NewService(clinic.Id);
        service.Price = -1m;
        scope.Context.Services.Add(service);

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23514",
            "CK_Services_Price_NonNegative");
    }

    [Fact]
    public async Task ZeroPetWeight_IsRejectedByNamedCheckConstraint()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var user = NewUser();
        scope.Context.Users.Add(user);
        await scope.Context.SaveChangesAsync();
        var pet = NewPet(user.Id);
        pet.Weight = 0m;
        scope.Context.Pets.Add(pet);

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23514",
            "CK_Pets_Weight_Positive");
    }

    [Fact]
    public async Task MissingPetWeight_IsRejectedByNotNullColumn()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var user = NewUser();
        scope.Context.Users.Add(user);
        await scope.Context.SaveChangesAsync();
        await using var command = scope.Context.Database.GetDbConnection().CreateCommand();
        command.Transaction = scope.Context.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "Pets" ("OwnerId", "Name", "Species", "Breed", "BirthDate", "Weight")
            VALUES (@ownerId, @name, @species, @breed, @birthDate, @weight)
            """;
        command.Parameters.Add(new NpgsqlParameter("ownerId", user.Id));
        command.Parameters.Add(new NpgsqlParameter("name", "Mavi"));
        command.Parameters.Add(new NpgsqlParameter("species", "Kedi"));
        command.Parameters.Add(new NpgsqlParameter("breed", "Tekir"));
        command.Parameters.Add(new NpgsqlParameter("birthDate", new DateOnly(2020, 1, 1)));
        command.Parameters.Add(new NpgsqlParameter("weight", NpgsqlDbType.Numeric) { Value = DBNull.Value });

        var exception = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());

        Assert.Equal("23502", exception.SqlState);
        Assert.Equal("Pets", exception.TableName);
        Assert.Equal("Weight", exception.ColumnName);
    }

    [Fact]
    public async Task VaccinationWithNextDoseBeforeCurrentDose_IsRejectedByNamedCheckConstraint()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var (pet, veterinarian) = await AddPetAndVeterinarianAsync(scope.Context);
        scope.Context.VaccinationRecords.Add(new VaccinationRecord
        {
            PetId = pet.Id,
            VeterinarianId = veterinarian.Id,
            VaccineName = "Karma",
            VaccinationDate = new DateOnly(2026, 2, 10),
            NextDoseDate = new DateOnly(2026, 2, 9)
        });

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23514",
            "CK_VaccinationRecords_NextDoseDate");
    }

    [Fact]
    public async Task Appointment_CannotHaveASecondExaminationNote()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var appointment = await AddAppointmentAsync(scope.Context);
        scope.Context.ExaminationNotes.Add(NewExaminationNote(appointment.Id));
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();
        scope.Context.ExaminationNotes.Add(NewExaminationNote(appointment.Id));

        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23505",
            "UX_ExaminationNotes_AppointmentId");
    }

    [Fact]
    public async Task DeleteRestrictions_PreserveHistoricalRecords()
    {
        await using var scope = await DatabaseScope.OpenAsync();
        var appointment = await AddAppointmentAsync(scope.Context);
        scope.Context.VaccinationRecords.Add(new VaccinationRecord
        {
            PetId = appointment.PetId,
            VeterinarianId = appointment.VeterinarianId,
            VaccineName = "Karma",
            VaccinationDate = new DateOnly(2026, 1, 10)
        });
        scope.Context.ExaminationNotes.Add(NewExaminationNote(appointment.Id));
        await scope.Context.SaveChangesAsync();
        scope.Context.ChangeTracker.Clear();
        var clinicId = await scope.Context.Services
            .Where(entity => entity.Id == appointment.ServiceId)
            .Select(entity => entity.ClinicId)
            .SingleAsync();

        await AssertDeleteRestrictedAsync(
            scope,
            () => scope.Context.Pets.SingleAsync(entity => entity.Id == appointment.PetId),
            "FK_Appointments_Pets_PetId",
            "FK_VaccinationRecords_Pets_PetId");
        await AssertDeleteRestrictedAsync(
            scope,
            () => scope.Context.Services.SingleAsync(entity => entity.Id == appointment.ServiceId),
            "FK_Appointments_Services_ServiceId");
        await AssertDeleteRestrictedAsync(
            scope,
            () => scope.Context.Veterinarians.SingleAsync(entity => entity.Id == appointment.VeterinarianId),
            "FK_Appointments_Veterinarians_VeterinarianId",
            "FK_VaccinationRecords_Veterinarians_VeterinarianId");
        await AssertDeleteRestrictedAsync(
            scope,
            () => scope.Context.Clinics.SingleAsync(entity => entity.Id == clinicId),
            "FK_Services_Clinics_ClinicId",
            "FK_Veterinarians_Clinics_ClinicId");
        await AssertDeleteRestrictedAsync(
            scope,
            () => scope.Context.Appointments.SingleAsync(entity => entity.Id == appointment.Id),
            "FK_ExaminationNotes_Appointments_AppointmentId");

        Assert.True(await scope.Context.Pets.AnyAsync(entity => entity.Id == appointment.PetId));
        Assert.True(await scope.Context.Appointments.AnyAsync(entity => entity.Id == appointment.Id));
        Assert.True(await scope.Context.VaccinationRecords.AnyAsync(record => record.PetId == appointment.PetId));
        Assert.True(await scope.Context.ExaminationNotes.AnyAsync(note => note.AppointmentId == appointment.Id));
    }

    [Fact]
    public async Task EntityRelationships_DoNotCreateShadowForeignKeys()
    {
        await using var scope = await DatabaseScope.OpenAsync();

        var shadowForeignKeys = scope.Context.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetForeignKeys())
            .SelectMany(foreignKey => foreignKey.Properties)
            .Where(property => property.IsShadowProperty())
            .Select(property => property.Name)
            .ToArray();

        Assert.Empty(shadowForeignKeys);
    }

    private static ApplicationUser NewUser()
    {
        var id = Guid.NewGuid().ToString();
        return new ApplicationUser
        {
            Id = id,
            UserName = $"test-{id}",
            FirstName = "Test",
            LastName = "User"
        };
    }

    private static Clinic NewClinic()
    {
        var id = Guid.NewGuid().ToString("N");
        return new Clinic { Name = $"Test Clinic {id}", Address = $"Test address {id}" };
    }

    private static Service NewService(int clinicId)
    {
        var id = Guid.NewGuid().ToString("N");
        return new Service
        {
            ClinicId = clinicId,
            Name = $"Test service {id}",
            DurationMinutes = 30,
            Price = 500m
        };
    }

    private static Veterinarian NewVeterinarian(int clinicId, string userId)
    {
        return new Veterinarian
        {
            ClinicId = clinicId,
            ApplicationUserId = userId,
            ProfessionalTitle = "Veteriner hekim"
        };
    }

    private static Specialization NewSpecialization()
    {
        return new Specialization { Name = $"Test specialization {Guid.NewGuid():N}" };
    }

    private static Pet NewPet(string ownerId)
    {
        return new Pet
        {
            OwnerId = ownerId,
            Name = "Mavi",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = new DateOnly(2020, 1, 1),
            Weight = 4.25m
        };
    }

    private static async Task<(Clinic Clinic, ApplicationUser User, Veterinarian Veterinarian)> AddVeterinarianAsync(
        ApplicationDbContext context)
    {
        var clinic = NewClinic();
        var user = NewUser();
        context.AddRange(clinic, user);
        await context.SaveChangesAsync();
        var veterinarian = NewVeterinarian(clinic.Id, user.Id);
        context.Veterinarians.Add(veterinarian);
        await context.SaveChangesAsync();
        return (clinic, user, veterinarian);
    }

    private static async Task<(Pet Pet, Veterinarian Veterinarian)> AddPetAndVeterinarianAsync(
        ApplicationDbContext context)
    {
        var (_, user, veterinarian) = await AddVeterinarianAsync(context);
        var pet = NewPet(user.Id);
        context.Pets.Add(pet);
        await context.SaveChangesAsync();
        return (pet, veterinarian);
    }

    private static async Task<Appointment> NewAppointmentAsync(ApplicationDbContext context)
    {
        var (pet, veterinarian) = await AddPetAndVeterinarianAsync(context);
        var service = NewService(veterinarian.ClinicId);
        context.Services.Add(service);
        await context.SaveChangesAsync();
        var start = DateTimeOffset.UtcNow.AddDays(1);
        return new Appointment
        {
            PetId = pet.Id,
            VeterinarianId = veterinarian.Id,
            ServiceId = service.Id,
            StartDateTime = start,
            EndDateTime = start.AddMinutes(service.DurationMinutes),
            DurationMinutes = service.DurationMinutes,
            Price = service.Price
        };
    }

    private static async Task<Appointment> AddAppointmentAsync(ApplicationDbContext context)
    {
        var appointment = await NewAppointmentAsync(context);
        context.Appointments.Add(appointment);
        await context.SaveChangesAsync();
        return appointment;
    }

    private static ExaminationNote NewExaminationNote(int appointmentId)
    {
        return new ExaminationNote
        {
            AppointmentId = appointmentId,
            Notes = "Test muayene notu"
        };
    }

    private static async Task AssertDeleteRestrictedAsync<TEntity>(
        DatabaseScope scope,
        Func<Task<TEntity>> loadEntity,
        params string[] expectedConstraints)
        where TEntity : class
    {
        var entity = await loadEntity();
        scope.Context.Remove(entity);
        await AssertConstraintViolationAsync(
            () => scope.Context.SaveChangesAsync(),
            "23001",
            expectedConstraints);
        scope.Context.ChangeTracker.Clear();
    }

    private static async Task AssertConstraintViolationAsync(
        Func<Task<int>> saveChanges,
        string expectedSqlState,
        params string[] expectedConstraintNames)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(saveChanges);
        var postgresException = FindPostgresException(exception);

        Assert.Equal(expectedSqlState, postgresException.SqlState);
        Assert.Contains(postgresException.ConstraintName, expectedConstraintNames);
    }

    private static PostgresException FindPostgresException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgresException)
            {
                return postgresException;
            }
        }

        throw new Xunit.Sdk.XunitException(
            $"Expected a PostgreSQL exception, received {exception.GetType().Name}.");
    }

    private sealed class DatabaseScope : IAsyncDisposable
    {
        private readonly IDbContextTransaction transaction;

        private DatabaseScope(ApplicationDbContext context, IDbContextTransaction transaction)
        {
            Context = context;
            this.transaction = transaction;
        }

        public ApplicationDbContext Context { get; }

        public static async Task<DatabaseScope> OpenAsync()
        {
            var configuration = new ConfigurationBuilder()
                .AddUserSecrets<PostgreSqlIntegrationTests>(optional: false)
                .Build();
            var connectionString = configuration.GetConnectionString("TestConnection")
                ?? throw new InvalidOperationException("TestConnection User Secret is required.");
            var connection = new NpgsqlConnectionStringBuilder(connectionString);
            if (!string.Equals(connection.Database, TestDatabaseName, StringComparison.Ordinal)
                || !string.Equals(connection.Username, TestUserName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"PostgreSQL integration tests only run as {TestUserName} against {TestDatabaseName}.");
            }

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(connectionString)
                .Options;
            var context = new ApplicationDbContext(options);
            try
            {
                await context.Database.OpenConnectionAsync();
                var actualDatabase = await context.Database
                    .SqlQueryRaw<string>("SELECT current_database() AS \"Value\"")
                    .SingleAsync();
                if (!string.Equals(actualDatabase, TestDatabaseName, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Refusing integration test connection to unexpected database '{actualDatabase}'.");
                }

                var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                return new DatabaseScope(context, transaction);
            }
            catch
            {
                await context.DisposeAsync();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await transaction.RollbackAsync();
            await transaction.DisposeAsync();
            await Context.DisposeAsync();
        }
    }
}
