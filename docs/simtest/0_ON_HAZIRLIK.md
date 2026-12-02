# Canlı test: ortak ön hazırlık

Sıra: **1) PMDG 737-800 → 2) iFly 737 MAX 8 → 3) Fenix A320.** Her uçak için ayrı föy. Henüz hiçbiri denenmedi.

## Hazır olanlar (29.11.2026)
| | Durum |
|---|---|
| Kayıt aracı `tools\SimKayit` | Derlendi. Sim kapalıyken bekliyor. PMDG alan yerleri (366 satır, 916 bayt) ikinci bir hesapla (Python) aynı. Sime yazan çağrı yok. **Canlı simde denenmedi** |
| Uygulama 0.4.1 | `release\CheckerenList-0.4.1\CheckerenList\` içine açıldı; profilleri depodakilerle aynı |
| Uygulama testleri | 113 geçti, 0 kaldı |
| PMDG veri yayını | `737_Options.ini` içinde açık. Veri gerçekten geliyor mu: canlıda belli olacak |

## Test günü, senden
- [ ] **IVAO istemcisi** kapalı ya da bağlanmamış.
- [ ] **ActiveSky**, **Ultra Turbulence Live**, **GSX** kapalı. ChasePlane de kapalı olsun (kamerayı oynatabilir; tahmin).
- [ ] AutoFPS ve FSRealistic sorun çıkarırsa kapatılacak.
- [ ] Joystick, throttle ve WinWing panellerine test sırasında dokunulmayacak.
- [ ] Test süresince ekran, fare ve klavye bende. Durdurmak istersen yaz.

## Test günü, ben
1. Çalışan CheckerenList'i kontrol ederim. MSFS açılışında **0.4.0** kendiliğinden açılacak şekilde kayıtlı; tek kopya ve **0.4.1** olmalı. Gerekirse açılan 0.4.0'ı kapatıp 0.4.1'i açmak için sana sorarım. Uygulama 0.4.1 açılınca MSFS açılış kaydını yeni sürüme güncelleyebilir.
2. Eski uçuş günlüğünün (`%LOCALAPPDATA%\CheckerenList\ucus-gunlugu.txt`) kopyasını alırım.
3. Kayıt aracını başlatırım:

```powershell
dotnet run --project F:\Claude\CheckerenList\tools\SimKayit
```

Kayıtlar `docs\simtest\kayitlar\` klasörüne gider. Durdurmak: Ctrl+C ya da o klasörde `dur` adlı bir dosya.

4. Ekran ve fare izni isterim (MSFS ve CheckerenList için). Oyun ayarı, tuş ataması, hesap ve mağazaya dokunmam.

## Not (29.11.2026 gecesi)
Eren programla düğme oynatmaya izin verdi (`tools\SimKumanda`, sime yazar; “her şeye basabilirsin”). Uçak kartı
çift tıkla seçiliyor; menü düğmeleri fare tuşu kısa süre basılı tutulunca çalışıyor.

## Kurallar
- Uygulama da kayıt aracı da sime **yazmaz**. Düğmeleri yalnız fareyle tıklarım. Programla düğme oynatmak gerekirse önce sorarım.
- Tıklama ilk 8 dakikada çalışmazsa dururum; sen basarsın, ben kaydederim.
- Her adımda: tek kumanda → en az 5 sn bekle (süresi yazan adımda o kadar) → ekran görüntüsü → kayıt ve günlük.
- Aynı düğmeye sonuç görmeden ikinci kez basmam.
- Sonuç sözleri: **geçti** / **kaldı** / **denenemedi**. Slew, hızlandırılmış sim ya da elle açılan liste "geçti" sayılmaz.
- Ses ve mikrofon bu testte **denenmez**.
- Uçağın cold & dark nasıl yükleneceği üç uçakta da doğrulanmadı; kokpitten kontrol edeceğim.
- Liste açılıp beklerse maddelerini ekrandan onaylarım. Sonraki listenin şartı "öncekinin tamamlanması" olan yerlerde bu gerekli.
