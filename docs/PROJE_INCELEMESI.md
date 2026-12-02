# PilotPing ve FlightOLED Guardian incelemesi (26.11.2026)

## Hangi kopyalar karşılaştırıldı
- Yerel: `F:\Codex\ChatGPT\PilotPing` (git deposu değil).
- GitHub `erencevikk/PilotPing`: depoda yalnız `README.md` var; kaynak, sürüm eklerinde yayımlanıyor.
- Yayımlanan `PilotPing-v1.0.6-Source.zip`: GitHub'daki SHA-256 özeti yerel zip ile aynı
  (`73f857a9…5e03`). Zip içindeki `src/tests/plugins/installer/tools` yerel klasörle satır sonu farkı dışında
  aynı; zipte olmayanlar yalnız `tools/manual.html` ve `tools/pause-experiment.ps1`.
- Guardian: en yeni yerel kaynak `FlightOLEDGuardian-v0.5.7`; GitHub deposu da bu sürümün README'sinde.
  Guardian için dosya dosya karşılaştırma yapılmadı.

## Bulgular ve kararlar
| Dosya / sınıf | Ne yapıyor | CheckerenList kararı |
|---|---|---|
| `PilotPing/Msfs.cs` · `Msfs` | Resmi x64 SimConnect C ABI; `Open` → veri tanımı → saniyelik istek → `GetNextDispatch`; tek paket hatasında bağlantıyı düşürmüyor; 4 sn'de yeniden abone, 9 sn'de yeniden bağlanma | **Uyarlandı** (`MsfsSource`). Eklendi: 2020/2024 ayrımı (OPEN mesajı), `AircraftLoaded` yolu, her sinyal ayrı tanım. **Çıkarıldı:** `PAUSE_ON/OFF` yazması, iniş/pist kodu |
| `PilotPing/Msfs.cs` · `OptionalSources` | Eklenti LVar'larını SimConnect ile okuyor (Fenix, PMDG…) | Yöntem alındı; adlar koddan çıkarılıp **profil JSON'una** taşındı |
| `Core/AutopilotReader.cs` | LVar yalnız bir kez "açık" görüldükten sonra güvenilir sayılıyor | Fikir genelleştirildi: 0 okuyan LVar, var olduğunu kanıtlamadan "OFF" sayılmaz |
| `Core/PauseDetector.cs` | `Pause_EX1`, konum ve `ABSOLUTE TIME` ile duraklatma (2024'te saat akabiliyor) | **Aynen kopyalandı**; ek olarak `Sim=0` durumu korunuyor |
| `installer/SimConnectFiles.cs` | Eksik DLL sorunu: SDK, Steam, Xbox, Fenix/BeyondATC/FSUIPC konumlarını tarıyor, x64 PE denetliyor | **Aynen kopyalandı**; yayın betiği DLL'i uygulamanın yanına da koyuyor |
| `PilotPing/XPlane.cs` · `XPlane` | X-Plane yerel Web API (REST), DataRef kimliği çözme | **Uyarlandı** (`XPlaneSource`), yalnız GET; dizi indeksi ve kimlik DataRef'leri eklendi. PilotPing'de de canlı doğrulanmamış (EXPERIMENTAL) |
| `Core/Presence.cs` · `PhaseDetector` | Dikey hız + 30 sn kararlılıkla basit aşama | **Yeniden yazıldı** (`PhaseEngine`): checklist için pushback, kalkış koşusu, RTO, pas geçme, touch-and-go, havada başlama gerekiyor |
| `Core/AirborneConfirmation.cs` | Yükleme anındaki tek "havada" örneğini yok sayıyor | Kural alındı (3 sn onay) |
| `PilotPing/ErrorLog.cs`, `Storage.cs` | Boyut sınırlı yerel log, atomik ayar kaydı | Aynı yaklaşım (`Log`, `SettingsStore`) |
| `PilotPing/InputActivity.cs`; Guardian `Windows/WindowsServices.cs` | **Fare/klavye takılması:** sistem geneli düşük seviyeli kancalar kaldırılıp Raw Input'a geçilmiş (PilotPing 0.1.24, Guardian README); 1.0.3'te sim kapanınca izleme de durduruluyor | CheckerenList kanca da Raw Input da **kullanmıyor**. Yalnız isteğe bağlı `RegisterHotKey`; bas-konuş tuşu yalnız mikrofon açıkken sorgulanıyor; fare izlenmiyor |
| Guardian `MainWindow.xaml.cs` | `RegisterHotKey` / çıkışta `UnregisterHotKey` | Aynı yöntem (`Bindings`) |
| Guardian `SimConnect/SimConnectProvider.cs` | Bağlantı denemeleri arasında bekleme | Aynı: sim kapalıyken seyrek deneme |
| `tools/publish.ps1` | Kendi başına çalışan win-x64 yayın, DLL export doğrulama, yasaklı dosya denetimi | Sadeleştirildi (`tools/yayinla.ps1`); kurulum programı sonraki sürüm |
| `tests/PilotPing.Tests` | Bağımlılıksız test çalıştırıcısı | Aynı biçim |

PilotPing ve Guardian klasörlerinde hiçbir dosya değiştirilmedi.
