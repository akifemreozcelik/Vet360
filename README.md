# Vet360 — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| Bilgi | Değer |
|---|---|
| Ad Soyad | Akif Emre Özçelik |
| Öğrenci No | B241210372 |
| Grup | 1A |
| Proje | Vet360 |
| GitHub | https://github.com/akifemreozcelik/Vet360 |

## Amaç ve kapsam

Vet360; klinik, hizmet, veteriner, uzmanlık, çalışma/müsaitlik saatleri, evcil hayvan, aşı, randevu ve muayene süreçlerini rol ve sahiplik kurallarıyla yöneten ASP.NET Core MVC uygulamasıdır. MVC ekranları, REST API ve MCP araçları ortak randevu servis katmanını kullanır. Üye panelinde Gemini function calling ile MCP araçlarını kullanan Türkçe AI Asistan bulunur.

## Teknolojiler

- ASP.NET Core MVC / .NET 10, C#
- PostgreSQL 18, EF Core 10 Code First, Npgsql, 3 migration
- ASP.NET Core Identity; `Admin`, `Veterinarian`, `Member`
- LINQ, REST API, DTO, `ModelContextProtocol.AspNetCore` 2.4.1
- Bootstrap 5, HTML5, CSS3, JavaScript, jQuery doğrulama
- xUnit ve gerçek PostgreSQL/HTTP/MCP entegrasyon testleri

## Mimari

```text
Browser / API client / MCP client
        │
Controllers + MVC Views + REST DTOs + /mcp
        │
IAppointmentService + AI/MCP istemci servisleri
        │
EF Core ApplicationDbContext + ASP.NET Core Identity
        │
PostgreSQL
```

`AppointmentService`; uygun saat, sahiplik, rol, durum geçişi, çakışma, transaction ve PostgreSQL advisory lock kurallarının ortak kaynağıdır. AI sohbeti ve süreli randevu onayı bellekte tutulur; kalıcı sohbet tablosu yoktur.

## Roller ve yetkiler

- **Admin:** Klinik/çalışma saati, hizmet, veteriner, uzmanlık, hayvan, aşı ve tüm randevuları yönetir.
- **Veteriner:** Yalnız aktif kendi profili ve kendi randevularını görür; onay/ret ve zamanı gelen muayene kaydını yapar.
- **Üye:** Yalnız kendi hayvanlarını, aşılarını ve randevularını yönetir; AI Asistan ve MCP araçları üye sahipliğiyle sınırlandırılır.

## Gereksinim kaynak denetimi

| Gereksinim | Durum / kaynak |
|---|---|
| MVC .NET 10, C#, PostgreSQL | `Vet360.Web.csproj`, `Program.cs` |
| EF Code First ve migration | `Data/ApplicationDbContext.cs`, `Data/Migrations/` |
| LINQ | Controller ve servis sorguları |
| Identity ve üç rol | `Program.cs`, `Security/IdentitySeeder.cs`, `Authorization/RoleNames.cs` |
| Klinik, saat, hizmet, ücret/süre CRUD | `AdminController`, `ServicesController` |
| Veteriner, uzmanlık ve müsaitlik | `AdminVeterinariansController`, `AdminSpecializationsController` |
| Hayvan, fotoğraf ve aşı yönetimi | `PetsController`, `AdminPetsController`, `AdminVaccinationRecordsController` |
| Randevu CRUD, çakışma, onay/ret, muayene | `AppointmentService` ve randevu controller/view'ları |
| REST API, DTO, LINQ filtreleri | `Controllers/Api`, `DTOs/ApiDtos.cs`, [API belgesi](docs/API.md) |
| MCP paketi, 3 araç ve yazma aracı | `Vet360.Web.csproj`, `Mcp/Vet360McpTools.cs`, [MCP belgesi](docs/MCP.md) |
| Ortak servis katmanı | `IAppointmentService`, `AppointmentService` |
| Bootstrap 5 / istemci doğrulama | `_Layout.cshtml`, `_ValidationScriptsPartial.cshtml` |
| Rol, IDOR ve sahiplik | `[Authorize]`, sahiplik kapsamlı sorgular ve testler |
| GitHub düzeni | İlk commit README içerir; 12 farklı günde düzenli commit bulunmaktadır |

Bu tablo, 2026-2027 Güz Dönemi Web Programlama dersi orijinal proje ödev belgesiyle karşılaştırılmıştır.

## Kurulum ve çalıştırma

Gereksinimler: .NET SDK `10.0.404`, PostgreSQL 18 ve Git.

```bash
dotnet restore
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=vet360_db;Username=vet360_app;Password=<uygulama-parolası>" --project src/Vet360.Web
dotnet tool run dotnet-ef database update --project src/Vet360.Web --startup-project src/Vet360.Web
dotnet run --project src/Vet360.Web --launch-profile http
```

