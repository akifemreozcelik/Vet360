# Vet360 – Veteriner Kliniği Randevu ve Hasta Takip Sistemi

**Öğrenci Numarası:** B241210372<br>
**Adı Soyadı:** Akif Emre Özçelik<br>
**Ders Grubu:** 1A<br>
**GitHub:** https://github.com/akifemreozcelik/Vet360

## Proje Hakkında

Vet360, Sakarya Üniversitesi Bilgisayar Mühendisliği Bölümü 2026-2027 Güz Dönemi Web Programlama dersi kapsamında geliştirilen bir veteriner kliniği randevu ve hasta takip sistemidir.

Projenin amacı, veteriner kliniklerinin hizmetlerini, veteriner hekimlerin çalışma saatlerini, evcil hayvanların sağlık geçmişlerini ve randevu süreçlerini merkezi bir web uygulaması üzerinden yönetmektir.

## Planlanan ve Aşamalı Özellikler

- Klinik ve hizmet yönetimi (uygulandı)
- Veteriner hekim ve uzmanlık alanı yönetimi (uygulandı)
- Veteriner müsaitlik saatlerinin yönetimi (uygulandı)
- Kullanıcı kayıt ve giriş işlemleri (uygulandı)
- Üye paneli, evcil hayvan CRUD ve güvenli fotoğraf yükleme (uygulandı)
- Yönetici evcil hayvan ve aşı kaydı yönetimi (uygulandı)
- Üyeye özel aşı geçmişi, yaklaşan ve gecikmiş doz takibi (uygulandı)
- Muayene geçmişi ve randevu oluşturma (sonraki aşamalar)
- Randevu oluşturma ve onaylama
- Hizmet süresine bağlı randevu çakışma kontrolü
- Rol bazlı yetkilendirme
- Admin yönetim paneli
- İstemci ve sunucu taraflı veri doğrulama
- LINQ tabanlı REST API (uygulandı)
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

Uygulama `/mcp` adresinde kimliği doğrulanmış, stateless Streamable HTTP MCP sunucusu sağlar. Mevcut MCP araçları:

- `uygun_saatler`
- `asi_takvimi`
- `randevu_olustur`

MVC, REST API ve MCP araçları ortak servis katmanını kullanır. Kısa ömürlü üye tokenı, rol/sahiplik sınırları ve MCP Inspector bağlantısı için [MCP belgesine](docs/MCP.md) bakın.

## AI Asistan

Üye panelindeki AI Asistan, yapılandırılabilir Gemini Flash modeli ve mevcut MCP araçlarıyla Türkçe klinik işlem desteği sağlar. Randevu yazma işlemi süreli, kullanıcıya bağlı ve tek kullanımlık açık onay gerektirir. API anahtarı yalnız backend User Secrets/ortam değişkeninde tutulur; anahtar yokken diğer uygulama işlevleri normal çalışır. Kurulum, mimari ve güvenlik ayrıntıları için [AI Asistan belgesine](docs/AI_ASSISTANT.md) bakın.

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
- Aşama 8 kapsamında üye paneli; sahiplik kapsamlı evcil hayvan listeleme, ekleme, düzenleme ve silme; özel fotoğraf saklama; yönetici hayvan/aşı yönetimi ve üyeye özel aşı durumu ekranları tamamlandı.
- Aşama 9 kapsamında ortak randevu servis katmanı; üye randevu talebi ve uygun saat seçimi; veteriner onay/ret ve atomik muayene kaydı; yönetici filtreleme ve durum yönetimi eklendi. Çakışmalar veteriner ve evcil hayvan için PostgreSQL transaction/advisory lock ile engellenir; saatler UTC saklanıp İstanbul saatinde gösterilir.
- Aşama 10 kapsamında kimliği doğrulanmış hizmet, veteriner, uygun saat ve rol/sahiplik kapsamlı randevu REST API uçları tamamlandı. Randevu yazma ucu antiforgery ile korunur; fiyat, süre ve durum sunucuda belirlenir. Ayrıntılı sözleşme için [docs/API.md](docs/API.md) belgesine bakın.
- Fotoğraflar içerik doğrulamasından geçirilir, 5 MB ve 16 megapiksel sınırlarına tabidir, rastgele dosya adıyla web root dışında saklanır ve yalnız yetkili yönetici veya hayvan sahibi tarafından görüntülenir.
- `20261208144821_AddPetPhotoFileNameAndStrictNextDose` migration'ı `vet360_db` ve `vet360_test_db` veritabanlarında uygulanmıştır. Migration yalnız nullable `Pets.PhotoFileName` kolonunu ekler ve sonraki doz tarihinin uygulama tarihinden sonra olmasını zorunlu kılar.
- Aşama 10 sonrasında toplam 197 otomatik test bulunur; 186 mevcut test korunmuş, 11 REST API entegrasyon testi eklenmiştir. Gerçek PostgreSQL ve ASP.NET Core HTTP testleri üyelik, sahiplik, fotoğraf, yönetici işlemleri, sağlık geçmişi, randevu, API yetkilendirmesi ve test-veritabanı izolasyonunu kapsar.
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
│       ├── DTOs/               # REST API veri aktarım modelleri
│       ├── Models/
│       │   ├── Entities/       # Veri modeli entity'leri
│       │   ├── Enums/
│       │   └── ViewModels/     # Hesap ve yönetim formları
│       ├── Security/           # Identity seed ve hesap güvenliği
│       ├── Services/           # Fotoğraf depolama, yaş ve aşı takvimi yardımcıları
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

