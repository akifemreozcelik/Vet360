# Vet360 REST API

## Genel kurallar

- Taban yol: `/api`
- Kimlik doğrulama: ASP.NET Core Identity oturum çerezi. Anonim istekler HTML yönlendirmesi yerine `401`, yetkisiz roller `403` alır.
- Yazma güvenliği: `POST /api/appointments` isteği geçerli antiforgery belirtecini `RequestVerificationToken` başlığında göndermelidir.
- Tarih/saat: Randevu yanıtları UTC `DateTimeOffset`; oluşturma isteği offset içeren ISO 8601 değeridir. İş kuralları İstanbul saatine göre uygulanır.
- Sayfalama: `page` varsayılan `1`, `pageSize` varsayılan `20`, en fazla `100`.
- Hatalar: Doğrulama hataları `400`, görünür olmayan kaynaklar `404`, saat çakışmaları `409` döndürür. Entity ve Identity alanları doğrudan serileştirilmez; yalnız DTO'lar döner.

## Uçlar

### `GET /api/services`

Aktif hizmetleri listeler. Tüm oturum açmış roller kullanabilir.

| Parametre | Tür | Açıklama |
|---|---|---|
| `search` | string | Ada göre büyük/küçük harf duyarsız arama |
| `minPrice`, `maxPrice` | decimal | Ücret aralığı |
| `durationMinutes` | int | Tam süre eşleşmesi |
| `page`, `pageSize` | int | Sayfalama |

Yanıt: `200` ve `ServiceDto[]`.

### `GET /api/veterinarians`

Aktif veterinerleri listeler. `search`, `specializationId`, `serviceId`, `page` ve `pageSize` filtrelerini kabul eder. Yanıt: `200` ve uzmanlık/hizmet adlarını içeren `VeterinarianDto[]`.

### `GET /api/appointments/availability`

`veterinarianId`, `serviceId` ve `date` (`yyyy-MM-dd`) zorunludur. Klinik/veteriner çalışma saatleri, hizmet süresi ve mevcut randevular ortak servis katmanında değerlendirilir. Yanıt: `200` ve `AvailableSlotDto[]`.

### `GET /api/appointments`

Rol kapsamındaki randevuları listeler: üye yalnız kendi hayvanlarının, veteriner yalnız kendi randevularının, yönetici tüm randevuların kayıtlarını görür. `startDate`, `endDate`, `status`, `veterinarianId`, `serviceId`, `page` ve `pageSize` filtrelerini kabul eder. Yanıt: `200` ve `AppointmentDto[]`.

### `GET /api/appointments/{id}`

Rol/sahiplik kapsamında tek randevuyu döndürür. Görünür olmayan veya bulunmayan kayıt için bilgi sızdırmamak amacıyla `404` verir.

### `POST /api/appointments`

Yalnız `Member` rolü kullanabilir. İstemciden fiyat, süre veya durum kabul edilmez; bu değerler sunucuda hizmetten alınır.

```json
{
  "petId": 1,
  "serviceId": 2,
  "veterinarianId": 3,
  "startDateTime": "2026-12-15T10:00:00+03:00"
}
```

Başarılı yanıt `201 Created`, `Location` başlığı ve `AppointmentDetailDto` gövdesidir. Hayvan sahipliği ihlalinde `404`, uygun olmayan/çakışan saatte `409` döner.

## DTO alanları

- `ServiceDto`: `id`, `name`, `durationMinutes`, `price`
- `VeterinarianDto`: `id`, `fullName`, `professionalTitle`, `specializations`, `services`
- `AvailableSlotDto`: `startTime`, `label`
- `AppointmentDto`: `id`, ad alanları, UTC başlangıç/bitiş, süre, fiyat, durum
- `AppointmentDetailDto`: `AppointmentDto` alanlarına ek olarak rol kapsamında muayene notu

## Doğrulama

API entegrasyon paketi anonim erişim, rol/sahiplik kapsamı, pasif veteriner, filtreleme, sayfalama, DTO veri sızıntısı, antiforgery, sunucu taraflı fiyat/süre/durum ve çakışma senaryolarını kapsayan 11 test içerir. Aşama 10 toplamı 197 testtir (186 mevcut + 11 API).
