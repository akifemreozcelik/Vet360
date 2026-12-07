# Vet360 Veri Modeli

Bu belge Aşama 3 kapsamında oluşturulan entity sınıflarını, alanlarını, doğrulamalarını ve planlanan ilişkisel veritabanı eşlemesini açıklar. Sınıflar şu anda yalnızca uygulama modelidir; bu aşamada `DbContext`, PostgreSQL bağlantısı, Identity servis kaydı veya migration oluşturulmamıştır.

## Genel yaklaşım

- Entity sınıfları `src/Vet360.Web/Models/Entities` altında, durum enum'u `Models/Enums` altında bulunur.
- Kimlik değerleri ve yabancı anahtarlar `int`, ASP.NET Core Identity'den gelen `ApplicationUser.Id` ile ona bağlı FK `ApplicationUserId` ise `string` türündedir.
- Para alanları `decimal` ve kuruş hassasiyetindedir. Hizmet ve randevu ücretleri, randevu oluşturulurken kopyalanan değerlerdir; kaynak hizmetin sonraki fiyat değişikliği mevcut randevunun `Price` değerini değiştirmez.
- Evcil hayvanın doğum tarihi `DateOnly?` olarak tutulur ve zorunlu doğrulanır. Böylece bilinmeyen tarih, alanı atlayarak değil doğrulama hatası vererek ele alınır. `Weight` CLR'de nullable `decimal?` olarak tutulur; `[Required]` ile zorunludur ve boş değer kabul edilmez.
- Aşı ve doğum tarihleri `DateOnly`, haftalık çalışma/müsaitlik saatleri `TimeOnly`, günler `DayOfWeek` kullanır.
- Randevu ve kayıt zamanları `DateTimeOffset` ile temsil edilir. Randevu zamanlarının offset'i sıfır (UTC) olmalı; `CreatedAt` değerleri `DateTimeOffset.UtcNow` ile başlatılır.
- Klinik çalışma saatleri ve veteriner müsaitlikleri yerel duvar saati olarak saklanır. Kliniğin saat dilimi **Europe/Istanbul** kabul edilir; saat dilimi dönüşümü ve randevu iş kuralları bu aşamada uygulanmaz.
- Koleksiyon navigation property'leri boş listelerle başlatılır. Tekil, veritabanı tarafından doldurulan navigation property'leri `null!` ile tanımlanmıştır.

## Entity'ler ve alanlar

Zorunlu alanlar null kabul etmez veya `[Required]` ile doğrulanır. `?` ile gösterilen alanlar nullable'dır. Kimlik navigation alanları ilgili FK ile birlikte kullanılır; bunların referential integrity'si sonraki EF Core aşamasında yapılandırılacaktır.

### ApplicationUser

`IdentityUser` sınıfından türetilir; Identity'nin kullanıcı adı, parola hash'i ve diğer alanlarını yeniden tanımlamaz.

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `string` | Identity'den gelir, PK |
| `FirstName` | `string` | Zorunlu, en fazla 50 karakter |
| `LastName` | `string` | Zorunlu, en fazla 50 karakter |
| `Pets` | `ICollection<Pet>` | Kullanıcının evcil hayvanları |
| `Veterinarian` | `Veterinarian?` | İsteğe bağlı tek veteriner profili |

### Clinic

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `int` | PK |
| `Name` | `string` | Zorunlu, en fazla 150 karakter |
| `Address` | `string` | Zorunlu, en fazla 300 karakter |
| `Phone` | `string?` | İsteğe bağlı, telefon biçimi doğrulanır |
| `Email` | `string?` | İsteğe bağlı, e-posta biçimi doğrulanır |
| `WorkingHours` | `ICollection<ClinicWorkingHour>` | Haftalık çalışma aralıkları |
| `Services` | `ICollection<Service>` | Klinik hizmetleri |
| `Veterinarians` | `ICollection<Veterinarian>` | Klinik veterinerleri |

Tek klinik hedeflense de model birden fazla klinik kaydını ve ilişkilerini destekler.

### ClinicWorkingHour

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `int` | PK |
| `ClinicId` | `int` | Zorunlu FK → `Clinic.Id` |
| `DayOfWeek` | `DayOfWeek` | Haftanın günü |
| `StartTime`, `EndTime` | `TimeOnly` | Europe/Istanbul yerel saati |
| `IsClosed` | `bool` | Kapalı gün işareti |
| `Clinic` | `Clinic` | Zorunlu navigation |

Kapalı olmayan bir aralıkta `EndTime`, `StartTime` değerinden sonra olmalıdır. `IsClosed` true ise saat aralığı karşılaştırılmaz.

