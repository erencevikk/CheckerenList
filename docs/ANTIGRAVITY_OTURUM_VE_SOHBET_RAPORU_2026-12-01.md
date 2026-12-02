# CheckerenList — Antigravity Tam Sohbet, Kararlar ve Teknik Devir Raporu (30 Kasım – 1 Aralık 2026)

> **Amaç:** Bu belge, `CheckerenList` projesini devralacak veya inceleyecek diğer yapay zekâ ajanları (`Claude Code`, `Codex / GPT`, `Gemini` vb.) için `0.4.5` sonrasında yürütülen tüm sohbet akışını, Eren Çevik'in verdiği ürün kararlarını, reddedilen/ertelenen fikirleri, eklenen mimari modülleri, MSFS 2024 canlı uçuş kanıtlarını, beyin fırtınası havuzunu ve son sürüm (`0.6.5`) durumunu tek bir yerde eksiksiz kayıt altına alır.

---

## 1. Hızlı Özet (Son Durum — `v0.6.5`)

- **Son Dağıtım Paketi:** `release/CheckerenList-0.6.5.rar` (`200,12 MB`, SHA-256: `9DFC6C49E3BC73E4CCE2B37790A80B28D40ED55E6EDBED7C99BB6AE77570A961`, `WinRAR All OK`, `dist/CheckerenList-0.6.5/CheckerenList.exe`)
- **Derleme & Regresyon:** `.NET 8.0` Release derlemesi **0 uyarı / 0 hata**, birim ve soket testleri **197 / 197 geçti** (`tests/CheckerenList.Tests/Program.cs`).
- **Aktif Uçak Profilleri (`11` adet — Eren tarafından onaylı ve seslendirilmiş 4 resmi checklist ailesi + genel yedek):**
  - **Airbus A320 Ailesi (`profiles/checklists/a32x.json` — 11 liste, 40 madde):**
    1. `fenix-a320.json` (Fenix A319 / A320 / A321)
    2. `a32x-inibuilds.json` (`v1.1` — iniBuilds / MSFS A320neo V2 & A321, 24 doğrulanmış `INI_*` sinyaliyle)
    3. `a32x-flybywire.json` (`v1.1` — FlyByWire A32NX, 24 doğrulanmış `A32NX_*` sinyaliyle)
    4. `a32x-fslabs.json` (`v1.0` — FSLabs A319 / A320 / A321neo, `RAPOR_FSLabs_2026-11-28.md` ortak tetik kararlarıyla)
    5. `toliss-a321-xp12.json` (X-Plane 12 ToLiss A321)
    6. `a32x-generic.json` (Diğer A320 ailesi)
  - **Airbus A350 Ailesi (`profiles/checklists/a350.json` — 10 liste, 49 madde):**
    7. `inibuilds-a350.json` (`v1.0` — iniBuilds A350-900 / A350-1000 v1.2.8 Airbus 2021 SOP MFD `C/L MENU` + `L:INI_*` sinyalleri ve Elektronik Checklist takibiyle)
  - **Boeing 737 Ailesi (`profiles/checklists/b737.json` — 12 liste, 72 madde):**
    8. `pmdg-737.json` (PMDG 737-600/700/800/900 NG — `PMDG_NG3_Data` istemci verisiyle)
    9. `ifly-737max.json` (iFly 737 MAX 8 / 8200 — MAX'a özel `Up` iniş takımı kolu ve `Continuous / Off` motor şalteri `ItemOverrides` ayrımıyla)
  - **Boeing 777 Ailesi (`profiles/checklists/b777.json` — 10 liste, 38 madde):**
    10. `pmdg-777.json` (`v1.0` — PMDG 777-200ER / 200LR / 777F / 300ER — `PMDG_777X_Data` + `EFIS_Display == 7` + `ECL_ChecklistComplete[0..9]` tam Elektronik Checklist takibiyle)
  - **Genel Yedek:**
    11. `generic-manual.json` (Özel profili olmayan tüm diğer uçaklar için yalnız pilot onaylı güvenli yedek)
- **Gizli Tutulan Taslaklar (`docs/taslak-profiller/`):**
  - `fbw-a380x.json` (Eren onaylayıp seslendirene kadar gizli tutulur).
- **Ses Kayıtları ve Vosk Modeli:** `recordings/*.wav` içinde **222 / 222** Eren ses kaydı tamdır (`0` eksik WAV — 777, A350 ve Elektronik Checklist uyarıları dâhil hiçbir cümlede robotik Windows TTS araya girmez). Paket varsayılan olarak geniş **`vosk-model-en-us-0.22-lgraph`** (`128 MB`) modelini içerir.
- **Kırmızı Çizgiler (Korunan Kurallar):**
  - Uygulama simülatöre **hiçbir şey yazmaz** (%100 salt-okunur).
  - Git deposu **yoktur** (`git init` yasaktır); her görev öncesi yedekler `docs/yedek/` altındadır.
  - Gerçek MSFS `EXE.xml`, `%LOCALAPPDATA%\CheckerenList` ve `F:\Codex\ChatGPT\PilotPing` / `%LOCALAPPDATA%\PilotPing` klasörlerine ajanlar tarafından **yazılmaz / dokunulmaz**.

---

## 2. Kronolojik Sohbet Özeti ve Eren'in Kararları (`0.4.6` → `0.6.2`)

### Aşama 1 — `0.4.6` → `0.5.0` → `0.5.1`: Çekirdek Donanım, Ses Modeli ve Canlı MSFS 2024 Doğrulamaları
1. **Özel Zamanlama Düzenleyicisi ve Çoklu Monitör (`0.4.6`):**
   - `CustomTiming.cs` ve `MainWindow.Timing.cs` ile uçağa/profile göre özel tetik oluşturma, `Replay` üzerinde önizleme, gece teması kontrast düzeltmesi ve çoklu ekranda köşe bildirimi monitör seçimi tamamlandı (`176/176` test).
2. **Pilot & Simmer İhtiyaçları Paketi (`0.5.0`):**
   - **Pasif Telsiz PTT Susturma:** Klavye veya joystick'ten atanan Telsiz PTT basılıyken aktif checklist sessizce `Bekle`'ye geçer, yeni otomatik okuma ve anons ertelenir; mandal bırakıldığında ATC cevabının üstüne konuşmamak için pilotun devam komutu beklenir.
   - **128 Düğmeli Kumanda (`RawControllers.cs`):** WinMM'in 32 düğme sınırını aşan Winwing/Virpil/Honeycomb throttle kuvadrantları için `Windows.Gaming.Input.RawGameController` ile 33–128 arası düğmeler pasif okunur.
   - **Geniş Vosk Modeli (`vosk-model-en-us-0.22-lgraph`):** Küçük modelde bulunmayan `config`, `detent`, `rto`, `chocks` kelimeleri sözlüğe girdi. Eren'in gerçek WAV kayıtlarıyla yapılan A/B matrisinde doğru kabul `132/143 → 139/143`'e çıktı, ters cevap kabulü `0/397` kaldı.
   - **iFly 737 MAX Kokpit Ayrımı (`ItemOverrides`):** `pmdg-737` NG cevapları bozulmadan `ifly-737max` üzerinde `Landing gear -> Up` (`OFF` konumu yok) ve `Engine start switches -> Continuous / Off` (`AUTO` konumu yok) ayrıldı.
   - **Yeni Bacak (`Turnaround`) & Tek Motor Taksi (`SingleEngineTaxi`):** İniş ve park sonrasında gücü kesmeden ikinci bacağa hazırlık düğmesi ve isteğe bağlı tek motor taksi ayarı eklendi.
   - **Canlı MSFS 2024 `iFly 737 MAX 8` Parktan Parka Uçuş (`docs/simtest/2_IFLY_737MAX.md`):** LTFJ 208A GSX geri itme, taksi, 06L kalkış, Marmara turu, ilk yaklaşmada canlı `GoAround` (`rearmOnGoAround`), 06R iniş ve tam kapanışla **12/12 listenin tamamı (`Mismatch = 0`)** doğrulandı.
3. **`iniBuilds A320neo V2` & `FlyByWire A32NX` 24 Sinyal Güncellemesi (`0.5.1`):**
   - Canlı MSFS 2024 kokpit testinde standart kemer SimVar'ının `0` kaldığı yakalandı; resmi `panelstates` ve FBW kaynak dosyaları taranarak her iki profilde 24 kokpit sinyali bağlandı ve MSFS 2024'te canlı doğrulandı (`docs/simtest/4_INIBUILDS_FLYBYWIRE_A320.md`, `184/184` test).

---

### Aşama 2 — Tester Mesajı, İlk Beyin Fırtınası ve `0.5.2` (Bose Kokpit İnterkom DSP)
- **Eren'in Sorusu:** *"ben en son testerlara 0.4.5 atmışım şimdi ne diyebilirim kısaca bunu atarken"* → `0.4.5`'ten `0.5.1`'e gelen yenilikleri özetleyen kısa Discord/WhatsApp tester duyuru metni hazırlandı.
- **Eren'in İsteği:** *"BAŞKA BEYİN FIRTINASIIIII NELER YAPILABİLİRRR"* → 13 maddelik ilk beyin fırtınası sunuldu:
  - `#1` Sesli PM Callout'lar (`80 kt`, `V1`, `Rotate`), `#2` Gerçek Zamanlı Kulaklık/İnterkom Ses Efekti (DSP), `#3` Yeni Uçak Profilleri, `#4` Telefon/Tablet QR Ekranı, `#5` Şifresiz SimBrief OFP, `#6` Canlı METAR/QNH, `#7` İniş & Checklist Karnesi, `#8` Otomatik ATC Dinleme (`vPilot`/`Altitude`/`BeyondATC`), `#9` 1000 ft Stabil Yaklaşma Koçu, `#10` Ses Paketi Seçici, `#11` OBS Yayın Katmanı, `#12` Turnaround Hafızası, `#13` PMDG `EnableDataBroadcast=1` INI Kontrolcüsü.
- **Eren'in Seçimi:** *"2yi hemen yapabilir misin deneyelim"*
  - `src/CheckerenList.Core/IntercomAudio.cs` yazıldı ve `Speech.cs` çıkışına bağlandı (WAV dosyalarını değiştirmeden gerçek zamanlı `270 Hz–4 kHz` biquad bant filtresi + yumuşak `tanh` doygunluk + `5/10 ms` VOX açılış/kapanış mikro-kliği).
  - *Not (Kullanıcı Deneyimi Dersi):* Sohbette `.bat` dosyasına tıklanabilir markdown linki verildiğinde editörde metin olarak açıldığı için Eren *"açma yerini düzgün versene açılmıyo"* uyarısında bulundu; bundan sonra her zaman doğrudan kopyalanabilir düz Windows yolu (`F:\Claude\CheckerenList\...`) kod bloğu içinde verildi.
- **Eren'in Onayı:** *"çok güzel olmuş eline sağlık varsayılan kokpit interkom bose olacak şekilde paketle"*
  - Varsayılan ayar `IntercomEffect.Headset` (*"Kokpit interkom (Bose / modern kulaklık)"*) yapıldı (eski `settings.json` dosyalarından yükseltmelerde de otomatik `Headset` seçilir, açıkça `Off` seçilmişse korunur) ve **`0.5.2`** paketlendi (`186/186` test).

---

### Aşama 3 — `PilotPing` Entegrasyonu (`0.6.0` → `0.6.1`) ve Kapsam Düzeltmesi
- **Eren'in İsteği:** *"8-3-4-5 pilotping klasörü var onun şeyleri kullan önce-13 ayarla crosscheck ve paketle"*
  - `F:\Codex\ChatGPT\PilotPing` salt-okunur incelenerek:
    - `#8` **Otomatik ATC Dinleme** (`AtcMonitor.cs`, `AtcAudioService.cs` — `PilotPing`'in VATSIM/IVAO süreç eşleştiricisi + AI ATC istemcilerinde WASAPI tepe ölçümüyle otomatik `Bekle` ve 2,2 sn sessizlik sonrası `"Resuming."` ile otomatik devam),
    - `#4` **Telefon / Tablet QR Ekranı** (`QrCode.cs` çevrimdışı ISO 18004 QR üreteci + `KneeboardServer.cs` yönetici izinsiz `TcpListener` sunucusu),
    - `#5` **Şifresiz SimBrief OFP** (`SimBrief.cs` — `PilotPing` ayarından otomatik Pilot ID okuma, blok yakıt / flap / `V1-VR-V2` / `TA-TL` kokpit karşılaştırması),
    - `#13` **PMDG `Options.ini` Kontrolcüsü** (`PmdgOptionsCheck.cs` — `[SDK] EnableDataBroadcast=1` salt-okunur denetimi; bu bilgisayarda `pmdg-aircraft-77w-2024\work\777_Options.ini` eksikliğini yakaladı) eklendi (`0.6.0`, `192/192` test).
- **Eren'in Kritik Düzeltmesi:**
  > *"bunların checklistleri yok ki gizli kalsın 320 ve 737 checklistlerini verdim sadece ben sana, pilotpingden landing raporu ve uçuş kayıtlarını kopya çekecektin onu yaptın mı bari"*
  - **Uygulanan Düzeltmeler (`0.6.1`):**
    1. Onaysız `pmdg-777.json`, `b777.json`, `inibuilds-a350.json` ve `fbw-a380x.json` derhal `profiles/` içinden çıkarılıp `docs/taslak-profiller/` altına gizlendi (`a32x-fslabs.json` ise Eren'in onaylı `a32x.json` checklistini kullandığı için aktif tutuldu → toplam **9 aktif profil**).
    2. `PilotPing`'in tüm **İniş Raporu & Uçuş Kayıtları (`Logbook`)** sistemi `CheckerenList`'e uyarlandı:
       - `src/CheckerenList.Sim/MsfsSource.Landing.cs`: SimConnect yüksek hızlı yaklaşma/teker koyma örneklemesi (`LandingSampleId = 91`) + MSFS Facility pist geometrisi (`SimConnect_AddToFacilityDefinition`, `SimConnect_RequestFacilitiesList_EX1`, `SimConnect_RequestFacilityData`).
       - `src/CheckerenList.Core/LandingReport.cs`: 7 bileşenli `/100` TouchdownFX iniş puanlayıcısı (`VS 30`, `G 15`, `TDZ 15`, `Centerline 10`, `Alignment 10`, `Bank 10`, `Pitch 10` + rüzgâr bonusu + güvenlik çarpanı) + **CheckerenList Checklist Karnesi** (`ChecklistsDone/Total`, `VerifiedItems`, `Mismatches`) + paylaşılabilir metin raporu.
       - `src/CheckerenList.Core/FlightJournal.cs`: Canlı uçuş izleyicisi (`FlightJournalTracker`), `PilotPing` ile %100 şema uyumlu iki satırlı `flights-v1/*.flight` kayıt deposu (`FlightJournalStore`), `PilotPing`'deki mevcut 14 uçuşu hiçbir dosyaya dokunmadan tek tıkla içeri alan **`📥 PilotPing'den içe aktar`** ve CSV dışa aktarma.
       - `src/CheckerenList.App/MainWindow.Logbook.cs` & `MainWindow.xaml`: Üst sekmede **`Uçuş kayıtları`** (`Uçuş listesi`, `İniş & checklist karnesi` 8 metrik kartı + 7 puan çubuğu + WPF palye `AGL/IAS` grafiği + GPS rota izi, `İstatistikler`) ve teker koyduktan 2 sn sonra ana ekranda açılan **`LandingBanner`**.

---

### Aşama 4 — GitHub Güncelleme Sorusu, İkinci Beyin Fırtınası ve `0.6.2` (`Mobil Checklist` İsimlendirmesi)
1. **GitHub Güncelleme Kontrolü Sorusu:**
   - Eren *"şimdi bunu yayınlasak güncelleme kontrolü yapıyor mu githubdan"* diye sordu.
   - `src/CheckerenList.Core/ReleaseUpdates.cs` doğrulandı: Uygulama açılışta `https://api.github.com/repos/erencevikk/CheckerenList/releases/latest` adresini kontrol eder. `erencevikk/CheckerenList` adlı Public bir repo açılıp `vX.Y.Z` etiketiyle (Draft ve Pre-release **olmadan**) Release yayınlandığında uygulama kullanıcıya *"Yeni sürüm var"* bildirimi gösterir ve tıklanınca resmi GitHub sayfasını açar (kodu açık kaynak yapmadan boş Public repoda yalnız `.rar` Release paylaşmak bile yeterlidir).
2. **İkinci Beyin Fırtınası (Gelecek Sürümler İçin Aday Havuzu — `1..12`):**
   - Eren *"beyin fırtınası neler yapabiliriz ekleyebiliriz"* diye sordu; aşağıdaki **12 yeni özellik adayı** konuşuldu (sonraki yapay zekâlar Eren numara söylediğinde bu listeyi referans almalıdır):
     - **`1`** — **Yardımcı Pilot Sesli Hız & İniş Çağrıları (*PM Callouts*):** Kalkışta `80/100 knots → V1 → Rotate → Positive rate` (SimBrief `V1/VR` ile), inişte `Spoilers → Reverse green → Decel → 70 knots` (Bose filtreli, tek tek aç/kapat).
     - **`2`** — **Akıllı Kalkış & Yaklaşma Brifing Kartı (*T.O / Approach Briefing*):** SimBrief OFP özet kartı; `"Briefing complete"` denince checklistteki ilgili brifing maddesini önceden hafızaya alıp otomatik onaylar.
     - **`3`** — **Kabin Ekibi İnterkom Çağrısı (*Chime + "Cabin Ready"*):** Taksi veya takım açılışından gerçekçi süre sonra kabin `ding-dong` sesiyle `"Cabin is ready for takeoff / landing"` anonsu.
     - **`4`** — **1000 ft / 500 ft Stabil Yaklaşma Koçu (*Stabilized Approach Gate*):** Takım, flap, dikey hız ve `Landing checklist` kontrolü + iniş karnesine *"1000 ft Stabil ✓"* rozeti.
     - **`5`** — **Altimetre (`QNH ↔ STD`) ve 10.000 ft Işık Unutma Koruması:** SimBrief `TA/TL` geçildiğinde altimetre unutulursa veya `10.000 ft` üstünde Landing Light / pistte Strobe unutulursa tek cümlelik hatırlatma.
     - **`6`** — **Canlı METAR Çözücü & QNH Doğrulaması:** Kalkış/varış METAR çekimi, rüzgâr limit/pist önerisi ve `Baro ref` maddesinde gerçek QNH karşılaştırması.
     - **`7`** — **İniş & Checklist Karnesini "Görsel PNG Kart" Olarak Panoya Kopyalama (`Ctrl+V`):** Karanlık temalı, logolu, 7 puan çubuklu, palye grafikli ve `11/11 Checklist` rozetli 1200×675 PNG görselini doğrudan panoya kopyalama.
     - **`8`** — **`📱 Mobil Checklist` v2: Dokunmatik ATC Klerans Defteri (*Scratchpad*) + Mobil İniş Karnesi Sekmesi:** Telefonda/iPad'de `SID · İlk İrtifa · Squawk · Frekans` kutuları, parmakla/kalemle karalama alanı ve canlı iniş raporu sekmesi.
     - **`9`** — **OBS / Yayın Şeffaf Tarayıcı Katmanı (`http://127.0.0.1:PORT/obs`):** Pencere yakalamasız şeffaf checklist ve animasyonlu TouchdownFX iniş skoru katmanı.
     - **`10`** — **Canlı VATSIM / IVAO Açık ATC Frekans Radarı:** Genel `data.vatsim.net` verisinden kalkış, rota ve varış meydanındaki açık gerçek kontrolörleri ve frekanslarını üst şeritte gösterme.
     - **`11`** — **Çevrimdışı Dünya / Türkiye Uçuş Rotaları Haritası & Pilot Rozetleri:** `Uçuş kayıtları > İstatistikler` içinde uçulan tüm bacakların harita çizgileri ve kişisel rekor rozetleri.
     - **`12`** — **QRH / Olağandışı Durum (*Memory Items*) Kartları:** Eren *"12'yi nasıl yapacaksın?"* diye sordu; kafadan checklist uydurmadan (yalnız Eren'in onaylayacağı 5–6 kısa Memory Item veya kullanıcı şablonuyla) açık normal checklisti `Bekle`'ye alıp sonra kaldığı yerden döndürecek şekilde anlatıldı. Eren **"bu şimdilik kalsın"** diyerek `#12`'yi şimdilik erteledi.
3. **İsim Değişikliği Kararı (`Dizlik (EFB)` → `Mobil Checklist`) ve `0.6.2` Yayın Kararı:**
   - Eren *"Telefon Dizlik (EFB) bunun adı neden böyle"* → *"Mobil Checklist nasıl?"* → *"önce ismini mobil checklist yap oranın sonra bu sohbetteki her şeyi klasöre de yaz konuşmaları vs rapor olarak başka yapay zekalar da görebilsin diye en son son sürümü çıkart"* talimatını verdi.
   - Uygulamadaki tüm arayüz düğmeleri (`📱 Mobil Checklist`), QR penceresi başlığı, Ayarlar bölümü, telefon HTML başlığı/alt başlığı, birim testi, `BENI OKU.txt` ve `README.md` üzerinde isim **`Mobil Checklist`** olarak güncellendi (geriye dönük uyumluluk için `settings.json` içindeki `KneeboardEnabled` ve `KneeboardPort` JSON anahtar adları korundu).
   - Ayrıca `tools/yayinla.ps1` betiği, farklı bir klasördeki eski `CheckerenList.exe` açıkken yeni hedef klasöre (`-OutputDirectory`) paket üretirken gereksiz yere hata vermeyecek (yalnız hedef klasördeki `.exe` açıksa uyaracak) şekilde iyileştirildi.
4. **SimBrief Otomatik Yenileme (`10 dk`), Sıfırdan Pilot ID Girişi ve Pilot ID Gizliliği (`0.6.3`):**
   - Eren *"simbrief ofp kendi yenileniyor mu"* → *"bakmasını ekle artı 10 dkda bir yenilesin artı simbrief id sıfırdan da girilebilsin pilotpingi olmayanlar olabilir artı pilot id gizlenebilsin"* talimatını verdi.
   - `SimBriefClient.ShouldAutoRefresh` ile açılışta, yeni simülatör uçuşunda, **`Yeni bacak` (`Turnaround`)** başlatıldığında ve **her 10 dakikada bir** sessiz arka plan OFP yenilemesi eklendi.
   - `PilotPing` kurulu olmayan kullanıcılar için ana ekranda kapatılabilir `Pilot ID gir` şeridi + hızlı kurulum penceresi (`OpenSimBriefDialog`) ve `Ayarlar > SimBrief OFP` altında sıfırdan `Enter` / `Kaydet & OFP getir` girişi eklendi (`PilotPing'den al` düğmesi yalnız bilgisayarda `PilotPing` ID'si varsa görünür).
   - Yayın ve ekran görüntüsü gizliliği için `Settings.HideSimBriefId` varsayılan **`true`** yapıldı: Pilot ID senkronize `PasswordBox` (`••••••`) ile maskelenir, yanındaki **`Göster / Gizle`** düğmesiyle açılıp kapatılabilir ve hata mesajları/günlükler hiçbir zaman `SimBriefId` veya ham URL sızdırmaz.
5. **Otomatik Yeni Bacak (`AutoTurnaround`) Algılama (`0.6.4`):**
   - Eren *"program yeni bacağı kendi algılasa bunun yolunu nasıl anlarız?"* → *"olur bunu yapıp yeni sürümü yap"* talimatını verdi.
   - `src/CheckerenList.Core/AutoTurnaround.cs` eklendi: İniş ve parktan sonra (`Arrived == true`), açık olan `Parking` / `Shutdown` checklistini yarıda kesmeden ve gün sonu `Securing` / `Secure` kapanışında yanlış tetiklemeden şu **3 kesin kanıttan biri** görülür görülmez ikinci bacağı (`StartNewLeg(preserveSeenOff: true)`) kendiliğinden kurar:
     1. **Yakıt ikmali (`Refueling`):** İniş sonrası en düşük yakıt miktarından **`+300 kg`** ve üzeri artış (en az 3 sn kalıcı),
     2. **Yeni SimBrief OFP (`SimBriefNewLeg`):** Arka plan yenilemesinde kalkış meydanı (`Origin`) inilen meydan olan yeni bir OFP yakalanması,
     3. **Kalkış hazırlığı (`DeparturePrep`):** Geri itme (`Pushback`) başlaması ya da kapıda kemer (`a32x.seatBelts` / `b737.signs` / `b777.seatBelts` / `a350.seatBelts`) veya beacon (`std.beacon` / `a32x.beacon` / `b737.beacon` / `b777.beacon` / `a350.beacon`) en az 25–30 sn kapalı kaldıktan sonra tekrar açılması (`preserveSeenOff` sayesinde `Before start` geçiş kenarı da korunur).
6. **PMDG 777 + iniBuilds A350 Profilleri, Akıllı Elektronik Checklist (`ECL` / `C/L MENU`) Sesli Takibi ve 22 Yeni WAV Kaydı (`0.6.5`):**
   - Eren hem kurulu **PMDG 777** (`B777_Checklist.xml` + `PMDG_777X_SDK.h`) hem de **iniBuilds A350** (`iniBuilds A350 Airliner.pdf` + kurulu `inibuilds-aircraft-a350` v1.2.8 `inibuilds-A350.wasm` `FMC_CHECKLIST_PAGE`) dosyalarının incelenip uçak içi elektronik checklist takibiyle birlikte aktif edilmesini istedi ve eksik 22 cümlenin tamamını kendi sesiyle (`F:\MACTEN GELENLER\Untitled sesler.wav`) kaydetti.
   - `Engine.cs` içine **Seçenek A** akıllı Elektronik Checklist hatırlatıcısı eklendi: manuel kutucuklu listeler başlarken ekran kapalıysa `sys.ecl_open` (*"Open the aircraft electronic checklist."*), önceki sayfada takılı kaldıysa `sys.ecl_wrong_page` (*"Select the active page on the electronic checklist."*), doğru sayfadaysa `sys.ecl_tick` (*"Tick items on the electronic checklist."*) der; liste tamamlandığında uçak ekranı yeşile dönmüşse susar, eksik bırakılmışsa `sys.ecl_complete` (*"Complete the aircraft electronic checklist."*) uyarısını çalar.
   - Eren'in kaydettiği 22 yeni cümle `48.000 Hz, 16-bit Mono PCM` stüdyo seviyesiyle kesilip `recordings/` klasörüne eklendi (`222/222` WAV tam) ve `release/CheckerenList-0.6.5.rar` üretildi.
7. **MSFS 2024 Canlı PMDG 777 & iniBuilds A350 Kokpit Testi, Tek Tık PMDG `"Otomatik Aç"` ve A350 `INI_FMC_PAGE == 89` Düzeltmesi (`0.6.6`):**
   - `tools/SimKayit` geliştirilerek (`PMDG_777X_Data` tam 684 baytlık ham struct kod çözücü + `inibuilds-a350` ek MFD sayfa izleyicileri) Eren'in canlı MSFS 2024 kokpit oturumu `docs/simtest/kayitlar/kayit_2026-12-01_205301.csv` dosyasına kaydedildi:
     - **PMDG 777 (`777-300ER`, `pmdg-aircraft-77w`):** `b777.battery`, `b777.adiru`, `b777.emerLights`, `b777.windowHeat1..4`, `b777.seatBelts`, `b777.parkBrake`, `b777.beacon`, `DSP_CHKL_Sw`, `EFIS_Display[3] == 7` (`b777.eclOpen = 1`), `ECL_ChecklistComplete[0] = 1` (`Preflight` yeşil) ve `ECL_ChecklistComplete[1] = 1` (`Before start` yeşil) canlı simde milisaniyesiyle doğrulandı.
     - **Kapanan 3 Canlı Bulgu:**
       1. *PMDG `Options.ini` kolaylığı:* Kaldırılmış eski `pmdg-aircraft-77w-2024\work\777_Options.ini` kalıntısı nedeniyle çıkan yanlış sarı uyarı `FilterByInstalledPackages` + `HasLivePmdgSignals()` ile susturuldu; ayrıca gerçek eksik kurulumlar için üst sarı banda ve Ayarlar'a `.bak` yedekli tek tık **`Otomatik Aç`** (`PmdgOptionsCheck.EnableBroadcast`) düğmesi eklendi.
       2. *777 `Preflight` erken tetiklemesi:* Overhead taraması ortasında (`ADIRU + Window Heat` sonrası 4 sn) girmemesi için `Seat Belts >= 1` + (`b777.eclOpen == 1` veya `b777.autobrake == 0` RTO) koşuluna çekildi.
       3. *iniBuilds A350 `C/L MENU` ekran tespiti:* Canlı kayıtta bataryalar, ADIRS 1–3, Crew Oxygen, Seat Belts, Emer Exit ve Beacon kusursuz okundu; MFD `C/L MENU` açıldığında `INI_CHECKLIST_MENU_FMC1` yerine **`L:INI_FMC_PAGE1 == 89`** (ve F/O için **`L:INI_FMC_PAGE2 == 89`**) değiştiği yakalandı (`21:16:23 -> 89`, `21:17:29 -> 1`, `21:18:32 -> 89`). `MsfsSignal.MapDefault = 0` eklenerek `a350.eclMenu1/2` doğrudan `89 -> 1, diğer -> 0` olarak bağlandı. (Not: A350 C++ WASM modülü MFD `C/L MENU` sayfa 89'un açık/kapalı olduğunu dışarı verir, tekil satır tiklerini WASM içinde tutar.)
8. **Kişisel Ses Profilleri + Uygulama İçi Stüdyo Kaydedici (`VoiceStudio.cs`) ve `iniBuilds / Headwind A330` Profilleri (`0.6.7`):**
   - Eren *"kendi seslerini kaydedip profil yapabiliyor mu insanlar bu son sürümde"* → *"o zaman normal airbus a320 checklistini ini ve headwind a330'a kur sonra da bunu yapıp paketle"* talimatını verdi.
   - **A330 Profilleri (`profiles/a330-inibuilds.json` ve `profiles/a330-headwind.json`):** Standart Airbus A320/A330 `a32x.json` 11 checklisti ve Tandır zamanlaması korunarak MSFS 2024 yerleşik `iniBuilds / Microsoft A330-200/300` (`microsoft-a330`, THY boyamaları dahil, `L:INI_*`) ve `Headwind A330-900neo` (`Headwind_A330neo` / `_Headwind_A330neo-LIVERY`, `aircraft_preset_procedures.xml` üzerinden doğrulanan `L:A32NX_*`) profilleri eklendi (`13` aktif profil, sıfır yeni ses ihtiyacı).
   - **Çoklu Ses Profilleri + Stüdyo Kaydedici (`src/CheckerenList.App/VoiceStudio.cs`):**
     - Paketle gelen `recordings/` klasörü **salt-okunur `Eren Çevik (Varsayılan)`** profili olarak korunur; kullanıcı `+ Yeni profil` ile `%LOCALAPPDATA%\CheckerenList\voice-profiles\<ProfilAdı>\` altında istediği kadar ses profili açabilir, `ZIP dışa aktar` / `ZIP içe aktar` (RIFF/WAVE başlık doğrulamalı ve çakışma korumalı) ile paylaşabilir ve `Ayarlar → Yardımcı pilotun sesi → Ses profili` üzerinden değiştirebilir.
     - `🎙 Stüdyo kaydı` penceresi ve her satırdaki `● Kaydet` düğmesi Audacity gerektirmeden mikrofondan (`WaveInEvent`, `48 kHz`) kayıt alır; `VoiceClipMastering.TryMaster` DC ofsetini temizler, baş/son sessizliği kırpar (`65 ms` pre-roll, `120 ms` post-roll), sesi `RMS ~0.075 / peak <= 0.62` stüdyo seviyesine dengeler, kosinüs fade-in/out uygular ve `48.000 Hz 16-bit Mono PCM` `.wav` olarak yazar. Eksik bırakılan cümlelerde isteğe göre Eren'in sesi (`CustomProfileFallbackToDefault = true`) veya yerel Windows TTS devreye girer.

---

## 3. Mimari Harita (Yeni Eklenen / Değişen Başlıca Dosyalar)

| Dosya | Rolü |
|---|---|
| `src/CheckerenList.Core/AutoTurnaround.cs` | 3 kanıtlı (yakıt +300 kg, yeni SimBrief OFP, kemer/beacon/pushback) otomatik yeni bacak algılayıcısı. |
| `src/CheckerenList.Core/IntercomAudio.cs` | Gerçek zamanlı havacılık kulaklığı DSP filtresi (`Off`, varsayılan `Headset` / Bose, `Classic`). |
| `src/CheckerenList.Core/AtcMonitor.cs` | VATSIM/IVAO/AI ATC süreç eşleştiricisi ve 2,2 sn hangover'lı ses etkinlik durum makinesi. |
| `src/CheckerenList.App/AtcAudioService.cs` | Arka plan WASAPI `AudioSessionManager2` ses tepe izleyicisi (`CheckerenList` kendi sesini hariç tutar). |
| `src/CheckerenList.Core/QrCode.cs` | Sıfır bağımlılıklı çevrimdışı ISO/IEC 18004 QR Kod üreteci (Byte mode, Version 1–5, ECC-L). |
| `src/CheckerenList.App/KneeboardServer.cs` | Yönetici izinsiz `TcpListener` yerel Wi-Fi **Mobil Checklist** sunucusu (`?k=` sabit zamanlı token korumalı). |
| `src/CheckerenList.Core/SimBrief.cs` | Şifresiz SimBrief OFP çekici, `PilotPing` ID okuyucu ve kokpit yakıt/flap/`V1-VR-V2`/`TA-TL` karşılaştırıcısı. |
| `src/CheckerenList.Sim/PmdgOptionsCheck.cs` | MSFS 2020/2024 PMDG `737_Options.ini` / `777_Options.ini` denetleyicisi, kaldırılmış WASM klasörü süzgeci ve `.bak` yedekli tek tık `EnableBroadcast` yazıcısı. |
| `src/CheckerenList.Sim/Pmdg777X.cs` | Salt-okunur `PMDG_777X_Data` (`684` bayt) kod çözücü (`EFIS_Display == 7` CHKL ve `ECL_ChecklistComplete[0..9]` dahil). |
| `src/CheckerenList.App/VoiceStudio.cs` | Çoklu ses profili yöneticisi (`VoiceProfileManager`), ZIP paket paylaşımı, `48 kHz` otomatik sessizlik kırpma/seviyeleme DSP'si (`VoiceClipMastering`) ve `StudioRecorderDialog`. |
| `src/CheckerenList.Core/LandingReport.cs` | `PilotPing`'den uyarlanan 7 bileşenli `/100` TouchdownFX iniş analizi + `ChecklistDebrief` + metin formatlayıcı. |
| `src/CheckerenList.Core/FlightJournal.cs` | Canlı uçuş izleyicisi (`FlightJournalTracker`), `flights-v1/*.flight` deposu (`FlightJournalStore`), `PilotPing` salt-okunur içe aktarma ve CSV dışa aktarma. |
| `src/CheckerenList.Sim/MsfsSource.Landing.cs` | SimConnect yüksek hızlı yaklaşma/teker koyma paketi (`LandingSampleId = 91`) ve Facility pist geometrisi okuyucusu. |
| `src/CheckerenList.App/MainWindow.Logbook.cs` | WPF **`Uçuş kayıtları`** sekmesi (`Uçuş listesi`, `İniş & checklist karnesi`, `İstatistikler`, palye & rota `Canvas` grafikleri) ve iniş sonrası `LandingBanner`. |
| `src/CheckerenList.App/MainWindow.Extensions.cs` | ATC dinleme, SimBrief barı, Mobil Checklist QR penceresi, PMDG 737/777 tek tık `Otomatik Aç` şeridi ve `Logbook` yaşam döngüsü bağlantıları. |
| `profiles/pmdg-777.json` & `checklists/b777.json` | Canlı MSFS 2024 doğrulanmış PMDG 777 profili ve 10 bölümlük Boeing 777 ECL akışı. |
| `profiles/inibuilds-a350.json` & `checklists/a350.json` | Canlı MSFS 2024 doğrulanmış iniBuilds A350 v1.2.8 profili (`L:INI_FMC_PAGE1/2 == 89` MFD `C/L MENU` dahil). |
| `profiles/a330-inibuilds.json` & `a330-headwind.json` | Normal Airbus A320 (`a32x.json`) checklisti ve Tandır zamanlamasıyla çalışan iniBuilds A330-200/300 ve Headwind A330-900neo profilleri. |
| `profiles/a32x-fslabs.json` | FSLabs A321neo/A320/A319 profili (`TriggerOverrides` / `TimingOverrides` ile ortak rapor kuralları). |
| `docs/taslak-profiller/` | Henüz Eren'den onaylı checklisti gelmediği için gizli tutulan `fbw-a380x.json`. |

---

## 4. Sonraki Yapay Zekâlar İçin Güncel Durum (`v0.6.7`) ve Açık Noktalar

1. **Son Geçerli Dağıtım Paketi (`v0.6.7` — 2 Aralık 2026):**
   - **Arşiv:** `release/CheckerenList-0.6.7.rar` (`200,11 MB`, SHA-256: `3E743CDAAB833A25BD8D01AD30BE2AF75C05B2DC320B8B9C1BD9FC3E37F53891`, `WinRAR All OK`).
   - **Çalıştırılabilir Klasör:** `dist/CheckerenList-0.6.7/CheckerenList.exe`.
   - **Kalite Kapısı:** `200/200` Release birim testi (`0` uyarı, `0` hata), `13` aktif uçak profili (`17/17` JSON kaynakla birebir), `222/222` Eren WAV ses kaydı (`0` eksik).
   - **Yedekler:** `docs/yedek/2026-12-01_simkayit_oncesi/`, `docs/yedek/2026-12-01_pmdg_otomatik_ac_oncesi/`, `docs/yedek/2026-12-02_a330_ve_ses_profilleri_oncesi/` (Git deposu yok; her değişiklikten önce yedek kuralına devam edilmeli).
2. **Sırada Denenebilecek / Geliştirilebilecek Açık Noktalar:**
   - **Canlı Uçuş Denemeleri:**
     - `v0.6.7` ile **iniBuilds A330 / Headwind A330-900neo** canlı kokpit sinyal doğrulaması ve **PMDG 777 / iniBuilds A350** tam parktan parka uçuş + canlı `/100` İniş & Checklist Karnesi + ATC otomatik `Bekle → Devam` + `📱 Mobil Checklist` birlikte gözlemi.
     - Eğer ileride Eren eline özel bir **THY / Airbus A330 QRH Normal Checklist** belgesi geçirirse `a330-inibuilds` ve `a330-headwind` profilleri `a32x.json` yerine kendi özel `a330.json` checklist dosyasına geçirilebilir.
     - İstenirse PMDG 737 ve PMDG 777 fiziksel kokpit anahtarları için (`77W_Cockpit_Behavior.xml` içindeki `L:switch_*_a` / `L:switch_*_73X` üzerinden) `Options.ini` kapalıyken bile çalışan sıfır-kurulumlu L:Var yedek okuma katmanı da eklenebilir (şu an tek tık `Otomatik Aç` düğmesiyle SDK yayını zaten kolayca açılıyor).
     - `FSLabs A321neo` (`L5`) ham `L:` değişken ölçümü, `Fenix A320` (`L4`) güncel paketle tam uçuş, MSFS 2020 ve X-Plane 12 (`ToLiss A321`) canlı bağlantı testleri.
   - **Kırmızı Çizgiler (Kesinlikle Korunacak):**
     - Simülatöre **asla** olay/veri yazılmaz (`100%` salt-okunur SimConnect / Web API).
     - Kullanıcının gerçek MSFS `EXE.xml`, `%LOCALAPPDATA%\CheckerenList` ve `PilotPing` dosyalarına ajan tarafından doğrudan dokunulmaz; PMDG `Options.ini` değişikliği yalnızca kullanıcı arayüzde `Otomatik Aç` düğmesine bastığında `.bak` yedeğiyle çalışır.
     - Yeni bir uçak checklisti veya `#12 QRH` istenirse önce Eren'den resmi checklist metni / onayı alınmalı, asla tahmini checklist yazılmamalıdır.