Entity Framework Core 10.0.16, Npgsql 10.0.4, SkiaSharp/native assets 4.159.0 ve `dotnet-ef` 10.0.16 sürümleri proje dosyaları ve `dotnet-tools.json` içinde sabitlenmiştir. SkiaSharp, yüklenen JPEG/PNG/WebP fotoğraflarının içeriğini doğrulamak için kullanılır.

## PostgreSQL ve User Secrets

Uygulama ve entegrasyon testleri ayrı PostgreSQL rolleri ve User Secrets bağlantıları kullanır:

- `vet360_app`, `vet360_db` uygulama veritabanına bağlanır.
- `vet360_test_runner`, yalnızca `vet360_test_db` test veritabanına bağlanır. Superuser, veritabanı oluşturma veya rol oluşturma yetkisi yoktur; `vet360_db` bağlantısı PostgreSQL seviyesinde reddedilir.

Test rolünü PostgreSQL yöneticisiyle yalnızca `vet360_test_db` için oluşturup gerekli şema, tablo ve sequence izinlerini bu veritabanıyla sınırlayın. `vet360_db` için test rolüne `CONNECT` veya tablo yazma izni vermeyin; `PUBLIC` erişimini de denetleyin. Gizli bağlantı bilgilerini kaynak dosyalara yazmayın; her projeye Secret Manager ile ekleyin:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=vet360_db;Username=vet360_app;Password=<yerel-parolaniz>" --project src/Vet360.Web
dotnet user-secrets set "ConnectionStrings:TestConnection" "Host=localhost;Port=5432;Database=vet360_test_db;Username=vet360_test_runner;Password=<test-parolaniz>" --project tests/Vet360.Tests
```

`<yerel-parolaniz>` ve `<test-parolaniz>` yer tutucularını ilgili rollerin ayrı yerel parolalarıyla değiştirin. Gerçek parola veya connection string'i Git'e eklemeyin ve paylaşmayın.

Development demo yöneticisi ayrıca yalnızca uygulamanın User Secrets deposunda yapılandırılır:

```bash
dotnet user-secrets set "DemoAdmin:Enabled" "true" --project src/Vet360.Web
dotnet user-secrets set "DemoAdmin:Password" "<yerel-demo-parolaniz>" --project src/Vet360.Web
```

Demo yönetici e-posta adresi `b241210372@sakarya.edu.tr` değeridir. Demo parolası kaynak kodda veya belgelerde tutulmaz. Kısa demo parola istisnası yalnızca Development ortamında, bu hesap ve açık yapılandırma için geçerlidir; üretimde demo kurulumu etkinleştirilirse uygulama başlatılmaz. Normal üyelik parolaları güçlü parola politikasına tabidir.

## Migration ve Yerel Çalıştırma

Proje kökünde EF Core aracını geri yükleyip migration'ı uygulayın:

```bash
dotnet tool restore
dotnet tool run dotnet-ef database update --project src/Vet360.Web --startup-project src/Vet360.Web
```

Test veritabanına migration uygularken `vet360_test_runner` bağlantısını yalnızca geçici ortam değişkeni olarak verin; uygulamanın `DefaultConnection` User Secret'ını değiştirmeyin veya parolayı komut satırı argümanı olarak geçmeyin:

```bash
printf "Test veritabanı bağlantısı (gizli): "
read -r -s VET360_TEST_DB_CONNECTION
printf "\n"
ConnectionStrings__DefaultConnection="$VET360_TEST_DB_CONNECTION" dotnet tool run dotnet-ef database update --project src/Vet360.Web --startup-project src/Vet360.Web
unset VET360_TEST_DB_CONNECTION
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

Test projesi `TestConnection` User Secret'ını ve `vet360_test_runner` rolünü kullanır; bağlantı dizesindeki veritabanı ve rol ile gerçek `current_database()` sonucu doğrulanmadan test işlemi başlatılmaz. PostgreSQL ayrıca test rolünün `vet360_db` veritabanına bağlanmasını engeller. Identity HTTP test sunucusu da yalnızca test bağlantısını kullanır. Testleri çalıştırmadan önce test veritabanına migration uygulanmış ve Development demo yöneticisi ayarları User Secrets içinde yapılandırılmış olmalıdır.

Test paketi 224 otomatik test içerir; 197 MVC/REST testine ek olarak 7 gerçek MCP protokol testi ve 20 anahtarsız Gemini/asistan güvenlik/regresyon testi bulunur. Testler yalnızca `vet360_test_db` üzerinde çalışır.
