namespace CheckerenList.Core;

/// <summary>One version's user-facing changes, localized via I18n.</summary>
public sealed record ReleaseNote(AppVersion Version, IReadOnlyList<(string Turkish, string English)> Entries)
{
    public IReadOnlyList<string> Lines(string? language) =>
        Entries.Select(e => I18n.T(language, e.Turkish, e.English)).ToList();
}

/// <summary>
/// The "What's new" window shown once after an update.
/// </summary>
public static class ReleaseNotes
{
    public static readonly IReadOnlyList<ReleaseNote> All =
    [
        new(new AppVersion(0, 6, 32),
        [
            ("MSFS 2024 EFB tablet uygulaması: CheckerenList artık uçak içi EFB'de uygulama olarak açılıyor (VR dahil). Açılışta Community klasörüne kurulum/güncelleme önerilir; Ayarlar → Gelişmiş bölümünden elle kurulabilir ve Community klasörü değiştirilebilir. Gerçek EFB/VR içinde henüz denenmedi.",
             "MSFS 2024 EFB tablet app: CheckerenList now opens as an app in the in-cockpit EFB (including VR). At startup it offers to install/update it in the Community folder; Settings → Advanced also installs it manually and lets you change the Community folder. Not yet tested inside the EFB/VR."),
            ("Pist başlangıcı düzeltmeleri: kalkıştan hemen sonra yanlış Approach checklistinin okunması ve geç gelen runway sinyali yüzünden Before start'ın erken okunması engellendi; geç runway sinyali için 45 sn bekleniyor.",
             "Runway-start fixes: prevented the Approach checklist from being read right after take-off and Before start from being read too early when the runway signal arrives late; the runway signal is now awaited for up to 45 s.")
        ]),
        new(new AppVersion(0, 6, 31),
        [
            ("MSFS'in başlattığı (EXE.xml) kopya, MSFS kapanınca 10 saniye sonra kendiliğinden çıkar. Elle ya da Windows'la açılan kopya açık kalır. Ayarlar → Hızlı kurulum → MSFS kapanınca kapatılabilir.",
             "The copy MSFS started (EXE.xml) closes by itself 10 seconds after MSFS has gone. A copy started by hand or by Windows stays open. Settings → Quick setup → When MSFS closes turns it off."),
            ("Bağlantının kopması tek başına çıkış nedeni değildir; uçuş günlüğü ve konuşma tamamlanır, ön planda açık pencere varsa gizlenene/küçültülene kadar beklenir.",
             "Losing the link alone does not exit; the flight log and speech finish first, and a window open in the foreground delays exit until it is hidden or minimised.")
        ]),
        new(new AppVersion(0, 6, 30),
        [
            ("Kneeboard sayfasına aktif maddeyi takip eden büyük, yüksek kontrastlı VR görünümü (?vr=1) ve Ayarlar'a OpenKneeboard, OVR Toolkit ve XSOverlay için VR'da kullan bölümü eklendi. VR gözlükle henüz denenmedi.",
             "Kneeboard now has a large, high-contrast VR view (?vr=1) that follows the active item, plus a Use in VR section in Settings for OpenKneeboard, OVR Toolkit, and XSOverlay. Not yet tested in a VR headset."),
            ("Ses seviyesi artık %200'e kadar açılabiliyor; limiter patlamayı önler. Ayarlar → Hızlı kurulum → Ses seviyesi.",
             "Volume now goes up to 200%; a limiter keeps it from clipping. Settings → Quick setup → Volume.")
        ]),
        new(new AppVersion(0, 6, 28),
        [
            ("10.000 ft anonsu artık ATC'yi beklemez; geçiş anında söylenir, yarıda kesilirse tekrar edilir.",
             "The 10,000 ft call no longer waits for ATC; it is said at the crossing, and repeated if it is cut off."),
            ("ATC yüzünden kesilen \"checklist ready\" ve \"checklist complete\" boşlukta tekrar söylenir; sırasını bekleyen checklist 8 sn sessizlikte açılır.",
             "A “checklist ready” or “checklist complete” cut off by the radio is said again, and a waiting checklist opens after 8 s of ATC silence.")
        ]),
        new(new AppVersion(0, 6, 27),
        [
            ("Yeni uçak: Embraer Phenom 300E (FSReborn), 12 checklist. Uçakta henüz denenmedi; yalnız standart simülatör değerleri okunur, kalan maddeleri sen onaylarsın.",
             "New aircraft: Embraer Phenom 300E (FSReborn) with 12 checklists. Not yet tried in the aircraft; only standard simulator values are read and you confirm the other items."),
            ("Windows sesiyle okunan son checklist cümleleri de artık Eren'in sesiyle okunuyor.",
             "The last checklist lines that used the Windows voice are now read in Eren's voice.")
        ]),
        new(new AppVersion(0, 6, 26),
        [
            ("Yeni varsayılan Rahat ses onayı: bas-konuş basılıyken ret veya komut dışında söylediğin her şey maddeyi onaylar; \"start\" ya da adın bir kısmı checklist açar. Ayarlar'da Normal ve Sıkı duruyor.",
             "Relaxed voice confirmation is the new default: with push-to-talk held, anything except a refusal or a command confirms the item, and “start” or part of a name opens a checklist. Settings offers Normal and Strict."),
            ("Bas-konuş bırakıldıktan sonra 0,3 sn daha dinlenir, kısa cevaplar artık düşmez ve \"landing no blue\" ret sayılmaz.",
             "Listening continues for 0.3 s after push-to-talk is released, short answers are no longer dropped, and “landing no blue” is no longer taken for a refusal.")
        ]),
        new(new AppVersion(0, 6, 25),
        [
            ("Bas-konuş, açık checklistte ATC beklemesini hemen kaldırır. Elle verilen Bekle komutu için Devam et gerekir.",
             "Checklist push-to-talk releases an ATC hold immediately. A manual hold still requires Resume."),
            ("Uçuş raporları seçili dili kullanır. İlk kurulum Başlat düğmesiyle tamamlanır.",
             "Flight reports use the selected language. First-run setup completes when you select Start.")
        ]),
        new(new AppVersion(0, 6, 24),
        [
            ("Sesle istenen checklistlerde ATC duraklatması yok: Mikrofonla başlattığın veya yanıtladığın bir checklist, tüm maddeleri bitene kadar arkada ATC konuşuyor olsa bile duraklamadan devam eder.",
             "No ATC pause during voice-requested checklists: Once you start or answer a checklist by voice, it continues through all items without pausing for incoming ATC audio.")
        ]),
        new(new AppVersion(0, 6, 23),
        [
            ("Daha doğal sesli checklist başlatma: \"start <liste> checklist\", \"request <liste> checklist\", \"start the checklist\" ve \"begin checklist\" komutları eklendi.",
             "More natural voice checklist commands: added \"start <list> checklist\", \"request <list> checklist\", \"start the checklist\", and \"begin checklist\"."),
            ("ATC sesi varken bas-konuş kesintisiz çalışır: Arka planda vPilot/IVAO/ATC sesi aktifken mikrofonun artık susturulmaz; bas-konuşa bastığın her an sesin doğrudan alınır.",
             "Uninterrupted push-to-talk during ATC audio: Incoming vPilot/IVAO/ATC audio no longer mutes your microphone when you speak.")
        ]),
        new(new AppVersion(0, 6, 22),
        [
            ("10 dil desteği: Türkçe, İngilizce, Almanca, İspanyolca, Fransızca, Portekizce (Brezilya), İtalyanca, Lehçe, Rusça ve Basitleştirilmiş Çince. Varsayılan dil global kullanıcılar için İngilizce olarak ayarlandı; Ayarlar'dan seçildiğinde tüm arayüz anında güncellenir.",
             "10-language support: Turkish, English, German, Spanish, French, Portuguese (Brazil), Italian, Polish, Russian, and Simplified Chinese. Default language is set to English for global users; switching in Settings updates the entire UI immediately."),
            ("İlk kurulum sihirbazı ve Yenilikler penceresi: İlk açılışta dil, tema, mikrofon ve temel kontrolleri tek ekranda ayarlayabilirsin; güncelleme sonrası yenilikler seçtiğin dilde gösterilir.",
             "First-run setup and What's New window: Configure language, theme, microphone, and primary controls on first launch; after an update, release notes are shown in your selected language."),
            ("Tam yerelleştirilmiş Mobil Kneeboard, Ses Stüdyosu, tepsi menüsü, geliştirici kartı ve kültüre uygun sayı biçimleri.",
             "Fully localized Mobile Kneeboard, Voice Studio, system tray menu, creator card, and culture-aware number formatting.")
        ])
    ];

    public static IReadOnlyList<ReleaseNote> ToShow(string? lastSeen, AppVersion current, bool firstRun, IReadOnlyList<ReleaseNote>? notes = null)
    {
        notes ??= All;
        if (firstRun) return [];
        var from = AppVersion.Parse(lastSeen);
        if (from is not null && from.CompareTo(current) >= 0) return [];
        return notes
            .Where(n => n.Version.CompareTo(current) <= 0 && (from is null ? n.Version.Equals(current) : n.Version.CompareTo(from) > 0))
            .OrderByDescending(n => n.Version)
            .ToList();
    }
}
