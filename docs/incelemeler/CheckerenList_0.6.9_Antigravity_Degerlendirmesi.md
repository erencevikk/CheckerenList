# CheckerenList 0.6.9: simci pilot ve yazılımcı gözüyle değerlendirme

Tarih: 02.12.2026 · Değerlendiren: Antigravity (Claude)

> [!NOTE]
> **Kapsam ve sınırlar.** Kaynak kodu (≈15.960 satır, test hariç), profilleri, README ve `docs/UYUMLULUK.md` belgelerini okudum, birkaç hedefli aramayla kontrol ettim. Uygulamayı **çalıştırmadım**, derleyip test koşmadım (bu makinede yalnız .NET SDK 8.0.301 var, `global.json` 10.0.115 istiyor). Simülatörde uçmadım. Aşağıdaki "doğrulandı" ifadeleri projenin kendi kayıtlarına dayanır, benim sınamam değildir.

## Özet

| Başlık | Not |
|---|---|
| Fikir ve ürün odağı | Güçlü |
| Güvenlik tasarımı (sim'e yazmama) | Çok iyi |
| Checklist doğruluğu / yanlış onay koruması | İyi tasarım, kanıt kısmen |
| Canlı uçuş kanıtı | **Orta**: PMDG 737 ve iFly 12/12, Fenix kısmi. 0.6.x ile tekrarlanmadı |
| Kod organizasyonu | Orta (büyük dosyalar) |
| Test | Kapsamlı ama tek dosyada |
| Dağıtım ve hukuki durum | Açık riskler var |

Kısa hüküm: Mühendislik disiplini beklenenden iyi. En büyük açık, **eski sürümlerde alınan canlı kanıtın 0.6.9 ile ve gerçek pilot temposuyla tekrarlanmamış olması**.

---

## 1. Simci pilot gözüyle

### Güçlü yanlar
- **Doğru problem.** Cold & dark akışta checklisti doğru anda başlatan, okuyup doğrulayan yardımcı pilot gerçek bir ihtiyaç. Bas-konuş, "yalnız tam ad" komutu ve tuşa basınca yardımcı pilotun susması gerçek kullanımı düşünmüş.
- **Dürüst otomasyon.** `untested` eşleme maddeyi kendiliğinden kapatmıyor. Okunamayan maddede pilota soruyor. Güvenilir telemetri "uymuyor" derken onay verilirse bir kez uyarıyor, sonra kabul edip "telemetri uyuşmadı" diye kaydediyor. Pilotu hataya karşı korurken kontrolü ona bırakıyor, bu iyi bir denge.
- **Gerçek uçuş akışı senaryoları.** Pas geçme, touch-and-go, yeniden açılışta bacak sürdürme, tek motor taksi (varsayılan kapalı), ATC konuşurken sessiz bekleme, ikinci bacak otomasyonu. Bunlar yalnız gerçek uçuş yapan birinin düşüneceği şeyler.
- **Ses.** Gerçek kayıtlar, interkom efekti, cevabın kendisini söyleme ("checked" yerine "Set / Auto / Down") gerçekçilik katıyor.
- **Uçak kapsamı geniş:** Fenix, FBW, iniBuilds, FSLabs, ToLiss, PMDG 737/777, iFly.

### Riskler ve eksikler
1. **Canlı kanıt var ama kapsamı dar ve sonradan değişen koda bağlı.** Belgelere göre (`UYUMLULUK.md`, `docs/simtest/*`):
   - **PMDG 737-800 (29.11):** 12 listenin 12'si canlıda geldi, 5–12 arası tek kesintisiz uçuşta (LTFM). Veri yayını, window heat, APU, kemer, iniş takımı canlı geçti.
   - **iFly 737 MAX 8:** 12/12 liste, GSX geri itme, pas geçme, park geçişi canlı kaydedildi (0 telemetri uyuşmazlığı).
   - **Fenix A320 (29.11, 0.4.2):** Cockpit preparation (180 sn), Before start, After start sırası canlı geçti. İkinci denemede park yerinden pist başına taksi başarılı. Taxi, Line up, Approach, Landing, After landing, Parking ve Securing bu kayıtlarda "denenmedi". Fenix iniş takımı okuması **hatalıydı** (kayıtta yakalanmış).
   - **Kalan boşluklar:** Bu testler eski sürümlerde (0.4.x) yapıldı. 0.6.x'te Fenix ve 737 için yeni tam uçuş yok. Testler `SimPilot` ile yapay uçuşla ve **"Yalnız oku"** modunda yürütüldü, yani madde cevapları ve ses uçuşta sınanmadı. Fiziksel mikrofon ve joystick açık. Fenix tam uçuş listesi, iniBuilds A320neo V2 ve FlyByWire için canlı senaryo yok.
   Sonuç: "kanıt yok" değil, **"kanıt var, güncel sürümle ve gerçek pilot temposuyla tekrarlanmalı"**. Test araçları (`SimKumanda`, `SimPilot`) simülatöre yazıyor ama uygulama paketine girmiyor.
2. **Profillerde `verifiedOn` boş.** Dosyalardaki `verifiedOn` listeleri boş. Doğrulama kullanıcının yerel ayarında tutuluyor. Bu mantıklı, ama deponun "kim neyi doğruladı" bilgisi taşımaması paylaşılan güveni engelliyor. Doğrulanan eşlemeleri profile geri aktaran bir akış faydalı olur.
3. **Yalnız İngilizce ses.** Türk pilot için doğal ama yabancı kullanıcı için sorun yok. Türkçe arayüz var, komutlar yok. Beklenti açık yazılmış.
4. **Tanıma oranı.** Belgeye göre bağlamsal gramerle 137/143 madde cevabı doğru. Yani yaklaşık %4 kaçırma. Gerçek uçuşta kabin gürültüsü ve gerçek mikrofonla ölçülmemiş ("gerçek mikrofon doğrulaması açık").
5. **Bellek.** Örnek uçuşta ortalama ≈505 MiB çalışma kümesi ölçülmüş (MSFS ve ses matrisi açıkken). MSFS 2024 yanında 16 GB RAM'li biri için küçük değil. Vosk büyük modeli (lgraph) bunun büyük kısmı olabilir. Küçük modele geçiş seçeneği zaten var, ayarda önerilebilir.
6. **Monitör/VR.** Bildirim özel tam ekran ve VR'da görünmüyor (README'de yazılı). VR pilotlar için bu bir boşluk. Sesli yönlendirme bunu kısmen kapatıyor.