### Service

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `int` | PK |
| `ClinicId` | `int` | Zorunlu FK → `Clinic.Id` |
| `Name` | `string` | Zorunlu, en fazla 100 karakter |
| `Description` | `string?` | İsteğe bağlı, en fazla 1000 karakter |
| `DurationMinutes` | `int` | En az 1 |
| `Price` | `decimal` | 0–99.999.999,99; planlanan `numeric(10,2)` |
| `IsActive` | `bool` | Varsayılan `true` |
| `Clinic` | `Clinic` | Zorunlu navigation |
| `VeterinarianServices` | `ICollection<VeterinarianService>` | Veteriner eşleştirmeleri |
| `Appointments` | `ICollection<Appointment>` | Hizmetin randevuları |

### Veterinarian

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `int` | PK |
| `ClinicId` | `int` | Zorunlu FK → `Clinic.Id` |
| `ApplicationUserId` | `string` | Zorunlu FK → `ApplicationUser.Id` |
| `ProfessionalTitle` | `string` | Zorunlu, en fazla 100 karakter |
| `Description` | `string?` | İsteğe bağlı, en fazla 1000 karakter |
| `IsActive` | `bool` | Varsayılan `true` |
| `Clinic` | `Clinic` | Zorunlu navigation |
| `ApplicationUser` | `ApplicationUser` | Zorunlu navigation |
| `VeterinarianSpecializations` | `ICollection<VeterinarianSpecialization>` | Uzmanlık eşleştirmeleri |
| `VeterinarianServices` | `ICollection<VeterinarianService>` | Hizmet eşleştirmeleri |
| `Availabilities` | `ICollection<VeterinarianAvailability>` | Haftalık müsaitlik aralıkları |
| `Appointments` | `ICollection<Appointment>` | Randevular |
| `VaccinationRecords` | `ICollection<VaccinationRecord>` | Veterinerin kaydettiği aşılar |

`ApplicationUserId` aynı veteriner profiline ait Identity kullanıcısını gösterir; kullanıcı bilgileri Veterinarian üzerinde tekrarlanmaz.

### Specialization ve VeterinarianSpecialization

`Specialization`: `Id` (`int`, PK), `Name` (zorunlu `string`, en fazla 100 karakter), `Description` (`string?`, en fazla 500 karakter) ve `VeterinarianSpecializations` koleksiyonu.

`VeterinarianSpecialization`: `VeterinarianId` (`int`, FK → `Veterinarian.Id`), `SpecializationId` (`int`, FK → `Specialization.Id`) ve iki zorunlu navigation property. Bileşik PK sonraki EF Core yapılandırmasında `(VeterinarianId, SpecializationId)` olarak tanımlanmalıdır.

### VeterinarianService

`VeterinarianId` (`int`, FK → `Veterinarian.Id`) ve `ServiceId` (`int`, FK → `Service.Id`) alanları ile iki zorunlu navigation property içerir. Bileşik PK sonraki EF Core yapılandırmasında `(VeterinarianId, ServiceId)` olarak tanımlanmalıdır.

### VeterinarianAvailability

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `int` | PK |
| `VeterinarianId` | `int` | Zorunlu FK → `Veterinarian.Id` |
| `DayOfWeek` | `DayOfWeek` | Haftanın günü |
| `StartTime`, `EndTime` | `TimeOnly` | Europe/Istanbul yerel saati |
| `Veterinarian` | `Veterinarian` | Zorunlu navigation |

Her satır bir haftalık müsaitlik aralığıdır. Aynı veterinerin aynı gün içinde birden fazla aralığı olabilir. `EndTime`, `StartTime` değerinden sonra olmalıdır.

### Pet

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `int` | PK |
| `OwnerId` | `string` | Zorunlu FK → `ApplicationUser.Id` |
| `Name` | `string` | Zorunlu, en fazla 100 karakter |
| `Species` | `string` | Zorunlu, en fazla 50 karakter |
| `Breed` | `string` | Zorunlu, en fazla 100 karakter |
| `BirthDate` | `DateOnly?` | `[Required]`; gelecekte olamaz |
| `Weight` | `decimal?` | `[Required]`; 0'dan büyük ve en fazla 99.999,99 kg; planlanan `numeric(7,2)` |
| `Owner` | `ApplicationUser` | Zorunlu navigation |
| `VaccinationRecords` | `ICollection<VaccinationRecord>` | Aşı kayıtları |
| `Appointments` | `ICollection<Appointment>` | Randevular |

Fotoğraf alanı bu aşamaya dahil edilmemiştir.

### VaccinationRecord

`Id` (`int`, PK), `PetId` (`int`, FK → `Pet.Id`), `VeterinarianId` (`int`, FK → `Veterinarian.Id`), `VaccineName` (zorunlu `string`, en fazla 100 karakter), `VaccinationDate` (zorunlu `DateOnly`), `NextDoseDate` (`DateOnly?`), `Notes` (`string?`, en fazla 2000 karakter), `Pet` ve `Veterinarian` navigation property'leri.

