<div align="center">
  <img src="assets/wordmark.svg" width="360" alt="CheckerenList · Virtual Flight Copilot">

  **A voice checklist copilot for flight simulation**

  **Uçuş simülasyonu için sesli checklist yardımcısı**

  ![Local beta 0.6.17](https://img.shields.io/badge/local_beta-0.6.17-006b80?style=flat-square)
  ![Windows 10 and 11 x64](https://img.shields.io/badge/Windows-10%2F11_x64-17263a?style=flat-square)
  ![MSFS 2020 and 2024](https://img.shields.io/badge/MSFS-2020_%26_2024-17263a?style=flat-square)
  ![X-Plane 12](https://img.shields.io/badge/X--Plane-12-17263a?style=flat-square)
  ![Source license GPL-3.0](https://img.shields.io/badge/Source-GPL--3.0-006b80?style=flat-square)

  **[English](#english) · [Türkçe](#türkçe) · [Releases](https://github.com/erencevikk/CheckerenList/releases) · [Illustrated guide / Görsel kılavuz](docs/CheckerenList_Kilavuz.pdf)**
</div>

## English

CheckerenList reads normal checklists aloud and uses simulator telemetry to follow the flight phase. Keep the mini panel in view and answer by voice, keyboard, joystick or on-screen button. It leaves cockpit controls to you.

| Requirements | Current availability |
| --- | --- |
| Windows 10/11 x64. MSFS 2020/2024 or X-Plane 12 for live use. A microphone is optional. | **0.6.17 is the current private beta.** The source is in this repository. Check [Releases](https://github.com/erencevikk/CheckerenList/releases) for published downloads. |

### Your first checklist

1. **Extract the complete archive** and open `CheckerenList.exe` from the extracted folder. The Windows package includes the runtime, voice model and SimConnect.dll. Enable the local Web API for X-Plane 12.
2. **Set up your controls** in **Settings**. Assign **Confirm** and **Hold / Resume**. For voice, choose a microphone and a **Push-to-talk** key. Use English for spoken answers.
3. **Try it with the simulator closed.** Open **Settings → Practice and silent observation → Open first-flight practice** to try the sound, say **checked**, and test your assigned Confirm input. For a longer demo, open **Example data**, select **fenix-yer-akisi**, and start it.

![Before Start checklist with the current challenge, accepted responses and Confirm button](docs/images/checklist.png)

*The main checklist window using Fenix example data. The app version is in the footer.*

> [!IMPORTANT]
> Use it for flight simulation only. The executable is unsigned. Compare the archive’s SHA-256 with the checksum supplied for that package.

## Türkçe

CheckerenList normal checklistleri sesli okur ve telemetriyle uçuş evresini takip eder. Mini paneli görüş alanında tutup maddeleri ses, klavye, joystick veya ekrandaki düğmeyle onaylayabilirsin. Kokpit kumandaları sende kalır.

| Gereksinimler | İndirme durumu |
| --- | --- |
| Windows 10/11 x64. Canlı kullanım için MSFS 2020/2024 veya X-Plane 12. Mikrofon isteğe bağlıdır. | **Güncel kapalı beta sürümü 0.6.17.** Kaynak kod bu depoda. Yayımlanan indirmeler için [Releases](https://github.com/erencevikk/CheckerenList/releases) sayfasına bak. |

### İlk checklist

1. **Arşivi tamamen çıkar** ve çıkan klasördeki `CheckerenList.exe` dosyasını aç. Pakette çalışma zamanı, ses modeli ve SimConnect.dll bulunur. X-Plane 12 için yerel Web API’yi etkinleştir.
2. **Ayarlar**’da **Onayla** ve **Bekle / Devam** tuşlarını ata. Sesli kullanım için mikrofonu ve **Bas-konuş** tuşunu seç. Sesli cevapları İngilizce söyle.
3. **Simülatör kapalıyken dene.** **Ayarlar → Prova ve sessiz izleme → İlk uçuş provasını aç** yoluyla sesi, **checked** yanıtını ve atadığın Onayla tuşunu dene. Daha uzun bir deneme için **Örnek veri** sekmesinde **fenix-yer-akisi** senaryosunu başlat.

> [!IMPORTANT]
> Yalnız uçuş simülasyonu içindir. EXE imzasızdır. Arşivi güvenilir kaynaktan al ve dosyayı o paketin yanında verilen SHA-256 ile doğrula.

## ✈️ Supported aircraft

| Aircraft family | Add-ons with dedicated profiles | Coverage |
| --- | --- | --- |
| Airbus A319 / A320 / A321 | Fenix, FlyByWire A32NX, iniBuilds A320neo V2, FSLabs A321neo, ToLiss A321 | MSFS evidence varies by add-on. ToLiss has automated adapter coverage. |
| Airbus A330 | iniBuilds / Microsoft A330, Headwind A330-900neo | Earlier live ground evidence for iniBuilds. |
| Airbus A350 | iniBuilds A350 | Earlier MSFS 2024 evidence for selected ground signals and C/L MENU. |
| Boeing 737 | PMDG 737 NG, iFly 737 MAX 8 | Earlier live tests. Coverage depends on add-on and version. |
| Boeing 777 | PMDG 777 family | Earlier live ground evidence and selected ECL completion flags. |
| Other aircraft | Generic checklist | Pilot confirmation. |

See the [version-specific compatibility matrix](docs/UYUMLULUK.md) for simulator versions, test conditions and the coverage of cockpit signals.

## 🎛️ Kokpitte kullanım

| Özellik | Nasıl kullanılır? |
| --- | --- |
| **Sesli checklist** | Kokpitte gördüğün konumu söyle. Tanıma zorlanırsa maddeyi kontrol edip **checked** de. Güvenilir telemetri uyuşmazlığında bilinçli onay için tuş veya düğme kullan. |
| **737 sayılı yanıtlar** | PMDG 737 NG ve iFly 737 MAX’ta heading, altimetre, yakıt, MCP, V hızları ve diğer değerleri söyle. PMDG veri yayını varsa ilgili MCP ve FMC değerleri ekranda görünür. [Yanıt örnekleri](docs/CEVAP_LISTESI_B737.md) |
| **777 ve Airbus sayılı yanıtlar** | 777’de MCP, V hızları, VREF ve minimums gibi değerleri söyle. A320 ailesi, A330 ve A350’de yakıt, QNH, V hızları ve thrust, trim, pist/SID, FCU irtifası ve minimum yanıtları kullan. [Yanıt örnekleri](docs/CEVAP_LISTESI.md) |
| **After Landing** | Pist üstünde başlayıp pist dışında iki saniye boyunca güncel kalan veri, listeyi açar. Güvenilir pist verisi yoksa, yerdeyken teker koyduktan 90 saniye sonra açılır. |
| **Mini HUD** | Geçerli maddeyi, hazır veya beklenen sıradaki checklisti ve kısaca onay kaynağını gör. **Ayarlar → Mini HUD** altında Akıllı, Sabit ve Yalnız gerektiğinde modları bulunur. |
| **İkinci ekranda bildirim** | **Ayarlar → Bildirim modu → Kartı göster ve taşı** ile bildirim ekranını seç. |
| **Sessiz izleme** | **Ayarlar → Prova ve sessiz izleme** ile otomatik checklist kararlarını yalnız uçuş günlüğüne yazdır. Checklistleri elle açabilirsin. |
| **Ten thousand flow** | MSFS’te Eren’in kaydı, gösterge irtifası tırmanışta 9.500 ft ve alçalışta 10.500 ft eşiğini geçtiğinde çalar. Varsayılan açık. |
| **Mobil, karneler ve ses** | Yerel ağdaki mobil checklist, uçuş kayıtları, ses stüdyosu ve isteğe bağlı SimBrief. |

![Mini HUD showing the current challenge and expected next checklist](docs/images/mini-panel.png)

*Mini HUD, ana pencereyi kaplamadan geçerli maddeyi gösterir.*

<details>
<summary>Mini HUD ayarları ve ilk uçuş provası</summary>

![Ayarlar ekranında Mini HUD görünüm modu, opaklık, onay kaynağı ve ilk uçuş provası](docs/images/mini-hud-ayarlar.png)

*Mini HUD görünümünü önizle veya ilk uçuş provasını aç.*

</details>

## 🛠️ Sorun giderme ve destek

| Belirti | İlk kontrol |
| --- | --- |
| Bağlantı var ama kokpit anahtarları okunmuyor | Doğru uçak profilini kontrol et. PMDG veri yayını uyarısı varsa uygulamanın gösterdiği adımları takip et. |
| Sesli yanıt alınmıyor | Mikrofonu, bas-konuş atamasını ve İngilizce cevabı **İlk uçuş provası** ile ayrı ayrı dene. |
| Yanlış anda checklist açıldı | **Ayarlar → Uçuş günlüğünü göster**. Sürümü, simülatörü, tam uçak varyantını, saati ve ilgili günlük satırlarını ekle. Paylaşmadan önce kişisel bilgileri çıkar. |

> [!NOTE]
> Güncelleme kontrolü GitHub’daki herkese açık kararlı Release bilgisini okur. GitHub deposu özelken anonim kullanıcılar sürüm bildirimi alamaz.

[Görsel kullanıcı kılavuzu](docs/CheckerenList_Kilavuz.pdf) · [Sorun bildir](https://github.com/erencevikk/CheckerenList/issues) · [Eren Çevik’in YouTube kanalı](https://www.youtube.com/@eren_cevik)

## 🔧 Mimari ve proje kayıtları

```mermaid
flowchart LR
  MSFS["MSFS · SimConnect"] --> Sim["Simülatör adaptörleri"]
  XP["X-Plane · Yerel Web API"] --> Sim
  Replay["Örnek uçuş"] --> Sim
  Sim --> Core["Uçuş evresi · zamanlama · doğrulama"]
  Core --> App["Windows arayüzü · ses · Mini HUD"]
```

| Konum | İçerik |
| --- | --- |
| `src/CheckerenList.Core` ve `src/CheckerenList.Sim` | Checklist motoru, telemetri ve simülatör bağlantıları |
| `src/CheckerenList.App` | Windows uygulaması, ses ve kokpit panelleri |
| `profiles/`, `samples/` ve `tests/` | Uçak profilleri, örnek senaryolar ve regresyon testleri |
| [Mimari](docs/MIMARI.md) · [Katkı kuralları](AGENTS.md) | Teknik tasarım ve geliştirme kuralları |
| [İlerleme kaydı](docs/CODEX_ILERLEME.md) · [Uyumluluk](docs/UYUMLULUK.md) | Sürüm değişiklikleri ve doğrulama kanıtları |

0.6.17 kaynak kodu ve Windows beta paketi aynı sürümdedir. Paketten sonra kaynağa yalnız eski SimBrief OFP düzeltmesi eklendi (paketli 0.6.17 içinde yok). **Release derlemesinde 216 otomatik test** geçti.

- [x] Simülatörsüz ilk uçuş provası ve sessiz izleme
- [ ] Güncel paketle MSFS ve ToLiss parktan parka uçuşu
- [ ] Fiziksel joystick, mikrofon ve ikinci ekran kontrolü
- [ ] Açık dağıtım incelemesi ve ilk herkese açık Release

Kaynak kod lisansı [GPL-3.0](LICENSE). Paketlenen üçüncü taraf bileşenleri [lisans notlarında](tools/paket/LISANSLAR.txt) listelenir.
