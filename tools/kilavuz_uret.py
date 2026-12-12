"""Build the bilingual, illustrated CheckerenList guide from the README screenshots."""

import os
from pathlib import Path
from xml.etree import ElementTree

from PIL import Image
from reportlab.lib.colors import HexColor, white
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.utils import ImageReader
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen.canvas import Canvas
from reportlab.platypus import Paragraph


ROOT = Path(__file__).resolve().parents[1]
IMAGES = ROOT / "docs" / "images"
GUIDE = ROOT / "docs" / "CheckerenList_Kilavuz.pdf"
APP_PROJECT = ROOT / "src" / "CheckerenList.App" / "CheckerenList.App.csproj"
VERSION = ElementTree.parse(APP_PROJECT).findtext("./PropertyGroup/Version")
if not VERSION:
    raise ValueError("Missing CheckerenList application version")
FONTS = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts"
WIDTH, HEIGHT = A4
MARGIN = 44
CONTENT = WIDTH - 2 * MARGIN
NAVY = HexColor("#14263C")
TEAL = HexColor("#00687A")
MUTED = HexColor("#47576B")
PALE = HexColor("#EDF5F8")
RULE = HexColor("#CBDCE4")

pdfmetrics.registerFont(TTFont("Segoe", FONTS / "segoeui.ttf"))
pdfmetrics.registerFont(TTFont("SegoeBold", FONTS / "segoeuib.ttf"))
pdfmetrics.registerFontFamily("Segoe", normal="Segoe", bold="SegoeBold")

BODY = ParagraphStyle("body", fontName="Segoe", fontSize=11.3, leading=15.9, textColor=NAVY)
SMALL = ParagraphStyle("small", fontName="Segoe", fontSize=9.4, leading=12.8, textColor=MUTED)
INTRO = ParagraphStyle("intro", fontName="Segoe", fontSize=12.2, leading=17, textColor=MUTED)

