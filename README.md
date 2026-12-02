<div align="center">

<img src="assets/wordmark.svg" alt="CheckerenList" width="380">

### 🇬🇧 A free co-pilot that reads your flight sim checklists · 🇹🇷 Uçuş simülatörü için ücretsiz yardımcı pilot

![Version](https://img.shields.io/badge/version-0.6.9-00E5FF?style=for-the-badge&labelColor=0A0E17)
![Windows](https://img.shields.io/badge/Windows-10%2F11_x64-0A0E17?style=for-the-badge&logo=windows&logoColor=00E5FF)
![MSFS](https://img.shields.io/badge/MSFS-2020_%7C_2024-1E293B?style=for-the-badge)
![X-Plane](https://img.shields.io/badge/X--Plane-12-1E293B?style=for-the-badge)
![Offline](https://img.shields.io/badge/offline-no_internet_needed-22C55E?style=for-the-badge)
![Read only](https://img.shields.io/badge/read--only-never_writes_to_the_sim-22C55E?style=for-the-badge)
![License](https://img.shields.io/badge/license-GPL--3.0-blue?style=for-the-badge)

**🇬🇧 [English](#-english) · 🇹🇷 [Türkçe](#-türkçe)**

</div>

---

<div align="center">
<img src="docs/images/checklist.png" alt="CheckerenList checklist screen / Checklist ekranı" width="860">
<br><sub>The checklist screen. / Checklist ekranı. (Screenshot from an older version / eski sürümden ekran görüntüsü.)</sub>
</div>

---

# 🇬🇧 English

## What is it?

You fly a plane in **Microsoft Flight Simulator** or **X-Plane**. Before start, before takeoff, before landing, real pilots run checklists. **CheckerenList does this with you, like a co-pilot sitting next to you.**

1. It **watches the sim** and knows what you are doing (parked, taxiing, taking off, landing…).
2. At the right moment it **starts the right checklist** for your aircraft and **reads each item aloud**.
3. It **checks the cockpit by itself** (for example, "Beacon: ON?") and tells you if something is wrong.
4. If it cannot check an item, **you confirm** by voice, key, or button.

That is all. It never flies the plane and never changes anything in the sim.

## What do I need?

- Windows 10 or 11 (64-bit)
- MSFS 2020 / 2024, or X-Plane 12 (you can also try it **without any sim**, see below)
- A microphone is optional (only for voice commands)
- No internet, no account, no API key

## Install in 1 minute

1. Download `CheckerenList-0.6.9.rar` from the **Releases** page and extract it **completely** (WinRAR or 7-Zip).
2. Open the folder and run **`CheckerenList.exe`**. Keep all the files together.
3. Windows may warn "unknown publisher" because the app is not code-signed yet. Click **More info → Run anyway** (see the file check below).
4. Start your sim. The app finds your aircraft by itself.

**Try it without a sim:** open the **Örnek veri / Sample data** tab → `fenix-yer-akisi` → **Start**.

## Good to know

- **Safe:** it only reads from the sim. It never sends commands or writes data.
- **Languages:** the app screen is available in Turkish and English (Settings → Language). The co-pilot **speaks and understands English only** for now.
- **Aircraft:** Airbus A320 family (Fenix, FlyByWire, iniBuilds, FSLabs, ToLiss), A330, A350, Boeing 737 (PMDG, iFly), Boeing 777 (PMDG). Other aircraft use a simple "you confirm each item" checklist. Details: [compatibility notes](docs/UYUMLULUK.md).
- **Voice:** hold your push-to-talk key and say, for example, *"after start checklist"*. You can also just click ✓ on screen.
- **Free and open source** under GPL-3.0.

### 🛡️ Windows warning and file check

The app is **not code-signed yet** (certificates are paid), so Windows SmartScreen or an antivirus may show a warning. That happens with any unsigned program. The source code is public in this repository. To check your download, compare its hash with the `.sha256` file published next to it:

```powershell
Get-FileHash .\CheckerenList-0.6.9.rar -Algorithm SHA256
```

If the values are **different**, do not run the file.

➡️ Want the details? Everything below is in Turkish. Key docs: [compatibility](docs/UYUMLULUK.md), [architecture](docs/MIMARI.md), [aircraft inventory](docs/ENVANTER.md).

---

# 🇹🇷 Türkçe

## Nedir?

**Microsoft Flight Simulator** ya da **X-Plane** ile uçuyorsun. Gerçek pilotlar kalkıştan, inişten önce checklist okur. **CheckerenList bunu yanında oturan bir yardımcı pilot gibi seninle birlikte yapar.**

1. **Simülatörü izler** ve ne yaptığını anlar (park, taksi, kalkış, iniş…).
2. Doğru anda uçağına uygun **checklisti başlatır** ve her maddeyi **sesli okur**.
3. Kokpite **kendisi bakıp doğrular** (örneğin "Beacon: ON mu?"), yanlış bir şey varsa söyler.
4. Bir maddeyi kendisi kontrol edemiyorsa **sen onaylarsın**: sesle, tuşla ya da düğmeyle.

Bu kadar. Uçağı uçurmaz, simülatörde hiçbir şeyi değiştirmez.

> [!IMPORTANT]
> Uygulama simülatöre **hiçbir şey yazmaz** (SimConnect olayı veya DataRef yazımı yok). Yalnız okur, yalnız simülasyon içindir. Gerçek uçuşta kullanılmaz.

## Neler gerekir?

- Windows 10 veya 11 (64 bit)
- MSFS 2020 / 2024 ya da X-Plane 12 (aşağıdaki yolla **simülatör olmadan da** deneyebilirsin)
- Mikrofon isteğe bağlıdır (yalnız sesli komut için)
- İnternet, hesap veya API anahtarı gerekmez
## 🚀 Hızlı başlangıç (1 dakika)

1. `CheckerenList-0.6.9.rar` arşivini **tamamen** çıkar. (Arşiv boyutu nedeniyle depoda yoktur, sürüm olarak dağıtılır.)
2. `CheckerenList-0.6.9\CheckerenList.exe` dosyasını çalıştır. Klasörün içeriğini birlikte tut.
3. Uygulama imzasız olduğu için Windows "bilinmeyen yayımcı" uyarısı verebilir: **Ek bilgi → Yine de çalıştır**.
4. **Ayarlar**'dan mikrofonunu seç ve bir **bas-konuş** tuşu ata.
5. Simülatörü aç. Uçak klasöründen tanınır ve profil kendiliğinden seçilir.

**Simülatör olmadan denemek için:** `Örnek veri` sekmesi → `fenix-yer-akisi` → **Başlat**. Teklif çıkınca **Başlat**'a bas.

Paket .NET 10 çalışma zamanını, tüm uçak profillerini, Vosk ses tanıma modelini ve 222 Eren ses kaydını içerir. Ayrı bir kurulum gerekmez. Ayrıntılı kullanım: [Kılavuz (PDF)](docs/CheckerenList_Kilavuz.pdf).

### 🛡️ Windows uyarısı ve dosya doğrulama

CheckerenList henüz **kod imzalı değildir** (imza sertifikası ücretlidir). Bu yüzden Windows SmartScreen ilk açılışta "Windows bilgisayarınızı korudu" ya da "bilinmeyen yayımcı" uyarısı verebilir, bazı antivirüsler yanlış alarm üretebilir. Bu, imzasız her programda görülür ve programın zararlı olduğu anlamına gelmez. Kaynak kod bu depoda açıktır.

İndirdiğin arşivin bozulmadığını ve bizim yayınladığımız dosya olduğunu şöyle doğrularsın. Arşivle birlikte yayınlanan `.sha256` dosyasındaki değeri karşılaştır:

```powershell
Get-FileHash .\CheckerenList-0.6.9.rar -Algorithm SHA256
```

Çıkan değer `CheckerenList-0.6.9.rar.sha256` içindekiyle **aynı değilse** dosyayı çalıştırma. Açarken: **Ek bilgi → Yine de çalıştır**.
## ✨ Özellikler

| | Özellik | Ne yapar |
|---|---|---|
| ✅ | **Otomatik checklist başlatma** | Uçuş evresi, telemetri ve bekleme süresine göre listeyi doğru anda önerir ya da başlatır |
| 🎯 | **Telemetriyle doğrulama** | Taze (≤3 sn) ve kararlı (≥2 sn) okumayla maddeyi kendiliğinden onaylar. Emin olmadığında sormadan geçmez |
| 🗣️ | **Sesli komut** | Bas-konuş ile "after start checklist", "checked", "set" gibi İngilizce komutlar. Çevrimdışı Vosk tanıma |
| 🎧 | **Gerçek ses kayıtları** | Yardımcı pilot Eren'in kayıtlarıyla konuşur. Kayıt yoksa yerel Windows sesine geçer. Kokpit interkomu / Bose kulaklık efekti |
| 📋 | **Checklist kartı** | Uçağın tüm listeleri ve cevapları kâğıt kart gibi tek sayfada, söylenebilecek sözlerle |
| 🔬 | **Sinyal testi** | Her eklenti değişkenini canlı simde doğrulayıp güvenilir işaretlersin. Doğrulanmamış eşleme maddeyi kendiliğinden kapatmaz |
| 📓 | **Uçuş kayıtları ve iniş karnesi** | 7 bileşenli `/100` iniş puanı, yaklaşma grafiği, rota izi, Checklist Karnesi. PilotPing içe aktarma ve CSV dışa aktarma |
| 🛫 | **SimBrief OFP** | Blok yakıt, kalkış flapı, V1/VR/V2 ve geçiş irtifasını kokpit verisiyle karşılaştırır. 10 dakikada bir yenilenir |
| 🔁 | **Otomatik yeni bacak** | Yakıt ikmali, yeni OFP veya kemer/beacon/pushback sinyaliyle ikinci bacağı kendiliğinden kurar |
| 📡 | **ATC dinleme** | vPilot, xPilot, TrackAudio, BeyondATC, SayIntentions vb. konuşurken checklisti sessizce bekletir |
| 📱 | **Mobil Checklist** | QR kodu okut, telefon veya tabletten canlı checklisti dokunmatik kullan |
| 🖥️ | **Bildirim ve mini panel** | Seçilen monitörde, odak almayan, tıklamaları geçiren bildirim kartı ve her zaman üstte mini panel |
| 🧩 | **Özel profil düzenleyici** | Kendi uçağın ve kuralların için profil yaz ya da düzenle. Hatalı profil yüklenmez, nedeni gösterilir |
| 🛡️ | **PMDG SDK denetimi** | 737/777 veri yayını kapalıysa tek tıkla, `.bak` yedeğiyle açar |
| 🔒 | **Gizlilik** | Ses kaydedilmez. Veriler yerelde kalır. SimBrief ID varsayılan olarak maskelenir |

<div align="center">
<img src="docs/images/sinyal-testi.png" alt="Sinyal testi ekranı" width="860">
<br><sub>Sinyal testi. Eklenti değişkenleri canlı değerleriyle listelenir, doğruladığın eşleme saklanır. (Eski sürüme ait ekran görüntüsü.)</sub>
</div>

## ✈️ Desteklenen uçaklar

Uçak, klasör adından tanınır. Boyama adı önemli değildir. Özel profili olmayan uçakta genel (yalnız pilot onaylı) checklist seçilir.

| Aile | Özel profil | Checklist içeriği |
|---|---|---|
| **Airbus A320 ailesi** | Fenix A319/A320/A321, FlyByWire A32NX, iniBuilds A320neo/A321, FSLabs A321neo, ToLiss A321 (X-Plane) | `a32x.json`: 11 liste, 40 madde |
| **Airbus A330** | iniBuilds A330, Headwind A330neo | profil ve sinyal eşlemesi |
| **Airbus A350** | iniBuilds A350-900/1000 | `a350.json`: MFD `C/L MENU` sıralaması |
| **Boeing 737** | PMDG 737 NG, iFly 737 MAX | `b737.json`: 12 bölüm, 72 madde |
| **Boeing 777** | PMDG 777 ailesi | `b777.json`: 10 normal checklist, ECL takibi |
| **Diğer** | A340, A380X, A400M, 787-9 (HorizonSim), Laminar 737-800 vb. | genel, pilot onaylı |

Hangi uçakta neyin **canlı doğrulandığı** [uyumluluk matrisinde](docs/UYUMLULUK.md), yüklü uçaklar [envanterde](docs/ENVANTER.md).

> [!NOTE]
> Checklist içerikleri üçüncü taraf belgelerden hazırlanmıştır (A32F, THY B737 NG Normal Checklist). Herkese açık dağıtımdan önce kullanım izni gerekir.

## 🎙️ Sesli kullanım

**Konuşma tuşunu basılı tut, checklistin adını + "checklist" söyle, bırak.**

```text
cockpit preparation checklist   before start checklist       after start checklist
taxi checklist                  departure change checklist   line up checklist
approach checklist              landing checklist            after landing checklist
parking checklist               securing checklist
```

- Başka bir checklist açıksa o bırakılır, söylediğin başlar.
- Tuşa basınca yardımcı pilot susar. Aynı tuşla cevap ve komutlar da söylenebilir (`tekrarla`, `bekle`, `devam et`, `geri al`, `atla`).
- Birden çok cevaplı maddelerde (park freni, flap, TCAS, auto brake…) **cevabın kendisi** söylenir, "checked" geçmez.
- Mikrofon sim bağlıyken açık kalır ama ses yalnız tuş basılıyken işlenir ve **kaydedilmez**.
- Şimdilik yalnız **İngilizce** cevap ve komutlar tanınır.
- Mikrofon kullanmak istemezsen ekrandaki ✓, mini panel veya atadığın **Onayla** tuşu/joystick düğmesi yeter.

## 🧭 Çalışma modları

| Mod | Ne yapar |
|---|---|
| **Otomatik yardımcı pilot** | Soruyu okur, doğrulanmış eşlemeden uygun değeri görürse cevabı söyleyip ilerler. Okunamıyorsa onay ister |
| **Sesli karşılıklı** | Pilotun cevabını bekler (bas-konuş) |
| **Manuel** | Ekrandan veya klavye tuşuyla tikle |
| **Yalnız oku** | Soru ve cevap okunur. Geçmişe "okundu" yazılır, "doğrulandı" yazılmaz |

Güvenilir telemetri "uymuyor" derken onaylarsan uygulama bir kez uyarır. İkinci onay kabul edilir ve geçmişte "telemetri uyuşmadı" diye işaretlenir.

## 🏗️ Mimari

```mermaid
flowchart LR
    subgraph SIM["Simülatör (yalnız okuma)"]
        MSFS["MSFS 2020/2024<br/>SimConnect"]
        XP["X-Plane 12<br/>Web API"]
        REP["Örnek veri<br/>(replay)"]
    end
    subgraph SIMDLL["CheckerenList.Sim"]
        SRC["MsfsSource · XPlaneSource · ReplaySource"]
    end
    subgraph CORE["CheckerenList.Core"]
        PH["Uçuş evresi"] --> TRG["Tetikleme + zamanlama"]
        TRG --> SES["Checklist oturumu<br/>durum makinesi"]
        PRF["profiles/*.json"] --> SES
    end
    subgraph APP["CheckerenList.App (WPF)"]
        UI["Ana ekran · Mini panel · Bildirim"]
        VOX["Vosk ses tanıma"]
        TTS["Eren kayıtları + Windows sesi"]
    end
    MSFS --> SRC
    XP --> SRC
    REP --> SRC
    SRC --> PH
    SES --> UI
    VOX --> SES
    SES --> TTS
```

| Katman | Görev |
|---|---|
| `src/CheckerenList.Core` | UI ve sim bağımsız mantık: telemetri modeli, uçuş evresi, tetikleme, doğrulama, checklist durum makinesi, profil eşleme |
| `src/CheckerenList.Sim` | `MsfsSource` (yerel x64 SimConnect), `XPlaneSource`, `ReplaySource` |
| `src/CheckerenList.App` | WPF arayüz, ses (TTS + kayıtlar), ses tanıma, kısayollar, joystick, mobil sunucu |
| `profiles/` | Uçağa özel, sürümlü checklist ve sinyal eşlemeleri. **Yeni uçak = yeni JSON** |
| `tools/` | Test ve yayın araçları (`SimKayit`, `SimPilot`, `SimKumanda`, `yayinla.ps1`…) |
| `tests/` | Otomatik testler (0.6.9 için 203 test geçti, bkz. [uyumluluk](docs/UYUMLULUK.md)) |

### Yanlış otomatik onaya karşı kurallar

1. Madde yalnız **taze** ve **kararlı** veriyle telemetriden onaylanır.
2. Var olmayan bir LVar 0 döndürebilir. Aynı oturumda 0'dan farklı görülmeden bu değer "okunamıyor" sayılır.
3. `untested` eşleme maddeyi kendiliğinden kapatmaz. Sinyal testinde doğrulanınca güvenilir olur.
4. Duraklatma, slew, kopma ve uçak değişimi sayaçları sıfırlar. Sim hızı 1x değilken telemetri maddeyi kapatmaz.
5. Uygulama simülatöre hiçbir şey yazmaz.
6. `verify` alanı olmayan maddeler yalnız pilot onayıyla kapanır.
7. Onay kaynağı ayrı tutulur: `Telemetry`, `PilotVoice`, `PilotManual`, `ReadOnly`, `Skipped`.

Ayrıntı: [docs/MIMARI.md](docs/MIMARI.md).

## 🧩 Profil yazma

`profiles\*.json` dosyaları checklisti, sinyal eşlemesini, tetikleme koşulunu ve kaynak bilgisini taşır. Kendi dosyanı `%LOCALAPPDATA%\CheckerenList\profiles` içine koy (aynı `id` yerleşiği değiştirir). Ya da **Ayarlar → Checklist profilleri → Özel profil düzenleyicisi**'ni kullan.

```json
{ "id": "beacon", "challenge": "Beacon?", "response": "On",
  "challengeAudio": "q_beacon", "responseAudio": "a_on", "accept": ["on", "açık"],
  "verify": { "signal": "fenix.beacon", "op": "eq", "value": 1 } }
```

`verify` yoksa madde pilot onayı ister. Hatalı profil yüklenmez, nedeni alt çubukta yazar.

## ⚙️ Ayarlar özeti

- **MSFS ile başlatma:** Ayarlar → Başlangıç. Yalnız `CheckerenList` kaydı yönetilir, değişiklikten önce yedek alınır.
- **Tek motor taksi:** Varsayılan kapalı. Açılırsa Airbus After start ve Boeing Before taxi tek motorla ilerleyebilir.
- **Tandır düzeni:** A320 ailesi için ikinci tetik takımı (`timings.tandir`).
- **Bildirim ekranı:** Kartı sürükleyip diğer monitöre bırak. Seçim kaydedilir, ekran kopsa ana ekranda görünür.
- **Joystick:** Bas-konuş, telsiz PTT, Onayla ve Bekle için cihaz başına 128 düğmeye kadar.

## 🛠️ Geliştirme

.NET 10 SDK (`global.json`: 10.0.115 veya güncel 10.0.x) gerekir.

```powershell
# Testleri çalıştır
dotnet run --project tests\CheckerenList.Tests

# Paketi hazırla (self-contained, Windows x64)
pwsh tools\yayinla.ps1
```

```text
CheckerenList/
├─ src/        Core · Sim · App
├─ tests/      otomatik testler
├─ tools/      sim araçları ve yayın betiği
├─ profiles/   uçak profilleri ve checklist içerikleri
├─ recordings/ Eren ses kayıtları (WAV)
├─ assets/     simge, logo
└─ docs/       mimari, uyumluluk, raporlar, ekran görüntüleri
```

Yapay zeka asistanları ve katkıcılar için kurallar: [AGENTS.md](AGENTS.md).

## 🗺️ Yol haritası

- [ ] A330, 777 ve A350 için tam uçuş canlı doğrulaması ([uyumluluk matrisi](docs/UYUMLULUK.md))
- [ ] Fiziksel fareyle monitör sürükleme ve MSFS yeniden başlatmanın birlikte sınanması
- [ ] GitHub sürümleri (Releases) üzerinden yayın dağıtımı
- [ ] Türkçe sesli komut desteği
- [ ] Güncel sürümle yeni ekran görüntüleri

## 📚 Belgeler

| Belge | İçerik |
|---|---|
| [Kılavuz (PDF)](docs/CheckerenList_Kilavuz.pdf) | Ayrıntılı kullanım |
| [Ses kayıt metni (PDF)](docs/CheckerenList_Ses_Kayit_Metni.pdf) | Kayıt için okunacak metin |
| [Mimari](docs/MIMARI.md) | Katmanlar ve kararlar |
| [Uyumluluk matrisi](docs/UYUMLULUK.md) | Sürüm sürüm test kanıtları |
| [İlerleme kaydı](docs/CODEX_ILERLEME.md) | Sürüm sürüm yapılanlar |
| [Eski sürüm notları](docs/SURUM_GECMISI_ESKI_README.md) | v0.3.x – v0.6.x ayrıntılı notlar |
| [A32X tetikleri](docs/A32X_TETIKLER.md) · [737 tetikleri](docs/B737_TETIK_ONERISI.md) | Checklist başlama koşulları |
| [Cevap listesi A32X](docs/CEVAP_LISTESI.md) · [B737](docs/CEVAP_LISTESI_B737.md) | Söylenebilir cevaplar |
| [Ses kayıt akışı](docs/SES_KAYIT.md) | Kendi ses kaydını ekleme |
| [Envanter](docs/ENVANTER.md) | Yüklü uçaklar |

## Teşekkür ve lisans

Geliştirici: **Eren Çevik**. Ses tanıma: [Vosk](https://alphacephei.com/vosk/) (Apache 2.0).

Bu proje **[GNU GPL v3](LICENSE)** ile lisanslıdır. Kodu kullanabilir, değiştirebilir ve paylaşabilirsin. Değiştirilmiş hâlini dağıtırsan kaynak kodunu da aynı lisansla açman gerekir. ecordings/ altındaki ses kayıtları Eren Çevik'e aittir.
