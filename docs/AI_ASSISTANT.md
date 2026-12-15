# Vet360 AI Asistan

Vet360 AI Asistan, üye panelindeki Türkçe sohbet ekranından Gemini API'ye bağlanır. Varsayılan model `gemini-3.5-flash-lite` olup `Gemini:Model` ile değiştirilebilir. Model seçimi, Google'ın function calling belgeleri ve ücretsiz katman bilgisindeki güncel Flash modeli temel alınarak yapılmıştır:

- https://ai.google.dev/gemini-api/docs/get-started
- https://ai.google.dev/gemini-api/docs/pricing

## Yapılandırma

Gerçek anahtarı yalnız backend User Secrets veya ortam değişkeninde saklayın:

```bash
dotnet user-secrets set "Gemini:ApiKey" "<anahtar>" --project src/Vet360.Web
dotnet user-secrets set "Gemini:Model" "gemini-3.5-flash-lite" --project src/Vet360.Web
```

Ortam değişkeni karşılığı `Gemini__ApiKey` ve `Gemini__Model` değerleridir. Anahtar yoksa uygulamanın diğer bölümleri çalışır; asistan sayfası yapılandırma uyarısı gösterir. Anahtar HTML, JavaScript, log veya Gemini istek gövdesine eklenmez; yalnız `x-goog-api-key` HTTP header'ında kullanılır.

## Mimari ve güvenlik

- Yalnız `Member` rolü erişebilir; mesaj, onay ve sıfırlama işlemleri CSRF korumalıdır.
- Gemini, kullanıcı kimliği/rolü, MCP bearer tokenı, parola veya doğrudan SQL erişimi almaz.
- Function calling çıktıları sunucudaki izinli araç listesiyle sınırlandırılır. `uygun_saatler`, `asi_takvimi` ve onay sonrası `randevu_olustur`, gerçek MCP Streamable HTTP istemcisi üzerinden çağrılır.
- Hayvan/hizmet/veteriner/klinik kataloğu sahiplik kapsamlı ve salt okunur yerel sorguyla sağlanır.
- Randevu çağrısı önce beş dakika geçerli, kullanıcıya bağlı ve tek kullanımlık onay kartına çevrilir. Açık backend onayı olmadan MCP yazma aracı çağrılmaz; MCP/ortak servis uygunluğu yeniden kontrol eder ve advisory lock mükerrer kaydı önler.
- Sohbet geçmişi veritabanına yazılmaz; kullanıcı+sohbet anahtarıyla bellekte tutulur ve son 12 içerikle sınırlıdır.
- Mesaj 1000 karakter, araç döngüsü 3 tur ve kullanıcı hızı dakikada 10 istekle sınırlıdır. Gemini timeout, 429 ve geçersiz yanıtları güvenli Türkçe hatalara çevrilir.
- Arayüz metni `textContent` ile üretir; model HTML'i çalıştırılmaz.

Asistan yalnız klinik işlemleri içindir; teşhis koymaz, ilaç veya tedavi önermez. Saat, ücret ve aşı tarihi uydurmaması sistem talimatı ve sunucu tarafı araç kontrolleriyle zorlanır.

## Test

`AiAssistantTests` gerçek Gemini anahtarı kullanmadan sahte HTTP yanıtlarıyla sohbet, function calling, MCP yönlendirme, sahiplik, onay zorunluluğu/tek kullanımlılık, kullanıcı izolasyonu, eksik anahtar, geçersiz yanıt, timeout, 429 ve anonim erişimi doğrular. `McpIntegrationTests` gerçek MCP JSON-RPC protokolünü ayrıca test eder. Bu aşamada gerçek Gemini çağrısı yapılmamıştır.
