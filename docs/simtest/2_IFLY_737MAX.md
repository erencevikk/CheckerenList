# Föy 2: iFly 737 MAX 8

Amaç: iFly'ın `L:` değerlerinin anlamını görmek ve yerdeki liste zincirini denemek. Karşılaştırma kaynağı **ekrandaki
kokpit** (iFly için veri yayını okumuyoruz). Not: uygulamanın checklisti 737 NG içindir.

## Sonuçlar: 29.11.2026, 00:54–01:09 (LTFM D1, MSFS 2024, uygulama 0.4.1)
Düğmeler `tools\SimKumanda` ile oynatıldı: iFly'ın kendi kokpit tıklama kodunun yazdığı komut numaraları aynı
`L:VC_*_trigger_VAL` değişkenine yazıldı (`iFly737Max_INTERIOR.xml`). Sime yazar. Maddeler uygulamada **Onayla**
düğmesiyle geçildi; ses ve mikrofon denenmedi.

| Adım | Sonuç | Ne görüldü |
|---|---|---|
| A0 dokunmadan liste gelmemeli | **Geçti** | Liste gelmedi |
| A1 üç window heat | **Geçti** | Her komut yalnız kendi değerini 0→10 yaptı; Preflight gelmedi |
| A2 dördüncü window heat | **Geçti** | **Preflight 3 sn sonra kendiliğinden okundu** (00:58:33) |
| A9 Preflight tamam + APU | **Geçti** | **Before start kendiliğinden okundu** (01:06:12). APU anahtarı 10/20 ve devir 12→100 doğru okundu |
| A7 IRS (yalnız IRS 1) | **Geçti** | 0 / 10 / 20 okundu |
| A4 anti collision | **KALDI** | iFly anahtarı 10 (ON); uygulama **0** |
| A5 kemer ikazı | **KALDI** | iFly anahtarı 10 (AUTO), 20 (ON); uygulama **0** |
| A6 iniş ışıkları | **KALDI olabilir** | iFly anahtarları 10; uygulama **0**. Işığın gerçekten yandığı dışarıdan kontrol edilmedi |
| "Passenger signs" maddesi | **Yanlış uyarı** | Kemer anahtarı açıkken "Telemetri farklı gösteriyor" yazdı |
| A3 park freni, A8 autobrake, A10 flap | Denenmedi | Okunan başlangıç: park freni 1, autobrake 10 (beklenen "0=RTO" ile uyuşmuyor, anlamı bakılmadı) |
| B motorlar, C uçuş | Denenmedi | |

**Düzeltme yolu (onay bekler):** beacon, kemer ve iniş ışığı iFly'da `L:VC_Beacon_Light_SW_VAL`,
`L:VC_Fasten_Belts_SW_VAL` (0 OFF, 10 AUTO, 20 ON), `L:VC_Landing_Light_1/2_SW_VAL` değerlerinden okunabilir; bu dört
değerin anahtarla değiştiği bu testte görüldü.

## İniş takımı hatasının nedeni (uygulama tarafı)
Aynı anda, takım aşağıda: `GEAR TOTAL PCT EXTENDED` "percent over 100" birimiyle **0,01** (uygulamanın okuması),
"percent" ve "number" birimleriyle sırasıyla **1** ve **0,01**; `GEAR LEFT/RIGHT/CENTER POSITION` ("percent over 100")
**1, 1, 1**. PMDG'de de 0,01 okunmuştu. `MsfsSource.cs` ve `std.gearExtended` eşlemesi olan profiller bu birimi
kullanıyor; "takım aşağı > 0,98" şartı bu yüzden sağlanamıyor. Takım **hareket ederken** hangi birimin ne verdiği
denenmedi. Fenix ve FSLabs'te ölçülmedi; Tandır'ın "landing no blue" uyarısıyla uyumlu güçlü bir adaydır, kanıtı değil.

