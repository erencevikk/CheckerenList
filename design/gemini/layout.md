# CheckerenList Arayüz Spesifikasyonu

Kokpitte tek bakışta algılanabilen, yüksek kontrastlı Windows arayüzü.

## 1. Ana Pencere
- **Üst Bar (Durum & Telemetri):** 
  - Sol: Bağlı simülatör rozeti (MSFS, X-Plane; yeşil/amber bağlantı noktası) ve tespit edilen hava aracı (ör. `A320neo`, `C172`).
  - Orta: Aktif kontrol listesi seçici sekmesi (ör. `Before Taxi`, `Approach`).
  - Sağ: Mikrofon durumu rozeti (Dinliyor: yanıp sönen camgöbeği halka; Sessiz/PTT: turuncu ikon) ve `pin-on-top` butonu.
- **Odak Alanı (Hero Callout Box):**
  - **Mevcut Madde (Challenge):** 28px kalın fontla okunan ana sistem (ör. `FLAPS`).
  - **Beklenen Yanıt (Response):** 32px vurgulu yeşil/camgöbeği metin (ör. `T.O. CONFIG / SET 1+F`).
  - **Doğrulama İndikatörü:** Maddenin telemetri ile mi otomatik, yoksa sesli pilot onayıyla mı geçileceğini gösteren dinamik simge.
- **Liste Akışı (Checklist Table):**
  - Tamamlanan maddeler soluklaşır ve solunda yeşil onay işareti belirir.
  - Aktif satır `activeRowBg` rengi ve solundaki neon dikey şeritle vurgulanır.
- **Alt Bar (Hızlı Kontroller):**
  - `Repeat`, `Undo`, `Skip`, `Play/Pause`, `Next` düğmeleri; dokunmatik veya eldivenli kullanıma uygun geniş (44x44px) tıklama alanları.

## 2. Always-On-Top Mini Panel
Uçuş esnasında tek ekranda kokpit görüşünü engellemeyen 320x96px boyutunda kompakt HUD şeridi:
- Sol: Canlı mikrofon durum göstergesi ve ses dalgası.
- Orta: Tek satırda büyük puntolu aktif madde ve beklenen yanıt (`BEACON ... ON`).
- Sağ: Telemetri eşleşme durumu (otomatik yeşil tik) ve sonraki maddeye manuel geçiş/atlama butonları.
