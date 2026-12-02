# Föy 4: iniBuilds A320neo V2 ve FlyByWire A32NX (01.12.2026)

Amaç: MSFS 2024 üzerinde `iniBuilds / Microsoft A320neo V2` (`a32x-inibuilds`) ve `FlyByWire A32NX` (`a32x-flybywire`) eklentilerinin `L:` kokpit değişkenlerini doğrulamak, otomatik profil geçişini ve yer tetik/doğrulama zincirini canlı sınamak.

## 1. Sinyal keşfi ve profil düzeltmeleri (`0.5.1`)

İlk canlı denemede (`23:58:14`–`00:01:00`) `iniBuilds A320neo V2` uçağının standart `CABIN SEATBELTS ALERT SWITCH` değerini güncellemediği (`0` kaldığı), buna karşılık `SimKayit` üzerinden gerçek `L:INI_SEATBELTS_SWITCH` (`2 = OFF, 1 = AUTO, 0 = ON`) değerinin anlık değiştiği yakalandı. Ardından her iki uçağın kurulu paket kaynakları (`StreamedPackages\fs24-microsoft-aircraft-a320neo\content\data\panelstates\cold_and_dark.ini` ↔ `ready_for_takeoff.ini` farkı, `flybywire-aircraft-a320-neo\...\aircraft_preset_procedures.xml` / `index.js` / `sd.js` ve `C:\FSUIPC7\events.txt`) taranarak tüm 24 sinyal eşlemesi güncellendi:

| Alan | `a32x-inibuilds` (`v1.1`) | `a32x-flybywire` (`v1.1`) |
|---|---|---|
| Seat belts (`1 = ON`) | `L:INI_SEATBELTS_SWITCH` (`2→0, 0→1`, `1=AUTO` okunmaz) | `CABIN SEATBELTS ALERT SWITCH` (`0/1`) |
| ADIRS 1–3 (`0/1/2`) | `L:INI_IRS1_STATE` .. `IRS3_STATE` | `L:A32NX_OVHD_ADIRS_IR_1..3_MODE_SELECTOR_KNOB` |
| Batarya 1–2 (`0/1`) | `L:INI_OVHD_ELEC_BAT_1/2_PB_IS_AUTO_SWITCH` | `L:A32NX_OVHD_ELEC_BAT_1/2_PB_IS_AUTO` |
| Beacon (`0/1`) | `L:INI_BEACON_LIGHT_SWITCH` (`std.beacon` dâhil) | `LIGHT BEACON` |
| Strobe ON (`std.strobe`) | `L:INI_STROBE_LIGHT_SWITCH` (`2/1→0, 0→1`) | `L:LIGHTING_STROBE_0` (`2/1→0, 0→1`) |
| Sol / sağ Landing light | `L:A320_LANDING_LIGHT_SWITCH_LEFT/RIGHT` (`2/1→0, 0→1`) | `L:LIGHTING_LANDING_2` / `3` (`2/1→0, 0→1`) |
| Nose / Wing light | `L:INI_TAXI_LIGHT_SWITCH` (`2/1/0→0/1/2`), `L:INI_WING_LIGHT_SWITCH` | `L:LIGHTING_LANDING_1` (`2/1/0→0/1/2`), `LIGHT WING` |
| APU bleed (`0/1`) | `L:INI_APU_BLEED_BUTTON` | `L:A32NX_OVHD_PNEU_APU_BLEED_PB_IS_ON` |
| Pack 1–2 (`0/1`) | `L:INI_PACK1_BUTTON`, `L:INI_PACK2_BUTTON` | `L:A32NX_OVHD_COND_PACK_1/2_PB_IS_ON` |
| Emergency exit (`0/1/2`) | `L:INI_EMER_EXIT_SWITCH` (`2→0, 1→1, 0→2`) | `L:XMLVAR_SWITCH_OVHD_INTLT_EMEREXIT_Position` (`2→0, 1→1, 0→2`) |
| Engine mode (`0/1/2`) | `L:INI_IGNITION_KNOB` | `L:XMLVAR_ENG_MODE_SEL` |
| Radar / PWS | `L:INI_WXR_ON` (`0→1, 1→0`), `L:INI_WX_PWS_SWITCH` | `L:XMLVAR_A320_WEATHERRADAR_SYS`, `L:A32NX_SWITCH_RADAR_PWS_POSITION` |
| TCAS (`0/1/2`) | `L:INI_TCAS_MODE_PEDESTAL` (`0/1→0, 3→1, 2→2`) | `L:A32NX_SWITCH_TCAS_Position` |
| Autobrake (`0..3`) | `L:INI_AUTOBRAKE_LEVEL` | `L:A32NX_AUTOBRAKES_ARMED_MODE` |
| Park freni / T.O CONFIG / STD | `L:INI_PARKING_BRAKE_STATUS`, `L:PUSH_ECAM_TOCONFIG`, `L:XMLVAR_Baro1_Mode` | `L:A32NX_PARK_BRAKE_LEVER_POS`, `L:A32NX_BTN_TOCONFIG`, `L:XMLVAR_Baro1_Mode` |

