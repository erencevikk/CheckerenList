<div align="center">
  <img src="assets/wordmark.svg" width="360" alt="CheckerenList · Virtual Flight Copilot">

  **A voice checklist copilot for flight simulation**

  **Uçuş simülasyonu için sesli checklist yardımcısı**

  [![Release 0.6.32](https://img.shields.io/github/v/release/erencevikk/CheckerenList?style=flat-square&label=release&color=006b80)](https://github.com/erencevikk/CheckerenList/releases/latest)
  ![Windows 10 and 11 x64](https://img.shields.io/badge/Windows-10%2F11_x64-17263a?style=flat-square)
  ![MSFS 2020 and 2024](https://img.shields.io/badge/MSFS-2020_%26_2024-17263a?style=flat-square)
  ![X-Plane 12](https://img.shields.io/badge/X--Plane-12-17263a?style=flat-square)
  ![261 tests](https://img.shields.io/badge/tests-261-2e7d32?style=flat-square)
  [![Source license GPL-3.0](https://img.shields.io/badge/Source-GPL--3.0-006b80?style=flat-square)](LICENSE)

  **[English](#-english) · [Türkçe](#-türkçe) · [⬇️ Download / İndir](https://github.com/erencevikk/CheckerenList/releases/latest) · [▶️ Video](https://youtu.be/vOq34GsPcb4) · [Illustrated guide / Görsel kılavuz](docs/CheckerenList_Kilavuz.pdf)**
</div>

<div align="center">
  <a href="https://youtu.be/vOq34GsPcb4"><img src="https://img.youtube.com/vi/vOq34GsPcb4/maxresdefault.jpg" width="640" alt="CheckerenList introduction video on YouTube"></a>
  <br><sub>▶️ Tanıtım videosu / Introduction video (Türkçe, YouTube)</sub>
</div>

# 🇬🇧 English

**CheckerenList is a free virtual first officer for your flight simulator.** It reads the normal checklists aloud in a real human voice, listens to your answers and follows the flight phase to open the right checklist at the right moment. It checks cockpit switches through simulator telemetry and asks you to confirm whatever it cannot see. It never flies the aircraft and **never writes anything to the simulator**.

| Requirements | Download |
| --- | --- |
| Windows 10/11 x64. MSFS 2020/2024 or X-Plane 12 for live use (you can also try it without a simulator). 10 UI languages (default: English; Turkish, German, Spanish, French, Portuguese (Brazil), Italian, Polish, Russian, Simplified Chinese). A microphone is optional. No account, no API key. | **0.6.32 public beta:** [`CheckerenList-0.6.32-win-x64.zip`](https://github.com/erencevikk/CheckerenList/releases/tag/v0.6.32) and its SHA-256 file on the Releases page. |

**Aircraft:** Airbus A320 family (Fenix, FlyByWire, iniBuilds, FSLabs, ToLiss), A330 (iniBuilds, Headwind), A350 (iniBuilds), Boeing 737 (PMDG 737 NG, iFly 737 MAX), Boeing 777 (PMDG), Embraer Phenom 300E (FSReborn; new in 0.6.27, not yet tried in the aircraft). Other aircraft get a simple checklist that you confirm item by item.

**VR:** Open **Settings → Advanced → Use in VR** to enable the local kneeboard and copy the `127.0.0.1` VR URL (`?vr=1`) for a large, high-contrast, no-scroll view in **OpenKneeboard** (Web Dashboard), **OVR Toolkit**, or **XSOverlay**. On MSFS 2024, CheckerenList also **offers at startup** to install or update the bundled **CheckerenList** EFB app into the detected Community folder (like an in-game package offer); **Settings → MSFS 2024 EFB tablet app** installs it manually, shows the status and lets you choose another Community folder. Then open CheckerenList from the in-cockpit EFB tablet, including in VR. Voice push-to-talk works in VR as usual *(not yet tested in a VR headset or in the EFB)*.

**Close with MSFS:** When MSFS starts CheckerenList from its `EXE.xml` (`--msfs`), the app checks the process list every 5 seconds regardless of the simulator link and closes itself 10 seconds after both MSFS processes are gone (this also works after a crash on a pause, menu or loading screen). An unreadable process list is treated as unknown and does not count; the count restarts after PC sleep/resume. An X-Plane link blocks closing only while X-Plane really sends data or its process exists. A copy started by hand or by Windows stays open. Turn this off in **Settings → Quick setup → When MSFS closes**.

### Your first checklist

1. **Extract the complete archive** and open `CheckerenList.exe` from the extracted folder. Keep the folder together. The package includes the .NET runtime, the offline voice model, all aircraft profiles and SimConnect.dll. For X-Plane 12, enable the local Web API.
2. **Pick your language & controls** in the **First-run Setup** (10 UI languages; English default) or **Settings**. Assign **Confirm** and **Hold / Resume** (keyboard or joystick). For voice, choose a microphone and a **Push-to-talk** key. Spoken answers are in English (`"start checklist"`, `"start line up checklist"`, `"checked"`). By default (**Relaxed**), anything you say while holding push-to-talk confirms the item, except a refusal or a command; Settings offers **Normal** and **Strict**.
3. **Try it with the simulator closed.** Open **Settings → Practice and silent observation → Open first-flight practice** to test the sound, say **checked**, and try your Confirm input. For a longer demo, open **Example data**, select **fenix-yer-akisi** and start it.
4. **Fly.** Start the simulator. The aircraft is recognised from its folder and the profile is selected automatically.

> [!NOTE]
> From a cold and dark start, the first checklist waits **7 minutes** so it does not interrupt your cockpit flow: 737 and 777 Preflight after the window heat switches (777: plus ADIRU and seat belts), Airbus Cockpit preparation after the seat belts. Ready earlier? Open it by name, e.g. say "preflight checklist".

![Before Start checklist with the current challenge, accepted responses and Confirm button](docs/images/checklist.png)

*The main checklist window using Fenix example data. The app version is in the footer.*

> [!IMPORTANT]
> For flight simulation only. The executable is **not code-signed**, so Windows SmartScreen may warn you (**More info → Run anyway**). Check your download first:
> ```powershell
> Get-FileHash .\CheckerenList-0.6.32-win-x64.zip -Algorithm SHA256
> ```
> If the value differs from `CheckerenList-0.6.32-win-x64.sha256.txt` on the Releases page, do not run it.

➡️ The detailed sections below are in Turkish. Key docs: [compatibility](docs/UYUMLULUK.md), [architecture](docs/MIMARI.md), [aircraft inventory](docs/ENVANTER.md).

---

# 🇹🇷 Türkçe

**CheckerenList, simülatörün için ücretsiz bir sanal first officer'dır.** Normal checklistleri gerçek bir insan sesiyle okur, cevabını dinler ve uçuş evresini takip ederek doğru checklisti doğru anda açar. Kokpit anahtarlarını telemetriden kontrol eder, göremediği maddeyi sana onaylatır. Uçağı uçurmaz ve **simülatöre hiçbir şey yazmaz**.

1. **Simülatörü izler** ve ne yaptığını anlar (park, taksi, kalkış, iniş…).
2. Doğru anda uçağına uygun **checklisti başlatır** ve her maddeyi **sesli okur**.
3. Kokpite **kendisi bakıp doğrular** (ör. "Beacon: ON mu?"), uyuşmazlık varsa söyler.
4. Kendisi kontrol edemediği maddeyi **sen onaylarsın**: sesle, tuşla, joystick düğmesiyle ya da ekrandan.

| Gereksinimler | İndirme |
| --- | --- |
| Windows 10/11 x64. Canlı kullanım için MSFS 2020/2024 veya X-Plane 12 (simülatörsüz de denenebilir). 10 arayüz dili (varsayılan: İngilizce; Türkçe, Almanca, İspanyolca, Fransızca, Brezilya Portekizcesi, İtalyanca, Lehçe, Rusça, Basitleştirilmiş Çince). Mikrofon isteğe bağlıdır. Hesap veya API anahtarı gerekmez. | **0.6.32 herkese açık beta:** [`CheckerenList-0.6.32-win-x64.zip`](https://github.com/erencevikk/CheckerenList/releases/tag/v0.6.32) ve SHA-256 dosyası Releases sayfasında. |

**VR:** **Ayarlar → Gelişmiş → VR'da kullan** bölümünden yerel kneeboard'ı açıp `127.0.0.1` VR adresini (`?vr=1`) kopyalayabilir, **OpenKneeboard** (Web Dashboard), **OVR Toolkit** veya **XSOverlay** içinde büyük, yüksek kontrastlı görünümü kullanabilirsin. MSFS 2024'te CheckerenList açılışta paketle gelen **CheckerenList** EFB uygulamasını bulunan Community klasörüne kurmayı/güncellemeyi önerir; **Ayarlar → MSFS 2024 EFB tablet uygulaması** elle kurar, durumu gösterir ve istersen başka bir Community klasörü seçmeni sağlar. Sonra uçak içi EFB tabletinden (VR dahil) CheckerenList'i aç. Sesli bas-konuş VR'da da aynı şekilde çalışır *(gerçek VR gözlüğüyle ve EFB'de henüz denenmedi)*.

**MSFS kapanınca:** MSFS, CheckerenList'i `EXE.xml` üzerinden (`--msfs`) başlattıysa uygulama süreç listesini bağlantı durumundan bağımsız 5 saniyede bir okur ve MSFS 2020/2024 süreçleri 10 saniye yoksa kendiliğinden çıkar (duraklatma, menü veya yükleme ekranında çökme dahil). Okunamayan süreç listesi belirsiz sayılır ve sayacı başlatmaz/sürdürmez; PC uyku/uyanma sonrası sayaç baştan başlar. X-Plane bağlantısı yalnız X-Plane gerçekten veri gönderiyorsa veya X-Plane süreci varsa kapanmayı engeller. Elle veya Windows'la açılan kopya açık kalır. **Ayarlar → Hızlı kurulum → MSFS kapanınca** ile kapatılabilir.

### 🚀 İlk checklist

1. **Arşivi tamamen çıkar** ve çıkan klasördeki `CheckerenList.exe` dosyasını aç. Klasörün içeriğini birlikte tut. Pakette .NET çalışma zamanı, çevrimdışı ses modeli, tüm uçak profilleri ve SimConnect.dll bulunur. X-Plane 12 için yerel Web API'yi etkinleştir.
2. İlk açılışta **İlk Kurulum** ekranından dilini, temanı ve mikrofonunu seç; **Ayarlar**'da **Onayla**, **Bekle / Devam** ve **Bas-konuş** tuşlarını ata. Sesli cevaplar İngilizcedir (`"start checklist"`, `"start line up checklist"`, `"checked"`). Varsayılan **Rahat** modda bas-konuş basılıyken ret veya komut dışında söylediğin her şey maddeyi onaylar; Ayarlar'da **Normal** ve **Sıkı** da var.
3. **Simülatör kapalıyken dene.** **Ayarlar → Prova ve sessiz izleme → İlk uçuş provasını aç** yoluyla sesi, **checked** yanıtını ve Onayla tuşunu dene. Daha uzun bir deneme için **Örnek veri** sekmesinde **fenix-yer-akisi** senaryosunu başlat.
4. **Uç.** Simülatörü aç. Uçak klasör adından tanınır, profil kendiliğinden seçilir.

> [!NOTE]
> Cold and dark başlangıçta ilk checklist, kokpit akışını bölmemek için **7 dakika** bekler: 737 ve 777'de Preflight window heat anahtarlarından sonra (777'de ADIRU ve seat belts de açık olmalı), Airbus'ta Cockpit preparation seat belts'ten sonra. Daha önce hazırsan listeyi adıyla aç, ör. "preflight checklist".

> [!IMPORTANT]
> Yalnız uçuş simülasyonu içindir, gerçek uçuşta kullanılmaz. EXE **kod imzalı değildir** (sertifika ücretli), bu yüzden Windows SmartScreen uyarı verebilir: **Ek bilgi → Yine de çalıştır**. Önce dosyayı doğrula:
> ```powershell
> Get-FileHash .\CheckerenList-0.6.32-win-x64.zip -Algorithm SHA256
> ```
> Çıkan değer Releases sayfasındaki `CheckerenList-0.6.32-win-x64.sha256.txt` ile **aynı değilse** dosyayı çalıştırma.

## ✨ Özellikler

| | Özellik | Ne yapar |
|---|---|---|
| ✅ | **Otomatik checklist başlatma** | Uçuş evresi, telemetri ve bekleme süresine göre listeyi doğru anda önerir ya da başlatır |
| 🎯 | **Telemetriyle doğrulama** | Taze (≤3 sn) ve kararlı (≥2 sn) okumayla maddeyi kendiliğinden onaylar. Emin olmadığında sormadan geçmez |
| 🗣️ | **Sesli komut ve cevap** | Bas-konuş ile "after start checklist", "checked", "set" gibi İngilizce komutlar. Varsayılan **Rahat ses onayı** (0.6.26): bas-konuş basılıyken ret ve komutlar dışında söylediğin her şey aktif maddeyi onaylar, "start" ya da adın bir kısmı checklist açar; kokpitteki konum uymuyorsa yine uyarır. Ayarlar'dan **Normal** ve **Sıkı** seçilebilir |
| 🔢 | **Sayılı yanıtlar** | Heading, altimetre, yakıt, MCP/FCU, V hızları, VREF, minimums gibi değerleri söylersin, kokpit verisiyle karşılaştırılır |
| 🎧 | **Gerçek ses kayıtları** | Eren'in 232 ses kaydıyla konuşur. Kayıt yoksa Windows sesine geçer. İsteğe bağlı kokpit interkomu / kulaklık efekti ve %200'e kadar limiter'lı ses seviyesi |
| 🪟 | **Mini HUD ve bildirim kartı** | Akıllı, Sabit veya Yalnız gerektiğinde modlarında her zaman üstte mini panel. Bildirim kartı seçtiğin monitörde, odak çalmadan görünür |
| 📋 | **Checklist kartı** | Uçağın tüm listeleri ve cevapları kâğıt kart gibi tek sayfada |
| 🔬 | **Sinyal testi** | Eklenti değişkenlerini canlı simde doğrulayıp güvenilir işaretlersin. Doğrulanmamış eşleme maddeyi kendiliğinden kapatmaz |
| 🛫 | **SimBrief OFP** | Blok yakıt, kalkış flapı, V1/VR/V2 ve geçiş irtifasını kokpit verisiyle karşılaştırır (isteğe bağlı) |
| 🔁 | **Otomatik yeni bacak** | Yakıt ikmali, yeni OFP veya kemer/beacon/pushback sinyaliyle ikinci bacağı kendiliğinden kurar |
| 📡 | **ATC dinleme** | vPilot, xPilot, TrackAudio, BeyondATC ve benzeri istemciler konuşurken otomatik checklistler bekler. Sırasını bekleyen checklist 8 sn ATC sessizliğinde açılır; telsizin kestiği “checklist ready / complete” tekrar söylenir. Bas-konuş tuşuna bastığında ve sesle istediğin checklist bitene kadar ATC bekletmesi uygulanmaz; mikrofonun kesilmez. |
| 🔗 | **Yerel yardımcı pilot bağlantısı** | Aynı bilgisayardaki bir yardımcı pilot uygulaması checklist durumunu okuyabilir, maddeleri onaylayabilir ve sunulan listeyi başlatabilir. Bağlantı yalnızca `127.0.0.1` üzerinde çalışır. |
| 📱 | **Mobil, VR ve EFB checklist** | QR kodu okut, yerel ağdaki telefon veya tabletten canlı checklisti kullan; VR için `?vr=1` büyük, yüksek kontrastlı görünümü `127.0.0.1` adresinden OpenKneeboard, OVR Toolkit veya XSOverlay'de aç. MSFS 2024'te kokpit EFB'sine **CheckerenList** uygulaması olarak eklenir (Ayarlar → MSFS 2024 EFB tablet uygulaması) *(VR gözlükle ve EFB'de henüz denenmedi)* |
| 📓 | **Uçuş kayıtları, 3B ödüller ve rütbeler** | `/100` iniş puanı, yaklaşma grafiği, rota izi, Checklist Karnesi, Tam SOP / Sıfır Uyuşmazlık / Kusursuz Uçuş 3B madalyaları, SOP serisi ve 3B kaptan rütbe rozetleri. PilotPing içe aktarma, CSV dışa aktarma |
| 🔟 | **Ten thousand flow** | MSFS'te gösterge irtifası tırmanışta 9.500 ft, alçalışta 10.500 ft eşiğini geçince Eren'in kaydı çalar. ATC konuşmasını beklemez; checklist ya da bas-konuş sırasında 3 dakikaya kadar erteler |
| 🤫 | **Sessiz izleme ve ilk uçuş provası** | Otomatik kararları yalnız günlüğe yazdır ya da simülatörsüz prova yap |
| ⏻ | **MSFS kapanınca çıkış** | MSFS'in `EXE.xml` (`--msfs`) ile başlattığı kopya, süreç listesini bağlantıdan bağımsız 5 sn'de bir okuyup MSFS 2020/2024 süreçleri 10 sn yoksa kendiliğinden çıkar; bağlantı kopması tek başına çıkış nedeni değildir. Okunamayan liste belirsiz sayılır; uyku/uyanma sonrası sayaç baştan başlar. X-Plane linki yalnız gerçek veri veya X-Plane süreci varken engeller. Elle veya Windows'la açılan kopya açık kalır. **Ayarlar → Hızlı kurulum → MSFS kapanınca** ile kapatılabilir (varsayılan açık) |
| 🧩 | **Özel profiller** | Kendi uçağın için JSON profil ekle; hatalı profil yüklenmez, nedeni gösterilir. Uygulamadaki düzenleyici checklist zamanlamasını değiştirir |
| 🛡️ | **PMDG veri yayını denetimi** | 737/777 SDK veri yayını kapalıysa uyarır, tek tıkla `.bak` yedeğiyle açar |
| 🌐 | **10 Arayüz dili** | İngilizce (varsayılan), Türkçe, Almanca, İspanyolca, Fransızca, Brezilya Portekizcesi, İtalyanca, Lehçe, Rusça, Basitleştirilmiş Çince. Dil değişince arayüz anında güncellenir; sesli konuşma İngilizcedir |
| 🔒 | **Gizlilik** | Ses kaydedilmez, veriler yerelde kalır, SimBrief ID varsayılan olarak maskelenir |

Vosk’un sesçe yakın yazımları, açık checklist maddesinin yanıtına veya sayısal okuma kalıbına göre düzeltilir. [Sesçe benzer ifadeler](docs/CHECKLIST_SES_BENZERLERI.md) · [Önceki ses tanıma bulguları](docs/SESLI_CHECKLIST_YANIT_ONERILERI.md)

![Mini HUD showing the current challenge and expected next checklist](docs/images/mini-panel.png)

*Mini HUD, ana pencereyi kaplamadan geçerli maddeyi ve sıradaki checklisti gösterir.*

<details>
<summary>Mini HUD ayarları ve ilk uçuş provası</summary>

![Ayarlar ekranında Mini HUD görünüm modu, opaklık, onay kaynağı ve ilk uçuş provası](docs/images/mini-hud-ayarlar.png)

*Mini HUD görünümünü önizle veya ilk uçuş provasını aç.*

</details>

## ✈️ Desteklenen uçaklar

Uçak, klasör adından tanınır, boyama adı önemli değildir. Özel profili olmayan uçakta genel (yalnız pilot onaylı) checklist seçilir.

| Aile | Özel profil | Checklist içeriği | Kapsam |
|---|---|---|---|
| **Airbus A319/A320/A321** | Fenix, FlyByWire A32NX, iniBuilds A320neo V2, FSLabs A321neo, ToLiss A321 (X-Plane 12) | `a32x.json`: 11 liste, 40 madde | Kanıt eklentiye göre değişir. ToLiss için otomatik adaptör testi var |
| **Airbus A330** | iniBuilds / Microsoft A330, Headwind A330-900neo | `a32x.json` tabanlı, kendi sinyal eşlemesi | iniBuilds için önceki canlı yer kanıtı |
| **Airbus A350** | iniBuilds A350-900/1000 | `a350.json`: 10 liste, 50 madde, MFD `C/L MENU` sırası | Seçili yer sinyalleri MSFS 2024'te sınandı |
| **Boeing 737** | PMDG 737 NG, iFly 737 MAX 8 | `b737.json`: 12 bölüm, 72 madde | Önceki canlı testler, eklenti sürümüne bağlı |
| **Boeing 777** | PMDG 777 ailesi | `b777.json`: 10 liste, 38 madde, ECL takibi | Önceki canlı yer kanıtı, seçili ECL tamamlanma bayrakları |
| **Embraer Phenom 300E** | FSReborn (MSFS), 0.6.27 | 12 liste, 52 madde | Uçakta henüz denenmedi; yalnız standart simülatör değerleri okunur |
| **Diğer** | A340, A380X, A400M, 787-9, Laminar 737-800 vb. | `generic-manual.json` | Pilot onayı |

Hangi uçakta neyin **canlı doğrulandığı** [uyumluluk matrisinde](docs/UYUMLULUK.md), yüklü uçaklar [envanterde](docs/ENVANTER.md).

> [!NOTE]
> Checklist içerikleri üçüncü taraf belgelerden (A32F, THY B737 NG Normal Checklist) uyarlanmıştır. Kaynak PDF'ler depoda tutulmaz.

## 🎙️ Sesli kullanım

**Bas-konuş tuşunu basılı tut, `"start checklist"` veya `"<liste> checklist"` / `"start <liste> checklist"` / `"request <liste> checklist"` söyle, bırak.**

```text
preflight checklist (737/777)
cockpit preparation checklist   before start checklist       after start checklist
taxi checklist                  departure change checklist   line up checklist
approach checklist              landing checklist            after landing checklist
parking checklist               securing checklist
```

- Başka bir checklist açıksa o bırakılır, söylediğin başlar.
- Tuşa basınca yardımcı pilot susar. Aynı tuşla cevap ve komutlar da söylenir: `repeat`, `hold`, `continue`, `undo`, `skip` vb.
- Birden çok cevaplı maddelerde (park freni, flap, TCAS, auto brake…) **cevabın kendisi** söylenir, "checked" geçmez.
- Sayılı maddelerde değeri söyle: 737 için [yanıt örnekleri](docs/CEVAP_LISTESI_B737.md), Airbus ve 777 için [yanıt örnekleri](docs/CEVAP_LISTESI.md).
- Mikrofon sim bağlıyken açık kalır ama ses yalnız tuş basılıyken işlenir ve **kaydedilmez**.
- Mikrofon istemezsen ekrandaki ✓, Mini HUD ya da atadığın **Onayla** tuşu/joystick düğmesi yeter.

## 🧭 Çalışma modları

| Mod | Ne yapar |
|---|---|
| **Otomatik doğrula** | Uygulama simülatörden doğrulayabildiği maddeleri kendi geçer. Kalanları sen onaylarsın. |
| **Sesle yanıtla** | Uygulama her soruda yanıtını bekler. Bas-konuş açıksa tuşu kullan. Varsayılan **Rahat** moddur (bas-konuş basılıyken); **Ayarlar → Hızlı kurulum → Ses onayı** ile **Normal** ve **Sıkı** da seçilebilir. |
| **Elle onayla** | Her maddeyi ekrandaki Onayla düğmesi, klavye veya joystick ile onayla. |
| **Sadece dinle** | Uygulama soruyu ve cevabı okuyup ilerler. Maddeler geçmişe “okundu” olarak işlenir. |

Güvenilir telemetri "uymuyor" derken onaylarsan uygulama bir kez uyarır. İkinci onay kabul edilir ve geçmişte "telemetri uyuşmadı" diye işaretlenir.

## 🎛️ Kokpitte kullanım

| Durum | Davranış |
| --- | --- |
| **İlk checklist (cold and dark)** | Koşul sağlandıktan 7 dakika sonra açılır. **737 Preflight:** dört window heat ON. **777 Preflight:** ADIRU + dört window heat + seat belts AUTO/ON. **A320 ailesi, A330, A350 Cockpit preparation:** seat belts ON. Koşul 3 saniyeden uzun bozulursa süre baştan başlar. Adıyla veya Airbus'ta "departure briefing completed" cümlesiyle hemen açılır. |
| **After Landing** | Pist çıkışı güncel verilerle doğrulandığında, ilk pist dışı ölçümden 60 saniye sonra açılır. Güvenilir pist verisi yoksa yerdeyken teker koyduktan 90 saniye sonra açılır. |
| **Securing the Aircraft (Airbus)** | Parking tamamlanıp profilin koşulları sağlandıktan 999 saniye sonra kendiliğinden açılır. Beklemeden açmak için “securing the aircraft” veya “securing checklist” söyle. İnişten sonra “last passenger left” dersen açık bir checklist varsa Securing sıraya alınır. |
| **Pistte başlangıç** | Uçuşa pistte başlarsan yer checklistleri kendiliğinden açılmaz. Gerekirse listeden elle başlatırsın. |
| **İkinci ekranda bildirim** | **Ayarlar → Bildirim modu → Kartı göster ve taşı** ile kartı diğer monitöre sürükle. Seçim kaydedilir, ekran kopsa ana ekranda görünür. |
| **Tek motor taksi** | Varsayılan kapalı. Açılırsa Airbus After Start ve Boeing Before Taxi tek motorla ilerleyebilir. |
| **Tandır düzeni** | A320 ailesi için ikinci tetik takımı (`timings.tandir`). |
| **MSFS ile başlatma** | **Ayarlar → Başlangıç.** Yalnız `CheckerenList` kaydı yönetilir, değişiklikten önce yedek alınır. |
| **MSFS kapanınca** | Yalnız `EXE.xml` (`--msfs`) ile açılan kopya, süreç listesini bağlantı durumundan bağımsız 5 sn'de bir okuyup MSFS 2020/2024 süreçleri 10 sn yoksa normal çıkış yoluyla kapanır (bağlantı "connected" kalsa bile). Okunamayan süreç listesi belirsiz sayılır; PC uyku/uyanma sonrası sayaç baştan başlar. X-Plane linki yalnız X-Plane gerçekten veri gönderiyorsa veya X-Plane süreci varsa kapanmayı engeller. Uçuş günlüğü ve konuşma biter, ön plandaki pencere gizlenene/küçültülene kadar beklenir. |
| **Joystick** | Bas-konuş, telsiz PTT, Onayla ve Bekle için cihaz başına 128 düğmeye kadar. |

## 🥽 VR'da kullanım

CheckerenList simülatöre müdahale etmez ve kendi OpenXR katmanını yazmaz; VR'da ekran gösteren hazır araçlarla (**OpenKneeboard**, **OVR Toolkit**, **XSOverlay**) veya MSFS 2024'ün kokpit içi **EFB** tabletiyle birlikte çalışır:

1. **MSFS 2024 EFB (VR dahil):** MSFS 2024'ün Community klasörü bulunduğunda CheckerenList açılışta EFB uygulamasını kurmayı/güncellemeyi önerir (**Kur**, **Şimdi değil**, **Bir daha sorma**; Community klasörünü değiştirebilir veya otomatik buldurabilirsin). Elle kurmak ya da klasörü değiştirmek için **Ayarlar → Gelişmiş → MSFS 2024 EFB tablet uygulaması** bölümünü kullan; **EFB uygulamasını kur** düğmesi `checkerenlist-efb` paketini Community klasörüne kopyalar ve Mobil Checklist sunucusunu açar. MSFS'i yeniden başlatıp uçak içi EFB'de **CheckerenList** uygulamasını seç; EFB içindeki büyük görünüm dokunmatik düğmelerle (Onayla, Bekle, Tekrarla, Atla) çalışır. MSFS 2020'de EFB uygulama sistemi yoktur; 2-6. adımları kullan.
2. **Ayarlar → Gelişmiş → VR'da kullan** bölümünde **Kneeboard'ı aç ve VR adresini al** düğmesine bas (veya yerel sunucuyu açılışta otomatik başlat).
3. Verilen `127.0.0.1` VR adresini (`?vr=1`) tek tıkla kopyala. Bu görünüm kaydırma gerektirmez; etkin checklist adını, etkin maddeyi, beklenen yanıtı ve sıradaki 3 maddeyi büyük, yüksek kontrastlı yazıyla otomatik takip eder.
4. **OpenKneeboard:** Yeni bir **Web Dashboard** sekmesi ekle ve kopyaladığın `127.0.0.1` adresini yapıştır.
5. **OVR Toolkit / XSOverlay:** **VR görünümünü aç** ile sayfayı bu bilgisayarda küçük bir tarayıcı penceresinde açıp VR içine sabitle. Alternatif olarak pencere yakalama ile **Mini HUD** (`CheckerenList mini`, Sabit modda — sabit başlıklı ve tıklamayı geçirmeyen penceredir) veya ana pencere yakalanabilir.
6. Sesli yardımcı pilot kulaklıkta duyulur; atadığın **Bas-konuş** (joystick/klavye) VR'da da aynı şekilde çalışır.

> [!NOTE]
> VR görünümü yerel tarayıcıda ve otomatik testlerle, EFB sayfası yerel tarayıcıda görsel olarak denetlendi; **gerçek VR gözlüğüyle ve MSFS 2024 EFB içinde henüz denenmedi**.

## 🛠️ Sorun giderme ve destek

| Belirti | İlk kontrol |
| --- | --- |
| Windows "bilgisayarınızı korudu" diyor | EXE imzasız. SHA-256'yı doğrula, sonra **Ek bilgi → Yine de çalıştır**. |
| Bağlantı var ama kokpit anahtarları okunmuyor | Doğru uçak profilini kontrol et. PMDG veri yayını uyarısı varsa uygulamanın gösterdiği adımları takip et. |
| Sesli yanıt alınmıyor | Mikrofonu, bas-konuş atamasını ve İngilizce cevabı **İlk uçuş provası** ile ayrı ayrı dene. |
| Yanlış anda checklist açıldı | **Ayarlar → Uçuş günlüğünü göster**. Sürümü, simülatörü, tam uçak varyantını, saati ve ilgili günlük satırlarını ekle. Paylaşmadan önce kişisel bilgileri çıkar. |

> [!NOTE]
> Güncelleme kontrolü GitHub'daki herkese açık kararlı Release bilgisini okur, başka veri göndermez.

[Görsel kullanıcı kılavuzu](docs/CheckerenList_Kilavuz.pdf) · [Sorun bildir](https://github.com/erencevikk/CheckerenList/issues) · [Eren Çevik'in YouTube kanalı](https://www.youtube.com/@eren_cevik)

## 🏗️ Mimari

```mermaid
flowchart LR
    subgraph SIM["Simülatör (yalnız okuma)"]
        MSFS["MSFS 2020/2024<br/>SimConnect"]
        XP["X-Plane 12<br/>Yerel Web API"]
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
        UI["Ana ekran · Mini HUD · Bildirim · Mobil"]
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
| `src/CheckerenList.Core` | UI ve simülatörden bağımsız mantık: telemetri modeli, uçuş evresi, tetikleme, doğrulama, checklist durum makinesi, profil eşleme |
| `src/CheckerenList.Sim` | `MsfsSource` (yerel x64 SimConnect), `XPlaneSource`, `ReplaySource` |
| `src/CheckerenList.App` | WPF arayüz, ses (kayıtlar + TTS), ses tanıma, kısayollar, joystick, mobil sunucu |
| `profiles/` | Uçağa özel, sürümlü checklist ve sinyal eşlemeleri. **Yeni uçak = yeni JSON** |
| `samples/` | Simülatörsüz deneme için örnek uçuş senaryoları |
| `tools/` | Test ve yayın araçları (`SimKayit`, `SimPilot`, `SimKumanda`, `yayinla.ps1`…) |
| `efb/` | MSFS 2024 EFB tablet uygulaması kaynakları ve derlenmiş `checkerenlist-efb` paketi (`efb/build.ps1`) |
| `tests/` | Otomatik regresyon ve I18n testleri (**261 test**; ayrıntılar [uyumluluk matrisinde](docs/UYUMLULUK.md)) |

### 🛡️ Yanlış otomatik onaya karşı kurallar

1. Madde yalnız **taze** ve **kararlı** veriyle telemetriden onaylanır.
2. Var olmayan bir LVar 0 döndürebilir. Aynı oturumda 0'dan farklı görülmeden bu değer "okunamıyor" sayılır.
3. `untested` eşleme maddeyi kendiliğinden kapatmaz. Sinyal testinde doğrulanınca güvenilir olur.
4. Duraklatma, slew, kopma ve uçak değişimi sayaçları sıfırlar. Sim hızı 1x değilken telemetri maddeyi kapatmaz.
5. Uygulama simülatöre **hiçbir şey yazmaz** (SimConnect olayı veya DataRef yazımı yok).
6. `verify` alanı olmayan maddeler yalnız pilot onayıyla kapanır.
7. Onay kaynağı ayrı tutulur: `Telemetry`, `PilotVoice`, `PilotManual`, `ReadOnly`, `Skipped`.

Ayrıntı: [docs/MIMARI.md](docs/MIMARI.md).

## 🧩 Profil yazma

`profiles\*.json` dosyaları checklisti, sinyal eşlemesini, tetikleme koşulunu ve kaynak bilgisini taşır. Kendi dosyanı `%LOCALAPPDATA%\CheckerenList\profiles` içine koy (aynı `id` yerleşiği değiştirir). **Ayarlar → Checklist profilleri → Özel profil düzenleyicisi** yeni uçak eklemez; yalnız listelerin ne zaman açılacağını değiştirir.

```json
{ "id": "beacon", "challenge": "Beacon?", "response": "On",
  "challengeAudio": "q_beacon", "responseAudio": "a_on", "accept": ["on", "açık"],
  "verify": { "signal": "fenix.beacon", "op": "eq", "value": 1 } }
```

`verify` yoksa madde pilot onayı ister. Hatalı profil yüklenmez, nedeni alt çubukta yazar.

## 👩‍💻 Geliştirme

.NET 10 SDK gerekir (`global.json`: 10.0.115 veya güncel 10.0.x).

```powershell
# Testleri çalıştır
dotnet run --project tests\CheckerenList.Tests

# Paketi hazırla (self-contained, Windows x64)
.\tools\yayinla.ps1
```

```text
CheckerenList/
├─ src/        Core · Sim · App
├─ tests/      otomatik testler
├─ tools/      sim araçları ve yayın betiği
├─ profiles/   uçak profilleri ve checklist içerikleri
├─ samples/    örnek uçuş senaryoları
├─ recordings/ Eren ses kayıtları (WAV)
├─ assets/     simge, logo
└─ docs/       mimari, uyumluluk, raporlar, ekran görüntüleri
```

Yapay zeka asistanları ve katkıcılar için kurallar: [AGENTS.md](AGENTS.md).

## 🗺️ Yol haritası

- [x] Simülatörsüz ilk uçuş provası ve sessiz izleme
- [x] 737, 777 ve Airbus için sayılı yanıtlar
- [x] GitHub Releases üzerinden ilk herkese açık sürüm (0.6.17)
- [x] İlk checklist için 7 dakikalık bekleme (0.6.18)
- [x] ATC sonrası sessizlik ve iniş sonrası checklist zamanlamaları (0.6.19)
- [x] Esnek sesli onay, sadeleştirilmiş 4 sekmeli arayüz, 3B bildirim animasyonları ve checklist ödülleri/rütbeleri (0.6.21)
- [x] 10 dil arayüz desteği, ilk kurulum sihirbazı, Yenilikler penceresi ve I18n eşlik testleri (0.6.22)
- [x] Doğal sesli başlatma komutları (`start/request/run/read <liste> checklist`) ve ATC sırasında kesintisiz bas-konuş / checklist akışı (0.6.23 – 0.6.25)
- [x] Rahat ses onayı varsayılan, bas-konuş bırakıldıktan sonra 0,3 sn dinleme (0.6.26)
- [x] Embraer Phenom 300E profili ve eksik kalan ses kayıtları (0.6.27); uçakta denenmesi bekliyor
- [x] 10.000 ft anonsu ve telsizin kestiği checklist sözlerinin susmaması (0.6.28); uçuşta denenmesi bekliyor
- [x] Ses seviyesi %200'e kadar (limiter ile) ve VR uyumlu büyük/yüksek kontrastlı kneeboard görünümü + Ayarlar VR rehberi (0.6.30)
- [x] MSFS'in açtığı kopyanın MSFS kapanınca kendiliğinden çıkması (0.6.31); canlı MSFS'te denenmesi bekliyor
- [x] MSFS 2024 EFB tablet uygulaması (`checkerenlist-efb`), açılışta Community'ye kurulum/güncelleme teklifi ve Ayarlar'dan kurulum (0.6.32)
- [x] Pist başlangıcı: kalkıştan hemen sonra yanlış Approach ve geç runway sinyalinde erken Before start okuma düzeltmeleri (0.6.32); canlı uçuşta denenmesi bekliyor
- [ ] VR gözlükte denenmesi bekliyor (OpenKneeboard, OVR Toolkit, XSOverlay)
- [ ] MSFS 2024 EFB uygulamasının gerçek uçakta ve VR'da denenmesi
- [ ] Açılışta EFB kurulum teklifinin gerçek MSFS 2024 Community klasörüyle denenmesi
- [ ] Rahat ses onayının canlı uçuşta denenmesi
- [ ] 7 dakikalık beklemenin canlı uçuşta denenmesi
- [ ] Güncel paketle MSFS ve ToLiss parktan parka uçuşu
- [ ] A330, 777 ve A350 için tam uçuş canlı doğrulaması ([uyumluluk matrisi](docs/UYUMLULUK.md))
- [ ] Fiziksel joystick, mikrofon ve ikinci ekran kontrolü
- [ ] Türkçe sesli komut desteği
- [ ] Kod imzalı EXE

Son sürümlerde 10 dilli arayüz, ilk kurulum sihirbazı, doğal sesli başlatma komutları, ATC sırasında kesintisiz bas-konuş ve MSFS kapanınca kendiliğinden çıkış desteği eklendi. [Sürüm notları](docs/CODEX_ILERLEME.md) · [Uyumluluk ve testler](docs/UYUMLULUK.md)

## 📚 Belgeler

| Belge | İçerik |
|---|---|
| [Kılavuz (PDF)](docs/CheckerenList_Kilavuz.pdf) | Görsel, ayrıntılı kullanım |
| [Uyumluluk matrisi](docs/UYUMLULUK.md) | Sürüm sürüm test kanıtları, neyin sınanmadığı |
| [İlerleme kaydı](docs/CODEX_ILERLEME.md) | Sürüm sürüm yapılanlar |
| [Mimari](docs/MIMARI.md) | Katmanlar ve kararlar |
| [Envanter](docs/ENVANTER.md) | Yüklü uçaklar |
| [A32X tetikleri](docs/A32X_TETIKLER.md) · [737 tetikleri](docs/B737_TETIK_ONERISI.md) | Checklist başlama koşulları |
| [Cevap listesi Airbus/777](docs/CEVAP_LISTESI.md) · [B737](docs/CEVAP_LISTESI_B737.md) | Söylenebilir cevaplar |
| [Ses kayıt akışı](docs/SES_KAYIT.md) · [Ses kayıt metni (PDF)](docs/CheckerenList_Ses_Kayit_Metni.pdf) | Kendi ses kaydını ekleme |
| [Eski sürüm notları](docs/SURUM_GECMISI_ESKI_README.md) | v0.3.x – v0.6.x ayrıntılı notlar |

## 📄 Teşekkür ve lisans

Geliştirici: **Eren Çevik**. Ses tanıma: [Vosk](https://alphacephei.com/vosk/) (Apache 2.0).

Kaynak kod **[GNU GPL v3](LICENSE)** ile lisanslıdır: kullanabilir, değiştirebilir ve paylaşabilirsin. Değiştirilmiş hâlini dağıtırsan kaynak kodunu da aynı lisansla açman gerekir. `recordings/` altındaki ses kayıtları Eren Çevik'e aittir. Paketlenen üçüncü taraf bileşenleri [lisans notlarında](tools/paket/LISANSLAR.txt) listelenir.
