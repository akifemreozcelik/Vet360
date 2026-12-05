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
- GitHub deposu ve başlangıç dokümantasyonu hazırlanıyor.
- Uygulama geliştirme süreci devam etmektedir.

Geliştirme süreci boyunca kaynak kodlar, veritabanı modeli, API dokümantasyonu, MCP araçları ve uygulama ekran görüntüleri bu depo üzerinden paylaşılacaktır.
