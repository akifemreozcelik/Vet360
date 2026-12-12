# Vet360 Veri Modeli

Bu belge entity sınıflarını ve uygulanan EF Core/PostgreSQL eşlemesini açıklar. `ApplicationDbContext` `IdentityDbContext<ApplicationUser>` sınıfından türemiştir; `OnModelCreating` içinde Identity yapılandırması korunarak iş alanı ilişkileri ve constraint'leri açıkça tanımlanmıştır. Migration'lar `vet360_db` ve `vet360_test_db` üzerinde uygulanmış ve gerçek veritabanı şeması sorgulanmıştır.

## Genel yaklaşım

- Entity sınıfları `src/Vet360.Web/Models/Entities` altında, durum enum'u `Models/Enums` altında bulunur.
- Identity dışındaki primary key ve yabancı anahtarlar `int`, ASP.NET Core Identity'den gelen `ApplicationUser.Id` ile ona bağlı FK `ApplicationUserId` ve `Pet.OwnerId` ise `string` türündedir.
- Para alanları `decimal` ve kuruş hassasiyetindedir. Hizmet ve randevu ücretleri, randevu oluşturulurken kopyalanan değerlerdir; kaynak hizmetin sonraki fiyat değişikliği mevcut randevunun `Price` değerini değiştirmez.
- Evcil hayvanın doğum tarihi `DateOnly?` olarak tutulur ve zorunlu doğrulanır. Böylece bilinmeyen tarih, alanı atlayarak değil doğrulama hatası vererek ele alınır. `Weight` CLR'de nullable `decimal?` olarak tutulur; `[Required]` ile zorunludur ve boş değer kabul edilmez.
- Aşı ve doğum tarihleri `DateOnly`, haftalık çalışma/müsaitlik saatleri `TimeOnly`, günler `DayOfWeek` kullanır.
- Randevu ve kayıt zamanları `DateTimeOffset` ile temsil edilir. Randevu zamanlarının offset'i sıfır (UTC) olmalı; `CreatedAt` değerleri `DateTimeOffset.UtcNow` ile başlatılır.
- Klinik çalışma saatleri ve veteriner müsaitlikleri yerel duvar saati olarak saklanır. Kliniğin saat dilimi **Europe/Istanbul** kabul edilir; saat dilimi dönüşümü ve randevu iş kuralları bu aşamada uygulanmaz.
- Koleksiyon navigation property'leri boş listelerle başlatılır. Tekil, veritabanı tarafından doldurulan navigation property'leri `null!` ile tanımlanmıştır.

## Entity'ler ve alanlar

Zorunlu alanlar null kabul etmez veya `[Required]` ile doğrulanır. `?` ile gösterilen alanlar nullable'dır. Foreign key'ler ve navigation property'ler Fluent API ile açıkça eşleştirilmiş, gerçek şemada shadow FK oluşmadığı test edilmiştir.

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

`20261207175546_AddClinicWorkingHourUniqueDay` migration'ı `(ClinicId, DayOfWeek)` kolonlarında `UX_ClinicWorkingHours_ClinicId_DayOfWeek` benzersiz indeksini ekler. Böylece aynı klinik için bir güne birden fazla çalışma saat kaydı oluşturulamaz. Tek klinik kuralı uygulama katmanında PostgreSQL transaction advisory lock ile korunur.

### Service

| Alan | Tür | Zorunluluk / ilişki |
|---|---|---|
| `Id` | `int` | PK |
| `ClinicId` | `int` | Zorunlu FK → `Clinic.Id` |
| `Name` | `string` | Zorunlu, en fazla 100 karakter |
| `Description` | `string?` | İsteğe bağlı, en fazla 1000 karakter |
| `DurationMinutes` | `int` | En az 1 |
| `Price` | `decimal` | 0–99.999.999,99; PostgreSQL `numeric(10,2)` |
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