## 2. MSFS 2024 Canlı Kokpit Doğrulaması (01.12.2026, `00:13`–`00:44`)

- **`iniBuilds A320neo V2` (`SimObjects\Airplanes\microsoft-a320neo\presets\inibuilds\a20n\config\aircraft.CFG`):**
  - Otomatik `a32x-inibuilds` eşleşmesi (`0` reddedilen profil sinyali).
  - Canlı doğrulanan kumandalar: Batarya 1–2 (`0 → 1`), ADIRS 1–3 (`0 → 1 NAV`), Strobe (`OFF=2 ↔ AUTO=1`), Seat belts (`OFF=2 → AUTO=1 (NaN) → ON=0 (1)`), Emergency exit (`OFF=2 → ARM=1`), Pack 1–2 (`1`), Park freni (`1`), Takım kolu (`1`).
  - `00:35:23`'te Seat belts `ON` yapıldığında `Cockpit preparation` sayacı başladı ve tam 180 sn sonra **`00:38:24`'te** `read cockpit_preparation (its moment)` otomatik tetiklendi.
- **`FlyByWire A32NX`:**
  - Simde uçak değiştirildiğinde (`00:39:26`) hem `CheckerenList` hem `SimKayit` yeniden başlatılmadan otomatik olarak `a32x-flybywire` profiline geçti (`0` reddedilen profil sinyali).
  - Canlı doğrulanan kumandalar: Batarya 1–2 (`00:40:48` `0 → 1`), ADIRS 1–3 (`00:40:52` `0 → 1 NAV`), Sol altimetre `STD ↔ QNH` (`00:40:25` `1`, `00:40:54` `0`), Seat belts (`00:41:06` `0 → 1`), Emergency exit (`00:41:11` `0 OFF → 1 ARM`), Park freni (`1`).
  - Tam 180 sn sonra **`00:44:07`'de** `read cockpit_preparation (its moment)` otomatik açıldı; pilotun onayladığı 5 maddenin tamamı (`seat_belts=1`, `adirs1..3=1` dâhil) **`Mismatch = 0`** ile tamamlandı.
  - Tam parktan parka uçuş bu iki uçakta henüz koşulmadı (yerde sinyaller ve ilk otomatik tetik/madde doğrulaması tamamlandı).

### Kanıt Dosyaları
- [Uçuş ve tetik günlüğü](../kanit/0.5/eren-canli-ucus/ucus-gunlugu.txt)
- [Tamamlanan madde geçmişi](../kanit/0.5/eren-canli-ucus/history/2026-12-01.jsonl)
- [İlk iniBuilds keşif SimKayit CSV](kayitlar/kayit_2026-11-30_235213.csv)
- [Düzeltme sonrası iniBuilds + FlyByWire SimKayit CSV](kayitlar/kayit_2026-12-01_001306.csv)
