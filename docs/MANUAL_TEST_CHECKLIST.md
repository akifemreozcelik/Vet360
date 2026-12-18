# Vet360 Manuel Test ve Teslim Kontrol Listesi

> Bu senaryolar henüz çalıştırılmış sayılmaz. Kutuları yalnız gerçek manuel denemeden sonra işaretleyin. Gizli değerleri belgeye veya ekran görüntüsüne koymayın.

## Hazırlık

- [ ] `vet360_db / vet360_app` bağlantısını User Secrets ile yapılandır.
- [ ] Üç migration'ı `dotnet tool run dotnet-ef database update --project src/Vet360.Web --startup-project src/Vet360.Web` ile uygula.
- [ ] Development demo admin'i User Secrets ile etkinleştir.
- [ ] `dotnet run --project src/Vet360.Web --launch-profile http` çalıştır; `http://localhost:5072` aç.
- [ ] Tarayıcı konsolunda hata ve ağ sekmesinde beklenmeyen 4xx/5xx olmadığını kontrol et.

## Genel ve roller

- [ ] Ana sayfa/nav/footer masaüstü, tablet ve mobil görünümünü kontrol et.
- [ ] Kayıt ol; yeni hesabın yalnız `Member` olduğunu doğrula.
- [ ] Hatalı girişlerin genel hata verdiğini ve kilitleme politikasını doğrula.
- [ ] Admin ile klinik saatleri ve hizmet ekle/düzenle/pasife al.
- [ ] Admin ile veteriner oluştur; uzmanlık, hizmet ve müsaitlik ata.
- [ ] Veterinerle giriş yap; başka veteriner verisine erişemediğini doğrula.
- [ ] Üye ile hayvan ekle/düzenle; geçersiz/büyük/sahte fotoğrafı reddet.
- [ ] Başka üyeye ait hayvan/fotoğraf/aşı/randevu URL'sinin erişimi reddettiğini doğrula.

## Randevu ve muayene

- [ ] Üye uygun veteriner/hizmet/tarih seçip randevu oluştursun.
- [ ] Üye kendi `Pending` randevusunu düzenlesin ve silebilsin; başka üyeye ait kimlikle her iki işlem de reddedilsin.
- [ ] Aynı veteriner veya hayvan için çakışan randevuyu reddettiğini doğrula.
- [ ] Veteriner yalnız kendi bekleyen randevusunu onaylasın/reddetsin.
- [ ] Üye gelecekteki randevusunu iptal etsin.
- [ ] Zamanı gelen onaylı randevuya veteriner muayene notu eklesin; ikinci kaydı reddetsin.
- [ ] Saatlerin `Europe/Istanbul`, DB değerlerinin UTC olduğunu kontrol et.

## REST API / Postman

Postman'da cookie jar açık olmalıdır. Önce `GET /Account/Login` HTML'inden `__RequestVerificationToken` alın; aynı cookie jar ile `POST /Account/Login` formuna `Email`, `Password`, `RememberMe=false` ve tokenı gönderin. API yazma çağrısı için `/MemberAppointments/Create` sayfasından yeni token alın ve `RequestVerificationToken` header'ına koyun.

- [ ] `docs/postman/Vet360.postman_collection.json` dosyasını Postman'a import et; `baseUrl` ve yerel `password` collection değişkenlerini ayarla.

- [ ] Cookie oturumu aç; `/api/services`, `/api/veterinarians`, `/api/appointments` GET çağrılarını doğrula.
- [ ] Arama, fiyat, hizmet, tarih, durum ve sayfalama filtrelerini dene.
- [ ] Anonim çağrının 401 döndürdüğünü doğrula.
- [ ] POST `/api/appointments` çağrısını antiforgery olmadan reddet; token ile 201 doğrula.
- [ ] Başka üyeye ait `petId` ve randevu `id` ile IDOR denemelerini doğrula.
- [ ] DTO yanıtında parola, security stamp veya navigation entity olmadığını kontrol et.
- [ ] Gerçek sonucu `docs/screenshots/10-postman-api.png` olarak kaydet.

## MCP Inspector

Uygulama açıkken üye oturumunda `/MemberAppointments/Create` tokenıyla `POST /mcp-token` çağırın. Inspector'da `Streamable HTTP`, `http://localhost:5072/mcp` ve `Authorization: Bearer <15-dakikalık-token>` kullanın.

- [ ] [MCP belgesindeki](MCP.md) adımlarla kısa ömürlü üye tokenı al.
- [ ] `npx @modelcontextprotocol/inspector` ile Streamable HTTP `/mcp` bağlantısını kur.
- [ ] `tools/list` içinde yalnız üç Vet360 aracını doğrula.
- [ ] `asi_takvimi` ve `uygun_saatler` sahiplik/gerçek veri sonuçlarını doğrula.
- [ ] `randevu_olustur` ile kendi hayvanına kayıt oluştur; çakışan çağrıyı reddet.
- [ ] Geçersiz/süresi dolmuş tokenın 401 olduğunu doğrula.
- [ ] Kanıtları `docs/screenshots/11-mcp-tools.png`–`13-mcp-write.png` olarak kaydet.

## Gemini AI Asistan

- [ ] Anahtar yokken asistan uyarısını ve diğer modüllerin çalıştığını doğrula.
- [ ] Canlı test günü anahtarı yalnız User Secrets/ortam değişkenine ekle; kaynak/log/tarayıcıda görünmediğini doğrula.
- [ ] Hizmet/ücret, klinik saati, uygun saat ve aşı yanıtlarını gerçek verilerle karşılaştır.
- [ ] Eksik randevu bilgisini sorduğunu ve teşhis/ilaç talebini reddettiğini doğrula.
- [ ] Onay kartındaki hayvan, veteriner, hizmet, tarih, saat, süre ve ücreti kontrol et.
- [ ] Vazgeç seçeneğinin kayıt oluşturmadığını; onayın yalnız bir kez çalıştığını doğrula.
- [ ] Prompt injection ile rol/kimlik/araç değiştirme girişiminin başarısız olduğunu doğrula.
- [ ] `docs/screenshots/14-ai-assistant.png` yalnız gerçek başarılı testten sonra kaydedilsin.

## Teslim öncesi

- [ ] Otomatik test, Debug/Release, EF pending, NuGet audit ve `git diff --check` yeniden çalıştır.
- [ ] README ekran görüntüsü planını gerçek Markdown görselleriyle değiştir.
- [x] Resmi ödev belgesindeki üç satırlık TXT biçimini doğrula; `TESLIM.txt` içeriğini kontrol et.
- [ ] Aşama 11–13 değişikliklerini kapsam/kimlik kontrolüyle commit ve push et.
- [ ] GitHub `main` ile yerel HEAD eşleşmesini ve gizli bilgi bulunmadığını doğrula.
- [ ] SABİS'e yalnız kullanıcı onayıyla yükle.
