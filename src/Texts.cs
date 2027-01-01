// The texts in the languages that are not written next to the call. English is the key: L.T("Exit", "Выход") finds its row here.
// Also the fonts of the window (Faces) and the check that every text fits its place (Texts.Misfit, run by blade-cli selftest).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

namespace BladeBoss
{
    static class Faces
    {
        static readonly Dictionary<string, Font> made = new Dictionary<string, Font>();
        public static bool Wide(string s) { foreach (char c in s) if (c >= 0x2E80) return true; return false; }

        // Chinese, Japanese and Korean words get the face of their own language. Left to Windows, one borrowed font draws all three,
        // and the characters they share come out in the wrong style. Everything else stays in Segoe UI, so the numbers never change.
        public static Font Of(float px, bool bold, string s)
        {
            string code = Wide(s) ? L.Code : "";
            string key = px + (bold ? "b" : "") + code;
            Font f;
            if (made.TryGetValue(key, out f)) return f;
            if (code == "zh") f = new Font("Microsoft YaHei UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            else if (code == "ja") f = new Font(bold ? "Yu Gothic UI Semibold" : "Yu Gothic UI", px, GraphicsUnit.Pixel);
            else if (code == "ko") f = new Font("Malgun Gothic", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            else f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel);
            return made[key] = f;
        }
    }

    static class Texts
    {
        static Dictionary<string, string[]> rows;

        // language: 0 de, 1 fr, 2 es, 3 pt, 4 zh, 5 ja, 6 ko. A text without a row stays English.
        public static string Of(string en, int language)
        {
            if (rows == null) { Dictionary<string, string[]> d = new Dictionary<string, string[]>(); foreach (string[] r in Table) d[r[0]] = r; rows = d; }
            string[] row;
            return rows.TryGetValue(en, out row) ? row[language + 1] : en;
        }

        static string T(string en) { return L.T(en, en); } // never asked in Russian
        static float Width(Graphics g, string s, float px, bool bold) { return g.MeasureString(s, Faces.Of(px, bold, s), 9999, StringFormat.GenericTypographic).Width; }
        static string Holes(string s) { List<string> all = new List<string>(); foreach (Match m in Regex.Matches(s, @"\{[^}]*\}")) all.Add(m.Value); all.Sort(string.CompareOrdinal); return string.Join("", all.ToArray()); } // a language may put them in another order
        static string Ends(string s) { return (s.Length - s.TrimStart(' ').Length) + "," + (s.Length - s.TrimEnd(' ').Length); }

        // Every text that is broken or does not fit its place in some language, one on a line, or null.
        public static string Misfit()
        {
            List<string> bad = new List<string>();
            foreach (string[] r in Table)
            {
                if (r.Length != L.Codes.Length - 1) { bad.Add("a row of " + r.Length + ": " + r[0]); continue; }
                foreach (string s in r) if (s.Trim() == "" || Holes(s) != Holes(r[0]) || Ends(s) != Ends(r[0])) bad.Add("\"" + s + "\" does not match \"" + r[0] + "\"");
            }
            string was = L.Code;
            try
            {
                using (Bitmap b = new Bitmap(1, 1))
                using (Graphics g = Graphics.FromImage(b))
                    foreach (string code in L.Codes)
                    {
                        if (code == "ru") continue; // Russian is written next to the calls, T() below cannot ask for it. It was fitted on the screen
                        L.Code = code;
                        Misfit(g, bad);
                    }
            }
            finally { L.Code = was; }
            return bad.Count == 0 ? null : string.Join(Environment.NewLine + "     ", bad.ToArray());
        }

