# Bağımsız görüş isteği: CheckerenList, FSLabs A321neo geri bildirimi (28.11.2026)

Proje kökü: F:\Claude\CheckerenList. YALNIZ OKU: proje dosyalarını değiştirme, simülatör veya uygulama başlatma.

CheckerenList, uçuş simülatöründe Airbus/Boeing checklistlerini doğru anda okuyan salt-okur bir yardımcı pilot
(C# / WPF). Ana senaryo park alanında cold & dark. Sahibi Eren; arkadaşları deniyor.

## Kanıtlar
- Uçuş günlüğü (0.4.0, profil a32x-generic): docs\inceleme_2026-11-28\ucus-gunlugu.txt
- Profil: profiles\a32x-generic.json · Liste ve tetikler: profiles\checklists\a32x.json · docs\A32X_TETIKLER.md
- Kod: src\CheckerenList.Core\{Scheduler,CopilotSession,Engine,Phase,Verification}.cs, src\CheckerenList.Sim\MsfsSource.cs
- Önceki rapor: docs\RAPOR_Tetik_Zamanlamasi_2026-11-27.md · docs\UYUMLULUK.md
- FSLabs bu bilgisayarda kurulu: F:\FlightSimLabs2024 (yalnız okunabilir).

## Pilotun (FSLabs A321neo, MSFS 2024) şikâyeti, aynen
"after start cl daha 2. motoru bile çalıştırmamışken geldi. taxi checklistin normalde t.o config tuşuna bastıktan
sonra gelmesi gerekli, uçak hareket ettikten bi 15 saniye sonra geldi ve flap setting doğru olmasına rağmen yanlış
olduğunu söyledi. lineup checklist biraz geç geldi, geldiğinde ben flexe bile atmıştım. approach checklist 10000ft
altı ve qnh set edildikten sonra gelmesi gerekli, 12000ftte geldi. landing checklist gear down yaptığımda geldi,
normalde full flap conf olduğunda gelmesi gerekliydi ve landing no blue olmasına rağmen buna da yanlış dedi,
olmadığını iddia etti. parking checklist ve securing aircraft ne yaptıysam otomatik olarak gelmedi."

## İlk analizin (doğrulanmamış sayılmalı; çürütmeye çalış)
Nedenler ve seçenekler (A = ilk öneri):
1. After start: günlükte iki motor combustion=1, APU bleed=0. A: FSLabs'te yalnız "hand signal received". B: canlı testte motor devriyle otomatik.
2. Taxi: Taxi evresinden tam 60 s sonra. A: süre kalksın, yalnız "cabin report received". B: canlı testte T.O CONFIG okumayı dene.
3. Line up: iniş ışığıyla geldi. A: strobe tetik, iniş ışığı yedek. B: aynı kalsın.
4. Approach: AGL<10000 (o an AGL 8327). A: MSL/gösterge irtifası <10000 ve QNH ayarlanınca. B: yalnız cümle.
5. Landing: takım kolu. A: FSLabs'te yalnız "cabin report received". B: full flap tetiği hemen (CONF 3 inişi de var).
6. Parking: std.parkBrake günlükte hep 0. Securing: a32x-generic'te a32x.bat1 sinyali tanımlı değil. A: inişten sonra iki motor durunca Parking, bittikten 2 dk sonra Securing. B: yalnız cümle.
7. "Negative": doğrulanmamış standart okuma farklı. A: FSLabs'te flap ve landing no blue okumayla karşılaştırılmasın. B: canlı teste kadar aynı.
Ek: ayrı a32x-fslabs profili; günlüğe madde cevapları, Negative anındaki değerler ve sinyal değişimleri yazılsın.

Eren'in daha önce verdiği kararlar: "kendiliğinden başlasın" işaretleri açık kalsın; birden çok doğru konumu olan
maddeler pilotun cevabını beklesin; tetik değişikliği ancak Eren onayıyla.

## Henüz karar verilmemiş / açık işler (bunlar için de tavsiye ver)
a. Tek cevaplı maddelerde "checked" kabul edilsin mi?
b. Fenix predictive windshear L:S_WR_PRED_WS (0 kapalı, 1 açık): ikisi birlikte okunsun / yalnız radar uyarsın / olduğu gibi.
c. Salt okunur "Checklist kartı" sekmesine başlatma düğmesi veya ayrı pencere.
d. Radar + predictive windshear tek okumayla kontrol ediliyor.
e. Küçük Vosk en-US modeli Eren'in sesindeki "On" cevabını "ah/arm" duyuyor; "config" sözcüğü modelde yok.
f. Diğer erken tetik durumları (erken açılan ışıklar, çok kısa taksi). docs ve CheckerenList_Profesyonel_Degerlendirme.md'ye bak.
g. V1/VR/V2/flex okuma, T.O CONFIG tetiği.
h. Canlı sim doğrulaması: Eren FSLabs'te kısa bir testle neyi, hangi sırayla ölçmeli?
i. THY kaynaklı checklist metni içeren paketin dağıtımı.

## İstenen çıktı (Türkçe, en fazla ~1500 sözcük)
Her madde (1-7, a-i) için: teşhise katılıyor musun (kanıtla, dosya:satır), önerin (A/B/başka), güven düzeyi,
riskler. Gözden kaçan kök nedenleri ve ilk analizdeki hataları özellikle ara. Kanıt ile tahmini ayır.
