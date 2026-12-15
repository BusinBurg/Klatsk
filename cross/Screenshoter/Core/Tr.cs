using System.Collections.Generic;

namespace Screenshoter
{
    // Надписи, которых нет в Windows-версии (src/Lang.cs общий и не меняется).
    // Порядок языков тот же, что в L.Codes.
    static class Tr
    {
        static readonly Dictionary<string, string[]> t = new Dictionary<string, string[]>();

        public static string T(string key)
        {
            string[] a;
            string s;
            if (t.TryGetValue(key, out a)) s = L.Current < a.Length && !string.IsNullOrEmpty(a[L.Current]) ? a[L.Current] : a[1];
            else s = L.T(key);
            // На Mac вставка — ⌘V, а не Ctrl + V
            if (Os.IsMac) s = s.Replace("Ctrl + V", "⌘V").Replace("Strg + V", "⌘V");
            return s;
        }

        public static string F(string key, params object[] args) { return string.Format(T(key), args); }

        public static List<string> Missing()
        {
            List<string> m = new List<string>();
            foreach (KeyValuePair<string, string[]> p in t) if (p.Value.Length != L.Codes.Length) m.Add(p.Key + " (" + p.Value.Length + ")");
            return m;
        }

        public static IEnumerable<string> Keys => t.Keys;

        static void A(string key, params string[] v) { t[key] = v; }