EN = {
    "language": "ENGLISH",
    "start": "Your first checklist",
    "intro": "A free voice copilot for MSFS 2020/2024 and X-Plane 12 on Windows x64, with 10 UI languages (English default) and instant switching. Use it for flight simulation only.",
    "steps": [
        ("Extract the archive", "Keep the whole folder together. Open <b>CheckerenList.exe</b>. The package contains the local speech model and SimConnect.dll. For X-Plane 12, enable the local Web API."),
        ("Assign your controls", "In <b>Settings</b>, assign <b>Confirm</b> and <b>Hold / Resume</b>. Choose a microphone and <b>Push-to-talk</b> for English voice responses."),
        ("Practise before connecting", "Open <b>Settings → Practice and silent observation → Open first-flight practice</b>. Listen to the question, hold push-to-talk and say <b>checked</b>, then try your assigned Confirm key or button."),
    ],
    "checklist_caption": "Fenix example data. The current challenge and available responses are above the Confirm button. The app version is in the footer.",
    "tip": "<b>Take a demo flight.</b> Under <b>Example data</b>, open <b>fenix-yer-akisi</b> and select <b>Start</b>. You can also pick a checklist from the left column.",
    "flight": "Using it in flight",
    "flight_intro": "Check the cockpit, then answer. By default (<b>Relaxed</b>), anything you say while holding push-to-talk confirms the item, except a refusal or a command. <b>Settings → Voice confirmation</b> offers Normal and Strict.",
    "mini_caption": "Mini HUD · Current item, expected next checklist and quick controls. The checkmark confirms the item or accepts a ready offer.",
    "settings_caption": "Mini HUD settings and offline practice (shown in the Turkish interface).",
    "options": [
        "<b>If telemetry disagrees,</b> check the cockpit. Deliberate confirmation requires a key or button.",
        "<b>Set up the HUD.</b> Choose Smart, Fixed or Only when needed. To move the corner notification to a different monitor, use <b>Settings → Corner notification → Show and move card</b>.",
        "<b>Observe quietly.</b> Silent observation logs automatic checklist decisions. Manual opening stays available. In normal use, MSFS plays <b>Ten thousand flow</b> at 9,500 ft indicated in climb and 10,500 ft on descent.",
        "<b>Report an issue.</b> Open <b>Settings → Show the flight log</b>. Include the app version, simulator, exact aircraft variant, item and time. Share only the relevant lines.",
    ],
    "verify": "Use a trusted download source. The executable is unsigned. Compare the archive’s SHA-256 with the checksum for that exact package.",
}
TR = {
    "language": "TÜRKÇE",
    "start": "İlk checklistin",
    "intro": "Windows x64 üzerinde MSFS 2020/2024 ve X-Plane 12 için 10 arayüz dilli (varsayılan İngilizce) ücretsiz sesli yardımcı pilot. Yalnız uçuş simülasyonu içindir.",
    "steps": [
        ("Arşivi çıkar", "Klasörün tamamını çıkar ve <b>CheckerenList.exe</b> dosyasını aç. Pakette yerel ses modeli ve SimConnect.dll bulunur. X-Plane 12 için yerel Web API’yi etkinleştir."),
        ("Tuşları ata", "<b>Ayarlar</b>’da <b>Onayla</b> ve <b>Bekle / Devam</b> tuşlarını ata. İngilizce sesli cevaplar için mikrofonu ve <b>Bas-konuş</b> tuşunu seç."),
        ("Bağlanmadan prova yap", "<b>Ayarlar → Prova ve sessiz izleme → İlk uçuş provasını aç</b>. Soruyu dinle, bas-konuşu tutup <b>checked</b> de ve atadığın Onayla tuşunu veya kumanda düğmesini dene."),
    ],
    "checklist_caption": "Fenix örnek verisi (İngilizce arayüz). Geçerli madde ve yanıtlar Onayla düğmesinin üstünde, sürüm bilgisi alt çubuktadır.",
    "tip": "<b>Örnek uçuşu dene.</b> <b>Örnek veri</b> sekmesinde <b>fenix-yer-akisi</b> senaryosunu seç ve başlat. Sol sütundan bir checklist de açabilirsin.",
    "flight": "Uçuşta kullanım",
    "flight_intro": "Kokpiti kontrol et, sonra cevap ver. Varsayılan <b>Rahat</b> modda bas-konuş basılıyken ret veya komut dışında söylediğin her şey maddeyi onaylar. <b>Ayarlar → Ses onayı</b> altında Normal ve Sıkı da var.",
    "mini_caption": "Mini HUD · Geçerli madde, sıradaki liste ve hızlı kontroller. Onay işareti maddeyi onaylar veya hazır checklisti başlatır.",
    "settings_caption": "Mini HUD görünümü, onay kaynağı ve simülatörsüz prova ayarları.",
    "options": [
        "<b>Telemetri uyuşmazsa</b> kokpiti kontrol et. Bilinçli onay için tuş veya düğme kullan.",
        "<b>HUD’u ayarla.</b> Akıllı, Sabit veya Yalnız gerektiğinde modunu seç. Bildirimi başka ekrana almak için <b>Ayarlar → Bildirim modu → Kartı göster ve taşı</b> yolunu kullan.",
        "<b>Sessiz izle.</b> Otomatik checklist kararları günlüğe yazılır. Checklisti elle açabilirsin. Normal kullanımda MSFS, gösterge irtifası tırmanışta 9.500 ft ve alçalışta 10.500 ft eşiğini geçince <b>Ten thousand flow</b> kaydını çalar.",
        "<b>Sorun bildir.</b> <b>Ayarlar → Uçuş günlüğünü göster</b> ile sürümü, simülatörü, tam uçak varyantını, checklist maddesini ve saati bul. Yalnız ilgili satırları paylaş.",
    ],
    "verify": "Paketi güvenilir bir kaynaktan al. EXE imzasızdır. Arşivin SHA-256 değerini o paketin yanında verilen özetle doğrula.",
}


def paragraph(pdf, value, top, style=BODY, x=MARGIN, width=CONTENT):
    block = Paragraph(value, style)
    _, height = block.wrap(width, HEIGHT)
    block.drawOn(pdf, x, HEIGHT - top - height)
    return top + height


