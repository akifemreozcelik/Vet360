# Vet360 – Veteriner Kliniği Randevu ve Hasta Takip Sistemi

**Öğrenci Numarası:** B241210372  
**Adı Soyadı:** Akif Emre Özçelik  
**Ders Grubu:** 1A  
**GitHub:** https://github.com/akifemreozcelik/Vet360

## Proje Hakkında

Vet360, Sakarya Üniversitesi Bilgisayar Mühendisliği Bölümü 2026-2027 Güz Dönemi Web Programlama dersi kapsamında geliştirilen bir veteriner kliniği randevu ve hasta takip sistemidir.

Projenin amacı, veteriner kliniklerinin hizmetlerini, veteriner hekimlerin çalışma saatlerini, evcil hayvanların sağlık geçmişlerini ve randevu süreçlerini merkezi bir web uygulaması üzerinden yönetmektir.

## Planlanan Özellikler

- Klinik ve hizmet yönetimi
- Veteriner hekim ve uzmanlık alanı yönetimi
- Veteriner müsaitlik saatlerinin yönetimi
- Kullanıcı kayıt ve giriş işlemleri
- Evcil hayvan yönetimi
- Aşı ve muayene geçmişi takibi
- Randevu oluşturma ve onaylama
- Hizmet süresine bağlı randevu çakışma kontrolü
- Rol bazlı yetkilendirme
- Admin yönetim paneli
- İstemci ve sunucu taraflı veri doğrulama
- LINQ tabanlı REST API
- MCP tabanlı yapay zekâ entegrasyonu

## Kullanılacak Teknolojiler

- ASP.NET Core MVC (.NET 10 LTS)
- C#
- PostgreSQL
- Entity Framework Core (Code First ve Migration)
- ASP.NET Core Identity
- LINQ
- REST API
- ModelContextProtocol.AspNetCore
- Bootstrap 5
- HTML5
- CSS3
- JavaScript
- jQuery

## Kullanıcı Rolleri

### Admin

Klinik, hizmet, veteriner ve randevu yönetimi ile raporlama işlemlerini gerçekleştirir.

### Veteriner

Kendi müsaitlik saatlerini, randevularını, muayene notlarını ve aşı kayıtlarını yönetir.

### Üye (Hayvan Sahibi)

Evcil hayvanlarını kaydedebilir, randevu oluşturabilir ve hayvanlarının sağlık geçmişini takip edebilir.

## MCP Entegrasyonu

Proje kapsamında yapay zekâ asistanlarının uygulama ile iletişim kurabilmesini sağlayan bir MCP sunucusu geliştirilecektir.

Planlanan MCP araçları:

- `uygun_saatler`
- `asi_takvimi`
- `randevu_olustur`

MVC, REST API ve MCP araçları ortak servis katmanını kullanacaktır.

## Proje Durumu

- Proje planlaması tamamlandı.
- GitHub deposu ve başlangıç dokümantasyonu hazırlandı.
- .NET 10 SDK sürümü proje düzeyinde sabitlendi.
- ASP.NET Core MVC çözümü, klasör mimarisi ve Türkçe başlangıç arayüzü hazırlandı.
- Aşama 3 kapsamında veri modeli entity'leri, ilişkileri, temel doğrulamaları ve birim testleri eklendi.
- Veri modeli ayrıntıları için [docs/DATABASE_MODEL.md](docs/DATABASE_MODEL.md) belgesine bakın.
- Aşama 4 kapsamında EF Core `ApplicationDbContext`, PostgreSQL yapılandırması ve `InitialCreate` migration'ı eklendi.
- `vet360_db` ve `vet360_test_db` veritabanlarına migration uygulandı; gerçek PostgreSQL entegrasyon testleri eklendi.
- Identity tabloları şemaya dahil edildi; Identity servisleri, kullanıcı arayüzü ve giriş/kayıt akışları henüz eklenmedi.
- Randevu oluşturma, çakışma kontrolü ve sağlık takibi iş akışları henüz geliştirilmedi.
- Uygulama geliştirme süreci devam etmektedir.

Geliştirme süreci boyunca kaynak kodlar, veritabanı modeli, API dokümantasyonu, MCP araçları ve uygulama ekran görüntüleri bu depo üzerinden paylaşılacaktır.

## Proje Klasör Yapısı

```text
Vet360/
├── docs/                       # Proje belgeleri
│   └── DATABASE_MODEL.md       # Veri modeli, migration ve şema
├── src/
│   └── Vet360.Web/             # ASP.NET Core MVC uygulaması
│       ├── Controllers/
│       ├── Data/
│       │   ├── ApplicationDbContext.cs
│       │   └── Migrations/
│       ├── DTOs/               # Sonraki aşamalarda kullanılacak
│       ├── Models/
│       │   ├── Entities/       # Veri modeli entity'leri
│       │   └── Enums/
│       ├── Services/           # Sonraki aşamalarda kullanılacak
│       ├── Views/
│       └── wwwroot/
├── tests/
│   └── Vet360.Tests/           # Entity doğrulama testleri
├── global.json                 # .NET SDK sürüm sabitlemesi
└── Vet360.sln                  # Solution dosyası
```

## Geliştirme Ortamı Gereksinimleri

- .NET SDK 10.0.404
- Git
- ASP.NET Core 10 çalışma zamanı
- PostgreSQL 18

Entity Framework Core, Npgsql ve `dotnet-ef` sürümleri proje dosyaları ve `dotnet-tools.json` içinde sabitlenmiştir.

## PostgreSQL ve User Secrets

Uygulama ve entegrasyon testleri farklı veritabanı bağlantı anahtarları kullanır. Yerel PostgreSQL'de `vet360_app` rolü ile `vet360_db` ve `vet360_test_db` veritabanları hazır olmalıdır. Gizli bağlantı bilgilerini kaynak dosyalara yazmayın; her projeye Secret Manager ile ekleyin:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=vet360_db;Username=vet360_app;Password=<yerel-parolaniz>" --project src/Vet360.Web
dotnet user-secrets set "ConnectionStrings:TestConnection" "Host=localhost;Port=5432;Database=vet360_test_db;Username=vet360_app;Password=<yerel-parolaniz>" --project tests/Vet360.Tests
```

`<yerel-parolaniz>` yer tutucusunu kendi yerel parolanızla değiştirin. Gerçek parola veya connection string'i Git'e eklemeyin ve paylaşmayın.

## Migration ve Yerel Çalıştırma

Proje kökünde EF Core aracını geri yükleyip migration'ı uygulayın:

```bash
dotnet tool restore
dotnet tool run dotnet-ef database update --project src/Vet360.Web --startup-project src/Vet360.Web
```

Bağımlılıkları geri yüklemek ve uygulamayı HTTP profiliyle başlatmak için:

```bash
dotnet restore
dotnet build --no-restore
dotnet run --project src/Vet360.Web --launch-profile http
```

Uygulama `http://localhost:5072` adresinde açılır. Durdurmak için `Ctrl+C` kullanın.

## Testler

```bash
dotnet test
```

Test projesi `TestConnection` User Secret'ını kullanır ve yalnızca `vet360_test_db` veritabanına bağlanmayı kabul eder. Model doğrulama testleri yanında gerçek PostgreSQL entegrasyon testleri de çalışır. Testleri çalıştırmadan önce test veritabanına migration uygulanmış olmalıdır.