---

## 2. Yazılımcı gözüyle

### Güçlü yanlar
- **Katmanlı mimari.** `Core` (UI ve sim bağımsız) / `Sim` / `App` ayrımı net. Yeni uçak = yeni JSON kuralı iyi bir genişleme noktası.
- **Güvenlik varsayımı kodda da doğrulandı.** Kaynakta `TransmitClientEvent`, `SetDataOnSimObject`, `MapClientEventToSimEvent` ve `SendInput` araması **sonuç vermedi**: simülatöre yazan çağrı yok. "Sim'e yazmaz" kuralı gerçekten sağlanıyor.
- **Mobil sunucu makul tasarlanmış.** `KneeboardServer` varsayılan olarak `IPAddress.Loopback`'e bağlanıyor, yönetici izni gerektirmeyen `TcpListener` kullanıyor, her oturumda 16 baytlık rastgele token (`RandomNumberGenerator`) üretiyor, istemci başına zaman aşımı var. Yerel ağa açıldığında token QR ile gidiyor. Düz HTTP olduğu için aynı Wi-Fi'deki biri trafiği dinleyebilir. Ev ağı için kabul edilebilir, README'ye bir cümle not düşülmeli.
- **Yanlış onaya karşı katı kurallar:** veri tazeliği (≤3 sn), kararlılık (≥2 sn), LVar-0 tuzağı, sim hızı 1x kontrolü, duraklatma sıfırlama. Bunlar ince ve doğru tespitler.
- **Test kültürü.** `tests/Program.cs` 4.496 satır, ~1.100 kontrol çağrısı, belgelere göre 203 test geçiyor. Regresyon için paket denetimi (arşiv testi, 749 dosya SHA-256, açılış) de yapılmış.
- **Yedekleme alışkanlığı.** PMDG INI ve kayıt defteri değişikliklerinden önce yedek alınıyor.

