# Canlı sim denemesini nasıl yapacağım: araştırma ve plan (29.11.2026)

Görüş verenler: **Opus** ve **GPT-6.2 Astra** (ayrı ayrı). Gemini'ye de soruldu. İnternette araştırıldı, kurulu dosyalara bakıldı.
Sim açılmadı, ekran kullanılmadı, uygulama kodu değişmedi. Aşağıdakilerin **hiçbiri canlı denenmedi**.
Ham dosyalar: `docs\inceleme_2026-11-29_simtest\`.

## Kısa cevap
- **Yerde (park alanında) test büyük olasılıkla yapılabilir.** Listelerin ilk kısmı burada.
- **Taksi, kalkış ve inişi bana güvenme.** O kısımda sen uçurursun, ya da sim havada başlatılır ve o parçalar tek tek denenir. Autoland denenebilir, garanti değil.
- **Ses, mikrofon ve senin uçuş temponu deneyemem.**

## Bilgisayarında bulunanlar
| | Durum |
|---|---|
| PMDG 737-800 | Kurulu. Veri yayını zaten açık (`EnableDataBroadcast=1`). Resmi SDK dosyaları kurulu: hem okuma alanları hem düğme komutları tanımlı |
| iFly 737 MAX 8 | Kurulu. Uygulama anahtarların çoğunu doğrudan okuyor. Kurulu pakette SDK başlığı bulunmadı (Opus) |
| Fenix A319/320/321 | Kurulu. Anahtarlar `L:` değişkeni olarak tutuluyor; SimConnect bunları dışarıdan okuyup yazabiliyor (MSFS belgesi) |
| Ekran | 3 ekran; ana ekran 4K |

## Uçmadan önce görülen olası hata (PMDG)
PMDG profilinde dört window heat anahtarı **aynı tek standart değerden** okunuyor; Preflight ise dördünün de açık olmasını istiyor. İki ihtimal var:
- Bu değer PMDG'de hiç değişmiyorsa Preflight hiç kendiliğinden gelmez ve ona bağlı Before start da gelmez.
- Değer tek anahtarla değişiyorsa Preflight tek anahtarla gelir.

Her iki durumda da uygulama dört anahtarı ayrı ayrı göremez. Bu, dosyalardan kesin. Hangisinin olacağı canlıda belli olur. Çözüm büyük olasılıkla PMDG SDK'sından okumak (ayrı iş, onayın gerekir).

## Üç yöntem
| Yöntem | Ne yapar | Artı | Eksi |
|---|---|---|---|
| 1. Yalnız ekran + fare | Menü ve kokpit düğmesine tıklarım | Pilotun yaptığının aynısı | Yavaş; 3D kokpitte ıskalayabilirim; simin tıklamamı kabul ettiği henüz denenmedi |
| 2. Ayrı okuma aracı | Değerleri saniyede birkaç kez kaydeder; sime **yazmaz** | Hangi değerin ne zaman değiştiği kanıtlanır | Önce yazmam gerekir |
| 3. Ayrı kumanda aracı | Düğmeleri programla oynatır (PMDG komutu, Fenix `L:` değişkeni) | Hızlı ve isabetli | Sime **yazar**; ayrıca onayın gerekir |

**Önerim:** 2 + 1 ile başlamak. Her düğme türünü en az bir kez gerçekten tıklamak. 3'ü yalnız tıklama yetmezse ve sen onay verirsen kullanmak. Uygulamanın kendisi her durumda salt-okur kalır.

## Hangi Boeing
Astra: PMDG ile başla, sonra Fenix. Opus: PMDG'de önce gözlem, sonra tam yer akışı için iFly.
**Önerim:** önce **PMDG 737-800** (resmi SDK olduğu için uygulamanın okuduklarını gerçek değerle karşılaştırabiliriz), sonra **iFly** ile yerdeki liste zinciri, en son **Fenix**.

## Neyi nasıl deneriz
| Bölüm | Listeler | Nasıl |
|---|---|---|
| Park, cold & dark | Preflight, Before start, Before taxi | Ben deneyebilirim |
| Taksi, kalkış | Before takeoff, After takeoff | Sen uçurursun; ya da havada başlatıp yalnız After takeoff |
| Tırmanıştan yaklaşmaya | Descent, Approach, Landing | Uçağın otopilotu; havada başlangıç mümkünse. Takım zaten açık başlarsa Landing denenemez |
| İniş ve sonrası | After landing, Shutdown, Secure | Kesintisiz zinciri kanıtlamak için aynı uçuşun devamı gerekir: sen indirirsin ya da autoland denenir |

Slew ya da hızlandırılmış sim ile görülen hiçbir şeye "doğrulandı" denmez.

## Başlamadan önce (senden)
MSFS açılınca kendiliğinden başlayacak şekilde kayıtlı olanlar arasında **IVAO istemcisi, ActiveSky, Ultra Turbulence Live, GSX, FSUIPC7, ChasePlane, AutoFPS, FSRealistic** var. Test sırasında:
- IVAO **bağlanmamalı** (yanlışlıkla ağda uçuş görünmesin).
- Hava, türbülans ve GSX kapalı olmalı.
- ChasePlane kamerayı oynatabilir; kapalı olması iyi (tahmin).
- Joystick ve diğer kumandalara dokunulmamalı.

Başlangıç kaydını ve oyun ayarlarını ben değiştirmem. Kayıtta CheckerenList **0.4.0** klasörü yazıyor; teste başlamadan hangi sürümün açıldığını kontrol ederim.
Test süresince ekran, fare ve klavye bende olur.

## İlk deneme (yaklaşık 30 dk, PMDG 737-800)
| Süre | Adım | Başarılı sayılır |
|---|---|---|
| Önce | Okuma aracını yazarım (sim gerekmez) | Derlenir; sim yokken sessizce bekler |
| 0–8 | Sim'i açar, Free Flight'ta parkta cold & dark yüklerim; menü ve kokpit tıklamasını denerim | Tek tıklama tek tepki veriyor |
| 8–13 | CheckerenList bağlantısı, sürüm ve profil | Tek uygulama açık, profil `pmdg-737` |
| 13–23 | Gereken elektriği verip dört window heat'i sırayla açarım; her adımda bekler, PMDG verisiyle uygulamanın okuduğunu yan yana kaydederim | Her anahtarın etkisi iki kaynakta da görülür ya da farkı yazılır |
| 23–30 | Günlükle zamanları karşılaştırır, anahtarları geri alırım | Preflight'ın ne zaman geldiği ya da gelmediği belli |

Süreler tahmindir; sim'in yüklenmesi uzayabilir. İlk 8 dakikada tıklama çalışmazsa durup sana söylerim.

## Programla yazılan değer neyi kanıtlar
- Pilotun bastığı düğmeyle aynı davrandığı ancak aynı düğme bir kez gerçekten tıklanıp karşılaştırılınca söylenebilir.
- Opus'a göre PMDG komutları tıklamanın kendisini taklit eder; Astra bir değişkene yazabilmenin düğmeye basmakla aynı olduğunu göstermediğini vurguluyor. Temkinli olan esas alınmalı.
- Günlükte listenin açılması, sesin duyulduğunu ya da cevabın tanındığını göstermez.

## Görüşlerin güvenilirliği
- **Opus ve Astra:** PMDG window heat sorununu proje dosyasından kontrol ettim, doğru. Diğer iddiaların her birini doğrulamadım. Astra SDK başlığına erişemedi; Opus ve ben okuduk.
- **Gemini:** Cevabı geldi, web araması hata verdi. Günlükte olmayan bir satır biçimi tarif ediyor ve Fenix için MobiFlight/FSUIPC'yi şart sayıyor; MSFS belgesine göre SimConnect `L:` değişkenini doğrudan okuyabiliyor (Fenix'te denenmedi). Yalnız yan görüş sayıldı.

## Kaynaklar
- [MSFS 2024: SimConnect ile L: değişkeni](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/events-and-data/simconnect_addtodatadefinition/)
- [MSFS 2024: SimConnect Input Events](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/inputevents/input-events/)
- [Microsoft: SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)
- [Forum: MSFS'e programla tuş gönderme](https://forums.flightsimulator.com/t/can-i-send-key-commands-to-msfs-2020-not-using-the-sdk/711758) (kullanıcı anlatımı, MSFS 2020)
- Yerel: `PMDG_NG3_SDK.h` ve `PMDG_737_MSFS_SDK.pdf` (PDF açılmadı), `EXE.xml`, `profiles\pmdg-737.json`, `profiles\checklists\b737.json`