Varsayılan tarih değeri geçerli aşı tarihi kabul edilmez. Sonraki doz tarihi varsa mevcut aşı tarihinden önce olamaz.

### Appointment

`Id` (`int`, PK), `PetId` (`int`, FK → `Pet.Id`), `VeterinarianId` (`int`, FK → `Veterinarian.Id`), `ServiceId` (`int`, FK → `Service.Id`), `StartDateTime` ve `EndDateTime` (`DateTimeOffset`, UTC), `DurationMinutes` (`int`, en az 1), `Price` (`decimal`, 0–99.999.999,99; planlanan `numeric(10,2)`), `Status` (`AppointmentStatus`, varsayılan `Pending`), `CreatedAt` (`DateTimeOffset`, varsayılan `DateTimeOffset.UtcNow`), `Pet`, `Veterinarian` ve `Service` navigation property'leri, isteğe bağlı `ExaminationNote`.

Başlangıç ve bitiş zamanları UTC olmalı, bitiş başlangıçtan sonra gelmeli ve iki zaman arasındaki dakika farkı `DurationMinutes` ile eşleşmelidir. `DurationMinutes` ve `Price`, randevu anındaki hizmet değerlerinin snapshot alanlarıdır. Çakışma kontrolü veya randevu oluşturma/durum geçişi servisi bu aşamada yoktur.

### ExaminationNote

`Id` (`int`, PK), `AppointmentId` (`int`, FK → `Appointment.Id`), `Notes` (zorunlu `string`, en fazla 4000 karakter), `CreatedAt` (`DateTimeOffset`, UTC varsayılanı), `UpdatedAt` (`DateTimeOffset?`) ve zorunlu `Appointment` navigation property'si.

Model navigation'ı bir randevu için en fazla bir not hedefler. Veritabanında bire-bir ilişkiyi ve tekilliği EF Core yapılandırması sağlamalıdır.

## İlişkiler

| İlişki | Kardinalite |
|---|---|
| `Clinic` → `ClinicWorkingHour` | 1-N |
| `Clinic` → `Service` | 1-N |
| `Clinic` → `Veterinarian` | 1-N |
| `ApplicationUser` → `Pet` | 1-N |
| `ApplicationUser` → `Veterinarian` | 1-0..1 |
| `Veterinarian` ↔ `Specialization` | N-N, `VeterinarianSpecialization` ile |
| `Veterinarian` ↔ `Service` | N-N, `VeterinarianService` ile |
| `Veterinarian` → `VeterinarianAvailability` | 1-N |
| `Pet` → `VaccinationRecord` | 1-N |
| `Veterinarian` → `VaccinationRecord` | 1-N |
| `Pet` → `Appointment` | 1-N |
| `Veterinarian` → `Appointment` | 1-N |
| `Service` → `Appointment` | 1-N |
| `Appointment` → `ExaminationNote` | 1-0..1 |

## ER diyagramı

```mermaid
erDiagram
    ApplicationUser {
        string Id PK
        string FirstName
        string LastName
    }
    Clinic {
        int Id PK
        string Name
        string Address
        string Phone "nullable"
        string Email "nullable"
    }
    ClinicWorkingHour {
        int Id PK
        int ClinicId FK
        DayOfWeek DayOfWeek
        TimeOnly StartTime
        TimeOnly EndTime
        bool IsClosed
    }
    Service {
        int Id PK
        int ClinicId FK
        string Name
        string Description "nullable"
        int DurationMinutes
        decimal Price
        bool IsActive
    }
    Veterinarian {
        int Id PK
        int ClinicId FK
        string ApplicationUserId FK
        string ProfessionalTitle
        string Description "nullable"
        bool IsActive
    }
    Specialization {
        int Id PK
        string Name
        string Description "nullable"
    }
    VeterinarianSpecialization {
        int VeterinarianId PK, FK
        int SpecializationId PK, FK
    }
    VeterinarianService {
        int VeterinarianId PK, FK
        int ServiceId PK, FK
    }
    VeterinarianAvailability {
        int Id PK
        int VeterinarianId FK
        DayOfWeek DayOfWeek
        TimeOnly StartTime
        TimeOnly EndTime
    }
    Pet {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        DateOnly BirthDate
        decimal Weight
    }
    VaccinationRecord {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        string VaccineName
        DateOnly VaccinationDate
        DateOnly NextDoseDate "nullable"
        string Notes "nullable"
    }
    Appointment {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        int ServiceId FK
        DateTimeOffset StartDateTime
        DateTimeOffset EndDateTime
        int DurationMinutes
        decimal Price
        AppointmentStatus Status
        DateTimeOffset CreatedAt
    }
    ExaminationNote {
        int Id PK
        int AppointmentId FK
        string Notes
        DateTimeOffset CreatedAt
        DateTimeOffset UpdatedAt "nullable"
    }

    Clinic ||--o{ ClinicWorkingHour : has
    Clinic ||--o{ Service : offers
    Clinic ||--o{ Veterinarian : employs
    ApplicationUser ||--o{ Pet : owns
    ApplicationUser ||--o| Veterinarian : profile
    Veterinarian ||--o{ VeterinarianSpecialization : has
    Specialization ||--o{ VeterinarianSpecialization : classifies
    Veterinarian ||--o{ VeterinarianService : provides
    Service ||--o{ VeterinarianService : assigned
    Veterinarian ||--o{ VeterinarianAvailability : available
    Pet ||--o{ VaccinationRecord : receives
    Veterinarian ||--o{ VaccinationRecord : records
    Pet ||--o{ Appointment : attends
    Veterinarian ||--o{ Appointment : serves
    Service ||--o{ Appointment : booked
    Appointment ||--o| ExaminationNote : documents
```