Yerel adres: `http://localhost:5072`. Gerçek parola veya bağlantı dizesini kaynak koduna eklemeyin.

### Development admin

```bash
dotnet user-secrets set "DemoAdmin:Enabled" "true" --project src/Vet360.Web
dotnet user-secrets set "DemoAdmin:Password" "sau" --project src/Vet360.Web
```

- E-posta: `b241210372@sakarya.edu.tr`
- Parola: `sau` (ödev belgesinin zorunlu Development hesabı)

Demo admin Production ortamında etkinleştirilemez; parola README veya Git geçmişinde tutulmaz.

## Veritabanı ve ER diyagramı

Detaylı model: [docs/DATABASE_MODEL.md](docs/DATABASE_MODEL.md).

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : has
    AspNetRoles ||--o{ AspNetUserRoles : has
    AspNetUsers ||--o{ AspNetUserClaims : has
    AspNetUsers ||--o{ AspNetUserLogins : has
    AspNetUsers ||--o{ AspNetUserTokens : has
    AspNetRoles ||--o{ AspNetRoleClaims : has
    AspNetUsers ||--o| Veterinarians : profile
    AspNetUsers ||--o{ Pets : owns
    Clinics ||--o{ ClinicWorkingHours : has
    Clinics ||--o{ Services : offers
    Clinics ||--o{ Veterinarians : employs
    Veterinarians ||--o{ VeterinarianAvailabilities : has
    Veterinarians ||--o{ VeterinarianSpecializations : maps
    Specializations ||--o{ VeterinarianSpecializations : maps
    Veterinarians ||--o{ VeterinarianServices : maps
    Services ||--o{ VeterinarianServices : maps
    Pets ||--o{ VaccinationRecords : has
    Veterinarians ||--o{ VaccinationRecords : applies
    Pets ||--o{ Appointments : has
    Veterinarians ||--o{ Appointments : attends
    Services ||--o{ Appointments : snapshots
    Appointments ||--o| ExaminationNotes : has

    Clinics { int Id PK }
    ClinicWorkingHours { int Id PK int ClinicId FK }
    Services { int Id PK int ClinicId FK }
    Veterinarians { int Id PK int ClinicId FK string ApplicationUserId FK }
    Specializations { int Id PK }
    VeterinarianSpecializations { int VeterinarianId PK, FK int SpecializationId PK, FK }
    VeterinarianServices { int VeterinarianId PK, FK int ServiceId PK, FK }
    VeterinarianAvailabilities { int Id PK int VeterinarianId FK }
    Pets { int Id PK string OwnerId FK }
    VaccinationRecords { int Id PK int PetId FK int VeterinarianId FK }
    Appointments { int Id PK int PetId FK int VeterinarianId FK int ServiceId FK }
    ExaminationNotes { int Id PK int AppointmentId FK_UK }
```

## REST API

Tüm uçlar kimlik doğrulaması gerektirir; randevu yazma ucu antiforgery korumalıdır.

```http
GET /api/services?search=muayene&minPrice=100&page=1&pageSize=20
GET /api/veterinarians?serviceId=1
GET /api/appointments/availability?veterinarianId=1&serviceId=1&date=2026-12-15
GET /api/appointments?status=Pending&page=1&pageSize=20
```

DTO ve POST örnekleri: [docs/API.md](docs/API.md).
İçe aktarılabilir collection: [docs/postman/Vet360.postman_collection.json](docs/postman/Vet360.postman_collection.json).

### Postman ile kesin doğrulama

1. Postman'da cookie jar açıkken `GET http://localhost:5072/Account/Login` gönderin.
2. HTML içindeki `__RequestVerificationToken` değerini alın. Aynı adrese `POST` ve `application/x-www-form-urlencoded` gövdeyle `Email`, `Password`, `RememberMe=false`, `__RequestVerificationToken` gönderin. `302` ve `Vet360.Identity` cookie'sini doğrulayın.
3. `GET http://localhost:5072/api/services?search=muayene&page=1&pageSize=20` çağrısında `200` ve yalnız DTO alanlarını doğrulayın.
4. `GET http://localhost:5072/api/veterinarians?serviceId=<gerçek-hizmet-id>` çağrısında `200`; ardından `GET /api/appointments/availability?veterinarianId=<id>&serviceId=<id>&date=<yyyy-MM-dd>` çağrısında uygun saatleri doğrulayın.
5. Üye oturumunda `GET /MemberAppointments/Create` yanıtındaki yeni antiforgery değerini alın. `POST /api/appointments` isteğinde `Content-Type: application/json`, `RequestVerificationToken: <değer>` başlığı ve aşağıdaki gövdeyi gönderin. Başarıda `201` ve `Location`; çakışmada `409`; başka üyeye ait `petId` için `404` bekleyin.

```json
{
  "petId": 1,
  "serviceId": 2,
  "veterinarianId": 3,
  "startDateTime": "2026-12-18T10:00:00+03:00"
}
```

## MCP

Stateless Streamable HTTP adresi `/mcp`'dir. Üye bearer tokenı antiforgery korumalı `POST /mcp-token` ile alınır ve 15 dakika geçerlidir.

- `uygun_saatler` — okuma
- `asi_takvimi` — sahiplik kapsamlı okuma
- `randevu_olustur` — `Pending` randevu yazma

Inspector bağlantısı: [docs/MCP.md](docs/MCP.md).

### Gerçek JSON-RPC araç çağrısı kanıtı

Terminalden `/mcp` adresine gönderilen gerçek JSON-RPC `tools/call` isteğiyle `asi_takvimi` aracı başarıyla çalıştırılmış ve `success: true` yanıtıyla aşı takvimi alınmıştır. Bu kanıt MCP Inspector testi değildir; bearer token değeri görüntüde yer almamaktadır.

<img src="docs/screenshots/28-mcp-asi-takvimi.png" alt="MCP asi_takvimi gerçek JSON-RPC tools/call isteği ve başarılı yanıtı" width="800">

### MCP Inspector ile kesin doğrulama

1. Üye oturumuyla `/MemberAppointments/Create` sayfasından antiforgery tokenını alın; `POST /mcp-token` çağrısında `RequestVerificationToken` başlığıyla 15 dakikalık token üretin.
2. `npx @modelcontextprotocol/inspector` çalıştırın. Transport `Streamable HTTP`, URL `http://localhost:5072/mcp`, header `Authorization: Bearer <token>` olmalıdır.
3. `tools/list` sonucunda `uygun_saatler`, `asi_takvimi`, `randevu_olustur` araçlarını doğrulayın.
4. Önce kendi gerçek kimliklerinizle `asi_takvimi` ve `uygun_saatler` çağırın. Başka üyenin `petId` değeriyle sahiplik reddini doğrulayın.
5. `randevu_olustur` aracını gerçek `petId`, `serviceId`, `veterinarianId` ve `2026-12-18T10:00:00+03:00` biçimli saatle çağırın. İlk çağrıda `Pending`, aynı saatte ikinci çağrıda çakışma hatası bekleyin. Süresi dolmuş token ile `/mcp` çağrısı `401` vermelidir.

## Gemini AI Asistan

```bash
dotnet user-secrets set "Gemini:ApiKey" "<anahtar>" --project src/Vet360.Web
dotnet user-secrets set "Gemini:Model" "gemini-3.5-flash-lite" --project src/Vet360.Web
```

Anahtar yalnız backend `x-goog-api-key` header'ında kullanılır. Anahtar yoksa diğer modüller çalışır ve asistan uyarı gösterir. Yazma işlemi kullanıcıya bağlı, 5 dakika süreli, tek kullanımlık açık onay gerektirir. Ayrıntı: [docs/AI_ASSISTANT.md](docs/AI_ASSISTANT.md).

## Güvenlik

- Identity parola/kilitleme politikası, güvenli cookie ve security-stamp doğrulaması
- Rol tabanlı authorization, sahiplik kapsamı ve IDOR testleri
- POST antiforgery; Razor encoding ve DOM `textContent` ile XSS koruması
- EF parametreli LINQ sorguları; filtre ve model doğrulaması
- Fotoğrafta 5 MB/16 MP sınırı, gerçek içerik decode'u ve web-root dışı saklama
- Randevuda transaction, advisory lock ve veteriner/hayvan çakışma kontrolü
- Kısa ömürlü, security-stamp bağlı MCP tokenı
- AI araç allowlist'i, sınırlı geçmiş/döngü, kullanıcı rate limit'i ve tek kullanımlık onay
- Güvenlik response header'ları; Development/Production demo ayrımı

## Otomatik testler

```bash
dotnet test
```

Son doğrulama: **230/230 başarılı, 0 atlanan**. Testler yalnız `vet360_test_db / vet360_test_runner` ile çalışır; test rolünün `vet360_db` erişimi reddedilir. Gemini testleri sahte HTTP yanıtları kullanır; canlı Gemini testi yapılmamıştır.

## Ekran görüntüleri

### 01 — Ana sayfa
<img src="docs/screenshots/01-ana-sayfa.png" alt="Vet360 ana sayfa" width="800">

### 02 — Giriş ekranı
<img src="docs/screenshots/02-giris-ekrani.png" alt="Giriş ekranı" width="800">

### 03 — Üye kayıt ekranı
<img src="docs/screenshots/03-uye-kayit.png" alt="Üye kayıt ekranı" width="800">

### 04 — Admin paneli
<img src="docs/screenshots/04-admin-paneli.png" alt="Admin paneli" width="800">

### 05 — Hizmet paneli
<img src="docs/screenshots/05-hizmet-paneli.png" alt="Hizmet paneli" width="800">

### 06 — Veteriner yönetimi
<img src="docs/screenshots/06-veteriner-yonetimi.png" alt="Veteriner yönetimi" width="800">

### 07 — Uzmanlık alanları
<img src="docs/screenshots/07-uzmanlik-alanlari.png" alt="Uzmanlık alanları" width="800">

### 08 — Klinik bilgileri
<img src="docs/screenshots/08-klinik-bilgileri.png" alt="Klinik bilgileri" width="800">

### 09 — Çalışma saatleri
<img src="docs/screenshots/09-calisma-saatleri.png" alt="Çalışma saatleri" width="800">

### 10 — Evcil hayvan yönetimi
<img src="docs/screenshots/10-evcil-hayvan-yonetimi.png" alt="Evcil hayvan yönetimi" width="800">

### 11 — Aşı yönetimi
<img src="docs/screenshots/11-asi-yonetimi.png" alt="Aşı yönetimi" width="800">

### 12 — Randevu yönetimi
<img src="docs/screenshots/12-randevu-yonetimi.png" alt="Randevu yönetimi" width="800">

### 13 — Veteriner paneli
<img src="docs/screenshots/13-veteriner-paneli.png" alt="Veteriner paneli" width="800">

### 14 — Veteriner takvimi
<img src="docs/screenshots/14-veteriner-takvimi.png" alt="Veteriner takvimi" width="800">

### 15 — Veteriner randevuları
<img src="docs/screenshots/15-veteriner-randevulari.png" alt="Veteriner randevuları" width="800">

### 16 — Randevu detayı
<img src="docs/screenshots/16-randevu-detayi.png" alt="Randevu detayı" width="800">

### 17 — Muayene kaydı
<img src="docs/screenshots/17-muayene-kaydi.png" alt="Muayene kaydı" width="800">

### 18 — Üye paneli
<img src="docs/screenshots/18-uye-paneli.png" alt="Üye paneli" width="800">

### 19 — Evcil hayvanlarım
<img src="docs/screenshots/19-evcil-hayvanlarim.png" alt="Evcil hayvanlarım" width="800">

### 20 — Evcil hayvan detayı
<img src="docs/screenshots/20-evcil-hayvan-detayi.png" alt="Evcil hayvan detayı" width="800">

### 21 — Aşı takvimi
<img src="docs/screenshots/21-asi-takvimi.png" alt="Aşı takvimi" width="800">

### 22 — Randevu oluşturma
<img src="docs/screenshots/22-randevu-olusturma.png" alt="Randevu oluşturma" width="800">

### 23 — Randevularım
<img src="docs/screenshots/23-randevularim.png" alt="Randevularım" width="800">

### 24 — Yapay zekâ asistanı
<img src="docs/screenshots/24-yapay-zeka-asistani.png" alt="Yapay zekâ asistanı" width="800">

### 25 — Yapay zekâ randevu onayı
<img src="docs/screenshots/25-yapay-zeka-randevu-onayi.png" alt="Yapay zekâ randevu onayı" width="800">

### 26 — API hizmet sorgulama
<img src="docs/screenshots/26-api-hizmet-sorgulama.png" alt="API hizmet sorgulama" width="800">

### 27 — API veteriner filtreleme
<img src="docs/screenshots/27-api-veteriner-filtreleme.png" alt="API veteriner filtreleme" width="800">

### 28 — MCP aşı takvimi araç çağrısı
<img src="docs/screenshots/28-mcp-asi-takvimi.png" alt="MCP asi_takvimi gerçek JSON-RPC tools/call isteği ve başarılı yanıtı" width="800">

Gerçek JSON-RPC `asi_takvimi` çağrı kanıtı eklenmiştir. Bu görüntü Inspector kanıtı değildir; planlanan dört MCP Inspector ekran görüntüsü hâlâ mevcut değildir.

## Bilinen sınırlamalar ve teslim durumu

- Gemini canlı bağlantı testi yapılmadı.
- MCP Inspector, Postman ve rol bazlı uçtan uca manuel testler henüz uygulanmadı.
- Dört MCP Inspector ekran görüntüsü eksiktir; mevcut MCP kanıtı doğrudan JSON-RPC çağrısıdır.
- Sohbet/onaylar process belleğindedir; yeniden başlatmada silinir.
- Mevcut 28 gerçek ekran görüntüsü README'ye eklenmiştir.

Manuel teslim kontrolü: [docs/MANUAL_TEST_CHECKLIST.md](docs/MANUAL_TEST_CHECKLIST.md).
