# Görüş isteği: bir yapay zekâ ajanı MSFS 2024'te CheckerenList'i canlı nasıl test edebilir?

Proje kökü: F:\Claude\CheckerenList. YALNIZ OKU: dosya değiştirme, simülatör/uygulama başlatma, simülatöre veri yazma.

## Amaç
CheckerenList (C#/WPF, salt-okur yardımcı pilot) Boeing/Airbus checklistlerini doğru anda okur.
Ajan (Claude Code), bu Windows 11 bilgisayarda MSFS 2024'ü açıp uçak seçip uygulamayı canlı denemek istiyor.
Sıra: ÖNCE Boeing, SONRA Fenix A320. FSLabs yok. Henüz hiçbir canlı deneme yapılmadı.

## Ajanın araçları
- Masaüstü denetimi: ekran görüntüsü (birincil ekran), fare tıklama/sürükleme/tekerlek, tuş basma ve basılı tutma.
  Her işlem birkaç saniye gecikmeli. Joystick ekseni yok. Ses duyamaz, mikrofona konuşamaz.
  Yönetici yetkisiyle çalışan pencereleri denetleyemez.
- PowerShell/Bash: program yazıp çalıştırabilir (C#/.NET, Python). Uygulamanın uçuş günlüğünü okuyabilir.

## Bilgisayarda doğrulanan durum
- MSFS 2024 (Store); MSFS 2020 de kurulu. 3 ekran, birincil 3840x2160, sim kenarlıksız tam ekran ayarlı. RTX 5080.
- Community: pmdg-aircraft-738, pmdg-aircraft-77f, pmdg-aircraft-77w, ifly-aircraft-737max8, fnx-aircraft-320/319/321,
  asobo/inibuilds uçakları.
- PMDG 737-800: LocalState\WASM\MSFS2024\pmdg-aircraft-738\work\737_Options.ini içinde EnableDataBroadcast=1.
  SDK: ...\Community\pmdg-aircraft-738\Documentation\SDK\PMDG_NG3_SDK.h ve PMDG_737_MSFS_SDK.pdf
  (%LOCALAPPDATA%\Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\Packages altında).
- FSUIPC7 (C:\FSUIPC7, events.txt var), MobiFlight (WASM modülü ve Connector), Little Navmap, SimBrief, GSX olabilir.
- Uygulama profilleri: profiles\pmdg-737.json (yalnız standart SimVar; PMDG SDK okuma YOK),
  profiles\ifly-737max.json (standart + L:var), profiles\fenix-a320.json (L:var). Listeler ve tetikler:
  profiles\checklists\b737.json, a32x.json. Sim kaynağı: src\CheckerenList.Sim\MsfsSource.cs.
  Örnek veri oynatma: ReplaySource.cs. Testler: tests\CheckerenList.Tests\Program.cs (bir "probe" komutu da var).
- Uçuş günlüğü: %LOCALAPPDATA%\CheckerenList\ucus-gunlugu.txt (liste açılış anlarını ve tetik sinyallerini yazar).

## Düşünülen yollar (çürütmeye / iyileştirmeye çalış)
1. Yalnız ekran + fare: menüler ve 3D kokpit düğmeleri.
2. Ayrı bir test aracı (uygulamadan bağımsız, uygulama salt-okur kalır): SimConnect ile SimVar/L:var okur ve kaydeder;
   gerekirse SimConnect event / L:var yazımı / PMDG SDK control event / iFly arayüzü ile düğmeleri oynatır.
3. Uçuş: MSFS'in kendi otopilotu/AI pilotu, uçağın otopilotu, havada başlangıç ya da Dünya haritasından
   "rampa / kalkış pisti / yaklaşma" başlangıçları, slew, sim hızı.
4. Taksi, kalkış rotasyonu ve iniş: elle uçurmak büyük olasılıkla olanaksız; alternatif (ör. sanal joystick ile
   kapalı döngü kontrol programı, autoland) gerçekçi mi?

## Sorular (Türkçe, en fazla ~1200 sözcük; kanıt ile tahmini ayır, emin olmadığını söyle)
a. MSFS 2024 sentetik fare/klavye girdisini kabul eder mi? Bilinen engeller ve çözümler.
b. PMDG 737, iFly 737 MAX 8 ve Fenix A320'de kokpit sistemlerini programla okuma ve oynatmanın en güvenilir yolu.
   Hangi Boeing ile başlanmalı? Fenix'te hangi yöntem?
c. Cold & dark'tan Securing'e tam tur için gerçekçi plan: hangi aşamalar gerçek uçuşla, hangileri sim'in
   başlangıç seçenekleri/AI/otopilot/autoland ile; hangileri denenemez.
d. Testin kanıt değeri: programla yazılan değer pilotun kokpitte bastığı düğmeyle aynı davranır mı? Nelere
   "doğrulandı" denmemeli?
e. Riskler (uçak eklentisi durumunun bozulması, kontrolcü/eklenti çakışmaları, hesap/ayar değişikliği) ve önlemler.
f. Önerdiğin ilk 30 dakikalık deneme adımları ve her adımın başarı ölçütü.
İnternet erişimin varsa güncel kaynak ver.