## Doğrulamalar

- Zorunlu metinler boş olamaz ve tanımlı `StringLength` sınırlarını aşamaz.
- Sayısal foreign key değerleri pozitif olmalıdır; `0` geçerli ilişki kimliği kabul edilmez.
- Klinik e-posta ve telefon değerleri verilmişse sırasıyla `EmailAddress` ve `Phone` ile doğrulanır.
- Hizmet/randevu ücreti negatif olamaz; planlanan `numeric(10,2)` sınırına uyması için en fazla 99.999.999,99'dur.
- Evcil hayvan kilosu zorunludur, sıfır veya negatif olamaz; planlanan `numeric(7,2)` sınırına uyması için en fazla 99.999,99 kg'dır.
- Hizmet ve randevu süresi en az 1 dakikadır.
- Doğum tarihi UTC gününe göre gelecekte olamaz.
- Sonraki aşı tarihi, mevcut aşı tarihinden önce olamaz.
- Açık klinik çalışma ve veteriner müsaitlik aralıklarında bitiş saati başlangıçtan sonra olmalıdır. Kapalı klinik günü bu saat kontrolünden muaftır.
- Randevuda bitiş, başlangıçtan sonra olmalı; başlangıç-bitiş farkı süreyle eşleşmeli ve her iki tarih saatinin offset'i UTC olmalıdır. Randevu ve muayene notu oluşturulma zamanları varsayılan tarih değeri olamaz.
- İlişkisel bütünlük, benzersizlik, yetkilendirme, randevu çakışması ve durum geçişleri entity doğrulaması değildir; sonraki aşamalara bırakılmıştır.

## PostgreSQL ve EF Core aşamasına bırakılanlar

Henüz uygulanmamış plan:

- Tüm tekil entity'lere `int` primary key; `IdentityUser.Id` alanına `string` PK.
- `VeterinarianSpecialization` için `(VeterinarianId, SpecializationId)`, `VeterinarianService` için `(VeterinarianId, ServiceId)` bileşik primary key.
- FK'leri ve tekil ilişkiyi Fluent API ile açıkça yapılandırma. `Veterinarian.ApplicationUserId` unique index olmalı; `ExaminationNote.AppointmentId` unique FK olmalı.
- FK kolonlarında uygun indexler ekleme; join tablolardaki bileşik PK'lerin FK erişimlerini değerlendirme.
- Ücretleri `numeric(10,2)`, kiloyu `numeric(7,2)` olarak eşleme.
- `DateOnly` → `date`, `TimeOnly` → `time`, UTC `DateTimeOffset` → PostgreSQL `timestamp with time zone` eşlemesini doğrulama.
- Negatif ücret/kilo, sıfır veya negatif süre ve açık saat aralıklarının sırası için DB check constraint'leri değerlendirme.
- Silme davranışlarını açık belirleme: join/sahip olunan haftalık aralık satırlarında sahip kayıtla birlikte silme; klinik, kullanıcı, evcil hayvan, veteriner, hizmet ve randevu geçmişini yanlışlıkla silmemek için geçmişi olan ana kayıtlarda `Restrict`/`NoAction`. `ExaminationNote` için randevu FK'sinde cascade kararı veritabanı şemasına geçerken açıkça tanımlanmalı.
- Tüm `DayOfWeek` değerlerinin .NET ve PostgreSQL eşlemesini test etme.
- İlişki kardinaliteleri, FK'ler, composite key'ler, precision ve constraints için migration oluşturmadan önce yapılandırma ve test ekleme.

Bu belge uygulanan sınıfları ve mevcut doğrulamaları yansıtır; sonraki aşamada Fluent API yapılandırması veya migration varmış gibi değerlendirilmemelidir.