        // Rooms are in the units of the window, a little less than the boxes in Window.cs: the screen draws a touch wider than this measures.
        static void Misfit(Graphics g, List<string> bad)
        {
            List<object[]> places = new List<object[]>(); // text, font size, bold, room
            Action<string, int, bool, int> put = delegate(string s, int px, bool bold, int room) { places.Add(new object[] { s, px, bold, room }); };
            put(T("UPDATE"), 14, true, 86); put(T("PROCESSOR"), 14, true, 150); put(T("GRAPHICS"), 14, true, 150);
            put(T("Memory"), 15, false, 70); put(T("Chipset"), 15, false, 92); put(T("GHz"), 15, false, 32); put(T("W"), 15, false, 32);
            put(T("max ") + "9.0", 15, false, 74); put(T("avg ") + "165", 15, false, 74); put(T("max ") + "100°C", 15, false, 150); // the limit of a drive has a row of its own
            foreach (string s in new string[] { "QUIET", "AUTO", "WORK", "GAME" }) put(T(s), 17, true, 170);
            foreach (string s in new string[] { "LOW", "MID", "HIGH", "AUTO", "MAX" }) put(T(s), 15, true, 68);
            put(T("Graphics"), 15, false, 126); put(T("Fans"), 15, false, 126); put("4900 " + T("rpm"), 15, true, 126);
            put(T("Start with Windows"), 15, false, 296);
            put(T("Load 10 min") + "      " + T("Fans"), 14, false, 240); put(string.Format(T("Test {0}:{1:00}"), 4, 59) + "      " + T("Fans"), 14, false, 240); // the title and the legend share a line
            put(T("TEST"), 14, true, 48); put(T("STOP"), 14, true, 48); put(T("GRAPH"), 14, true, 60); // small buttons: 5 units of air on each side
            put(T("CPU peak ") + "100°C / 121" + T(" W"), 14, true, 166); put(T("GPU peak ") + "100°C / 165" + T(" W"), 14, true, 166); // the two meet in the middle of the card: 344 for both
            put(T("Test result"), 14, false, 158); put(T("Setup"), 14, false, 126); put(T("CPU"), 14, false, 50); put(T("GPU"), 14, false, 50);
            put(T("Quiet"), 15, true, 126);
            foreach (string m in new string[] { "Auto", "Work", "Game" }) foreach (string l in new string[] { "Low", "Mid", "High" }) put(T(m) + " · " + T(l), 15, true, 126);
            foreach (string s in new string[] { "checking...", "no connection", "latest version", "plug in first", "test failed", "test stopped" }) put(T(s), 14, false, 144);
            foreach (string s in new string[] { "Another program changes the mode (Synapse?)", "Very hot, power is reduced", "Hot, fans at full speed", "On battery, no boost", "Test..." }) put(T(s), 14, false, 370);
            put(string.Format(T("Test: goal {0} FPS"), 240), 14, false, 370); put(string.Format(T("Test: CPU only, goal {0} FPS"), 240), 14, false, 370);
            foreach (string s in new string[] { "this laptop is not supported", "laptop controller not found", "write failed, code ", "read failed, code ", "command {0:X4} is not supported", "command {0:X4}: {1}",
                "command {0:X4} was not confirmed", "read commands only", "custom mode is required", "the mode did not hold", "no power plan", "Windows refused the clock cap, code ", "Windows refused the power mode, code ",
                "the answer was No", "this laptop answers differently" })
                put(T("Not applied: ") + string.Format(T(s), 0x0D02, T("status ") + "5") + (s.EndsWith(" ") ? "1234" : ""), 14, false, 370);
            put(T("Not applied: ") + string.Format(T("command {0:X4}: {1}"), 0x0D02, T("busy")), 14, false, 370);
            foreach (string s in T("Before using Blade Boss, please close\nthe other programs that control\nthe power and the fans.").Split('\n')) put(s, 17, true, 370);
            foreach (string s in T("Blade Boss does this itself. Two programs\nat the same time get in each other's way.").Split('\n')) put(s, 16, false, 370);
            put(T("Razer Synapse, ThrottleStop and similar."), 16, false, 370); put(T("It is best to turn off their autostart too."), 16, false, 370); put(T("GOT IT"), 17, true, 360);
            foreach (object[] p in places)
            {
                string s = (string)p[0]; float w = Width(g, s, (int)p[1], (bool)p[2]);
                if (w > (int)p[3]) bad.Add(L.Code + ": \"" + s + "\" is " + (int)Math.Ceiling(w) + " wide, the room is " + p[3]);
            }
            string tip = T("Work") + ": 100°C, " + T("CPU ") + "100%, 165 " + T("W"); // Windows takes 63 characters for the tray icon
            if (tip.Length > 63 || T("Blade Boss: error").Length > 63) bad.Add(L.Code + ": the tray hint is too long");
        }