`ApplicationUserId` aynı veteriner profiline ait Identity kullanıcısını gösterir; kullanıcı bilgileri Veterinarian üzerinde tekrarlanmaz. FK `Restrict` davranışındadır ve `UX_Veterinarians_ApplicationUserId` unique index'i aynı kullanıcı için ikinci profili engeller.

### Specialization ve VeterinarianSpecialization

`Specialization`: `Id` (`int`, PK), `Name` (zorunlu `string`, en fazla 100 karakter), `Description` (`string?`, en fazla 500 karakter) ve `VeterinarianSpecializations` koleksiyonu.

`VeterinarianSpecialization`: `VeterinarianId` (`int`, FK → `Veterinarian.Id`), `SpecializationId` (`int`, FK → `Specialization.Id`) ve iki zorunlu navigation property. Bileşik PK `(VeterinarianId, SpecializationId)` olarak yapılandırılmıştır.

### VeterinarianService

`VeterinarianId` (`int`, FK → `Veterinarian.Id`) ve `ServiceId` (`int`, FK → `Service.Id`) alanları ile iki zorunlu navigation property içerir. Bileşik PK `(VeterinarianId, ServiceId)` olarak yapılandırılmıştır.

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
| `Weight` | `decimal?` | `[Required]`; 0'dan büyük ve en fazla 99.999,99 kg; PostgreSQL `numeric(7,2)`, `NOT NULL` ve pozitif check constraint |
| `PhotoFileName` | `string?` | İsteğe bağlı, en fazla 100 karakter; yalnız güvenli saklama adı, dosya web root dışında tutulur |
| `Owner` | `ApplicationUser` | Zorunlu navigation |
| `VaccinationRecords` | `ICollection<VaccinationRecord>` | Aşı kayıtları |
| `Appointments` | `ICollection<Appointment>` | Randevular |

### VaccinationRecord

`Id` (`int`, PK), `PetId` (`int`, FK → `Pet.Id`), `VeterinarianId` (`int`, FK → `Veterinarian.Id`), `VaccineName` (zorunlu `string`, en fazla 100 karakter), `VaccinationDate` (zorunlu `DateOnly`), `NextDoseDate` (`DateOnly?`), `Notes` (`string?`, en fazla 2000 karakter), `Pet` ve `Veterinarian` navigation property'leri.

Varsayılan tarih değeri geçerli aşı tarihi kabul edilmez. Sonraki doz tarihi varsa mevcut aşı tarihinden **sonra** olmalıdır; uygulama doğrulamasına ek olarak `CK_VaccinationRecords_NextDoseDate` check constraint'i bunu veritabanında da uygular.

### Appointment

`Id` (`int`, PK), `PetId` (`int`, FK → `Pet.Id`), `VeterinarianId` (`int`, FK → `Veterinarian.Id`), `ServiceId` (`int`, FK → `Service.Id`), `StartDateTime` ve `EndDateTime` (`DateTimeOffset`, UTC), `DurationMinutes` (`int`, en az 1), `Price` (`decimal`, 0–99.999.999,99; PostgreSQL `numeric(10,2)`), `Status` (`AppointmentStatus`, varsayılan `Pending`), `CreatedAt` (`DateTimeOffset`, varsayılan `DateTimeOffset.UtcNow`), `Pet`, `Veterinarian` ve `Service` navigation property'leri, isteğe bağlı `ExaminationNote`.

Başlangıç ve bitiş zamanları UTC olmalı, bitiş başlangıçtan sonra gelmeli ve iki zaman arasındaki dakika farkı `DurationMinutes` ile eşleşmelidir. `DurationMinutes` ve `Price`, randevu anındaki hizmet değerlerinin snapshot alanlarıdır. Çakışma kontrolü veya randevu oluşturma/durum geçişi servisi bu aşamada yoktur.

### ExaminationNote

`Id` (`int`, PK), `AppointmentId` (`int`, FK → `Appointment.Id`), `Notes` (zorunlu `string`, en fazla 4000 karakter), `CreatedAt` (`DateTimeOffset`, UTC varsayılanı), `UpdatedAt` (`DateTimeOffset?`) ve zorunlu `Appointment` navigation property'si.

