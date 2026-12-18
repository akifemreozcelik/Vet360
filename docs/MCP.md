# Vet360 MCP

Vet360, resmi `ModelContextProtocol.AspNetCore` paketi üzerinden `/mcp` adresinde stateless Streamable HTTP sunucusu sağlar. MVC, REST API, MCP ve Türkçe Gemini asistanının randevu araçları aynı `IAppointmentService` katmanını kullanır.

## Güvenlik

- MCP tokenı yalnız oturum açmış `Member` rolüne `POST /mcp-token` ile ve antiforgery doğrulamasından sonra verilir.
- Data Protection ile korunan bearer token 15 dakika geçerlidir; kullanıcı security stamp'i değiştiğinde hemen geçersizleşir.
- `/mcp` yalnız `McpBearer` şemasını kabul eder. Üretimde HTTPS zorunludur ve farklı origin reddedilir.
- Araçlar rolü tekrar denetler. Hayvan ve aşı sorguları kullanıcı kimliğiyle sahiplik kapsamına alınır; randevu oluşturma ortak servis katmanındaki sahiplik, uygunluk, transaction ve advisory lock kontrollerinden geçer.
- Tokenı URL'ye, kaynak koda, loga veya kalıcı Inspector yapılandırmasına yazmayın.

## Araçlar

| Araç | İşlem |
|---|---|
| `uygun_saatler` | Üyenin sahip olduğu isteğe bağlı `petId`, aktif hizmet, veteriner ve İstanbul tarihi için uygun saatleri döndürür. |
| `asi_takvimi` | Yalnız üyenin kendi hayvanlarının aşı durumunu döndürür. |
| `randevu_olustur` | Kullanıcı onayı gerektiren, idempotent olmayan yazma aracıdır; `Pending` randevu oluşturur. |

Tarih `yyyy-MM-dd`, randevu başlangıcı ISO 8601 offset'li değer olarak gönderilmelidir. Saatler `Europe/Istanbul`, veritabanı zamanları UTC'dir.

## Gerçek araç çağrısı kanıtı

[`28-mcp-asi-takvimi.png`](screenshots/28-mcp-asi-takvimi.png), `/mcp` adresine terminalden gönderilen gerçek JSON-RPC `tools/call` isteğinde `asi_takvimi` aracının `success: true` yanıtıyla çalıştığını gösterir. Görüntü MCP Inspector testi değildir ve gerçek bearer token içermez; komutta yalnız `$MCP_TOKEN` ortam değişkeni kullanılmıştır.

## MCP Inspector

1. Uygulamayı başlatın: `dotnet run --project src/Vet360.Web --launch-profile http`.
2. Tarayıcıda `http://localhost:5072` üzerinden üye olarak oturum açıp `/MemberAppointments/Create` sayfasını açın.
3. Tarayıcı geliştirici konsolunda geçici token alın:

```javascript
const html = await fetch('/MemberAppointments/Create').then(r => r.text());
const csrf = new DOMParser().parseFromString(html, 'text/html')
  .querySelector('input[name="__RequestVerificationToken"]').value;
const { accessToken } = await fetch('/mcp-token', {
  method: 'POST',
  headers: { RequestVerificationToken: csrf }
}).then(r => r.json());
copy(accessToken);
```

4. Inspector'ı çalıştırın: `npx @modelcontextprotocol/inspector`.
5. Transport olarak `Streamable HTTP`, URL olarak `http://localhost:5072/mcp` seçin; header'a `Authorization: Bearer <geçici-token>` ekleyin.
6. Bağlanıp `tools/list` ile üç aracı doğrulayın. Yazma aracını çağırmadan önce kullanıcı onayı alın.

Token 15 dakika sonra veya parola/security stamp değişiminde yenilenmelidir. Üretim bağlantısında yalnız HTTPS kullanın.

## Protokol testleri

`McpIntegrationTests`, gerçek JSON-RPC istekleriyle `initialize`, `tools/list` ve `tools/call` akışlarını; bearer reddini, security-stamp iptalini, rol/sahiplik sınırlarını, origin kontrolünü ve üç aracın davranışını test eder.