## Bölüm A: yerde, motorlar kapalı
| # | Yapılacak | Okunan | Beklenen / not edilecek | Sonuç |
|---|---|---|---|---|
| A0 | iFly MAX 8, park yeri, cold & dark | profil `ifly-737max` | Dokunmadan Preflight gelmemeli. Anahtarların başlangıç ham değerleri | |
| A1 | Window heat 1, 2, 3 sırayla ON (10'ar sn) | `b737.windowHeat1..4` | Her anahtar yalnız kendi değerini değiştiriyor mu; Preflight gelmemeli | |
| A2 | Window heat 4 ON, 10 sn | aynı | Preflight bir kez gelmeli | |
| A3 | Park freni | `b737.parkBrake` | İki yönde | |
| A4 | Anti collision | `b737.beacon` | İki yönde | |
| A5 | Kemer ikazı OFF/AUTO/ON | `b737.signs` | AUTO'daki değer | |
| A6 | İniş ışıkları | `b737.landingLight` | | |
| A7 | IRS OFF → NAV → OFF | `b737.irs1`, `b737.irs2` | Ham değerler (beklenen 0/10/20/30; doğrulanmadı) | |
| A8 | Autobrake tüm kademeler | `b737.autoBrake` | RTO ve OFF'un ham değeri. RTO'nun 0 okunması bekleniyor | |
| A9 | Preflight'ı tamamla, APU ON/START | `b737.apuSwitch`, `b737.apuRpm` | Before start gelmeli | |
| A10 | Flap kademeleri | `b737.flaps` | İndeks sırası | |

## Bölüm B: motorlar
| # | Yapılacak | Beklenen | Sonuç |
|---|---|---|---|
| B1 | İki motoru çalıştır | `eng*Running` hangi anda 1 | |
| B2 | Duruyorken flap indir | Before taxi gelmeli | |

## Bölüm C: uçuş parçaları
PMDG föyündeki C ile aynı liste. iFly'da fark: **Secure**, Shutdown tamamlanıp iki IRS OFF olunca gelmeli.

## 29.11.2026 düzeltme (canlıda henüz denenmedi)
Beacon, kemer ikazı ve sol iniş ışığı artık `L:VC_Beacon_Light_SW_VAL`, `L:VC_Fasten_Belts_SW_VAL` ve
`L:VC_Landing_Light_1_SW_VAL` değerlerinden okunuyor (profildeki `map`). Kemer AUTO konumu “okunmadı” sayılır.

### 30.11.2026 · iFly yaklaşma hazırlığı

SolKoltuk pilot kaydında (F:\Claude\SolKoltuk\kayitlar\ifly_145116.csv) yaklaşma ve pas geçme evreleri var. Touchdown, taksiye dönüş ve park yok. CheckerenList kaydı ayrı tutuluyor ve kalkış sonrası tırmanışta bitiyor.

Yaklaşma kademesi düzeltmesi, SolKoltuk ana dosyasına yazma erişimi olmadığı için F:\workspace\CheckerenList-iFly-20261130 altında derlendi. Eşleme: detent 3 → flap 5, detent 4 → flap 10, detent 5 → flap 15. Hedef dönüşümü 2 → detent 4 ve 3 → detent 5. Kalkış burun komutu ve reddetme korumaları değişmedi. MSFS penceresine erişilemediği için yeni canlı kayıt oluşmadı. iFly'ın üç sinyal eşlemesi 0.4.5 paketinde kaynakla eşleşiyor.

### 30.11.2026 · 0.5.0 iFly yer, uçuş, pas geçme ve tam kapanış doğrulaması (12/12 liste)

MSFS 2024, `iFly 737-MAX8 Turkish TC-LCD (178Seat)`, LTFJ `208A → 06L kalkış → Marmara turu → 06R pas geçme ve iniş → tam kapanış`. Yer hazırlığı, GSX geri itme, motor çalıştırma, taksi ve tam uçuş/varış/kapanış zinciri `0.5.0` paketiyle ayrı yalıtılmış `--data-dir` klasörlerinde canlı doğrulandı:

| Liste | Tetik kaydı | Madde / doğrulama kanıtı |
| --- | --- | --- |
| 1. Preflight | `20:54:33`, dört window heat açılınca (`b737.windowHeat1..4 = 10`) | 9 madde `ReadAloud`, `Mismatch = 0` |
| 2. Before start | `20:55:19`, `Preflight` tamam + APU `%100` (`b737.apuSwitch = 10`, `b737.apuRpm = 100`) | 10 madde `ReadAloud`, `b737.signs = 1` ve `b737.beacon = 1` doğrulandı |
| 3. Before taxi | `21:00:41`, iki motor çalışırken ve flap seçilince (`b737.flaps = 3`, `gs < 1`) | 12 madde `ReadAloud`, MAX `start_switches_taxi -> Continuous` ve `b737.autoBrake = 0` (`RTO`) |
| 4. Before takeoff | `21:46:47`, `208A` geri itme (`Parked → Pushback → Parked`) ve taksi başlangıcında (`Taxi`) | `Taxi` safhasında 2 sn tutma ile tetiklendi |
| 5. After takeoff | `22:42:02`, `06L` kalkışı sonrası takım yukarı (`b737.gearLever = 0`) ve flap `0` (`Climb`) | 5 madde `ReadAloud`, MAX `gear_up -> Up` guard ve `start_switches_climb` uyarlaması (`Mismatch = 0`) |
| 6. Descent | `22:47:02`, `7.200 ft` düz uçuştan Marmara rüzgâr altında `Climb → Descent` geçişinde | 5 madde `ReadAloud` (`Mismatch = 0`) |
| 7. Approach | `22:47:43` (`Descent` bitimini bekleyip sırayla) ve pas geçme sonrası `23:06:50` (`rearmOnGoAround`) | İki kez 1 madde `ReadAloud` (`Mismatch = 0`) |
| 8. Landing | `22:52:40` ve pas geçme sonrası `23:06:58`, son yaklaşmada takım açılınca (`b737.gearLever = 1`) | İki kez 4 madde `ReadAloud`, MAX `Continuous` ve `b737.gearLever=1, std.gearExtended=1` (`Mismatch = 0`) |
| 9. After landing | `23:12:11`, `06R` teker koymadan (`23:11:08`) 60 sn sonra (`Landing → AfterLanding`, duruşta) | 2 madde `ReadAloud` (`Mismatch = 0`) |
| 10. Shutdown | `23:14:41`, APU devredeyken iki motor kesilip `AfterLanding → Parked` (`NewLeg`) geçişinde | 13 madde `ReadAloud`, `b737.parkBrake=1`, `b737.signs=0`, `b737.irs1/2=20`, `b737.landingLight=0`, `b737.beacon=0` (`Mismatch = 0`) |
| 11. Secure | `23:16:46`, `Shutdown` tamamlanıp her iki IRS `OFF` (`b737.irs1 = 0`, `b737.irs2 = 0`) yapılınca | 4 madde `ReadAloud`, `irs_off` `b737.irs1=0, b737.irs2=0` doğrulandı (`Mismatch = 0`) |
| 12. Electrical power down | `23:17:08`, `Secure` tamamlandıktan 5 sn sonra (`Parked`, `afterCompleted = true`) | 4 madde `ReadAloud` (`Mismatch = 0`) |

- **Özel safha geçişleri (`error.log` içinde canlı doğrulandı):**
  - `RunwayStart`: `06L` pist başında iki motor çalışır durumda oturum açıldığında (`22:39:09`) `EngineStart -> EngineStart (RunwayStart)` algılandı ve kalkış öncesi 4 liste yanlış tetiklenmeden bastırıldı.
  - `GoAround` ve `rearmOnGoAround`: İlk kısa son yaklaşmada (`22:56:22`) pas geçildiğinde `22:56:33` itibarıyla `Approach -> Climb (GoAround)` algılandı; `Approach` (`23:06:50`) ve `Landing` (`23:06:58`) ikinci turda kendiliğinden yeniden kurularak okundu.
  - `NewLeg`: İniş ve duruş sonrasında her iki motor kapatıldığında (`23:14:33`) `AfterLanding -> Parked (NewLeg)` üretildi ve post-flight zinciri (`Shutdown → Secure → Electrical power down`) kesintisiz tamamlandı (`43/43` uçuş/varış/kapanış maddesinde `Mismatch = 0`).
- **Sinyal okumaları (canlı doğrulandı):** Kemer OFF/AUTO/ON ham `0/10/20` → uygulama `0/okunamadı/1`; beacon ve sol iniş ışığı ham `0/10` → uygulama `0/1`; IRS seçicileri `0 (OFF) / 10 (ALIGN) / 20 (NAV) / 30 (ATT)`; autobrake `0 (RTO) / 10 (OFF) / 20..50 (1..MAX)`; iniş takımı `b737.gearLever = 0/1` ve aşağıdayken `std.gearExtended = 1` (`percent` birimiyle 0,01 hatası giderildi).
- Paketin `a_up.wav` kaydı, iFly MAX `After takeoff` takım kolu maddesinin sözlüğünde çevrimdışı olarak `up` (`1,00`) tanındı ve kabul edildi. [MAX kayıt testi](../kanit/0.5/devralma/max-up-nav.log)
- İlk denemede GSX, MSFS 2024 EFB üzerinden açıldı; `208A` park yerinden geri itme (`Parked → Pushback → Parked`), `BUS TRANSFER` AUTO + APU GEN ile iki pnömatik hattın beslenmesi, Motor 2 (`21:39:38`) ve Motor 1 (`21:42:39`) GRD marşı, `06L` pist başına taksi, tam uçuş ve `06R` inişi (`-664 ft/dk`, `G 0,94`, merkez hattından `10 m`) tamamlandı. (`Mode = 3` Yalnız oku kullanıldığından fiziksel hoparlör duyumu ve canlı mikrofon PTT ayrı kullanıcı doğrulamasıdır.)

- [Yalıtılmış ilk yer günlüğü](../kanit/0.5/canli-ifly-data/ucus-gunlugu.txt)
- [Devralma ve taksi günlüğü](../kanit/0.5/devralma/data/ucus-gunlugu.txt)
- [Uçuş, pas geçme, iniş ve kapanış günlüğü](../kanit/0.5/canli-ifly-ucus/ucus-gunlugu.txt) · [Safha olayları günlüğü](../kanit/0.5/canli-ifly-ucus/error.log)
- [Uçuş ve kapanış madde geçmişi (43 satır, 0 uyuşmazlık)](../kanit/0.5/canli-ifly-ucus/history/2026-11-30.jsonl)
- [Ham SimConnect yer kaydı](kayitlar/kayit_2026-11-30_205117.csv) · [Ham SimConnect uçuş/kapanış kaydı](kayitlar/kayit_2026-11-30_223857.csv)
- [Taksi kaydı](kayitlar/taksi_214631.csv) · [Test pilotu uçuş/iniş kaydı](kayitlar/ifly_224038.csv)