Model navigation'ı bir randevu için en fazla bir not hedefler. `AppointmentId` FK'si ve `UX_ExaminationNotes_AppointmentId` unique index'i veritabanı seviyesinde bire-bir ilişkiyi ve tekilliği sağlar.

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

## Aşama 7 uygulama kuralları

Aşama 7 mevcut PostgreSQL şemasını kullanır ve yeni migration gerektirmez.

- Veteriner Identity hesabı ve `Veterinarian` profili aynı veritabanı transaction'ında oluşturulur. `ClinicId` ve `Veterinarian` rolü istemciden alınmaz; sunucuda atanır. E-posta, uygulama akışında benzersiz tutulur ve demo yönetici e-posta adresi veteriner hesabına ayrılamaz.
- Yönetici veteriner bilgilerini değiştirebilir. Randevu veya aşı geçmişi, evcil hayvan sahipliği ya da ek rol bulunan hesap silinmez. Geçmiş kaydı olmayan ve yalnızca `Veterinarian` rolüne sahip bağımsız profil ile hesabı atomik olarak silinebilir.
- Pasif veteriner veya profili bulunmayan Veterinarian rolündeki kullanıcı için her istek sırasında aktif profil kontrol edilir; rol claim'i yoksa veteriner paneline erişim verilmez. Kişisel panel kimliği URL'den değil oturumdaki Identity kullanıcı kimliğinden alınır ve yalnızca GET ekranıdır.
- Uzmanlık adı, uygulama katmanında boşlukları normalize edip büyük/küçük harfe duyarsız denetlenir. Bu ad için şema seviyesinde unique index yoktur. Veteriner-uzmanlık ve veteriner-hizmet tekrarları bileşik primary key ile engellenir.
- Veteriner müsaitlik kayıtları kliniğin açık olduğu gün ve saatler içinde kalmalı; aynı veterinerin aynı gündeki aralıkları çakışmamalıdır. Bitişik aralıklar (ör. 09:00–12:00 ve 12:00–13:00) geçerlidir. Çalışma saati ve müsaitlik değişiklikleri ortak PostgreSQL transaction advisory lock kullanır; mevcut müsaitliği geçersiz kılacak çalışma saati daraltması reddedilir.
- Veteriner, uzmanlık, hizmet, müsaitlik, çalışma saati ve hesap oluşturma işlemleri ilgili akışlarda aynı advisory lock ile eşgüdümlenir. Kilit uygulama akışlarının eşzamanlı yazımlarını sıralar; veritabanı constraint'lerinin yerine geçmez.

## Aşama 8 uygulama ve şema değişiklikleri

`20261208144821_AddPetPhotoFileNameAndStrictNextDose` migration'ı hem uygulama hem test veritabanına uygulanmıştır. Yalnız `Pets.PhotoFileName` nullable kolonu eklenmiş ve sonraki doz check constraint'i sıkılaştırılmıştır; Identity veya mevcut kullanıcı kolonları değiştirilmemiştir.

