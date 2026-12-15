using System;
using System.Collections.Generic;
using System.Globalization;

namespace Screenshoter
{
    // Переводы интерфейса. Порядок языков в каждой строке совпадает с Codes.
    static class L
    {
        public static readonly string[] Codes = { "ru", "en", "zh", "hi", "es", "ar", "fr", "bn", "pt", "id", "de", "ja", "tr", "ko", "it" };
        public static readonly string[] Names = { "Русский", "English", "简体中文", "हिन्दी", "Español", "العربية", "Français", "বাংলা",
            "Português", "Bahasa Indonesia", "Deutsch", "日本語", "Türkçe", "한국어", "Italiano" };

        static int cur = 1;
        static readonly Dictionary<string, string[]> t = new Dictionary<string, string[]>();

        public static int Current { get { return cur; } }
        public static bool Rtl { get { return Codes[cur] == "ar"; } }

        // "" — язык системы; незнакомый язык — английский
        public static void Set(string code)
        {
            if (string.IsNullOrEmpty(code)) code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            int i = Array.IndexOf(Codes, code);
            cur = i >= 0 ? i : 1;
        }

        public static string T(string key)
        {
            string[] a;
            if (!t.TryGetValue(key, out a)) return key;
            return cur < a.Length && !string.IsNullOrEmpty(a[cur]) ? a[cur] : a[1];
        }

        public static string F(string key, params object[] args) { return string.Format(T(key), args); }

        // Для проверки: ключи, где перевода меньше, чем языков
        public static List<string> Missing()
        {
            List<string> m = new List<string>();
            foreach (KeyValuePair<string, string[]> p in t) if (p.Value.Length != Codes.Length) m.Add(p.Key + " (" + p.Value.Length + ")");
            return m;
        }

        static void A(string key, params string[] v) { t[key] = v; }