        static Tr()
        {
            //   ключ            ru, en, zh, hi, es, ar, fr, bn, pt, id, de, ja, tr, ko, it
            // В общем файле здесь написано «вместе с Windows»
            A("main.Autostart", "Запускать вместе с системой", "Start with the system", "随系统启动", "सिस्टम के साथ शुरू करें",
                "Iniciar con el sistema", "التشغيل مع بدء النظام", "Lancer au démarrage du système", "সিস্টেমের সাথে চালু করুন",
                "Iniciar com o sistema", "Jalankan saat sistem menyala", "Mit dem System starten", "システム起動時に開始",
                "Sistemle birlikte başlat", "시스템 시작 시 실행", "Avvia con il sistema");
            A("x.MacPermTitle", "Нужен доступ к записи экрана", "Screen Recording permission needed", "需要屏幕录制权限",
                "स्क्रीन रिकॉर्डिंग की अनुमति चाहिए", "Se necesita permiso de grabación de pantalla", "مطلوب إذن تسجيل الشاشة",
                "Autorisation d’enregistrement de l’écran requise", "স্ক্রিন রেকর্ডিংয়ের অনুমতি প্রয়োজন", "É necessária a permissão de Gravação de Tela",
                "Perlu izin Perekaman Layar", "Berechtigung „Bildschirmaufnahme“ erforderlich", "画面収録の許可が必要です", "Ekran Kaydı izni gerekli",
                "화면 기록 권한이 필요합니다", "Serve il permesso di Registrazione schermo");
            A("x.MacPerm", "Системные настройки → Конфиденциальность и безопасность → Запись экрана: включите Скриншотер и перезапустите программу.",
                "System Settings → Privacy & Security → Screen Recording: turn on Screenshoter, then restart it.",
                "系统设置 → 隐私与安全性 → 屏幕录制：打开 Screenshoter，然后重新启动它。",
                "सिस्टम सेटिंग्स → गोपनीयता और सुरक्षा → स्क्रीन रिकॉर्डिंग: Screenshoter चालू करें, फिर उसे दोबारा शुरू करें।",
                "Ajustes del Sistema → Privacidad y seguridad → Grabación de pantalla: activa Screenshoter y reinícialo.",
                "إعدادات النظام ← الخصوصية والأمن ← تسجيل الشاشة: فعّل Screenshoter ثم أعد تشغيله.",
                "Réglages Système → Confidentialité et sécurité → Enregistrement de l’écran : activez Screenshoter, puis relancez-le.",
                "সিস্টেম সেটিংস → গোপনীয়তা ও নিরাপত্তা → স্ক্রিন রেকর্ডিং: Screenshoter চালু করুন, তারপর আবার খুলুন।",
                "Ajustes do Sistema → Privacidade e Segurança → Gravação de Tela: ative o Screenshoter e reinicie-o.",
                "Pengaturan Sistem → Privasi & Keamanan → Perekaman Layar: aktifkan Screenshoter, lalu mulai ulang.",
                "Systemeinstellungen → Datenschutz & Sicherheit → Bildschirmaufnahme: Screenshoter einschalten und neu starten.",
                "システム設定 → プライバシーとセキュリティ → 画面収録で Screenshoter をオンにして、再起動してください。",
                "Sistem Ayarları → Gizlilik ve Güvenlik → Ekran Kaydı: Screenshoter'ı açın ve yeniden başlatın.",
                "시스템 설정 → 개인정보 보호 및 보안 → 화면 기록에서 Screenshoter를 켠 다음 다시 시작하세요.",
                "Impostazioni di Sistema → Privacy e sicurezza → Registrazione schermo: attiva Screenshoter e riavvialo.");
            A("x.NoWindows",
                "В сеансе Wayland система не сообщает программам список окон, поэтому выбор окна недоступен. Выделите окно рамкой вручную.",
                "In a Wayland session the system doesn't let apps see other windows, so window selection is unavailable. Drag a frame around the window instead.",
                "在 Wayland 会话中，系统不允许程序获取其他窗口，因此无法选择窗口。请手动框选窗口。",
                "Wayland सत्र में सिस्टम ऐप्स को दूसरी विंडो नहीं देखने देता, इसलिए विंडो चुनना उपलब्ध नहीं है। विंडो के चारों ओर फ़्रेम खींचें।",
                "En una sesión Wayland el sistema no deja ver otras ventanas, así que no se puede seleccionar una ventana. Dibuja un marco a su alrededor.",
                "في جلسة Wayland لا يسمح النظام للتطبيقات برؤية النوافذ الأخرى، لذا لا يتوفر تحديد النافذة. اسحب إطارًا حول النافذة بدلًا من ذلك.",
                "Dans une session Wayland, le système ne laisse pas voir les autres fenêtres : la sélection de fenêtre n’est pas disponible. Encadrez la fenêtre à la main.",
                "Wayland সেশনে সিস্টেম অন্য উইন্ডো দেখতে দেয় না, তাই উইন্ডো নির্বাচন পাওয়া যায় না। উইন্ডোর চারপাশে ফ্রেম টানুন।",
                "Numa sessão Wayland o sistema não deixa ver outras janelas, por isso a seleção de janela não está disponível. Desenhe um quadro em volta dela.",
                "Di sesi Wayland sistem tidak mengizinkan aplikasi melihat jendela lain, jadi pemilihan jendela tidak tersedia. Seret bingkai di sekitar jendela.",
                "In einer Wayland-Sitzung dürfen Programme andere Fenster nicht sehen, daher ist die Fensterauswahl nicht verfügbar. Ziehen Sie stattdessen einen Rahmen um das Fenster.",
                "Wayland セッションでは他のウィンドウを取得できないため、ウィンドウ選択は使えません。ウィンドウを枠で囲んでください。",
                "Wayland oturumunda sistem diğer pencereleri göstermez, bu yüzden pencere seçimi kullanılamaz. Pencerenin etrafına çerçeve çizin.",
                "Wayland 세션에서는 다른 창 목록을 볼 수 없어 창 선택을 사용할 수 없습니다. 창 주위로 영역을 직접 드래그하세요.",
                "In una sessione Wayland il sistema non mostra le altre finestre, quindi la selezione della finestra non è disponibile. Trascina un riquadro attorno alla finestra.");
            A("x.SysKeys", "Система не дала назначить глобальные клавиши. Задайте сочетание в настройках клавиатуры системы и укажите команду:",
                "The system didn't allow global shortcuts. Add a shortcut in your system keyboard settings with this command:",
                "系统不允许设置全局快捷键。请在系统键盘设置中添加快捷键，并使用此命令：",
                "सिस्टम ने ग्लोबल शॉर्टकट की अनुमति नहीं दी। सिस्टम की कीबोर्ड सेटिंग्स में इस कमांड के साथ शॉर्टकट जोड़ें:",
                "El sistema no permitió atajos globales. Añade un atajo en los ajustes de teclado del sistema con este comando:",
                "لم يسمح النظام بالاختصارات العامة. أضف اختصارًا في إعدادات لوحة المفاتيح بالنظام بهذا الأمر:",
                "Le système n’autorise pas les raccourcis globaux. Ajoutez un raccourci dans les réglages clavier du système avec cette commande :",
                "সিস্টেম গ্লোবাল শর্টকাটের অনুমতি দেয়নি। সিস্টেমের কীবোর্ড সেটিংসে এই কমান্ড দিয়ে একটি শর্টকাট যোগ করুন:",
                "O sistema não permitiu atalhos globais. Adicione um atalho nas configurações de teclado do sistema com este comando:",
                "Sistem tidak mengizinkan pintasan global. Tambahkan pintasan di pengaturan keyboard sistem dengan perintah ini:",
                "Das System erlaubt keine globalen Tastenkürzel. Legen Sie in den Tastatureinstellungen des Systems ein Kürzel mit diesem Befehl an:",
                "システムがグローバルショートカットを許可しませんでした。システムのキーボード設定で次のコマンドにショートカットを割り当ててください:",
                "Sistem genel kısayollara izin vermedi. Sistem klavye ayarlarında bu komutla bir kısayol ekleyin:",
                "시스템이 전역 단축키를 허용하지 않았습니다. 시스템 키보드 설정에서 다음 명령으로 단축키를 추가하세요:",
                "Il sistema non consente scorciatoie globali. Aggiungi una scorciatoia nelle impostazioni della tastiera di sistema con questo comando:");
            A("x.ClipTool", "Чтобы копировать в буфер обмена, установите {0}", "To copy to the clipboard, install {0}", "要复制到剪贴板，请安装 {0}",
                "क्लिपबोर्ड पर कॉपी करने के लिए {0} इंस्टॉल करें", "Para copiar al portapapeles, instala {0}", "للنسخ إلى الحافظة، ثبّت {0}",
                "Pour copier dans le presse-papiers, installez {0}", "ক্লিপবোর্ডে কপি করতে {0} ইনস্টল করুন", "Para copiar para a área de transferência, instale {0}",
                "Untuk menyalin ke papan klip, pasang {0}", "Um in die Zwischenablage zu kopieren, installieren Sie {0}", "クリップボードにコピーするには {0} をインストールしてください",
                "Panoya kopyalamak için {0} yükleyin", "클립보드에 복사하려면 {0}을(를) 설치하세요", "Per copiare negli appunti, installa {0}");
            A("x.CmdHeader", "Команды", "Commands", "命令", "कमांड", "Comandos", "الأوامر", "Commandes", "কমান্ড", "Comandos", "Perintah", "Befehle", "コマンド",
                "Komutlar", "명령", "Comandi");
            A("x.CmdNote", "Эти команды можно назначить на сочетания в настройках системы — так клавиши работают и в Wayland.",
                "You can bind these commands to shortcuts in your system settings — this also works on Wayland.",
                "可以在系统设置中为这些命令绑定快捷键，在 Wayland 中同样有效。",
                "इन कमांड को सिस्टम सेटिंग्स में शॉर्टकट से जोड़ सकते हैं — यह Wayland में भी काम करता है।",
                "Puedes asignar atajos a estos comandos en los ajustes del sistema; también funciona en Wayland.",
                "يمكنك ربط هذه الأوامر باختصارات في إعدادات النظام، ويعمل ذلك في Wayland أيضًا.",
                "Vous pouvez associer ces commandes à des raccourcis dans les réglages du système ; cela marche aussi sous Wayland.",
                "সিস্টেম সেটিংসে এই কমান্ডগুলো শর্টকাটে বসাতে পারেন — Wayland-এও কাজ করে।",
                "Você pode atribuir atalhos a estes comandos nas configurações do sistema — funciona também no Wayland.",
                "Perintah ini bisa dipasang ke pintasan di pengaturan sistem — juga berfungsi di Wayland.",
                "Diese Befehle lassen sich in den Systemeinstellungen auf Tastenkürzel legen – das funktioniert auch unter Wayland.",
                "これらのコマンドはシステム設定でショートカットに割り当てられます。Wayland でも使えます。",
                "Bu komutları sistem ayarlarında kısayollara atayabilirsiniz; Wayland'de de çalışır.",
                "시스템 설정에서 이 명령을 단축키에 지정할 수 있으며 Wayland에서도 작동합니다.",
                "Puoi associare questi comandi a scorciatoie nelle impostazioni di sistema: funziona anche su Wayland.");
        }
    }
}