- Üye hayvan sorguları ve değişiklikleri oturumdaki Identity kullanıcı kimliğine göre sınırlandırılır. Sahip kimliği formdan kabul edilmez; yönetici hayvan oluştururken yalnız `Member` rolündeki hesabı seçebilir.
- Fotoğraf içeriği SkiaSharp ile JPEG, PNG veya WebP biçimi olarak doğrulanır; en fazla 5 MiB ve 16 megapiksel kabul edilir. Dosya adı uygulama tarafından rastgele üretilir, dosya `App_Data/PetPhotos` altında (web root dışında) saklanır ve veritabanında yalnız dosya adı yer alır.
- Fotoğraf uç noktası yalnız oturum açmış yönetici veya ilgili hayvanın sahibi için erişilebilirdir; dosya türü içerikten belirlenir ve yanıtta `nosniff`, `private` ve `no-store` başlıkları kullanılır.
- Üye paneli yalnız üyenin evcil hayvanlarını, aşı kayıtlarını ve doz durumlarını gösterir. En güncel kayıt aynı hayvan ve aşı adı için hesaplanır; önceki dozlar gecikmiş olarak gösterilmez. Yaklaşan doz penceresi `Europe/Istanbul` yerel tarihine göre 30 gündür.
- Yönetici, üye hesabına hayvan bağlayabilir ve aşı kayıtlarını oluşturup düzenleyebilir. Hayvanın aşı veya randevu geçmişi varsa hayvan silme engellenir; veritabanındaki `RESTRICT` ilişkiler son koruma katmanıdır.
- Pet fotoğraf alanı nullable olduğu için mevcut hayvan kayıtları korunur. Migration öncesi iki veritabanında da sonraki doz check constraint'iyle çelişen kayıt bulunmadığı doğrulanmıştır.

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
        string PhotoFileName "nullable"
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
- Hizmet/randevu ücreti negatif olamaz; `numeric(10,2)` sınırına uyması için en fazla 99.999.999,99'dur.
- Evcil hayvan kilosu zorunludur, sıfır veya negatif olamaz; `numeric(7,2)` sınırına uyması için en fazla 99.999,99 kg'dır.
- Hizmet ve randevu süresi en az 1 dakikadır.
- Doğum tarihi UTC gününe göre gelecekte olamaz.
- Sonraki aşı tarihi varsa mevcut aşı tarihinden sonra olmalıdır.
- Açık klinik çalışma ve veteriner müsaitlik aralıklarında bitiş saati başlangıçtan sonra olmalıdır. Kapalı klinik günü bu saat kontrolünden muaftır.
- Randevuda bitiş, başlangıçtan sonra olmalı; başlangıç-bitiş farkı süreyle eşleşmeli ve her iki tarih saatinin offset'i UTC olmalıdır. Randevu ve muayene notu oluşturulma zamanları varsayılan tarih değeri olamaz.
- İlişkisel bütünlük, benzersizlik, yetkilendirme, randevu çakışması ve durum geçişleri entity doğrulaması değildir; sonraki aşamalara bırakılmıştır.

## Uygulanan EF Core ve PostgreSQL şeması

`src/Vet360.Web/Data/ApplicationDbContext.cs` tüm 12 iş alanı entity'si için DbSet sağlar ve `base.OnModelCreating` çağrısından sonra tablo, ilişki, index, hassasiyet ve check constraint'leri Fluent API ile yapılandırır. Identity modelinin yedi tablosu da aynı context'e dahildir.

### Oluşturulan tablolar

- **12 iş alanı tablosu:** `Clinics`, `ClinicWorkingHours`, `Services`, `Veterinarians`, `Specializations`, `VeterinarianSpecializations`, `VeterinarianServices`, `VeterinarianAvailabilities`, `Pets`, `VaccinationRecords`, `Appointments`, `ExaminationNotes`.
- **7 Identity tablosu:** `AspNetUsers`, `AspNetRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserRoles`, `AspNetRoleClaims`, `AspNetUserTokens`.
- `__EFMigrationsHistory` ile birlikte her iki veritabanında toplam **20 tablo** vardır.
- Migration ve canlı şema sorgularında 20 primary key, 22 foreign key ve 13 check constraint doğrulanmıştır. Bileşik join anahtarları gerçek PostgreSQL PK'leridir.

### Index ve constraint'ler