### Riskler ve borçlar
1. **Büyük dosyalar.** `MainWindow.*.cs` dosyaları (Views 1.235, Logbook 963, Extensions 796, Timing 591, xaml.cs 665 satır) tek `MainWindow` sınıfını `partial` ile bölüyor. Bu dosya sayısını artırır ama bağımlılığı azaltmaz. Orta vadede ViewModel / hizmet sınıflarına ayrılmalı.
2. **Tek dosyada testler.** 4.496 satırlık `Program.cs` konsol uygulaması. Çalışıyor ama xUnit/NUnit gibi bir çatı olmadığı için tek tek test seçme, raporlama ve CI zor. Önerim: xUnit'e geçip `dotnet test` ve GitHub Actions kurmak.
3. **Sessiz `catch {}`.** Kaynakta 11 boş `catch` bloğu var. Çoğu kapanış/temizlik olabilir ama tek tek gözden geçirilmeli, en azından günlüğe yazılmalı. (Hepsini tek tek incelemedim.)
4. **CI yok, git yeni.** Depo bugün kuruldu. Önceki geçmiş klasör kopyalarında (`docs/yedek/`) ve bunlar `.gitignore` altında. Artık commit geçmişi başlıyor, bu iyi.
5. **SDK sabitleme.** `global.json` tam 10.0.115 istiyor. `rollForward` yoksa başka bir 10.0.x ile derleme hata verir. Bu makinede 10 hiç kurulu değil. `rollForward: latestFeature` eklenmesini öneririm.
6. **Belge şişmesi.** `CODEX_ILERLEME.md` ~55 KB, `UYUMLULUK.md` ~34 KB, ayrıca birçok devir raporu var. 0.6.8 ve 0.6.9 `CODEX_ILERLEME.md`'de yok (sadece UYUMLULUK'ta). Kurallar bunu zorunlu kılıyor, eksik kalmış.

---

## 3. Dağıtım ve hukuk (ikisi için de önemli)

- **Üçüncü taraf içerik.** Checklistler THY B737 NG ve "A32F Turkish" belgelerine dayanıyor. Belgeler kendi içinde "dağıtım için izin gerekir" diyor. Depo private olduğu sürece sorun yok. Herkese açmadan **önce** `profiles/checklists/*.json` ve `docs/*.docx` kararlaştırılmalı.
- **İmzasız EXE.** Windows SmartScreen uyarısı verecek. Gerçek dağıtımda kod imzalama düşünülmeli.
- **Paket 200+ MB.** Vosk modeli ve self-contained .NET yüzünden büyük. GitHub Releases limiti (dosya başına 2 GB) yeterli.
- **Lisans yok.** Kod için lisans belirlenmemiş. Public yapılırsa varsayılan "tüm hakları saklıdır" olur. Bilinçli bir seçim yapılmalı.
- **Sesler.** Eren'in kayıtları kendisine ait. Ancak README "metin ve ses paylaşım hakları açık" diyor, bu doğru bir uyarı.

---

## 4. Öncelikli öneriler

| # | İş | Etki | Çaba |
|---|---|---|---|
| 1 | Fenix A320 tam uçuş (Taxi→Securing) ve PMDG 737 / iFly için **0.6.9 ile tekrar** canlı test, "Yalnız oku" yerine Otomatik modda, sonuçları `UYUMLULUK.md`'ye yaz | Yüksek | Orta |
| 2 | `global.json`'a `rollForward` ekle, SDK 10'u bu makineye kur | Yüksek | Düşük |
| 3 | `CODEX_ILERLEME.md`'ye 0.6.8 ve 0.6.9 girişlerini ekle | Orta | Düşük |
| 4 | Testleri xUnit'e taşı ve GitHub Actions ile otomatik çalıştır | Yüksek | Orta |
| 5 | 11 boş `catch` bloğunu gözden geçir, günlüğe yaz | Orta | Düşük |
| 6 | `MainWindow` mantığını ViewModel ve servislere ayır | Orta | Yüksek |
| 7 | Doğrulanan eşlemeleri profillerdeki `verifiedOn` alanına aktarma akışı | Orta | Orta |
| 8 | Public yapmadan önce telif ve lisans kararı | Yüksek | Düşük |
| 9 | README'de kneeboard sunucusunun düz HTTP olduğunu belirt | Düşük | Düşük |

## Sınanmayanlar (bu değerlendirmede)
- Derleme, test koşusu ve uygulamanın açılması.
- Canlı simülatör, ses tanıma ve mikrofon.
- 11 `catch` bloğunun tek tek içeriği, güvenlik denetimi (sızma testi) ve bellek ölçümü.
- Profillerdeki SimVar/LVar adlarının gerçek eklentilerle uyumu.
