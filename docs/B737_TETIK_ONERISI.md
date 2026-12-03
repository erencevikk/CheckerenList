# B737 ailesi: checklist tetikleri

26.11.2026, Eren'in onayıyla. PMDG 737 serisi ve iFly 737 MAX.

| # | Liste | Başlama anı |
|---:|---|---|
| 1 | Preflight | Parkta dört window heat ON yapıldıktan 7 dakika sonra (03.12.2026; önceden 3 sn) |
| 2 | Before start | Preflight tamamlandıktan sonra, parkta, motorlar kapalıyken APU ON/START yapılınca. APU önceden açıldıysa Preflight biter bitmez |
| 3 | Before taxi | İki motor çalışıyor ve uçak duruyorken flap indirilince |
| 4 | Before takeoff | Taksi başlayınca |
| 5 | After takeoff | Tırmanışta flap UP |
| 6 | Descent | Alçalmada yalnız “hazır” der |
| 7 | Approach | Alçalırken 10.000 ft altında |
| 8 | Landing | İniş takımı indirilince (pas geçmeden sonra kol yeniden hareket etmeli) |
| 9 | After landing | Teker koyduktan 1 dakika sonra |
| 10 | Shutdown | Uçuştan sonra parkta iki motor da durunca |
| 11 | Secure | Shutdown tamamlanınca, iki IRS OFF olunca (29.11.2026’dan beri PMDG’de de) |
| 12 | Electrical power down | Secure tamamlanınca yalnız “hazır” |

**v0.3.0:** kutular baştan işaretli; Descent, Electrical power down ve PMDG’de Secure da kendiliğinden okunur (kutu kaldırılırsa yalnız “ready”).

**29.11.2026 (Eren’in isteği):** Approach, Descent’ten önce okunmaz: Approach’un anı geldiğinde Descent henüz okunmadıysa önce Descent okunur, Approach sırasını bekler.

Yalnız yapay telemetriyle test edildi; canlı simde denenmedi. PMDG standart kokpit değerlerini doğru yansıtmayabilir. IRS yalnız iFly profilinde okunur. Window heat ve APU: iFly’da paket dosyalarındaki `L:VC_Window_Heat_1..4_SW_VAL` ve `L:VC_APU_SW_VAL` (0 = kapalı, sıfırdan büyük = açık varsayıldı), ayrıca standart `APU PCT RPM`; PMDG’de standart `WINDSHIELD DEICE SWITCH`, `APU SWITCH`, `APU PCT RPM`. Bu veriler okunmazsa liste kendiliğinden başlamaz; adıyla açılır. APU yerine yer gücü kullanılırsa Before start da adıyla açılır. Eşikler Boeing SOP değeri değildir (FCOM/SOP okunmadı).

**29.11.2026:** PMDG’de window heat ve APU anahtarı artık standart değerlerden değil PMDG’nin veri yayınından okunur
(`EnableDataBroadcast=1`). Standart değerler PMDG’de hiç değişmediği için Preflight canlıda gelmiyordu. Düzeltmeden
sonra MSFS 2024’te PMDG 737-800 ile Preflight (dördüncü window heat’ten sonra) ve Before start (Preflight tamamlanıp
APU açıkken) kendiliğinden geldi; diğer listeler canlıda denenmedi.