- `UX_Veterinarians_ApplicationUserId` ve `UX_ExaminationNotes_AppointmentId` unique index'leri bire-bir kısıtları sağlar.
- Join tabloların primary key'leri tekrar eden veteriner-uzmanlık ve veteriner-hizmet eşleşmelerini engeller.
- EF Core convention index'leri FK alanlarında; ayrıca müsaitlik, randevu arama ve aşı takibi için bileşik index'ler tanımlıdır. Identity'nin `UserNameIndex` ve `RoleNameIndex` unique index'leri de mevcuttur.
- Check constraint'ler: çalışma/müsaitlik gün ve saat aralıkları; hizmet/randevu süre ve fiyatları; randevu durumu, zaman aralığı ve sürenin bitiş saatiyle tutarlılığı; pozitif evcil hayvan kilosu; sonraki aşı tarihinin sırası.
- `Pets.Weight` veritabanında `numeric(7,2) NOT NULL` ve `CK_Pets_Weight_Positive` ile pozitiftir. `Services.Price` ve `Appointments.Price`, `numeric(10,2)`'dir.
- `DateOnly` alanları PostgreSQL `date`, `TimeOnly` alanları `time without time zone`, randevu ve muayene notu zamanları `timestamp with time zone` olarak saklanır. Npgsql ve entity doğrulamaları zaman değerlerinde UTC offset'ini korur.

### Silme davranışları

- `Clinic` → `ClinicWorkingHour` ve veteriner → müsaitlik satırları cascade silinir; join tablosu eşleşmeleri de sahip kayıt silinince temizlenir.
- Klinik-hizmet, klinik-veteriner, kullanıcı-evcil hayvan, kullanıcı-veteriner, aşı kayıtlarının pet/veteriner FK'leri, randevuların pet/veteriner/hizmet FK'leri ve muayene notu-randevu ilişkisi `Restrict` kullanır.
- Gerçek PostgreSQL testleri ilgili constraint'lerin geçmişi koruduğunu ve beklenen SQLSTATE/constraint adlarını verdiğini doğrular.

### Migration ve doğrulama durumu

- Migration'lar: [`20261207100846_InitialCreate`](../src/Vet360.Web/Data/Migrations/20261207100846_InitialCreate.cs), [`20261207175546_AddClinicWorkingHourUniqueDay`](../src/Vet360.Web/Data/Migrations/20261207175546_AddClinicWorkingHourUniqueDay.cs) ve [`20261208144821_AddPetPhotoFileNameAndStrictNextDose`](../src/Vet360.Web/Data/Migrations/20261208144821_AddPetPhotoFileNameAndStrictNextDose.cs); son model snapshot [`ApplicationDbContextModelSnapshot.cs`](../src/Vet360.Web/Data/Migrations/ApplicationDbContextModelSnapshot.cs).
- Üç migration hem `vet360_db` hem `vet360_test_db` üzerinde uygulanmıştır. Test veritabanı yalnızca User Secrets'taki `TestConnection` ile kullanılır; HTTP ve PostgreSQL entegrasyon testleri yalnızca bu test veritabanında çalışır.
- Aşama 8 migration SQL'i incelenmiş; `Pets.PhotoFileName` dışında beklenmeyen kolon/anahtar değişikliği olmadığı ve sonraki doz check constraint'inin `>` karşılaştırması kullandığı doğrulanmıştır. Her iki veritabanında migration öncesi bu koşulla çelişen aşı kaydı bulunmamıştır.
- Gerçek PostgreSQL entegrasyon testleri ve entity doğrulama testleri `dotnet test` ile çalıştırılır.
- Migration sonrası model değişikliği denetimi `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Vet360.Web --startup-project src/Vet360.Web` komutuyla yapılabilir.

Identity giriş/kayıt ve rol bazlı yetkilendirme Aşama 5'te; klinik/hizmet yönetimi Aşama 6'da; veteriner ve uzmanlık yönetimi, hizmet/uzmanlık eşleştirmeleri, haftalık müsaitlik ve salt-okunur kişisel veteriner paneli Aşama 7'de uygulanmıştır. Üye hayvan ve fotoğraf yönetimi, aşı kayıtlarının yönetimi ve üyeye özel sağlık takibi Aşama 8'de uygulanmıştır. Randevu oluşturma/çakışma iş akışı ve muayene kaydı arayüzü sonraki aşamalara bırakılmıştır.