        // en, de, fr, es, pt, zh, ja, ko
        public static readonly string[][] Table =
        {
            new[] { "UPDATE", "UPDATE", "MISE À JOUR", "ACTUALIZAR", "ATUALIZAR", "更新", "更新", "업데이트" },
            new[] { "PROCESSOR", "PROZESSOR", "PROCESSEUR", "PROCESADOR", "PROCESSADOR", "处理器", "CPU", "프로세서" },
            new[] { "GRAPHICS", "GRAFIKKARTE", "CARTE GRAPHIQUE", "TARJETA GRÁFICA", "PLACA DE VÍDEO", "显卡", "GPU", "그래픽 카드" },
            new[] { "Memory", "Speicher", "Mémoire", "Memoria", "Memória", "内存", "メモリ", "메모리" },
            new[] { "Chipset", "Chipsatz", "Chipset", "Chipset", "Chipset", "芯片组", "チップセット", "칩셋" },
            new[] { "GHz", "GHz", "GHz", "GHz", "GHz", "GHz", "GHz", "GHz" },
            new[] { "W", "W", "W", "W", "W", "W", "W", "W" },
            new[] { " W", " W", " W", " W", " W", " W", " W", " W" },
            new[] { "max ", "bis ", "max. ", "máx. ", "até ", "最高 ", "最大 ", "최대 " },
            new[] { "avg ", "Ø ", "moy. ", "prom. ", "méd. ", "平均 ", "平均 ", "평균 " },
            new[] { "QUIET", "LEISE", "SILENCIEUX", "SILENCIOSO", "SILENCIOSO", "静音", "静音", "저소음" },
            new[] { "AUTO", "AUTO", "AUTO", "AUTO", "AUTO", "自动", "自動", "자동" },
            new[] { "WORK", "ARBEIT", "TRAVAIL", "TRABAJO", "TRABALHO", "工作", "作業", "작업" },
            new[] { "GAME", "SPIELEN", "JEU", "JUEGOS", "JOGOS", "游戏", "ゲーム", "게임" },
            new[] { "LOW", "NIEDRIG", "FAIBLE", "BAJA", "BAIXA", "低档", "低", "낮음" },
            new[] { "MID", "MITTEL", "MOYEN", "MEDIA", "MÉDIA", "中档", "中", "보통" },
            new[] { "HIGH", "HOCH", "ÉLEVÉ", "ALTA", "ALTA", "高档", "高", "높음" },
            new[] { "MAX", "MAX", "MAX", "MÁX.", "MÁX.", "全速", "最大", "최대" },
            new[] { "Graphics", "Grafikkarte", "Carte graphique", "Tarjeta gráfica", "Placa de vídeo", "显卡", "GPU", "그래픽 카드" },
            new[] { "Fans", "Lüfter", "Ventilateurs", "Ventiladores", "Ventiladores", "风扇", "ファン", "팬" },
            new[] { "rpm", "U/min", "tr/min", "rpm", "rpm", "rpm", "rpm", "rpm" },
            new[] { "Start with Windows", "Mit Windows starten", "Démarrer avec Windows", "Iniciar con Windows", "Iniciar com o Windows", "随 Windows 启动", "Windows と同時に起動", "Windows 시작 시 실행" },
            new[] { "Load 10 min", "Last (10 Min.)", "Charge (10 min)", "Carga (10 min)", "Carga (10 min)", "近 10 分钟负载", "負荷 (過去10分)", "최근 10분 부하" },
            new[] { "Test {0}:{1:00}", "Test {0}:{1:00}", "Test {0}:{1:00}", "Test {0}:{1:00}", "Teste {0}:{1:00}", "测试 {0}:{1:00}", "テスト {0}:{1:00}", "테스트 {0}:{1:00}" },
            new[] { "TEST", "TEST", "TEST", "TEST", "TESTE", "测试", "テスト", "테스트" },
            new[] { "STOP", "STOPP", "STOP", "PARAR", "PARAR", "停止", "停止", "중지" },
            new[] { "CPU peak ", "CPU-Max. ", "Pic CPU ", "Pico CPU ", "Pico CPU ", "CPU峰值 ", "CPUピーク ", "CPU 최고 " },
            new[] { "GPU peak ", "GPU-Max. ", "Pic GPU ", "Pico GPU ", "Pico GPU ", "GPU峰值 ", "GPUピーク ", "GPU 최고 " },
            new[] { "Test result", "Testergebnis", "Résultat du test", "Resultado del test", "Resultado do teste", "测试结果", "テスト結果", "테스트 결과" },
            new[] { "GRAPH", "VERLAUF", "COURBE", "GRÁFICO", "GRÁFICO", "曲线图", "グラフ", "그래프" },
            new[] { "Setup", "Modus", "Mode", "Modo", "Modo", "模式", "モード", "모드" },
            new[] { "CPU", "CPU", "CPU", "CPU", "CPU", "CPU", "CPU", "CPU" },
            new[] { "GPU", "GPU", "GPU", "GPU", "GPU", "GPU", "GPU", "GPU" },
            new[] { "before you start", "vor dem ersten Start", "avant de commencer", "antes de empezar", "antes de começar", "使用前须知", "ご利用の前に", "사용하기 전에" },
            new[] { "Before using Blade Boss, please close\nthe other programs that control\nthe power and the fans.", "Vor der Nutzung von Blade Boss müssen\nandere Programme geschlossen werden,\ndie Leistung und Lüfter steuern.", "Avant d’utiliser Blade Boss, il faut\nfermer les autres logiciels qui gèrent\nla puissance et les ventilateurs.", "Antes de usar Blade Boss, es necesario\ncerrar los otros programas que controlan\nla potencia y los ventiladores.", "Antes de usar o Blade Boss, é preciso\nfechar outros programas que controlam\na potência e os ventiladores.", "使用 Blade Boss 前，需要先关闭\n其他控制功耗和风扇的程序。", "Blade Boss をご利用の際は、\n電力やファンを制御する他のアプリを\n終了しておく必要があります。", "Blade Boss를 사용하려면\n전원과 팬을 제어하는 다른\n프로그램을 먼저 닫아야 합니다." },
            new[] { "Razer Synapse, ThrottleStop and similar.", "Etwa Razer Synapse oder ThrottleStop.", "Razer Synapse, ThrottleStop et autres.", "Razer Synapse, ThrottleStop y similares.", "Razer Synapse, ThrottleStop e similares.", "例如 Razer Synapse、ThrottleStop。", "Razer Synapse、ThrottleStop など。", "Razer Synapse, ThrottleStop 등이 해당합니다." },
            new[] { "Blade Boss does this itself. Two programs\nat the same time get in each other's way.", "Blade Boss übernimmt die Steuerung selbst.\nZwei Programme würden sich dabei stören.", "Blade Boss s’en charge. Deux logiciels\nlancés en même temps se gênent.", "Blade Boss ya controla ambos. Dos programas\npueden interferir entre sí.", "O Blade Boss já faz isso.\nDois programas ao mesmo tempo dão conflito.", "Blade Boss 可自行调节功耗和风扇。\n同时运行两个此类程序可能互相干扰。", "電力やファンは Blade Boss が制御します。\n同時に使うと、制御がうまくいきません。", "Blade Boss가 전원과 팬을 직접 제어합니다.\n함께 실행하면 충돌할 수 있습니다." },
            new[] { "It is best to turn off their autostart too.", "Auch deren Autostart sollte aus sein.", "Mieux vaut aussi les retirer du démarrage.", "También conviene que no se inicien solos.", "É melhor desativar o início automático deles.", "也建议关闭这些程序的开机启动。", "自動起動も無効にすることをおすすめします。", "다른 프로그램의 자동 시작도 꺼 두면 좋습니다." },
            new[] { "GOT IT", "VERSTANDEN", "COMPRIS", "ENTENDIDO", "ENTENDI", "知道了", "OK", "확인" },
            new[] { "Quiet", "Leise", "Silencieux", "Silencioso", "Silencioso", "静音", "静音", "저소음" },
            new[] { "Auto", "Auto", "Auto", "Auto", "Auto", "自动", "自動", "자동" },
            new[] { "Work", "Arbeit", "Travail", "Trabajo", "Trabalho", "工作", "作業", "작업" },
            new[] { "Game", "Spielen", "Jeu", "Juegos", "Jogos", "游戏", "ゲーム", "게임" },
            new[] { "Low", "Niedrig", "Faible", "Baja", "Baixa", "低档", "低", "낮음" },
            new[] { "Mid", "Mittel", "Moyen", "Media", "Média", "中档", "中", "보통" },
            new[] { "High", "Hoch", "Élevé", "Alta", "Alta", "高档", "高", "높음" },
            new[] { "Your laptop is a {0}. It understands the same commands, but nobody has checked it with this program yet. It will change power limits and fan modes.\n\nDo you want to use it?", "Ihr Laptop ist ein {0}. Das Modell unterstützt dieselben Befehle, wurde aber noch nicht mit Blade Boss getestet. Blade Boss ändert die Leistungsgrenzen und Lüftermodi.\n\nMöchten Sie Blade Boss verwenden?", "Votre ordinateur est un {0}. Ce modèle accepte les mêmes commandes, mais n’a pas encore été testé avec Blade Boss. Le logiciel modifiera les limites de puissance et les modes des ventilateurs.\n\nSouhaitez-vous utiliser Blade Boss ?", "Su equipo es un {0}. Acepta los mismos comandos, pero Blade Boss aún no se ha probado en ese modelo. El programa cambiará los límites de potencia y los modos de los ventiladores.\n\n¿Desea usar Blade Boss?", "Seu notebook é um {0}. Ele aceita os mesmos comandos, mas ainda não foi testado com o Blade Boss. O programa vai alterar os limites de potência e os modos dos ventiladores.\n\nVocê quer usar o Blade Boss?", "当前笔记本电脑的型号为 {0}。此型号支持相同的命令，但尚未验证与 Blade Boss 的兼容性。Blade Boss 会更改功耗上限和风扇模式。\n\n是否继续使用？", "お使いの機種は {0} です。同じコマンドに対応していますが、Blade Boss での動作は未確認です。このアプリは電力の上限とファンのモードを変更します。\n\nBlade Boss を使用しますか？", "이 노트북의 모델은 {0}입니다. 같은 명령을 처리할 수 있지만, Blade Boss에서 아직 테스트하지 않은 모델입니다. Blade Boss는 전력 한도와 팬 모드를 변경합니다.\n\nBlade Boss를 사용하시겠습니까?" },
            new[] { "the answer was No", "Antwort war „Nein“", "réponse « Non »", "se eligió «No»", "a resposta foi \"Não\"", "已选择“否”", "「いいえ」が選択されました", "'아니요'를 선택함" },
            new[] { "this laptop answers differently", "der Laptop reagiert anders", "réponse inattendue du portable", "este equipo responde distinto", "o notebook responde de outro jeito", "此笔记本电脑的响应与预期不同", "この機種の応答が想定と異なります", "노트북이 예상과 다르게 응답함" },
            new[] { "Update to ", "Update auf ", "Passer à la version ", "Actualizar a ", "Atualizar para ", "更新至 ", "更新: ", "업데이트: " },
            new[] { "Open window", "Fenster öffnen", "Ouvrir la fenêtre", "Abrir ventana", "Abrir janela", "打开窗口", "ウィンドウを開く", "창 열기" },
            new[] { "Exit", "Beenden", "Quitter", "Salir", "Sair", "退出", "終了", "종료" },
            new[] { "Language", "Sprache", "Langue", "Idioma", "Idioma", "语言", "言語", "언어" },
            new[] { "checking...", "Suche läuft …", "vérification…", "comprobando...", "verificando...", "正在检查更新...", "確認中...", "확인 중..." },
            new[] { "no connection", "Keine Verbindung", "pas de connexion", "sin conexión", "sem conexão", "无法连接", "接続できません", "연결 안 됨" },
            new[] { "latest version", "Version aktuell", "version à jour", "última versión", "última versão", "已是最新版本", "最新版です", "최신 버전" },
            new[] { "plug in first", "Netzteil nötig", "chargeur requis", "requiere cargador", "requer carregador", "测试需连接电源", "AC電源が必要です", "충전기 연결 필요" },
            new[] { "test failed", "Test fehlgeschlagen", "échec du test", "test fallido", "teste falhou", "测试失败", "テスト失敗", "테스트 실패" },
            new[] { "test stopped", "Test gestoppt", "test arrêté", "test detenido", "teste interrompido", "测试已停止", "テスト中止", "테스트 중지됨" },
            new[] { "Not applied: ", "Fehler: ", "Non appliqué : ", "No se aplicó: ", "Não aplicado: ", "未应用： ", "適用できません: ", "적용 안 됨: " },
            new[] { "Another program changes the mode (Synapse?)", "Anderes Programm ändert den Modus (Synapse?)", "Un autre logiciel change le mode (Synapse ?)", "Otro programa cambia el modo (¿Razer Synapse?)", "Outro programa muda o modo (Razer Synapse?)", "模式被其他程序更改（可能是 Synapse）", "別のアプリがモードを変更しています (Synapse?)", "다른 프로그램이 모드를 변경함 (Synapse?)" },
            new[] { "Very hot, power is reduced", "Sehr heiß, Leistung gesenkt", "Température très élevée, puissance réduite", "Temperatura muy alta, potencia reducida", "Temperatura muito alta, potência reduzida", "温度过高，已降低功耗", "温度が非常に高いため、電力を抑えています。", "온도가 매우 높아 전력을 낮췄습니다" },
            new[] { "Hot, fans at full speed", "Heiß, Lüfter laufen auf voller Stufe", "Température élevée, ventilateurs au maximum", "Temperatura alta, ventiladores al máximo", "Temperatura alta, ventiladores no máximo", "温度较高，风扇全速运行", "高温のため、ファンは最高速で回転しています。", "온도가 높아 팬이 최대 속도로 작동 중입니다" },
            new[] { "On battery, no boost", "Akkubetrieb: keine Zusatzleistung", "Sur batterie : pas de hausse de puissance", "Con batería no se aumenta la potencia", "Na bateria, sem aumento de potência", "电池供电时不提高功耗上限", "バッテリー駆動中は電力を引き上げません。", "배터리 사용 중에는 전력을 높이지 않습니다" },
            new[] { "Test: goal {0} FPS", "Test: Ziel {0} FPS", "Test : objectif {0} FPS", "Test: objetivo de {0} FPS", "Teste: meta de {0} FPS", "测试：目标 {0} FPS", "テスト: 目標 {0} FPS", "테스트: 목표 {0} FPS" },
            new[] { "Test: CPU only, goal {0} FPS", "Test: nur CPU, Ziel {0} FPS", "Test : CPU seul, objectif {0} FPS", "Test: solo CPU, objetivo de {0} FPS", "Teste: só CPU, meta de {0} FPS", "仅测试 CPU：目标 {0} FPS", "テスト: CPU のみ、目標 {0} FPS", "테스트: CPU만 사용, 목표 {0} FPS" },
            new[] { "Test...", "Test läuft …", "Test…", "Test en curso...", "Teste...", "测试中...", "テスト中...", "테스트 중..." },
            new[] { "CPU ", "CPU ", "CPU ", "CPU ", "CPU ", "CPU ", "CPU ", "CPU " },
            new[] { "Blade Boss: error", "Blade Boss: Fehler", "Blade Boss : erreur", "Blade Boss: error", "Blade Boss: erro", "Blade Boss：出错", "Blade Boss: エラー", "Blade Boss: 오류" },
            new[] { "this laptop is not supported", "dieser Laptop wird nicht unterstützt", "ordinateur non compatible", "este equipo no es compatible", "este notebook não é compatível", "不支持此笔记本电脑", "この機種には対応していません", "지원하지 않는 노트북" },
            new[] { "laptop controller not found", "kein Laptop-Controller gefunden", "contrôleur du portable introuvable", "no se detectó el controlador", "controlador não encontrado", "未找到笔记本电脑的控制器", "コントローラーが見つかりません", "노트북 컨트롤러를 찾을 수 없음" },
            new[] { "write failed, code ", "Schreiben fehlgeschlagen, Code ", "échec d’écriture, code ", "fallo al escribir, código ", "falha na gravação, código ", "写入失败，错误代码 ", "書き込み失敗、コード ", "쓰기 실패, 코드 " },
            new[] { "read failed, code ", "Lesen fehlgeschlagen, Code ", "échec de lecture, code ", "fallo al leer, código ", "falha na leitura, código ", "读取失败，错误代码 ", "読み取り失敗、コード ", "읽기 실패, 코드 " },
            new[] { "busy", "belegt", "occupé", "ocupado", "ocupado", "控制器忙", "応答不一致", "다른 응답 수신" },
            new[] { "command {0:X4} is not supported", "Befehl {0:X4} wird nicht unterstützt", "commande {0:X4} non prise en charge", "comando {0:X4} no compatible", "comando {0:X4} sem suporte", "不支持命令 {0:X4}", "コマンド {0:X4} は非対応です", "지원하지 않는 명령 {0:X4}" },
            new[] { "status ", "Status ", "statut ", "estado ", "status ", "状态 ", "状態 ", "상태 " },
            new[] { "command {0:X4}: {1}", "Befehl {0:X4}: {1}", "commande {0:X4} : {1}", "comando {0:X4}: {1}", "comando {0:X4}: {1}", "命令 {0:X4}：{1}", "コマンド {0:X4}: {1}", "명령 {0:X4}: {1}" },
            new[] { "command {0:X4} was not confirmed", "Befehl {0:X4} wurde nicht bestätigt", "commande {0:X4} non confirmée", "comando {0:X4} sin confirmar", "comando {0:X4} não confirmado", "命令 {0:X4} 未获确认", "コマンド {0:X4} を確認できません", "명령 {0:X4} 확인 안 됨" },
            new[] { "read commands only", "nur Lesebefehle möglich", "lecture seule", "solo comandos de lectura", "só comandos de leitura", "仅允许读取命令", "読み取りコマンドのみ", "읽기 명령만 사용 가능" },
            new[] { "custom mode is required", "nur im Modus custom möglich", "mode custom requis", "se requiere el modo custom", "é preciso usar o modo custom", "需要 custom 模式", "custom モードが必要です", "custom 모드 필요" },
            new[] { "the mode did not hold", "der Modus blieb nicht aktiv", "le mode n’a pas été conservé", "el modo no se mantuvo", "o modo não se manteve", "模式未能保持", "モードを維持できません", "모드가 유지되지 않음" },
            new[] { "no power plan", "kein Energiesparplan", "aucun plan d’alimentation", "sin plan de energía", "sem plano de energia", "未找到电源计划", "電源プランがありません", "전원 관리 옵션 없음" },
            new[] { "Windows refused the clock cap, code ", "Windows lehnt das Taktlimit ab, Code ", "fréq. max refusée par Windows, code ", "Windows rechazó la frec. máxima, cód. ", "limite de clock: Windows negou, código ", "Windows 未接受频率上限，错误代码 ", "Windows: 周波数上限の設定失敗、コード ", "Windows가 클럭 상한을 거부함, 코드 " },
            new[] { "Windows refused the power mode, code ", "Windows lehnt den Energiemodus ab, Code ", "mode refusé par Windows, code ", "Windows rechazó el modo, cód. ", "modo: Windows negou, código ", "Windows 未接受电源模式，错误代码 ", "Windows: 電源モードの設定失敗、コード ", "Windows가 전원 모드를 거부함, 코드 " },
        };
    }
}
