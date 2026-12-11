# Vet360 – Veteriner Kliniği Randevu ve Hasta Takip Sistemi

**Öğrenci Numarası:** B241210372  
**Adı Soyadı:** Akif Emre Özçelik  
**Ders Grubu:** 1A  
**GitHub:** https://github.com/akifemreozcelik/Vet360

## Proje Hakkında

Vet360, Sakarya Üniversitesi Bilgisayar Mühendisliği Bölümü 2026-2027 Güz Dönemi Web Programlama dersi kapsamında geliştirilen bir veteriner kliniği randevu ve hasta takip sistemidir.

Projenin amacı, veteriner kliniklerinin hizmetlerini, veteriner hekimlerin çalışma saatlerini, evcil hayvanların sağlık geçmişlerini ve randevu süreçlerini merkezi bir web uygulaması üzerinden yönetmektir.

## Planlanan ve Aşamalı Özellikler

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

Yalnızca kendi profilini, uzmanlıklarını, hizmetlerini ve haftalık müsaitliklerini görüntüler. Yönetici tarafından pasife alınan veteriner panel erişimini kaybeder.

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
- Aşama 5 kapsamında ASP.NET Core Identity, `Admin`, `Veterinarian` ve `Member` rolleri, üyelik/giriş/çıkış sayfaları ve role-gated paneller eklendi.
- Kayıt olan kullanıcılar yalnızca `Member` rolü alır. Yönetici rolü yalnızca Development ortamında, açıkça etkinleştirilmiş demo hesap kurulumu ile atanır.
- Parola politikası, başarısız giriş kilitlemesi, güvenli oturum çerezi ayarları ve POST/antiforgery korumalı çıkış etkinleştirildi.
- Klinik ve hizmet yönetimi Aşama 6'da tamamlandı; veteriner yönetimi ve veterinerin kişisel paneli Aşama 7'de uygulandı.
- Aşama 6 kapsamında Admin dashboard; tek klinik yönetimi; haftalık çalışma saatleri; hizmet listeleme, arama, filtreleme, ekleme, güncelleme, detay, pasife alma ve silme işlemleri kullanıma alındı.
- Dashboard gerçek `Clinic`, `Service`, `Veterinarian`, `Pet` ve `Appointment` kayıt sayımlarını LINQ ile gösterir.
- Çalışma günleri `(ClinicId, DayOfWeek)` benzersizliğiyle korunur. Hizmet ücretleri Türkçe virgüllü girişle doğru `decimal`/PostgreSQL `numeric(10,2)` değerine çevrilir.
- Randevu geçmişi olan bir hizmet silinemez; geçmiş veriler korunur ve kullanıcı pasife alma seçeneğini kullanabilir.
- Aşama 7 kapsamında Admin veteriner hesabı/profili oluşturabilir, güncelleyebilir, listeleyebilir ve güvenli koşullarda silebilir; uzmanlık alanlarını yönetip veterinerlere uzmanlık ve hizmet atayabilir.
- Veterinerlerin haftalık müsaitlik aralıkları klinik çalışma saatleri içinde doğrulanır, çakışmaları engellenir ve klinik saatleri mevcut aralıkları geçersiz kılacak şekilde daraltılamaz.
- Pasif veya etkin profili bulunmayan veterinerlerin eski oturumlarında veteriner rolü her istekte doğrulanır. Veteriner paneli sadece oturum sahibinin salt-okunur profil, uzmanlık, hizmet ve müsaitlik bilgilerini gösterir.
- Aşama 7 mevcut veritabanı şemasını değiştirmez; yeni migration gerekmedi. Uygulama ve test veritabanları PostgreSQL olarak kalır.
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
│       ├── Authorization/      # Rol adları
│       ├── Controllers/
│       ├── Data/
│       │   ├── ApplicationDbContext.cs
│       │   └── Migrations/
│       ├── DTOs/               # Sonraki aşamalarda kullanılacak
│       ├── Models/
│       │   ├── Entities/       # Veri modeli entity'leri
│       │   ├── Enums/
│       │   └── ViewModels/     # Hesap ve yönetim formları
│       ├── Security/           # Identity seed ve hesap güvenliği
│       ├── Services/           # Sonraki aşamalarda kullanılacak
│       ├── Views/
│       └── wwwroot/
├── tests/
│   └── Vet360.Tests/           # Model ve PostgreSQL/Identity entegrasyon testleri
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

Development demo yöneticisi ayrıca yalnızca uygulamanın User Secrets deposunda yapılandırılır:

```bash
dotnet user-secrets set "DemoAdmin:Enabled" "true" --project src/Vet360.Web
dotnet user-secrets set "DemoAdmin:Password" "<yerel-demo-parolaniz>" --project src/Vet360.Web
```

Demo yönetici e-posta adresi `admin@vet360.local` değeridir. Demo parolası kaynak kodda veya belgelerde tutulmaz. Kısa demo parola istisnası yalnızca Development ortamında, bu hesap ve açık yapılandırma için geçerlidir; üretimde demo kurulumu etkinleştirilirse uygulama başlatılmaz. Normal üyelik parolaları güçlü parola politikasına tabidir.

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

Test projesi `TestConnection` User Secret'ını kullanır ve yalnızca `vet360_test_db` veritabanına bağlanmayı kabul eder. Identity HTTP test sunucusu da uygulama bağlantısını bu test veritabanına yönlendirir; gerçek uygulama veritabanına test kaydı yazmaz. Testleri çalıştırmadan önce test veritabanına migration uygulanmış ve Development demo yöneticisi ayarları User Secrets içinde yapılandırılmış olmalıdır.

Test paketi 161 otomatik test içerir: Aşama 7 veteriner yönetimi, erişim güvenliği, uzmanlık/hizmet ilişkileri, haftalık müsaitlik ve eşzamanlılık için 24 gerçek PostgreSQL/HTTP entegrasyon testi; ayrıca önceki 137 model, PostgreSQL, Identity ve Aşama 6 testleri. Test veritabanı `vet360_test_db` dışına test kaydı yazılmaz.
