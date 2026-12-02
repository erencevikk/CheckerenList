# Ekip ve incelemeler (26.11.2026)

Güncel ortak devir kaydı: [CheckerenList ortak durum raporu](CheckerenList_Ortak_Durum_Raporu.md).

| Araç | Gerçekte ne oldu |
|---|---|
| Claude Sonnet | Ana geliştirici: inceleme, kod, derleme, testler, birleştirme |
| Claude Opus | İki yanıt alındı. (1) Mimari + aşama + otomatik doğrulama: 12 bulgu. (2) İlk çalışan prototip kod incelemesi: 8 bulgu |
| ChatGPT / GPT | Codex CLI ile `gpt-6.2-sol` (yüksek akıl yürütme), salt okunur kod incelemesi: 12 bulgu — [metin](incelemeler/gpt-inceleme-1.md). ChatGPT masaüstü uygulaması kullanılmadı |
| Gemini | **Gemini CLI** yanıt verdi (ilk denemede 503). Logo, yazılı logo, simge seti, gündüz/gece renkleri, yerleşim notu: `design/gemini/`. **Antigravity uygulaması kullanılmadı** |
| Küçük modeller | Kullanılmadı |

## Uygulananlar
- **Opus 1:** sinyal tazeliği kuralı netleşti; yeniden bağlantıda ilerleme korunuyor; daha sıkı yeni bacak,
  seyir/alçalma kararı; sim hızı ≠1x iken otomatik onay kapalı; 2 sn kararlılık; tetik titremesi toleransı.
  *Uygulanmayan:* aşama sürelerini sim zamanıyla ölçmek (duvar saati hızlandırmada eşiği kısaltmıyor);
  pushback/motor için ayrı bayrak modeli; LVar “canlılık değişkeni” (doğrulanmış aday yok).
- **GPT:** SimConnect Bool normalizasyonu; eski kayıtların hemen düşürülmesi; uçuş yüklemenin yeniden
  bağlantıdan ayrılması; kararlılığın gerçek sinyal okumasıyla sayılması; güven anahtarına birim/ölçek;
  Fenix A319/320/321 seçim anahtarı; `Sim=0`; komut/cevap çakışması; X-Plane DataRef yeniden çözme ve dizi denetimi.
  *Uygulanmayan:* kapatma yarışı (kaynaklar aynı görevde kapatılıyor); `VERSION_MISMATCH` için sıradaki DLL.
- **Opus 2:** okunmamış maddeye onay yok ve çift basma koruması; ses telemetriyi geçersiz kılamaz; susma
  saati düzeltmesi; inişten sonra beacon açıkken Before Start sunulmaz; motor verisi okunmadan aşama yok;
  yerde motorlar çalışırken başlamada geçmiş liste okunmaz; teklif kuyruğu; uzun duraklatma kopma sayılmaz;
  sim döngüsü hatadan sonra sürer; RTO sonrası biten liste yeniden sunulmaz.

Gemini'nin gündüz vurgu rengini kontrast için koyulaştırdım. Simge seti (`icons.svg`) ve yerleşim notundaki
simgeli düğmeler henüz arayüze alınmadı; düğmeler metinli.

## Boeing revizesi (26.11.2026)
Claude Opus ile bir tur daha: kaynak bulguları ve tetik önerileri tartışıldı. Uygulananlar: “Flaps” (after landing)
maddesinden “set” cevabı çıkarıldı; engine start switch maddelerine MAX notu; cevap listesinde iFly/PMDG okuma farkı;
tetikler yalnız [öneri](B737_TETIK_ONERISI.md) olarak yazıldı. Bu turda GPT ve Gemini’ye danışılmadı.

**Bekleyen inceleme:** Opus'un sürüm öncesi incelemesi, canlı sim testinden sonra, yayımlamadan önce yapılacak.

29.11.2026 19:30: Claude teknik incelemesi ve Codex’e devir ortak raporun sonunda (“Claude Teknik İncelemesi ve Codex’e Devir”). İlk görev: G1.

29.11.2026: Codex için üç günlük görev sırası ve Eren’in K1–K3 / sim izni kararları: [CODEX_GOREV_SIRASI.md](CODEX_GOREV_SIRASI.md).

01.12.2026: Antigravity oturumu (`0.4.6` → `0.6.2`) tam sohbet, kararlar, beyin fırtınası ve teknik devir raporu: [ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md](ANTIGRAVITY_OTURUM_VE_SOHBET_RAPORU_2026-12-01.md).