def header(pdf, language, title, intro):
    pdf.setFillColor(NAVY)
    pdf.rect(0, HEIGHT - 65, WIDTH, 65, fill=1, stroke=0)
    pdf.setStrokeColor(HexColor("#4FE2F8"))
    pdf.setLineWidth(2.4)
    path = pdf.beginPath()
    path.moveTo(MARGIN, HEIGHT - 34)
    path.lineTo(MARGIN + 5, HEIGHT - 39)
    path.lineTo(MARGIN + 16, HEIGHT - 27)
    pdf.drawPath(path)
    pdf.setFillColor(white)
    pdf.setFont("SegoeBold", 15)
    pdf.drawString(MARGIN + 24, HEIGHT - 39, "CheckerenList")
    pdf.setFont("Segoe", 9)
    pdf.drawRightString(WIDTH - MARGIN, HEIGHT - 38, f"{language}  /  {VERSION}")
    pdf.setFillColor(NAVY)
    pdf.setFont("SegoeBold", 33)
    pdf.drawString(MARGIN, HEIGHT - 115, title)
    return paragraph(pdf, intro, 129, INTRO) + 12


def figure(pdf, filename, caption, top, crop=None):
    with Image.open(IMAGES / filename) as source:
        image = source.crop(crop) if crop else source
        height = CONTENT * image.height / image.width
        pdf.drawImage(ImageReader(image), MARGIN, HEIGHT - top - height, CONTENT, height)
    return paragraph(pdf, caption, top + height + 7, SMALL) + 13


def footer(pdf, number, last_content):
    if last_content > 769:
        raise ValueError(f"Page {number} exceeds its content area: {last_content:.1f} pt")
    pdf.setStrokeColor(RULE)
    pdf.setLineWidth(0.7)
    pdf.line(MARGIN, 49, WIDTH - MARGIN, 49)
    pdf.setFillColor(TEAL)
    pdf.setFont("SegoeBold", 9)
    pdf.drawString(MARGIN, 32, "Eren Çevik · YouTube")
    pdf.linkURL("https://www.youtube.com/@eren_cevik", (MARGIN, 28, MARGIN + 115, 43))
    pdf.setFillColor(MUTED)
    pdf.setFont("Segoe", 9)
    pdf.drawRightString(WIDTH - MARGIN, 32, f"{number} / 4")
    pdf.showPage()


def create_guide():
    pdf = Canvas(str(GUIDE), pagesize=A4, invariant=True)
    pdf.setTitle(f"CheckerenList {VERSION} · Illustrated User Guide / Görsel Kullanıcı Kılavuzu")
    pdf.setAuthor("CheckerenList")
    for first_page, content in [(1, EN), (3, TR)]:
        pdf.bookmarkPage(content["language"])
        pdf.addOutlineEntry(content["language"], content["language"])
        y = header(pdf, content["language"], content["start"], content["intro"])
        for index, (title, description) in enumerate(content["steps"], 1):
            pdf.setFillColor(PALE)
            pdf.circle(MARGIN + 10, HEIGHT - y - 8, 10, fill=1, stroke=0)
            pdf.setFillColor(TEAL)
            pdf.setFont("SegoeBold", 10)
            pdf.drawCentredString(MARGIN + 10, HEIGHT - y - 11.5, str(index))
            y = paragraph(pdf, f"<b>{title}</b><br/>{description}", y, x=MARGIN + 29, width=CONTENT - 29) + 6
        y = figure(pdf, "checklist.png", content["checklist_caption"], y + 7)
        y = paragraph(pdf, content["tip"], y)
        footer(pdf, first_page, y)

        y = header(pdf, content["language"], content["flight"], content["flight_intro"])
        y = figure(pdf, "mini-panel.png", content["mini_caption"], y)
        y = figure(pdf, "mini-hud-ayarlar.png", content["settings_caption"], y, crop=(0, 383, 734, 667))
        for option in content["options"]:
            y = paragraph(pdf, option, y) + 8
        y = paragraph(pdf, content["verify"], y + 1, SMALL)
        footer(pdf, first_page + 1, y)
    pdf.save()


if __name__ == "__main__":
    create_guide()