        static L()
        {
            //   ключ            ru, en, zh, hi, es, ar, fr, bn, pt, id, de, ja, tr, ko, it
            A("app", "Скриншотер", "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter",
                "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter", "Screenshoter");

            // ── действия и инструменты ──
            A("act.Full", "Выделить весь экран", "Select whole screen", "选择整个屏幕", "पूरी स्क्रीन चुनें", "Seleccionar toda la pantalla", "تحديد الشاشة كاملة",
                "Sélectionner tout l’écran", "পুরো স্ক্রিন নির্বাচন", "Selecionar a tela inteira", "Pilih seluruh layar", "Ganzen Bildschirm auswählen",
                "画面全体を選択", "Tüm ekranı seç", "전체 화면 선택", "Seleziona tutto lo schermo");
            A("act.Window", "Выделить окно под курсором", "Select window under cursor", "选择光标下的窗口", "कर्सर के नीचे की विंडो चुनें",
                "Seleccionar la ventana bajo el cursor", "تحديد النافذة أسفل المؤشر", "Sélectionner la fenêtre sous le curseur", "কার্সারের নিচের উইন্ডো নির্বাচন",
                "Selecionar a janela sob o cursor", "Pilih jendela di bawah kursor", "Fenster unter dem Mauszeiger auswählen", "カーソル下のウィンドウを選択",
                "İmlecin altındaki pencereyi seç", "커서 아래 창 선택", "Seleziona la finestra sotto il cursore");
            A("act.Copy", "Копировать", "Copy", "复制", "कॉपी करें", "Copiar", "نسخ", "Copier", "কপি", "Copiar", "Salin", "Kopieren", "コピー", "Kopyala", "복사", "Copia");
            A("act.Save", "Сохранить", "Save", "保存", "सहेजें", "Guardar", "حفظ", "Enregistrer", "সংরক্ষণ", "Salvar", "Simpan", "Speichern", "保存", "Kaydet", "저장", "Salva");
            A("act.SaveAs", "Сохранить в…", "Save as…", "另存为…", "इस रूप में सहेजें…", "Guardar como…", "حفظ باسم…", "Enregistrer sous…", "এভাবে সংরক্ষণ…",
                "Salvar como…", "Simpan sebagai…", "Speichern unter…", "名前を付けて保存…", "Farklı kaydet…", "다른 이름으로 저장…", "Salva come…");
            A("act.Undo", "Отменить правку", "Undo", "撤销", "पूर्ववत करें", "Deshacer", "تراجع", "Annuler", "পূর্বাবস্থা", "Desfazer", "Urungkan", "Rückgängig",
                "元に戻す", "Geri al", "실행 취소", "Annulla");
            A("act.Redo", "Вернуть правку", "Redo", "重做", "फिर से करें", "Rehacer", "إعادة", "Rétablir", "পুনরায় করুন", "Refazer", "Ulangi", "Wiederholen",
                "やり直し", "Yinele", "다시 실행", "Ripristina");
            A("act.Close", "Закрыть", "Close", "关闭", "बंद करें", "Cerrar", "إغلاق", "Fermer", "বন্ধ", "Fechar", "Tutup", "Schließen", "閉じる", "Kapat", "닫기", "Chiudi");
            A("act.Area", "Выделение", "Selection", "选区", "चयन", "Selección", "تحديد", "Sélection", "নির্বাচন", "Seleção", "Seleksi", "Auswahl", "選択範囲",
                "Seçim", "선택", "Selezione");
            A("act.Pen", "Карандаш", "Pen", "画笔", "पेन", "Lápiz", "قلم", "Crayon", "কলম", "Caneta", "Pena", "Stift", "ペン", "Kalem", "펜", "Penna");
            A("act.Marker", "Маркер", "Highlighter", "荧光笔", "हाइलाइटर", "Marcador", "قلم تمييز", "Surligneur", "হাইলাইটার", "Marca-texto", "Stabilo",
                "Textmarker", "蛍光ペン", "Vurgulayıcı", "형광펜", "Evidenziatore");
            A("act.Line", "Линия", "Line", "直线", "रेखा", "Línea", "خط", "Ligne", "রেখা", "Linha", "Garis", "Linie", "直線", "Çizgi", "선", "Linea");
            A("act.Arrow", "Стрелка", "Arrow", "箭头", "तीर", "Flecha", "سهم", "Flèche", "তীর", "Seta", "Panah", "Pfeil", "矢印", "Ok", "화살표", "Freccia");
            A("act.Rect", "Рамка", "Rectangle", "矩形", "आयत", "Rectángulo", "مستطيل", "Rectangle", "আয়তক্ষেত্র", "Retângulo", "Persegi", "Rechteck", "四角形",
                "Dikdörtgen", "사각형", "Rettangolo");
            A("act.Ellipse", "Овал", "Ellipse", "椭圆", "अंडाकार", "Elipse", "شكل بيضاوي", "Ellipse", "উপবৃত্ত", "Elipse", "Elips", "Ellipse", "楕円", "Elips",
                "타원", "Ellisse");
            A("act.Text", "Текст", "Text", "文字", "टेक्स्ट", "Texto", "نص", "Texte", "লেখা", "Texto", "Teks", "Text", "テキスト", "Metin", "텍스트", "Testo");
            A("act.Blur", "Скрыть (мозаика)", "Hide (pixelate)", "隐藏（马赛克）", "छिपाएँ (पिक्सेलेट)", "Ocultar (pixelar)", "إخفاء (تمويه)", "Masquer (pixelliser)",
                "লুকান (পিক্সেলেট)", "Ocultar (pixelizar)", "Sembunyikan (piksel)", "Verbergen (verpixeln)", "隠す（モザイク）", "Gizle (pikselleştir)",
                "숨기기 (모자이크)", "Nascondi (pixel)");

            // ── панель на экране снимка ──
            A("bar.Grip", "Перетащить панель", "Drag the toolbar", "拖动工具栏", "टूलबार खींचें", "Arrastrar la barra", "اسحب شريط الأدوات", "Déplacer la barre",
                "টুলবার টানুন", "Arrastar a barra", "Seret bilah alat", "Leiste verschieben", "ツールバーを移動", "Araç çubuğunu sürükle", "도구 모음 끌기",
                "Trascina la barra");
            A("bar.Color", "Цвет", "Color", "颜色", "रंग", "Color", "اللون", "Couleur", "রং", "Cor", "Warna", "Farbe", "色", "Renk", "색", "Colore");
            A("bar.MoreColors", "Другой цвет…", "Other color…", "其他颜色…", "अन्य रंग…", "Otro color…", "لون آخر…", "Autre couleur…", "অন্য রং…", "Outra cor…",
                "Warna lain…", "Andere Farbe…", "その他の色…", "Başka renk…", "다른 색…", "Altro colore…");
            A("bar.Thin", "Тонко", "Thin", "细", "पतला", "Fino", "رفيع", "Fin", "পাতলা", "Fino", "Tipis", "Dünn", "細い", "İnce", "얇게", "Sottile");
            A("bar.Medium", "Средне", "Medium", "中", "मध्यम", "Medio", "متوسط", "Moyen", "মাঝারি", "Médio", "Sedang", "Mittel", "普通", "Orta", "보통", "Medio");
            A("bar.Thick", "Толсто", "Thick", "粗", "मोटा", "Grueso", "سميك", "Épais", "মোটা", "Grosso", "Tebal", "Dick", "太い", "Kalın", "굵게", "Spesso");
            A("bar.Full", "Весь экран", "Full screen", "全屏", "पूरी स्क्रीन", "Pantalla completa", "ملء الشاشة", "Plein écran", "পুরো স্ক্রিন", "Tela inteira",
                "Layar penuh", "Ganzer Bildschirm", "全画面", "Tam ekran", "전체 화면", "Schermo intero");
            A("bar.Window", "Окно", "Window", "窗口", "विंडो", "Ventana", "نافذة", "Fenêtre", "উইন্ডো", "Janela", "Jendela", "Fenster", "ウィンドウ", "Pencere", "창",
                "Finestra");
            A("bar.Hint", "Выделите область или дважды щёлкните по окну", "Drag to select an area or double-click a window", "拖动选择区域，或双击窗口",
                "क्षेत्र चुनने के लिए खींचें या विंडो पर डबल-क्लिक करें", "Arrastra para seleccionar un área o haz doble clic en una ventana",
                "اسحب لتحديد منطقة أو انقر نقرًا مزدوجًا على نافذة", "Faites glisser pour sélectionner une zone ou double-cliquez sur une fenêtre",
                "এলাকা বেছে নিতে টানুন বা উইন্ডোতে ডাবল-ক্লিক করুন", "Arraste para selecionar uma área ou clique duas vezes numa janela",
                "Seret untuk memilih area atau klik dua kali jendela", "Bereich aufziehen oder doppelt auf ein Fenster klicken",
                "ドラッグで範囲を選択、またはウィンドウをダブルクリック", "Alan seçmek için sürükleyin veya pencereye çift tıklayın",
                "드래그해 영역을 선택하거나 창을 더블클릭하세요", "Trascina per selezionare un'area o fai doppio clic su una finestra");
            A("bar.AllMonitors", ". Ещё раз — все мониторы", ". Again — all monitors", "。再按一次 — 所有显示器", ". दोबारा — सभी मॉनिटर",
                ". Otra vez: todos los monitores", ". مرة أخرى — كل الشاشات", ". Encore — tous les écrans", ". আবার — সব মনিটর",
                ". De novo — todos os monitores", ". Sekali lagi — semua monitor", ". Nochmal — alle Monitore", "。もう一度 — すべてのモニター",
                ". Tekrar — tüm monitörler", ". 한 번 더 — 모든 모니터", ". Di nuovo — tutti i monitor");

            // ── экран снимка ──
            A("ov.Chip", "двойной щелчок — выбрать", "double-click to select", "双击选择", "चुनने के लिए डबल-क्लिक", "doble clic para seleccionar",
                "انقر مزدوجًا للتحديد", "double-clic pour sélectionner", "বেছে নিতে ডাবল-ক্লিক", "clique duplo para selecionar", "klik dua kali untuk memilih",
                "Doppelklick zum Auswählen", "ダブルクリックで選択", "seçmek için çift tıklayın", "더블클릭해 선택", "doppio clic per selezionare");
            A("ov.ClipBusy", "Буфер обмена занят другой программой. Попробуйте ещё раз.", "The clipboard is busy with another program. Please try again.",
                "剪贴板正被其他程序占用，请重试。", "क्लिपबोर्ड किसी दूसरे प्रोग्राम द्वारा उपयोग में है। फिर से कोशिश करें।",
                "El portapapeles está ocupado por otro programa. Inténtalo de nuevo.", "الحافظة مشغولة ببرنامج آخر. حاول مرة أخرى.",
                "Le presse-papiers est utilisé par un autre programme. Réessayez.", "ক্লিপবোর্ড অন্য প্রোগ্রাম ব্যবহার করছে। আবার চেষ্টা করুন।",
                "A área de transferência está ocupada por outro programa. Tente novamente.", "Papan klip sedang dipakai program lain. Coba lagi.",
                "Die Zwischenablage wird von einem anderen Programm verwendet. Bitte erneut versuchen.",
                "クリップボードが他のプログラムで使用中です。もう一度お試しください。", "Pano başka bir program tarafından kullanılıyor. Tekrar deneyin.",
                "다른 프로그램이 클립보드를 사용 중입니다. 다시 시도하세요.", "Gli appunti sono occupati da un altro programma. Riprova.");
            A("ov.SaveFail", "Не удалось сохранить: {0}", "Could not save: {0}", "无法保存：{0}", "सहेजा नहीं जा सका: {0}", "No se pudo guardar: {0}",
                "تعذر الحفظ: {0}", "Impossible d’enregistrer : {0}", "সংরক্ষণ করা যায়নি: {0}", "Não foi possível salvar: {0}", "Gagal menyimpan: {0}",
                "Speichern fehlgeschlagen: {0}", "保存できませんでした: {0}", "Kaydedilemedi: {0}", "저장할 수 없습니다: {0}", "Impossibile salvare: {0}");
            A("ov.SaveFailHint", "Можно нажать «Сохранить в…» и выбрать другую папку.", "You can use “Save as…” to choose another folder.",
                "可以使用“另存为…”选择其他文件夹。", "“इस रूप में सहेजें…” से दूसरा फ़ोल्डर चुन सकते हैं।", "Puedes usar «Guardar como…» y elegir otra carpeta.",
                "يمكنك استخدام «حفظ باسم…» لاختيار مجلد آخر.", "Vous pouvez utiliser « Enregistrer sous… » pour choisir un autre dossier.",
                "“এভাবে সংরক্ষণ…” দিয়ে অন্য ফোল্ডার বেছে নিতে পারেন।", "Você pode usar “Salvar como…” e escolher outra pasta.",
                "Gunakan “Simpan sebagai…” untuk memilih folder lain.", "Mit „Speichern unter…“ können Sie einen anderen Ordner wählen.",
                "「名前を付けて保存…」で別のフォルダーを選べます。", "“Farklı kaydet…” ile başka bir klasör seçebilirsiniz.",
                "‘다른 이름으로 저장…’으로 다른 폴더를 선택할 수 있습니다.", "Puoi usare «Salva come…» per scegliere un'altra cartella.");
            A("ov.SaveTitle", "Сохранить скриншот", "Save screenshot", "保存截图", "स्क्रीनशॉट सहेजें", "Guardar captura", "حفظ لقطة الشاشة", "Enregistrer la capture",
                "স্ক্রিনশট সংরক্ষণ", "Salvar captura", "Simpan tangkapan layar", "Screenshot speichern", "スクリーンショットを保存", "Ekran görüntüsünü kaydet",
                "스크린샷 저장", "Salva screenshot");
            A("ov.File", "Снимок", "Screenshot", "截图", "स्क्रीनशॉट", "Captura", "لقطة شاشة", "Capture", "স্ক্রিনশট", "Captura", "Tangkapan layar", "Bildschirmfoto",
                "スクリーンショット", "Ekran görüntüsü", "스크린샷", "Screenshot");
            A("ov.Taskbar", "Панель задач", "Taskbar", "任务栏", "टास्कबार", "Barra de tareas", "شريط المهام", "Barre des tâches", "টাস্কবার", "Barra de tarefas",
                "Bilah tugas", "Taskleiste", "タスクバー", "Görev çubuğu", "작업 표시줄", "Barra delle applicazioni");

            // ── настройки ──
            A("nav.Main", "Основное", "General", "常规", "सामान्य", "General", "عام", "Général", "সাধারণ", "Geral", "Umum", "Allgemein", "一般", "Genel", "일반",
                "Generale");
            A("nav.Keys", "Клавиши", "Shortcuts", "快捷键", "शॉर्टकट", "Atajos", "الاختصارات", "Raccourcis", "শর্টকাট", "Atalhos", "Pintasan", "Tastenkürzel",
                "ショートカット", "Kısayollar", "단축키", "Scorciatoie");
            A("nav.Tools", "Инструменты", "Tools", "工具", "टूल", "Herramientas", "الأدوات", "Outils", "টুল", "Ferramentas", "Alat", "Werkzeuge", "ツール",
                "Araçlar", "도구", "Strumenti");
            A("nav.Mouse", "Мышь и окна", "Mouse & windows", "鼠标与窗口", "माउस और विंडो", "Ratón y ventanas", "الفأرة والنوافذ", "Souris et fenêtres",
                "মাউস ও উইন্ডো", "Mouse e janelas", "Mouse & jendela", "Maus & Fenster", "マウスとウィンドウ", "Fare ve pencereler", "마우스와 창",
                "Mouse e finestre");
            A("set.Settings", "Настройки", "Settings", "设置", "सेटिंग्स", "Ajustes", "الإعدادات", "Paramètres", "সেটিংস", "Configurações", "Pengaturan",
                "Einstellungen", "設定", "Ayarlar", "설정", "Impostazioni");
            A("set.Version", "версия {0}", "version {0}", "版本 {0}", "संस्करण {0}", "versión {0}", "الإصدار {0}", "version {0}", "সংস্করণ {0}", "versão {0}",
                "versi {0}", "Version {0}", "バージョン {0}", "sürüm {0}", "버전 {0}", "versione {0}");
            A("main.Sub", "Как запускать скриншот и куда его сохранять", "How to take screenshots and where to save them", "如何截图以及保存位置",
                "स्क्रीनशॉट कैसे लें और कहाँ सहेजें", "Cómo hacer capturas y dónde guardarlas", "كيفية التقاط الشاشة ومكان حفظها",
                "Comment faire une capture et où l’enregistrer", "কীভাবে স্ক্রিনশট নেবেন ও কোথায় রাখবেন", "Como capturar a tela e onde salvar",
                "Cara mengambil tangkapan layar dan tempat menyimpannya", "Wie Screenshots ausgelöst und wo sie gespeichert werden", "撮影方法と保存先",
                "Ekran görüntüsü nasıl alınır ve nereye kaydedilir", "스크린샷 방법과 저장 위치", "Come catturare lo schermo e dove salvare");
            A("main.Launch", "Запуск — работает в любой программе", "Launch — works in any program", "启动 — 在任何程序中都有效",
                "शुरू करें — किसी भी प्रोग्राम में काम करता है", "Inicio: funciona en cualquier programa", "التشغيل — يعمل في أي برنامج",
                "Lancement — fonctionne partout", "চালু — যেকোনো প্রোগ্রামে কাজ করে", "Início — funciona em qualquer programa",
                "Mulai — berfungsi di program apa pun", "Auslösen — funktioniert in jedem Programm", "起動 — どのアプリでも使えます",
                "Başlat — her programda çalışır", "실행 — 모든 프로그램에서 작동", "Avvio — funziona in ogni programma");
            A("main.Area", "Выбор области", "Select area", "选择区域", "क्षेत्र चुनें", "Seleccionar área", "تحديد منطقة", "Sélection de zone", "এলাকা নির্বাচন",
                "Selecionar área", "Pilih area", "Bereich auswählen", "範囲を選択", "Alan seç", "영역 선택", "Seleziona area");
            A("main.Full", "Сразу весь экран", "Whole screen at once", "直接全屏", "सीधे पूरी स्क्रीन", "Pantalla completa directa", "الشاشة كاملة مباشرة",
                "Plein écran direct", "সরাসরি পুরো স্ক্রিন", "Tela inteira direto", "Langsung layar penuh", "Sofort ganzer Bildschirm", "すぐに全画面",
                "Doğrudan tam ekran", "바로 전체 화면", "Subito schermo intero");
            A("main.Window", "Активное окно", "Active window", "活动窗口", "सक्रिय विंडो", "Ventana activa", "النافذة النشطة", "Fenêtre active", "সক্রিয় উইন্ডো",
                "Janela ativa", "Jendela aktif", "Aktives Fenster", "アクティブウィンドウ", "Etkin pencere", "활성 창", "Finestra attiva");
            A("main.Saving", "Сохранение", "Saving", "保存", "सहेजना", "Guardado", "الحفظ", "Enregistrement", "সংরক্ষণ", "Salvamento", "Penyimpanan", "Speichern",
                "保存", "Kaydetme", "저장", "Salvataggio");
            A("main.Folder", "Папка для кнопки «Сохранить»", "Folder for the “Save” button", "“保存”按钮的文件夹", "“सहेजें” बटन का फ़ोल्डर",
                "Carpeta del botón «Guardar»", "مجلد زر «حفظ»", "Dossier du bouton « Enregistrer »", "“সংরক্ষণ” বোতামের ফোল্ডার", "Pasta do botão “Salvar”",
                "Folder tombol “Simpan”", "Ordner für „Speichern“", "「保存」ボタンの保存先", "“Kaydet” düğmesinin klasörü", "‘저장’ 버튼 폴더",
                "Cartella del pulsante «Salva»");
            A("main.Open", "Открыть", "Open", "打开", "खोलें", "Abrir", "فتح", "Ouvrir", "খুলুন", "Abrir", "Buka", "Öffnen", "開く", "Aç", "열기", "Apri");
            A("main.Change", "Изменить", "Change", "更改", "बदलें", "Cambiar", "تغيير", "Modifier", "পরিবর্তন", "Alterar", "Ubah", "Ändern", "変更", "Değiştir",
                "변경", "Cambia");
            A("main.Downloads", "Загрузки", "Downloads", "下载", "डाउनलोड", "Descargas", "التنزيلات", "Téléchargements", "ডাউনলোড", "Downloads", "Unduhan",
                "Downloads", "ダウンロード", "İndirilenler", "다운로드", "Download");
            A("main.System", "Система", "System", "系统", "सिस्टम", "Sistema", "النظام", "Système", "সিস্টেম", "Sistema", "Sistem", "System", "システム", "Sistem",
                "시스템", "Sistema");
            A("main.Autostart", "Запускать вместе с Windows", "Start with Windows", "随 Windows 启动", "Windows के साथ शुरू करें", "Iniciar con Windows",
                "التشغيل مع Windows", "Lancer avec Windows", "Windows-এর সাথে চালু", "Iniciar com o Windows", "Mulai bersama Windows", "Mit Windows starten",
                "Windows と同時に起動", "Windows ile başlat", "Windows 시작 시 실행", "Avvia con Windows");
            A("main.Notify", "Показывать уведомления", "Show notifications", "显示通知", "सूचनाएँ दिखाएँ", "Mostrar notificaciones", "إظهار الإشعارات",
                "Afficher les notifications", "বিজ্ঞপ্তি দেখান", "Mostrar notificações", "Tampilkan notifikasi", "Benachrichtigungen anzeigen", "通知を表示",
                "Bildirimleri göster", "알림 표시", "Mostra notifiche");
            A("main.Anim", "Анимации", "Animations", "动画", "एनिमेशन", "Animaciones", "الرسوم المتحركة", "Animations", "অ্যানিমেশন", "Animações", "Animasi",
                "Animationen", "アニメーション", "Animasyonlar", "애니메이션", "Animazioni");
            A("main.Lang", "Язык", "Language", "语言", "भाषा", "Idioma", "اللغة", "Langue", "ভাষা", "Idioma", "Bahasa", "Sprache", "言語", "Dil", "언어", "Lingua");
            A("main.LangAuto", "Как в системе", "System default", "跟随系统", "सिस्टम जैसी", "Como el sistema", "لغة النظام", "Langue du système",
                "সিস্টেমের মতো", "Igual ao sistema", "Ikuti sistem", "Wie im System", "システムに合わせる", "Sistem dili", "시스템 기본값", "Come il sistema");
            A("keys.Sub", "Щёлкните по полю и нажмите сочетание. Backspace или крестик — убрать", "Click a field and press a shortcut. Backspace or × clears it",
                "点击字段并按下快捷键。Backspace 或 × 可清除", "फ़ील्ड पर क्लिक करके शॉर्टकट दबाएँ। हटाने के लिए Backspace या ×",
                "Haz clic en un campo y pulsa el atajo. Backspace o × lo borra", "انقر على الحقل واضغط الاختصار. Backspace أو × للحذف",
                "Cliquez sur un champ et appuyez sur le raccourci. Retour arrière ou × pour effacer", "ঘরে ক্লিক করে শর্টকাট চাপুন। মুছতে Backspace বা ×",
                "Clique num campo e pressione o atalho. Backspace ou × apaga", "Klik kolom lalu tekan pintasan. Backspace atau × untuk menghapus",
                "Feld anklicken und Tasten drücken. Rücktaste oder × löscht", "欄をクリックしてキーを押します。Backspace か × で解除",
                "Alana tıklayıp kısayola basın. Silmek için Backspace veya ×", "필드를 클릭하고 단축키를 누르세요. Backspace나 ×로 지우기",
                "Fai clic su un campo e premi la scorciatoia. Backspace o × per cancellare");
            A("keys.Header", "На экране скриншота", "On the screenshot screen", "截图界面", "स्क्रीनशॉट स्क्रीन पर", "En la pantalla de captura",
                "في شاشة الالتقاط", "Sur l’écran de capture", "স্ক্রিনশট স্ক্রিনে", "Na tela de captura", "Di layar tangkapan", "Auf dem Aufnahmebildschirm",
                "撮影画面", "Ekran görüntüsü ekranında", "캡처 화면에서", "Nella schermata di cattura");
            A("tools.Sub", "Быстрые клавиши для рисования на снимке", "Shortcuts for drawing on the screenshot", "在截图上绘制的快捷键",
                "स्क्रीनशॉट पर ड्रॉ करने के शॉर्टकट", "Atajos para dibujar en la captura", "اختصارات للرسم على اللقطة", "Raccourcis pour dessiner sur la capture",
                "স্ক্রিনশটে আঁকার শর্টকাট", "Atalhos para desenhar na captura", "Pintasan untuk menggambar di tangkapan", "Tastenkürzel zum Zeichnen auf dem Bild",
                "画像に描くためのショートカット", "Görüntü üzerine çizim kısayolları", "스크린샷에 그리기 단축키", "Scorciatoie per disegnare sullo screenshot");
            A("tools.Header", "Редактор", "Editor", "编辑器", "संपादक", "Editor", "المحرر", "Éditeur", "সম্পাদক", "Editor", "Editor", "Editor", "エディター",
                "Düzenleyici", "편집기", "Editor");
            A("mouse.Sub", "Что делают кнопки мыши на экране скриншота", "What the mouse buttons do on the screenshot screen", "截图界面中鼠标按键的功能",
                "स्क्रीनशॉट स्क्रीन पर माउस बटन क्या करते हैं", "Qué hacen los botones del ratón en la captura", "وظيفة أزرار الفأرة في شاشة الالتقاط",
                "Rôle des boutons de la souris sur l’écran de capture", "স্ক্রিনশট স্ক্রিনে মাউসের বোতাম কী করে",
                "O que os botões do mouse fazem na tela de captura", "Fungsi tombol mouse di layar tangkapan", "Was die Maustasten beim Aufnehmen tun",
                "撮影画面でのマウスボタンの動作", "Ekran görüntüsü ekranında fare düğmeleri", "캡처 화면에서 마우스 버튼 동작",
                "Cosa fanno i tasti del mouse nella cattura");
            A("mouse.Header", "Мышь", "Mouse", "鼠标", "माउस", "Ratón", "الفأرة", "Souris", "মাউস", "Mouse", "Mouse", "Maus", "マウス", "Fare", "마우스", "Mouse");
            A("mouse.Reset", "Сброс / назад", "Reset / back", "重置/返回", "रीसेट / वापस", "Restablecer / atrás", "إعادة تعيين / رجوع", "Réinitialiser / retour",
                "রিসেট / পেছনে", "Redefinir / voltar", "Atur ulang / kembali", "Zurücksetzen", "リセット / 戻る", "Sıfırla / geri", "초기화 / 뒤로",
                "Reimposta / indietro");
            A("mouse.Nothing", "Ничего не делать", "Do nothing", "不执行操作", "कुछ न करें", "No hacer nada", "لا شيء", "Ne rien faire", "কিছু না করা",
                "Não fazer nada", "Tidak melakukan apa pun", "Nichts tun", "何もしない", "Hiçbir şey yapma", "아무것도 안 함", "Nessuna azione");
            A("mouse.Right", "Правая кнопка", "Right button", "右键", "दायाँ बटन", "Botón derecho", "الزر الأيمن", "Bouton droit", "ডান বোতাম", "Botão direito",
                "Tombol kanan", "Rechte Taste", "右ボタン", "Sağ düğme", "오른쪽 버튼", "Tasto destro");
            A("mouse.Double", "Двойной щелчок по выделению", "Double-click on selection", "双击选区", "चयन पर डबल-क्लिक", "Doble clic en la selección",
                "النقر المزدوج على التحديد", "Double-clic sur la sélection", "নির্বাচনে ডাবল-ক্লিক", "Clique duplo na seleção", "Klik dua kali pada seleksi",
                "Doppelklick auf Auswahl", "選択範囲をダブルクリック", "Seçime çift tıklama", "선택 영역 더블클릭", "Doppio clic sulla selezione");
            A("mouse.WinHeader", "Снимок окна", "Window capture", "窗口截图", "विंडो कैप्चर", "Captura de ventana", "التقاط نافذة", "Capture de fenêtre",
                "উইন্ডো ক্যাপচার", "Captura de janela", "Tangkap jendela", "Fensteraufnahme", "ウィンドウの撮影", "Pencere yakalama", "창 캡처",
                "Cattura finestra");
            A("mouse.WinNote",
                "Наведите курсор на окно — оно подсветится. Двойной щелчок по нему выделит окно целиком. Клавиша W делает то же самое, а сочетание «Активное окно» сразу открывает снимок с выделенным окном.",
                "Hover over a window to highlight it. Double-click it to select the whole window. The W key does the same, and the “Active window” shortcut opens a capture with the window already selected.",
                "将光标悬停在窗口上即可高亮显示，双击即可选中整个窗口。W 键效果相同，“活动窗口”快捷键会直接打开已选中窗口的截图。",
                "किसी विंडो पर कर्सर ले जाएँ — वह हाइलाइट हो जाएगी। डबल-क्लिक करने पर पूरी विंडो चुन ली जाती है। W कुंजी भी यही करती है, और “सक्रिय विंडो” शॉर्टकट विंडो पहले से चुनी हुई स्क्रीनशॉट खोलता है।",
                "Pasa el cursor sobre una ventana para resaltarla. Haz doble clic para seleccionarla entera. La tecla W hace lo mismo y el atajo «Ventana activa» abre la captura con la ventana ya seleccionada.",
                "مرّر المؤشر فوق نافذة لتمييزها. انقر نقرًا مزدوجًا لتحديد النافذة كاملة. المفتاح W يفعل الشيء نفسه، واختصار «النافذة النشطة» يفتح اللقطة والنافذة محددة مسبقًا.",
                "Survolez une fenêtre pour la mettre en évidence. Double-cliquez pour la sélectionner entièrement. La touche W fait de même, et le raccourci « Fenêtre active » ouvre la capture avec la fenêtre déjà sélectionnée.",
                "কোনো উইন্ডোর ওপর কার্সার রাখলে সেটি হাইলাইট হবে। ডাবল-ক্লিক করলে পুরো উইন্ডো নির্বাচিত হবে। W কী একই কাজ করে, আর “সক্রিয় উইন্ডো” শর্টকাট উইন্ডো নির্বাচিত অবস্থায় স্ক্রিনশট খোলে।",
                "Passe o cursor sobre uma janela para destacá-la. Clique duas vezes para selecioná-la inteira. A tecla W faz o mesmo, e o atalho “Janela ativa” abre a captura com a janela já selecionada.",
                "Arahkan kursor ke jendela untuk menyorotnya. Klik dua kali untuk memilih seluruh jendela. Tombol W melakukan hal yang sama, dan pintasan “Jendela aktif” langsung membuka tangkapan dengan jendela terpilih.",
                "Zeigen Sie auf ein Fenster, um es hervorzuheben. Ein Doppelklick wählt das ganze Fenster aus. Die Taste W macht dasselbe, und das Kürzel „Aktives Fenster“ öffnet die Aufnahme mit bereits ausgewähltem Fenster.",
                "ウィンドウにカーソルを合わせると強調表示されます。ダブルクリックでウィンドウ全体を選択します。W キーでも同じ操作ができ、「アクティブウィンドウ」のショートカットはウィンドウを選択した状態で撮影画面を開きます。",
                "Bir pencerenin üzerine gelince vurgulanır. Çift tıklayınca pencerenin tamamı seçilir. W tuşu da aynısını yapar; “Etkin pencere” kısayolu ise pencere seçili olarak yakalamayı açar.",
                "창 위에 커서를 올리면 강조 표시됩니다. 더블클릭하면 창 전체가 선택됩니다. W 키도 같은 기능을 하며, ‘활성 창’ 단축키는 창이 선택된 상태로 캡처를 엽니다.",
                "Passa il cursore su una finestra per evidenziarla. Fai doppio clic per selezionarla tutta. Il tasto W fa lo stesso e la scorciatoia «Finestra attiva» apre la cattura con la finestra già selezionata.");
            A("mouse.TipsHeader", "Подсказки", "Tips", "提示", "सुझाव", "Consejos", "نصائح", "Astuces", "টিপস", "Dicas", "Tips", "Tipps", "ヒント", "İpuçları", "팁",
                "Suggerimenti");
            A("mouse.Tips",
                "Shift при рисовании — ровные фигуры и линии под 45°.\nСтрелки сдвигают выделение, с Shift — на 10 пикселей.\nПанель инструментов можно перетащить за точки слева.",
                "Shift while drawing — straight shapes and 45° lines.\nArrow keys move the selection, with Shift by 10 pixels.\nDrag the toolbar by the dots on its left.",
                "绘制时按住 Shift — 规则图形和 45° 直线。\n方向键移动选区，按住 Shift 每次移动 10 像素。\n拖动左侧圆点可移动工具栏。",
                "ड्रॉ करते समय Shift — सीधी आकृतियाँ और 45° रेखाएँ।\nतीर कुंजियाँ चयन को खिसकाती हैं, Shift के साथ 10 पिक्सेल।\nटूलबार को बाईं ओर के बिंदुओं से खींचें।",
                "Shift al dibujar: formas rectas y líneas a 45°.\nLas flechas mueven la selección; con Shift, 10 píxeles.\nArrastra la barra por los puntos de la izquierda.",
                "Shift أثناء الرسم — أشكال منتظمة وخطوط بزاوية 45°.\nمفاتيح الأسهم تحرك التحديد، ومع Shift بمقدار 10 بكسل.\nاسحب شريط الأدوات من النقاط على يساره.",
                "Maj en dessinant : formes régulières et lignes à 45°.\nLes flèches déplacent la sélection, avec Maj de 10 pixels.\nDéplacez la barre par les points à gauche.",
                "আঁকার সময় Shift — সোজা আকৃতি ও 45° রেখা।\nতীর কী নির্বাচন সরায়, Shift সহ 10 পিক্সেল।\nবাঁ দিকের বিন্দু ধরে টুলবার টানুন।",
                "Shift ao desenhar — formas retas e linhas a 45°.\nAs setas movem a seleção; com Shift, 10 pixels.\nArraste a barra pelos pontos à esquerda.",
                "Shift saat menggambar — bentuk rapi dan garis 45°.\nTombol panah menggeser seleksi, dengan Shift 10 piksel.\nSeret bilah alat lewat titik di kirinya.",
                "Umschalt beim Zeichnen — gerade Formen und 45°-Linien.\nPfeiltasten verschieben die Auswahl, mit Umschalt um 10 Pixel.\nDie Leiste lässt sich an den Punkten links verschieben.",
                "描画中に Shift — 整った図形と 45° の線。\n矢印キーで選択範囲を移動、Shift で 10 ピクセルずつ。\nツールバーは左側の点をドラッグして移動。",
                "Çizerken Shift — düzgün şekiller ve 45° çizgiler.\nOk tuşları seçimi taşır, Shift ile 10 piksel.\nAraç çubuğunu soldaki noktalardan sürükleyin.",
                "그릴 때 Shift — 반듯한 도형과 45° 선.\n화살표 키로 선택 영역 이동, Shift는 10픽셀씩.\n왼쪽 점을 끌어 도구 모음을 옮기세요.",
                "Shift mentre disegni: forme regolari e linee a 45°.\nLe frecce spostano la selezione, con Shift di 10 pixel.\nTrascina la barra dai punti a sinistra.");
            A("btn.Cancel", "Отмена", "Cancel", "取消", "रद्द करें", "Cancelar", "إلغاء", "Annuler", "বাতিল", "Cancelar", "Batal", "Abbrechen", "キャンセル", "İptal",
                "취소", "Annulla");
            A("btn.Defaults", "По умолчанию", "Defaults", "恢复默认", "डिफ़ॉल्ट", "Predeterminado", "الافتراضي", "Par défaut", "ডিফল্ট", "Padrão", "Bawaan",
                "Standard", "既定に戻す", "Varsayılan", "기본값", "Predefiniti");
            A("set.FolderDlg", "Куда сохранять скриншоты", "Where to save screenshots", "截图保存位置", "स्क्रीनशॉट कहाँ सहेजें", "Dónde guardar las capturas",
                "مكان حفظ اللقطات", "Où enregistrer les captures", "স্ক্রিনশট কোথায় রাখবেন", "Onde salvar as capturas", "Tempat menyimpan tangkapan",
                "Speicherort für Screenshots", "スクリーンショットの保存先", "Ekran görüntülerinin kaydedileceği yer", "스크린샷 저장 위치",
                "Dove salvare gli screenshot");
            A("set.NoFolder", "Папка не найдена", "Folder not found", "找不到文件夹", "फ़ोल्डर नहीं मिला", "No se encontró la carpeta", "المجلد غير موجود",
                "Dossier introuvable", "ফোল্ডার পাওয়া যায়নি", "Pasta não encontrada", "Folder tidak ditemukan", "Ordner nicht gefunden", "フォルダーが見つかりません",
                "Klasör bulunamadı", "폴더를 찾을 수 없습니다", "Cartella non trovata");
            A("set.Conflict", "{0} уже занято: «{1}» и «{2}»", "{0} is used twice: “{1}” and “{2}”", "{0} 被重复使用：“{1}”和“{2}”",
                "{0} दो बार इस्तेमाल हुआ: “{1}” और “{2}”", "{0} está repetido: «{1}» y «{2}»", "{0} مستخدم مرتين: «{1}» و«{2}»",
                "{0} est utilisé deux fois : « {1} » et « {2} »", "{0} দুবার ব্যবহৃত: “{1}” ও “{2}”", "{0} está repetido: “{1}” e “{2}”",
                "{0} dipakai dua kali: “{1}” dan “{2}”", "{0} ist doppelt belegt: „{1}“ und „{2}“", "{0} が重複しています:「{1}」と「{2}」",
                "{0} iki kez kullanılmış: “{1}” ve “{2}”", "{0}이(가) 중복됩니다: ‘{1}’, ‘{2}’", "{0} è usato due volte: «{1}» e «{2}»");
            A("set.NeedOne", "Задайте хотя бы одно сочетание для запуска скриншота", "Set at least one shortcut to take a screenshot",
                "请至少设置一个截图快捷键", "स्क्रीनशॉट के लिए कम से कम एक शॉर्टकट सेट करें", "Define al menos un atajo para hacer capturas",
                "عيّن اختصارًا واحدًا على الأقل لالتقاط الشاشة", "Définissez au moins un raccourci de capture", "স্ক্রিনশটের জন্য অন্তত একটি শর্টকাট দিন",
                "Defina pelo menos um atalho de captura", "Atur setidaknya satu pintasan tangkapan", "Mindestens ein Kürzel für Aufnahmen festlegen",
                "撮影用のショートカットを 1 つ以上設定してください", "En az bir yakalama kısayolu belirleyin", "캡처 단축키를 하나 이상 지정하세요",
                "Imposta almeno una scorciatoia di cattura");
            A("set.AutoFail", "Не удалось изменить автозапуск: {0}", "Could not change autostart: {0}", "无法更改自动启动：{0}",
                "ऑटोस्टार्ट नहीं बदला जा सका: {0}", "No se pudo cambiar el inicio automático: {0}", "تعذر تغيير التشغيل التلقائي: {0}",
                "Impossible de modifier le démarrage automatique : {0}", "অটোস্টার্ট বদলানো যায়নি: {0}", "Não foi possível alterar o início automático: {0}",
                "Gagal mengubah mulai otomatis: {0}", "Autostart konnte nicht geändert werden: {0}", "自動起動を変更できませんでした: {0}",
                "Otomatik başlatma değiştirilemedi: {0}", "자동 시작을 변경할 수 없습니다: {0}", "Impossibile modificare l'avvio automatico: {0}");

            // ── поле клавиш ──
            A("key.Press", "Нажмите клавиши…", "Press keys…", "请按键…", "कुंजियाँ दबाएँ…", "Pulsa las teclas…", "اضغط المفاتيح…", "Appuyez sur les touches…",
                "কী চাপুন…", "Pressione as teclas…", "Tekan tombol…", "Tasten drücken…", "キーを押してください…", "Tuşlara basın…", "키를 누르세요…", "Premi i tasti…");
            A("key.None", "не задано", "not set", "未设置", "सेट नहीं", "sin asignar", "غير محدد", "non défini", "সেট নেই", "não definido", "belum diatur",
                "nicht belegt", "未設定", "atanmadı", "설정 안 됨", "non impostato");
            A("key.Space", "Пробел", "Space", "空格", "स्पेस", "Espacio", "مسافة", "Espace", "স্পেস", "Espaço", "Spasi", "Leertaste", "スペース", "Boşluk", "스페이스",
                "Spazio");

            // ── уведомления и меню ──
            A("app.HotkeyFail", "Горячая клавиша не работает", "Shortcut doesn't work", "快捷键无法使用", "शॉर्टकट काम नहीं कर रहा", "El atajo no funciona",
                "الاختصار لا يعمل", "Le raccourci ne fonctionne pas", "শর্টকাট কাজ করছে না", "O atalho não funciona", "Pintasan tidak berfungsi",
                "Tastenkürzel funktioniert nicht", "ショートカットが使えません", "Kısayol çalışmıyor", "단축키가 작동하지 않습니다", "La scorciatoia non funziona");
            A("app.Busy", "Уже занято другой программой: {0}. Выберите другое сочетание в настройках.",
                "Already used by another program: {0}. Choose a different shortcut in settings.", "已被其他程序占用：{0}。请在设置中选择其他快捷键。",
                "किसी दूसरे प्रोग्राम द्वारा पहले से उपयोग में: {0}। सेटिंग्स में दूसरा शॉर्टकट चुनें।", "Ya lo usa otro programa: {0}. Elige otro atajo en los ajustes.",
                "مستخدم من برنامج آخر: {0}. اختر اختصارًا آخر من الإعدادات.",
                "Déjà utilisé par un autre programme : {0}. Choisissez un autre raccourci dans les paramètres.",
                "অন্য প্রোগ্রাম ব্যবহার করছে: {0}। সেটিংসে অন্য শর্টকাট বেছে নিন।", "Já usado por outro programa: {0}. Escolha outro atalho nas configurações.",
                "Sudah dipakai program lain: {0}. Pilih pintasan lain di pengaturan.",
                "Wird bereits von einem anderen Programm verwendet: {0}. Wählen Sie in den Einstellungen ein anderes Kürzel.",
                "他のプログラムが使用中です: {0}。設定で別のショートカットを選んでください。", "Başka bir program kullanıyor: {0}. Ayarlardan başka bir kısayol seçin.",
                "다른 프로그램이 사용 중입니다: {0}. 설정에서 다른 단축키를 선택하세요.", "Già usata da un altro programma: {0}. Scegli un'altra scorciatoia nelle impostazioni.");
            A("app.ShotFail", "Не удалось сделать снимок", "Could not take a screenshot", "无法截图", "स्क्रीनशॉट नहीं लिया जा सका", "No se pudo hacer la captura",
                "تعذر التقاط الشاشة", "Impossible de faire la capture", "স্ক্রিনশট নেওয়া যায়নি", "Não foi possível capturar a tela", "Gagal mengambil tangkapan layar",
                "Screenshot fehlgeschlagen", "撮影できませんでした", "Ekran görüntüsü alınamadı", "스크린샷을 찍을 수 없습니다", "Impossibile catturare lo schermo");
            A("app.Saved", "Скриншот сохранён", "Screenshot saved", "截图已保存", "स्क्रीनशॉट सहेजा गया", "Captura guardada", "تم حفظ اللقطة", "Capture enregistrée",
                "স্ক্রিনশট সংরক্ষিত", "Captura salva", "Tangkapan layar disimpan", "Screenshot gespeichert", "保存しました", "Ekran görüntüsü kaydedildi",
                "스크린샷 저장됨", "Screenshot salvato");
            A("app.ShowInFolder", "Нажмите, чтобы показать в папке", "Click to show in folder", "点击在文件夹中显示", "फ़ोल्डर में दिखाने के लिए क्लिक करें",
                "Haz clic para verla en la carpeta", "انقر لإظهارها في المجلد", "Cliquez pour l’afficher dans le dossier", "ফোল্ডারে দেখতে ক্লিক করুন",
                "Clique para mostrar na pasta", "Klik untuk membuka foldernya", "Klicken, um im Ordner anzuzeigen", "クリックしてフォルダーで表示",
                "Klasörde göstermek için tıklayın", "클릭하면 폴더에서 표시", "Fai clic per mostrarlo nella cartella");
            A("app.Copied", "Скопировано", "Copied", "已复制", "कॉपी हो गया", "Copiado", "تم النسخ", "Copié", "কপি হয়েছে", "Copiado", "Disalin", "Kopiert",
                "コピーしました", "Kopyalandı", "복사됨", "Copiato");
            A("app.Paste", "{0} × {1} — вставьте через Ctrl + V", "{0} × {1} — paste with Ctrl + V", "{0} × {1} — 按 Ctrl + V 粘贴",
                "{0} × {1} — Ctrl + V से पेस्ट करें", "{0} × {1}: pega con Ctrl + V", "{0} × {1} — الصق باستخدام Ctrl + V", "{0} × {1} — collez avec Ctrl + V",
                "{0} × {1} — Ctrl + V দিয়ে পেস্ট করুন", "{0} × {1} — cole com Ctrl + V", "{0} × {1} — tempel dengan Ctrl + V", "{0} × {1} — mit Strg + V einfügen",
                "{0} × {1} — Ctrl + V で貼り付け", "{0} × {1} — Ctrl + V ile yapıştırın", "{0} × {1} — Ctrl + V로 붙여넣기", "{0} × {1} — incolla con Ctrl + V");
            A("tray.OpenFolder", "Открыть папку", "Open folder", "打开文件夹", "फ़ोल्डर खोलें", "Abrir carpeta", "فتح المجلد", "Ouvrir le dossier", "ফোল্ডার খুলুন",
                "Abrir pasta", "Buka folder", "Ordner öffnen", "フォルダーを開く", "Klasörü aç", "폴더 열기", "Apri cartella");
            A("tray.Exit", "Выход", "Exit", "退出", "बाहर निकलें", "Salir", "خروج", "Quitter", "প্রস্থান", "Sair", "Keluar", "Beenden", "終了", "Çıkış", "종료", "Esci");
        }
    }
}
