# A32X: checklistler ne zaman başlar

26.11.2026. Akışlar Tandır'ın gerçek uçuş akışı önerisine, karma düzen ve hatırlatma anları Eren'in onayına dayanır.

| Liste | Başlatan | Yedek / hatırlatma |
|---|---|---|
| Cockpit preparation | **Cümle:** “departure briefing completed” | Seat belts ON'dan 7 dakika sonra (03.12.2026 öncesi 3 dk) yalnız “ready” |
| Before start | **Otomatik:** beacon açılınca | — |
| After start | **Otomatik:** APU bleed OFF (iki motor çalışıyorken) | Cümle: “hand signal received” |
| Taxi | **Cümle:** “cabin report received” | Taksi başladıktan 1 dakika sonra “ready” |
| Departure change | Elle | — |
| Line up | **Otomatik:** landing lights | Cümle: “line up flow completed” |
| Approach | **Cümle:** “below ten thousand” | Yerden yaklaşık 10.000 ft altında “ready” (meydan irtifası bilinmediği için AAL yerine yerden yükseklik) |
| Landing | **Otomatik:** iniş takımı indirilince | Cümle: “cabin report received” (havada bu liste demektir) |
| After landing | **Otomatik:** teker koyduktan 1 dakika sonra | Cümle: “after landing flow completed” |
| Parking | **Otomatik:** after landing sonrası durup park freni | Cümle: “parking flow completed” |
| Securing | **Cümle:** “last passenger left” | Parking bittikten 2 dakika sonra, bataryalar hâlâ açıksa “ready” |

**26.11.2026 (v0.3.0):** “kendiliğinden başlasın” kutuları artık baştan işaretli. Yani tabloda “ready” yazan anlarda liste (henüz açılmadıysa) kendiliğinden okunur; kutu kaldırılırsa yalnız “ready” der.

## Cümle kuralları
- Yalnız **bas-konuş** ile ve 0,8 güven eşiğiyle kabul edilir.
- Açılmış ya da bitmiş listeyi yeniden okutmaz. Baştan okutmak için listenin adı söylenir (“taxi checklist”).
- Okunan listeyi kesmez; yeni liste sırada bekler.
- Yalnız doğru uçuş aşamasında geçerlidir. Parking ve Securing cümleleri uçuştan önce sayılmaz.
- Cümleyle açılan liste de zamanı geçince kapanır.
- “ready” listeyi okumaz; “start checklist”, onay tuşu ya da akış cümlesiyle başlar.
- Mikrofonsuz kullanım: Ayarlar'dan **“Akış tamam”** tuşu atanır; her basış o an geçerli sıradaki listeyi açar.

## Henüz yapılmayanlar
- T.O CONFIG düğmesi tetik yapılmadı. Fenix için `L:S_ECAM_TO` FSUIPC7 listesinde var, ama kısa basış saniyelik okumada kaçabilir; canlı simde denenmeli.
- V1/VR/V2/flex değerlerini uçaktan okuma (Tandır'ın isteği) araştırılmadı.

## Doğrulama
Yapay telemetriyle otomatik testler ve Windows'un iki yapay sesiyle tanıma ölçümü: 16/16 akış cümlesi tanındı, 46 benzer söz/telsiz cümlesinden hiçbiri liste açmadı. **Canlı simde ve gerçek sesle denenmedi.**
