MSFS 2024 ve CheckerenList projesi için bir yapay zekâ ajanının ( Claude Code vb.) gerçekleştireceği canlı test süreci üzerine teknik değerlendirmem ve önerilerim aşağıdadır.

### a. MSFS 2024 Sentetik Girdi (Fare/Klavye) Durumu
MSFS 2024, önceki sürüme göre girdi güvenliğinde (UAC ve odaklanma) daha hassastır.
*   **Engeller:** Simülatör "Yönetici" (Admin) olarak çalışıyorsa, ajan düşük yetkili bir terminalden gönderdiği `SendInput` komutlarını göremez. Ayrıca, simülatörün odaklanmış (focus) olması gerekir.
*   **Çözüm:** Simülatörü **Kenarlıksız Tam Ekran (Borderless Windowed)** modunda tutmak ve ajanın her tıklama öncesi pencereye odaklanmasını sağlamak kritiktir. 3D kokpit düğmeleri için fare koordinatları, kamera açısı değiştikçe geçersiz kalır. Bu nedenle ajan, düğmelere basmak için fare yerine **SimConnect Event** veya **L:var** yazımı yapacak yardımcı bir "Stimulator" script kullanmalıdır.

### b. Uçak Bazlı Veri Okuma ve Kontrol Stratejisi

| Uçak | Okuma Yolu (En Güvenilir) | Yazma/Kontrol Yolu | Öneri |
| :--- | :--- | :--- | :--- |
| **PMDG 737** | **PMDG SDK (Client Data)** | SimConnect Control Events | Önce bununla başlanmalı. `EnableDataBroadcast=1` ile tüm sistem durumu SimConnect üzerinden (offset değil, özel veri blokları ile) okunabilir. |
| **iFly 737 MAX** | **L:vars (WASM)** | L:vars / H:vars | MobiFlight WASM modülü veya FSUIPC7 üzerinden L:var okuması yapılmalı. Standart SimVar'lar sistemin %30'unu ancak görür. |
| **Fenix A320** | **L:vars / Fenix Bridge** | L:vars | En karmaşık olanı. Fenix'in kendi değişkenleri SimConnect'in uzağındadır. MobiFlight/FSUIPC şarttır. |

**Hangi Boeing?** Kesinlikle **PMDG 737-800**. SDK'sı çok dökümante edilmiştir ve `CheckerenList`'in en çok ihtiyaç duyduğu "özel sistem durumları" (IRS, Window Heat vb.) burada en kararlı şekilde bulunur.

### c. Gerçekçi Test Planı (Cold & Dark -> Securing)
Ajanın uçağı "manuel" uçurması (kalkış rotasyonu, iniş flare) mümkün değildir. Bu yüzden hibrit bir plan uygulanmalıdır:
1.  **Hazırlık:** Park pozisyonunda (Gate) başla. Ajan, kokpitteki düğmeleri (L:vars veya script ile) sırayla açarak **Preflight** ve **Before Start** checklistlerini tetikler.
2.  **Motor Çalıştırma ve Taksi:** MSFS'in "AI Pilot" (Yapay Zekâ Pilotu) taksi için kullanılabilir ancak güvenilmezdir. Bunun yerine ajan, simülatörün "Ready for Takeoff" (Kalkışa Hazır) özelliğini kullanarak uçağı piste ışınlayabilir.
3.  **Kalkış ve Tırmanış:** Pist başında ajanın "gaz açması" (Throttle) yeterlidir. Uçak yerden kesilince otopilot (LNAV/VNAV) devreye alınır.
4.  **İniş:** MSFS'in "Approach" (Yaklaşma) başlangıç noktasını seç. Bu, uçağı iniş takımları açık, glideslope üzerinde başlatır. **Landing** checklisti burada canlı test edilebilir.

### d. Testin Kanıt Değeri ve Doğrulama
Ajanın bir L:var değerini `1` yapması (ör. `L:S_MIP_PARKING_BRAKE = 1`), bazen kokpitteki kolu hareket ettirir ama uçağın iç mantığını (logic) tetiklemeyebilir.
*   **Doğrulandı Denemez:** "Değişkeni yazdım, CheckerenList okudu" demek yeterli değildir.
*   **Doğrulandı Denir:** "Değişken yazıldı -> Uçağın sisteminde gerçek bir değişiklik oldu (ör. motor devri arttı veya ses duyuldu) -> CheckerenList bunu algılayıp checklist maddesini geçti."

### e. Riskler ve Önlemler
*   **WASM Kilitlenmesi:** Çok sık L:var okuma/yazma simülatörü çökertebilir. Polling süresi 100ms'den düşük olmamalıdır.
*   **UAC/Focus Çakışması:** Ajan ekran görüntüsü alırken simülatörün takılması.
*   **Önlem:** Test sırasında `ucus-gunlugu.txt` dosyasını `tail -f` (PowerShell'de `Get-Content -Wait`) ile izleyip anlık hataları ajan yakalamalıdır.

### f. İlk 30 Dakikalık Deneme Önerisi (Başarı Ölçütlü)

1.  **Adım (5 dk) - Bağlantı Testi:** MSFS'i PMDG 737 ile aç. Ajan, SimConnect üzerinden uçağın adını (`TITLE`) doğru okuyabiliyor mu?
    *   *Başarı:* `MsfsSource.cs` üzerinden uçağın "PMDG 737-800" olduğu loglarda görülmeli.
2.  **Adım (10 dk) - Statik Tetikleme:** Park frenini elinle çek/bırak. CheckerenList bunu `ucus-gunlugu.txt` içinde "Signal: b737.parkBrake changed" olarak görüyor mu?
    *   *Başarı:* Logda park freni değişikliğinin ve ilgili checklist maddesinin yeşile dönmesinin teyidi.
3.  **Adım (15 dk) - Ajan Müdahalesi:** Ajan bir PowerShell scripti ile (FSUIPC veya SimConnect üzerinden) `LIGHT BEACON` değişkenini `1` yapsın.
    *   *Başarı:* CheckerenList'in **Before Start** checklistindeki "Anti collision light? On" maddesini otomatik olarak "Verified" (Doğrulandı) sayması.

**Sonuç:** Ajanın en büyük gücü, uçağın durumunu (L:vars) değiştirip CheckerenList'in buna tepkisini (loglar üzerinden) milisaniyelik hassasiyetle raporlaması olacaktır. Uçuşun zor kısımları (iniş/kalkış) için "Slew" (Y) modu veya "Approach" başlangıçları kullanılmalıdır.
