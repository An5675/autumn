using System;
using System.Collections.Generic;
using System.Globalization;

namespace Autumn
{
    // Traduzioni dell'interfaccia visibile (menu tray, Almanacco, segreti, diario, notifiche).
    // La lingua si sceglie dal menu tray e si salva in almanac.txt (x.language).
    static class Loc
    {
        public static readonly string[] Codes = { "en", "it", "es", "de", "zh", "ja", "ko" };
        public static readonly string[] Names = { "English", "Italiano", "Español", "Deutsch", "中文", "日本語", "한국어" };

        public static string Language = DefaultLanguage();

        static string DefaultLanguage()
        {
            try
            {
                string n = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                if (string.IsNullOrEmpty(n)) n = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName;
                n = (n ?? "").ToLowerInvariant();
                if (n == "it" || n == "es" || n == "de" || n == "zh" || n == "ja" || n == "ko") return n;
                return "en";
            }
            catch (Exception) { return "en"; }
        }

        public static bool IsIt { get { return Language == "it"; } }

        public static bool IsValid(string code)
        {
            return code != null && Array.IndexOf(Codes, code) >= 0;
        }

        public static CultureInfo Culture
        {
            get
            {
                string c;
                switch (Language)
                {
                    case "it": c = "it-IT"; break;
                    case "es": c = "es-ES"; break;
                    case "de": c = "de-DE"; break;
                    case "zh": c = "zh-CN"; break;
                    case "ja": c = "ja-JP"; break;
                    case "ko": c = "ko-KR"; break;
                    default: return CultureInfo.InvariantCulture;
                }
                try { return new CultureInfo(c); } catch (Exception) { return CultureInfo.InvariantCulture; }
            }
        }

        // Font dell'Almanacco: Georgia per le lingue latine, font di sistema con i glifi CJK per le altre.
        public static string FontFamily
        {
            get
            {
                switch (Language)
                {
                    case "zh": return "Microsoft YaHei";
                    case "ja": return "Yu Gothic UI";
                    case "ko": return "Malgun Gothic";
                    default: return "Georgia";
                }
            }
        }

        public static string T(string en)
        {
            if (Language == "en") return en;
            Dictionary<string, string> table;
            if (!Tables.TryGetValue(Language, out table)) return en;
            string s;
            return table.TryGetValue(en, out s) ? s : en;
        }

        public static string F(string enFormat, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(enFormat), args);
        }

        public static string SeasonName(Season s)
        {
            switch (s)
            {
                case Season.Spring: return T("Spring");
                case Season.Summer: return T("Summer");
                case Season.Autumn: return T("Autumn");
                default: return T("Winter");
            }
        }

        // "Let autumn end" / "Lascia finire l'autunno" / ...
        public static string EndSeason(Season s)
        {
            switch (s)
            {
                case Season.Spring: return T("Let spring end");
                case Season.Summer: return T("Let summer end");
                case Season.Autumn: return T("Let autumn end");
                default: return T("Let winter end");
            }
        }

        public static string WeatherLower(WeatherKind k)
        {
            string n = Weather.Describe(k);
            if (Language == "en" || Language == "it" || Language == "es") return n.ToLowerInvariant();
            return n;
        }

        public static string TodayLine(Season s, WeatherKind k, string temp)
        {
            return F("{0}, {1}, {2} on the desktop", SeasonName(s), WeatherLower(k), temp);
        }

        // ---------------------------------------------------------------- date

        public static string DateFull(DateTime t)
        {
            switch (Language)
            {
                case "it": return t.ToString("dddd d MMMM", Culture);
                case "es": return t.ToString("dddd, d 'de' MMMM", Culture);
                case "de": return t.ToString("dddd, d. MMMM", Culture);
                case "zh": return t.ToString("M月d日 dddd", Culture);
                case "ja": return t.ToString("M月d日 dddd", Culture);
                case "ko": return t.ToString("M월 d일 dddd", Culture);
                default: return t.ToString("dddd, d MMMM", CultureInfo.InvariantCulture);
            }
        }

        public static string DateSince(DateTime t)
        {
            switch (Language)
            {
                case "it": return t.ToString("d MMMM yyyy", Culture);
                case "es": return t.ToString("d 'de' MMMM 'de' yyyy", Culture);
                case "de": return t.ToString("d. MMMM yyyy", Culture);
                case "zh": return t.ToString("yyyy年M月d日", Culture);
                case "ja": return t.ToString("yyyy年M月d日", Culture);
                case "ko": return t.ToString("yyyy년 M월 d일", Culture);
                default: return t.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
            }
        }

        public static string DateDayMonth(DateTime t)
        {
            switch (Language)
            {
                case "it": return t.ToString("d MMM", Culture);
                case "es": return t.ToString("d MMM", Culture);
                case "de": return t.ToString("d. MMM", Culture);
                case "zh": return t.ToString("M月d日", Culture);
                case "ja": return t.ToString("M月d日", Culture);
                case "ko": return t.ToString("M월 d일", Culture);
                default: return t.ToString("d MMM", CultureInfo.InvariantCulture);
            }
        }

        public static string DateJournal(DateTime t)
        {
            switch (Language)
            {
                case "it": return t.ToString("d MMM, HH:mm", Culture);
                case "es": return t.ToString("d MMM, HH:mm", Culture);
                case "de": return t.ToString("d. MMM, HH:mm", Culture);
                case "zh": return t.ToString("M月d日 HH:mm", Culture);
                case "ja": return t.ToString("M月d日 HH:mm", Culture);
                case "ko": return t.ToString("M월 d일 HH:mm", Culture);
                default: return t.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture);
            }
        }

        public static string DateSecretYear(DateTime t)
        {
            switch (Language)
            {
                case "it": return t.ToString("d MMM yyyy", Culture);
                case "es": return t.ToString("d MMM yyyy", Culture);
                case "de": return t.ToString("d. MMM yyyy", Culture);
                case "zh": return t.ToString("yyyy年M月d日", Culture);
                case "ja": return t.ToString("yyyy年M月d日", Culture);
                case "ko": return t.ToString("yyyy년 M월 d일", Culture);
                default: return t.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
            }
        }

        // ---------------------------------------------------------------- dizionari

        static readonly Dictionary<string, Dictionary<string, string>> Tables = new Dictionary<string, Dictionary<string, string>>();

        static void Row(string en, string it, string es, string de, string zh, string ja, string ko)
        {
            Add("it", en, it); Add("es", en, es); Add("de", en, de);
            Add("zh", en, zh); Add("ja", en, ja); Add("ko", en, ko);
        }

        static void RowIt(string en, string it) { Add("it", en, it); }

        static void Add(string lang, string en, string t)
        {
            Dictionary<string, string> d;
            if (!Tables.TryGetValue(lang, out d)) { d = new Dictionary<string, string>(); Tables[lang] = d; }
            d[en] = t;
        }

        static Loc()
        {
            // -------- menu tray
            Row("Autumn", "Autunno", "Otoño", "Herbst", "秋", "秋", "가을");
            Row("Almanac…", "Almanacco…", "Almanaque…", "Almanach…", "年鉴…", "暦…", "연감…");
            Row("Almanac", "Almanacco", "Almanaque", "Almanach", "年鉴", "暦", "연감");
            Row("Season", "Stagione", "Estación", "Jahreszeit", "季节", "季節", "계절");
            Row("Follow the calendar", "Segui il calendario", "Seguir el calendario", "Dem Kalender folgen", "跟随日历", "カレンダーに従う", "달력을 따름");
            Row("Spring", "Primavera", "Primavera", "Frühling", "春", "春", "봄");
            Row("Summer", "Estate", "Verano", "Sommer", "夏", "夏", "여름");
            Row("Winter", "Inverno", "Invierno", "Winter", "冬", "冬", "겨울");
            Row("Weather", "Meteo", "Tiempo", "Wetter", "天气", "天気", "날씨");
            Row("Let it be", "Naturale", "Natural", "Natürlich", "自然", "おまかせ", "자연스럽게");
            Row("Clear", "Sereno", "Despejado", "Klar", "晴", "晴れ", "맑음");
            Row("Breezy", "Ventoso", "Ventoso", "Windig", "微风", "微風", "바람");
            Row("Rain", "Pioggia", "Lluvia", "Regen", "雨", "雨", "비");
            Row("Thunderstorm", "Temporale", "Tormenta", "Gewitter", "雷雨", "雷雨", "뇌우");
            Row("Snow", "Neve", "Nieve", "Schnee", "雪", "雪", "눈");
            Row("Blizzard", "Tormenta", "Ventisca", "Schneesturm", "暴风雪", "吹雪", "눈보라");
            Row("Time of day", "Ora del giorno", "Hora del día", "Tageszeit", "时间段", "時間帯", "시간대");
            Row("Real time", "Ora reale", "Hora real", "Echte Zeit", "实时", "実際の時刻", "실제 시간");
            Row("Dawn", "Alba", "Amanecer", "Morgendämmerung", "黎明", "夜明け", "새벽");
            Row("Noon", "Mezzogiorno", "Mediodía", "Mittag", "正午", "正午", "정오");
            Row("Dusk", "Tramonto", "Atardecer", "Abenddämmerung", "黄昏", "夕暮れ", "해질녘");
            Row("Midnight", "Mezzanotte", "Medianoche", "Mitternacht", "午夜", "真夜中", "자정");
            Row("Summon a gust", "Evoca una raffica", "Invocar una ráfaga", "Böe rufen", "招来一阵风", "突風を呼ぶ", "돌풍 부르기");
            Row("More leaves", "Più foglie", "Más hojas", "Mehr Blätter", "更多叶子", "葉を増やす", "잎 늘리기");
            Row("Fewer leaves", "Meno foglie", "Menos hojas", "Weniger Blätter", "更少叶子", "葉を減らす", "잎 줄이기");
            Row("Sound", "Suono", "Sonido", "Ton", "声音", "音", "소리");
            Row("Off", "Spento", "Apagado", "Aus", "关", "オフ", "끄기");
            Row("Quiet", "Basso", "Bajo", "Leise", "轻", "小さく", "작게");
            Row("Full", "Pieno", "Alto", "Laut", "满", "大きく", "크게");
            Row("Pause", "Pausa", "Pausa", "Pause", "暂停", "一時停止", "일시정지");
            Row("Stop", "Stop", "Detener", "Stoppen", "停止", "停止", "중지");
            Row("Start", "Avvia", "Iniciar", "Starten", "启动", "開始", "시작");
            Row("Language", "Lingua", "Idioma", "Sprache", "语言", "言語", "언어");
            Row("Let spring end", "Lascia finire la primavera", "Dejar terminar la primavera", "Frühling enden lassen", "让春天结束", "春を終わらせる", "봄을 보내기");
            Row("Let summer end", "Lascia finire l'estate", "Dejar terminar el verano", "Sommer enden lassen", "让夏天结束", "夏を終わらせる", "여름을 보내기");
            Row("Let autumn end", "Lascia finire l'autunno", "Dejar terminar el otoño", "Herbst enden lassen", "让秋天结束", "秋を終わらせる", "가을을 보내기");
            Row("Let winter end", "Lascia finire l'inverno", "Dejar terminar el invierno", "Winter enden lassen", "让冬天结束", "冬を終わらせる", "겨울을 보내기");
            // -------- titolo del menu e saluto
            Row("night", "notte", "noche", "Nacht", "夜晚", "夜", "밤");
            Row("dawn", "alba", "amanecer", "Morgengrauen", "黎明", "夜明け", "새벽");
            Row("dusk", "tramonto", "atardecer", "Abendrot", "黄昏", "夕暮れ", "해질녘");
            Row("morning", "mattina", "mañana", "Morgen", "早晨", "朝", "아침");
            Row("afternoon", "pomeriggio", "tarde", "Nachmittag", "下午", "昼下がり", "오후");
            Row("evening", "sera", "anochecer", "Abend", "傍晚", "夕方", "저녁");
            Row("Still up?", "Ancora sveglio?", "¿Aún despierto?", "Noch wach?", "还没睡？", "まだ起きてる？", "아직 안 잤어요?");
            Row("Good morning.", "Buongiorno.", "Buenos días.", "Guten Morgen.", "早上好。", "おはようございます。", "좋은 아침입니다.");
            Row("Good afternoon.", "Buon pomeriggio.", "Buenas tardes.", "Guten Tag.", "下午好。", "こんにちは。", "좋은 오후입니다.");
            Row("Good evening.", "Buonasera.", "Buenas noches.", "Guten Abend.", "晚上好。", "こんばんは。", "좋은 저녁입니다.");
            Row("Good night.", "Buonanotte.", "Buenas noches.", "Gute Nacht.", "晚安。", "おやすみなさい。", "안녕히 주무세요.");
            Row("{0}, {1} on your desktop", "{0}, {1} sul tuo desktop", "{0}, {1} en tu escritorio", "{0}, {1} auf deinem Desktop", "{0}，{1}，在你的桌面", "{0}、{1}、デスクトップにて", "{0}, {1}, 데스크톱");
            // -------- notifiche
            Row("Drag a window. Give one a shake. Sweep your mouse through a pile.\nDouble-click the leaf down here for the Almanac.",
                "Trascina una finestra. Agitane una. Passa il mouse su un mucchio di foglie.\nDoppio clic sulla foglia qui sotto per l'Almanacco.",
                "Arrastra una ventana. Sacúdela. Pasa el ratón por un montón de hojas.\nDoble clic en la hoja de abajo para el Almanaque.",
                "Zieh ein Fenster. Schüttle es. Streiche mit der Maus durch einen Blätterhaufen.\nDoppelklicke auf das Blatt unten für den Almanach.",
                "拖动一个窗口，晃动它，用鼠标扫过一堆叶子。\n双击下面的叶子打开年鉴。",
                "ウィンドウをドラッグしたり揺らしたり、葉の山をマウスで払ってみてください。\n下の葉をダブルクリックすると暦が開きます。",
                "창을 끌거나 흔들고, 마우스로 잎 더미를 쓸어 보세요.\n아래의 잎을 두 번 클릭하면 연감이 열립니다.");
            Row("Your desktop kept its leaves while you were gone. Double-click the leaf for the Almanac.",
                "Il tuo desktop ha tenuto le sue foglie mentre eri via. Doppio clic sulla foglia per l'Almanacco.",
                "Tu escritorio guardó sus hojas mientras no estabas. Doble clic en la hoja para el Almanaque.",
                "Dein Desktop hat seine Blätter behalten, während du weg warst. Doppelklicke auf das Blatt für den Almanach.",
                "你不在时，桌面留下了它的叶子。双击叶子打开年鉴。",
                "留守中もデスクトップは葉を残していました。葉をダブルクリックで暦を開きます。",
                "자리를 비운 동안 데스크톱이 잎을 간직했습니다. 잎을 두 번 클릭하면 연감이 열립니다.");
            // -------- Almanacco
            Row("The Almanac", "L'Almanacco", "El Almanaque", "Der Almanach", "年鉴", "暦", "연감");
            Row("of this desktop, kept since {0}", "di questo desktop, tenuto dal {0}", "de este escritorio, desde el {0}", "dieses Desktops, geführt seit {0}", "属于这个桌面，始于 {0}", "このデスクトップの暦、{0} から", "이 데스크톱의 기록, {0}부터");
            Row("Today", "Oggi", "Hoy", "Heute", "今天", "今日", "오늘");
            Row(" (imagined)", " (immaginato)", " (imaginado)", " (vorgestellt)", "（想象）", "（想像）", " (상상)");
            Row("{0}, {1}, {2} on the desktop", "{0}, {1}, {2} sul desktop", "{0}, {1}, {2} en el escritorio", "{0}, {1}, {2} auf dem Desktop", "{0}，{1}，桌面 {2}", "{0}、{1}、デスクトップ {2}", "{0}, {1}, 데스크톱 {2}");
            Row("The sun keeps its own hours today.", "Oggi il sole fa di testa sua.", "Hoy el sol tiene sus propias horas.", "Die Sonne hält heute ihre eigenen Zeiten ein.", "今天太阳按自己的时间走。", "今日は太陽が自分の時間で動いています。", "오늘은 해가 제 시간대로 움직입니다.");
            Row("Sunrise {0}, sunset {1}, near {2}", "Alba {0}, tramonto {1}, vicino a {2}", "Amanecer {0}, atardecer {1}, cerca de {2}", "Sonnenaufgang {0}, Sonnenuntergang {1}, bei {2}", "日出 {0}，日落 {1}，靠近 {2}", "日の出 {0}、日の入り {1}、{2} 付近", "일출 {0}, 일몰 {1}, {2} 근처");
            Row("Tonight: the {0} meteor shower.", "Stanotte: lo sciame delle {0}.", "Esta noche: las {0}.", "Heute Nacht: die {0}.", "今晚：{0}流星雨。", "今夜は{0}流星群。", "오늘 밤: {0} 유성우.");
            Row("{0}, {1}% lit.", "{0}, {1}% illuminata.", "{0}, {1}% iluminada.", "{0}, {1}% beleuchtet.", "{0}，亮度 {1}%。", "{0}、照度 {1}%。", "{0}, {1}% 밝음.");
            Row("Full moon {0}.", "Luna piena {0}.", "Luna llena el {0}.", "Vollmond am {0}.", "满月：{0}。", "満月 {0}。", "보름달 {0}.");
            Row("Tallies", "Conteggi", "Recuento", "Zählung", "统计", "集計", "집계");
            Row("Leaves fallen", "Foglie cadute", "Hojas caídas", "Blätter gefallen", "落叶", "落ち葉", "떨어진 잎");
            Row("Leaves kicked", "Foglie calciate", "Hojas pateadas", "Blätter gekickt", "踢起的叶子", "蹴った葉", "찬 잎");
            Row("Petals", "Petali", "Pétalos", "Blütenblätter", "花瓣", "花びら", "꽃잎");
            Row("Snowflakes", "Fiocchi di neve", "Copos de nieve", "Schneeflocken", "雪花", "雪の結晶", "눈송이");
            Row("Birds visiting", "Uccelli in visita", "Aves de visita", "Vögel zu Besuch", "来访的鸟", "訪れた鳥", "찾아온 새");
            Row("Butterflies", "Farfalle", "Mariposas", "Schmetterlinge", "蝴蝶", "蝶", "나비");
            Row("Shooting stars", "Stelle cadenti", "Estrellas fugaces", "Sternschnuppen", "流星", "流れ星", "별똥별");
            Row("Lightning", "Fulmini", "Relámpagos", "Blitze", "闪电", "稲妻", "번개");
            Row("Whirlwinds", "Turbini", "Torbellinos", "Wirbelwinde", "旋风", "つむじ風", "회오리");
            Row("Hours of weather", "Ore di meteo", "Horas de clima", "Wetterstunden", "天气时长", "天気の時間", "날씨 시간");
            Row("Journal", "Diario", "Diario", "Tagebuch", "日记", "日記", "일기");
            Row("Nothing written yet.", "Ancora nulla di scritto.", "Nada escrito aún.", "Noch nichts geschrieben.", "还没有记录。", "まだ何も書かれていません。", "아직 기록이 없습니다.");
            Row("Secrets", "Segreti", "Secretos", "Geheimnisse", "秘密", "秘密", "비밀");
            Row("{0} of {1}", "{0} di {1}", "{0} de {1}", "{0} von {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}");
            Row("Wind the year  \u25B8", "Fai girare l'anno  \u25B8", "Avanzar el año  \u25B8", "Das Jahr drehen  \u25B8", "转动一年  \u25B8", "一年を早送り  \u25B8", "한 해 돌리기  \u25B8");
            Row("Find eight secrets to wind the year.", "Trova otto segreti per far girare l'anno.", "Encuentra ocho secretos para avanzar el año.", "Finde acht Geheimnisse, um das Jahr zu drehen.", "找到八个秘密即可转动一年。", "秘密を8つ見つけると一年を早送りできます。", "비밀 8개를 찾으면 한 해를 돌릴 수 있습니다.");
            Row("Next meteor shower: the {0}, in {1} days.", "Prossimo sciame: {0}, tra {1} giorni.", "Próxima lluvia: las {0}, en {1} días.", "Nächster Sternschnuppenregen: die {0}, in {1} Tagen.", "下一次流星雨：{0}，还有 {1} 天。", "次の流星群：{0}、あと {1} 日。", "다음 유성우: {0}, {1}일 후.");
            Row("Next meteor shower: the {0}, in {1} day.", "Prossimo sciame: {0}, tra un giorno.", "Próxima lluvia: las {0}, en {1} día.", "Nächster Sternschnuppenregen: die {0}, in {1} Tag.", "下一次流星雨：{0}，还有 {1} 天。", "次の流星群：{0}、あと {1} 日。", "다음 유성우: {0}, {1}일 후.");
            Row("central India", "India centrale", "India central", "Zentralindien", "印度中部", "インド中部", "인도 중부");
            // -------- luna
            Row("New moon", "Luna nuova", "Luna nueva", "Neumond", "新月", "新月", "삭");
            Row("Waxing crescent", "Luna crescente", "Luna creciente", "Zunehmende Sichel", "蛾眉月", "三日月", "초승달");
            Row("First quarter", "Primo quarto", "Cuarto creciente", "Erstes Viertel", "上弦月", "上弦の月", "상현달");
            Row("Waxing gibbous", "Gibbosa crescente", "Gibosa creciente", "Zunehmender Mond", "盈凸月", "満ちゆく月", "차오르는 달");
            Row("Full moon", "Luna piena", "Luna llena", "Vollmond", "满月", "満月", "보름달");
            Row("Waning gibbous", "Gibbosa calante", "Gibosa menguante", "Abnehmender Mond", "亏凸月", "欠けてゆく月", "기우는 달");
            Row("Last quarter", "Ultimo quarto", "Cuarto menguante", "Letztes Viertel", "下弦月", "下弦の月", "하현달");
            Row("Waning crescent", "Luna calante", "Luna menguante", "Abnehmende Sichel", "残月", "有明の月", "그믐달");
            // -------- sciami meteorici
            Row("Quadrantids", "Quadrantidi", "Cuadrántidas", "Quadrantiden", "象限仪座流星雨", "しぶんぎ座流星群", "사분의자리 유성우");
            Row("Lyrids", "Liridi", "Líridas", "Lyriden", "天琴座流星雨", "こと座流星群", "거문고자리 유성우");
            Row("Eta Aquariids", "Eta Aquaridi", "Eta Acuáridas", "Eta-Aquariiden", "宝瓶座η流星雨", "みずがめ座η流星群", "물병자리 에타 유성우");
            Row("Perseids", "Perseidi", "Perseidas", "Perseiden", "英仙座流星雨", "ペルセウス座流星群", "페르세우스자리 유성우");
            Row("Draconids", "Draconidi", "Dracónidas", "Draconiden", "天龙座流星雨", "りゅう座流星群", "용자리 유성우");
            Row("Orionids", "Orionidi", "Oriónidas", "Orioniden", "猎户座流星雨", "オリオン座流星群", "오리온자리 유성우");
            Row("Leonids", "Leonidi", "Leónidas", "Leoniden", "狮子座流星雨", "しし座流星群", "사자자리 유성우");
            Row("Geminids", "Geminidi", "Gemínidas", "Geminiden", "双子座流星雨", "ふたご座流星群", "쌍둥이자리 유성우");
            Row("Ursids", "Ursidi", "Úrsidas", "Ursiden", "小熊座流星雨", "こぐま座流星群", "작은곰자리 유성우");
            // -------- annunci dei segreti
            Row("Secret found: {0}", "Segreto trovato: {0}", "Secreto encontrado: {0}", "Geheimnis gefunden: {0}", "发现秘密：{0}", "秘密を発見：{0}", "비밀 발견: {0}");
            Row("{0}  ({1} of {2})", "{0}  ({1} di {2})", "{0}  ({1} de {2})", "{0}  ({1} von {2})", "{0}（{1}/{2}）", "{0}（{1}/{2}）", "{0} ({1}/{2})");
            // -------- i 21 segreti: nome, indizio, testo trovato
            Row("The Golden Leaf", "La foglia d'oro", "La hoja dorada", "Das goldene Blatt", "金叶子", "金色の葉", "황금 잎");
            Row("One leaf in hundreds is gold. Catch it.", "Una foglia su cento è d'oro. Prendila.", "Una hoja entre cientos es dorada. Atrápala.", "Ein Blatt von hundert ist golden. Fange es.", "百片叶中有一片是金色的。抓住它。", "百枚に一枚、金色の葉。つかまえて。", "백 개 중 하나는 황금 잎. 잡아 보세요.");
            Row("You caught a golden leaf.", "Hai preso una foglia d'oro.", "Atrapaste una hoja dorada.", "Du hast ein goldenes Blatt gefangen.", "你抓住了一片金叶子。", "金色の葉をつかまえました。", "황금 잎을 잡았습니다.");
            Row("Whirlwind", "Turbine", "Torbellino", "Wirbelwind", "旋风", "つむじ風", "회오리");
            Row("Stir the air in a circle.", "Mescola l'aria in cerchio.", "Remueve el aire en círculo.", "Rühre die Luft im Kreis.", "把空气搅成圈。", "空気を円を描くようにかき混ぜて。", "공기를 원으로 휘저어 보세요.");
            Row("You stirred up a whirlwind.", "Hai scatenato un turbine.", "Levantaste un torbellino.", "Du hast einen Wirbelwind entfacht.", "你掀起了一阵旋风。", "つむじ風を巻き起こしました。", "회오리를 일으켰습니다.");
            Row("Hitchhiker", "Autostoppista", "Autoestopista", "Anhalter", "搭便车", "ヒッチハイカー", "히치하이커");
            Row("A falling leaf may ride a patient pointer.", "Una foglia in caduta può cavalcare un puntatore paziente.", "Una hoja que cae puede viajar en un puntero paciente.", "Ein fallendes Blatt reitet auf einem geduldigen Zeiger.", "落叶可能会搭上耐心的指针。", "落ちる葉は辛抱強いポインタに乗ることも。", "떨어지는 잎은 참을성 있는 포인터를 탈 수 있습니다.");
            Row("A leaf rode on your pointer.", "Una foglia ha viaggiato sul tuo puntatore.", "Una hoja viajó en tu puntero.", "Ein Blatt ritt auf deinem Zeiger.", "一片叶子搭乘了你的指针。", "葉がポインタに乗りました。", "잎이 포인터를 타고 갔습니다.");
            Row("Wish", "Desiderio", "Deseo", "Wunsch", "愿望", "願いごと", "소원");
            Row("Clear nights. Patient eyes.", "Notti limpide. Occhi pazienti.", "Noches claras. Ojos pacientes.", "Klare Nächte. Geduldige Augen.", "晴朗的夜晚，耐心的眼睛。", "晴れた夜。辛抱強い目で。", "맑은 밤. 인내심 있는 눈.");
            Row("You saw a shooting star.", "Hai visto una stella cadente.", "Viste una estrella fugaz.", "Du hast eine Sternschnuppe gesehen.", "你看到了流星。", "流れ星を見ました。", "별똥별을 보았습니다.");
            Row("Meteor Shower", "Sciame di meteore", "Lluvia de estrellas", "Sternschnuppenregen", "流星雨", "流星群", "유성우");
            Row("Some nights of the year the sky is busier.", "Certe notti dell'anno il cielo è più affollato.", "Algunas noches del año el cielo está más ocupado.", "In manchen Nächten ist der Himmel geschäftiger.", "一年中有些夜晚，天空更热闹。", "一年のうち、空がにぎやかな夜もあります。", "어떤 밤에는 하늘이 더 분주합니다.");
            Row("You watched a meteor shower.", "Hai visto uno sciame di meteore.", "Viste una lluvia de estrellas.", "Du hast einen Sternschnuppenregen gesehen.", "你看到了一场流星雨。", "流星群を見ました。", "유성우를 보았습니다.");
            Row("Rainbow", "Arcobaleno", "Arcoíris", "Regenbogen", "彩虹", "虹", "무지개");
            Row("Sun after rain.", "Sole dopo la pioggia.", "Sol después de la lluvia.", "Sonne nach Regen.", "雨后的阳光。", "雨上がりの日差し。", "비 갠 뒤의 햇살.");
            Row("A rainbow crossed your screen.", "Un arcobaleno ha attraversato lo schermo.", "Un arcoíris cruzó tu pantalla.", "Ein Regenbogen zog über deinen Bildschirm.", "一道彩虹横跨你的屏幕。", "虹が画面を渡りました。", "무지개가 화면을 가로질렀습니다.");
            Row("Counting Seconds", "Contare i secondi", "Contar segundos", "Sekunden zählen", "数秒", "秒を数えて", "초 세기");
            Row("Flash, then thunder.", "Lampo, poi tuono.", "Relámpago, luego trueno.", "Blitz, dann Donner.", "先闪电，后打雷。", "光って、それから雷。", "번쩍, 그리고 천둥.");
            Row("You sat through a thunderstorm.", "Hai assistito a un temporale.", "Presenciaste una tormenta.", "Du hast ein Gewitter durchlebt.", "你经历了一场雷雨。", "雷雨をやり過ごしました。", "뇌우를 지켜보았습니다.");
            Row("Firefly Friends", "Amiche lucciole", "Amigas luciérnagas", "Glühwürmchen-Freunde", "萤火虫朋友", "ホタルの友だち", "반딧불 친구");
            Row("On summer nights, be still.", "Nelle notti d'estate, stai fermo.", "En las noches de verano, quédate quieto.", "In Sommernächten sei still.", "夏夜里，保持不动。", "夏の夜は、じっとして。", "여름밤에는 가만히.");
            Row("Fireflies gathered around your pointer.", "Le lucciole si sono radunate attorno al puntatore.", "Las luciérnagas se reunieron alrededor de tu puntero.", "Glühwürmchen sammelten sich um deinen Zeiger.", "萤火虫围住了你的指针。", "ホタルがポインタのまわりに集まりました。", "반딧불이 포인터 주위에 모였습니다.");
            Row("Perch", "Posatoio", "Percha", "Ansitz", "停歇", "とまり木", "횃대");
            Row("Something small might land on a still pointer.", "Qualcosa di piccolo può posarsi su un puntatore fermo.", "Algo pequeño puede posarse en un puntero quieto.", "Etwas Kleines kann auf einem ruhigen Zeiger landen.", "小东西也许会落在静止的指针上。", "小さなものが止まったポインタに降りるかも。", "작은 것이 멈춘 포인터에 앉을지도.");
            Row("A butterfly rested on your pointer.", "Una farfalla si è posata sul tuo puntatore.", "Una mariposa se posó en tu puntero.", "Ein Schmetterling ruhte auf deinem Zeiger.", "一只蝴蝶停在了你的指针上。", "蝶がポインタに休みました。", "나비가 포인터에 앉았습니다.");
            Row("The Long V", "La lunga V", "La larga V", "Das lange V", "长长的V", "長いV字", "긴 V자");
            Row("Look up in the migrating months.", "Guarda in alto nei mesi della migrazione.", "Mira arriba en los meses de migración.", "Schau in den Wandermonaten nach oben.", "迁徙的月份抬头看。", "渡りの季節は空を見上げて。", "철새가 떠나는 달에는 위를 보세요.");
            Row("Geese flew over, heading somewhere warmer.", "Oche selvatiche sono passate, verso un posto più caldo.", "Gansos pasaron, rumbo a un lugar más cálido.", "Gänse flogen vorbei, irgendwohin wärmer.", "雁群飞过，飞向更暖的地方。", "雁が暖かい方へ飛んでいきました。", "기러기 떼가 더 따뜻한 곳으로 날아갔습니다.");
            Row("Snow Hat", "Cappello di neve", "Sombrero de nieve", "Schneehut", "雪帽子", "雪の帽子", "눈 모자");
            Row("Stand still in the snow.", "Stai fermo sotto la neve.", "Quédate quieto bajo la nieve.", "Steh still im Schnee.", "在雪里站定不动。", "雪の中でじっとして。", "눈 속에서 가만히 서 있기.");
            Row("Your pointer wore a hat of snow.", "Il tuo puntatore si è messo un cappello di neve.", "Tu puntero se puso un sombrero de nieve.", "Dein Zeiger trug einen Schneehut.", "你的指针戴上了雪帽子。", "ポインタが雪の帽子をかぶりました。", "포인터가 눈 모자를 썼습니다.");
            Row("Icicle Crash", "Crollo di ghiaccioli", "Caída de carámbanos", "Eiszapfensturz", "冰凌掉落", "つららの落下", "고드름 낙하");
            Row("What hangs in winter can fall.", "Quel che pende d'inverno può cadere.", "Lo que cuelga en invierno puede caer.", "Was im Winter hängt, kann fallen.", "冬天挂着的东西会掉下来。", "冬にぶら下がるものは落ちることも。", "겨울에 매달린 것은 떨어질 수 있습니다.");
            Row("You knocked icicles loose.", "Hai staccato dei ghiaccioli.", "Desprendiste unos carámbanos.", "Du hast Eiszapfen abgeschlagen.", "你敲掉了冰凌。", "つららを落としました。", "고드름을 떨어뜨렸습니다.");
            Row("Sleeve on Glass", "Manica sul vetro", "Manga en el cristal", "Ärmel am Glas", "袖子擦玻璃", "窓辺の袖", "유리 위 소매");
            Row("Cold mornings leave their mark.", "Le mattine fredde lasciano il segno.", "Las mañanas frías dejan su marca.", "Kalte Morgen hinterlassen Spuren.", "寒冷的早晨会留下痕迹。", "寒い朝は跡を残します。", "추운 아침은 흔적을 남깁니다.");
            Row("You wiped the frost off the screen.", "Hai cancellato la brina dallo schermo.", "Limpiaste la escarcha de la pantalla.", "Du hast den Frost vom Bildschirm gewischt.", "你擦去了屏幕上的霜。", "画面の霜を拭き取りました。", "화면의 성에를 닦아냈습니다.");
            Row("Snowman", "Pupazzo di neve", "Muñeco de nieve", "Schneemann", "雪人", "雪だるま", "눈사람");
            Row("Leave the snow alone for a while.", "Lascia stare la neve per un po'.", "Deja la nieve en paz un rato.", "Lass den Schnee eine Weile in Ruhe.", "让雪静置一会儿。", "雪をしばらく放っておいて。", "눈을 한참 그냥 두세요.");
            Row("Someone built a snowman while you were away.", "Qualcuno ha fatto un pupazzo di neve mentre eri via.", "Alguien hizo un muñeco de nieve mientras no estabas.", "Jemand baute einen Schneemann, während du weg warst.", "你不在时，有人堆了个雪人。", "留守中に誰かが雪だるまを作りました。", "자리를 비운 사이 누군가 눈사람을 만들었습니다.");
            Row("Aurora", "Aurora", "Aurora", "Aurora", "极光", "オーロラ", "오로라");
            Row("Rare, cold, and very late.", "Rara, fredda, a notte fonda.", "Rara, fría y muy tarde.", "Selten, kalt und sehr spät.", "稀有、寒冷、深夜。", "めずらしく、寒く、とても夜更けに。", "드물고, 차갑고, 아주 늦게.");
            Row("The northern lights came out.", "È uscita l'aurora boreale.", "Salieron las auroras boreales.", "Die Nordlichter zeigten sich.", "极光出现了。", "オーロラが現れました。", "오로라가 나타났습니다.");
            Row("Night Owl", "Gufo notturno", "Búho nocturno", "Nachteule", "夜猫子", "夜ふかしのフクロウ", "올빼미");
            Row("Autumn, after midnight.", "Autunno, dopo mezzanotte.", "Otoño, después de medianoche.", "Herbst, nach Mitternacht.", "秋天，午夜之后。", "秋、真夜中を過ぎて。", "가을, 자정이 지나서.");
            Row("An owl kept you company.", "Un gufo ti ha tenuto compagnia.", "Un búho te hizo compañía.", "Eine Eule leistete dir Gesellschaft.", "一只猫头鹰陪伴着你。", "フクロウがそばにいました。", "올빼미가 함께 있었습니다.");
            Row("Festival", "Festa", "Festival", "Fest", "节日", "祭り", "축제");
            Row("Some nights the whole desktop celebrates.", "Certe notti tutto il desktop festeggia.", "Algunas noches todo el escritorio celebra.", "An manchen Nächten feiert der ganze Desktop.", "有些夜晚，整个桌面都在庆祝。", "夜によってはデスクトップ全体がお祝い。", "어떤 밤에는 데스크톱 전체가 축하합니다.");
            Row("You celebrated with the desktop.", "Hai festeggiato col desktop.", "Celebraste con el escritorio.", "Du hast mit dem Desktop gefeiert.", "你和桌面一起庆祝了。", "デスクトップと一緒に祝いました。", "데스크톱과 함께 축하했습니다.");
            Row("Heartleaf", "Foglia a cuore", "Hoja corazón", "Herzblatt", "心形叶", "ハートの葉", "하트 잎");
            Row("Keep autumn company long enough.", "Tieni compagnia all'autunno abbastanza a lungo.", "Hazle compañía al otoño bastante tiempo.", "Leiste dem Herbst lange genug Gesellschaft.", "陪伴秋天够久。", "秋に十分つきあって。", "가을과 충분히 오래 함께.");
            Row("The leaves made you a heart.", "Le foglie ti hanno fatto un cuore.", "Las hojas te hicieron un corazón.", "Die Blätter formten ein Herz für dich.", "叶子为你拼了一颗心。", "葉がハートを作りました。", "잎들이 하트를 만들어 주었습니다.");
            Row("Quick Hands", "Mani veloci", "Manos rápidas", "Schnelle Hände", "快手", "すばやい手", "빠른 손");
            Row("Some things can be caught mid-air.", "Certe cose si prendono al volo.", "Algunas cosas se atrapan en el aire.", "Manches lässt sich in der Luft fangen.", "有些东西能在半空接住。", "空中でつかまえられるものもあります。", "공중에서 잡을 수 있는 것도 있습니다.");
            Row("You caught five leaves mid-air.", "Hai preso cinque foglie al volo.", "Atrapaste cinco hojas en el aire.", "Du hast fünf Blätter in der Luft gefangen.", "你在半空接住了五片叶子。", "葉を5枚、空中でつかまえました。", "공중에서 잎 다섯 개를 잡았습니다.");
            Row("Gentle", "Delicatezza", "Suavidad", "Sanftheit", "温柔", "やさしさ", "다정함");
            Row("Birds trust a slow, still hand.", "Gli uccelli si fidano di una mano lenta e ferma.", "Las aves confían en una mano lenta y quieta.", "Vögel vertrauen einer langsamen, stillen Hand.", "鸟儿信任缓慢不动的手。", "鳥はゆっくり動かない手を信じます。", "새는 느리고 고요한 손을 믿습니다.");
            Row("A bird let you come close.", "Un uccello ti ha lasciato avvicinare.", "Un ave te dejó acercarte.", "Ein Vogel ließ dich nah heran.", "一只鸟让你靠近了。", "鳥が近づかせてくれました。", "새가 가까이 오게 해 주었습니다.");
            Row("The Year in a Minute", "L'anno in un minuto", "El año en un minuto", "Das Jahr in einer Minute", "一分钟的一年", "一分の一年", "1분의 한 해");
            Row("Find eight secrets, then ask the Almanac.", "Trova otto segreti, poi chiedi all'Almanacco.", "Encuentra ocho secretos y pídeselo al Almanaque.", "Finde acht Geheimnisse und frag den Almanach.", "找到八个秘密，然后问年鉴。", "秘密を8つ見つけたら暦に頼んで。", "비밀 8개를 찾고 연감에게 부탁하세요.");
            Row("You watched a whole year go by.", "Hai visto passare un anno intero.", "Viste pasar un año entero.", "Du sahst ein ganzes Jahr vorbeiziehen.", "你看完了一整年。", "一年が過ぎるのを見ました。", "한 해가 지나가는 것을 보았습니다.");
            // -------- diario
            Row("Autumn arrived on this desktop.", "L'autunno è arrivato su questo desktop.", "El otoño llegó a este escritorio.", "Der Herbst kam auf diesen Desktop.", "秋天来到了这个桌面。", "このデスクトップに秋が来ました。", "이 데스크톱에 가을이 찾아왔습니다.");
            Row("A whole year went by in a minute.", "Un anno intero è passato in un minuto.", "Un año entero pasó en un minuto.", "Ein ganzes Jahr verging in einer Minute.", "一年在一分钟里过去了。", "一年が一分で過ぎました。", "한 해가 1분 만에 지나갔습니다.");
            Row("First snow of the winter.", "Prima neve dell'inverno.", "Primera nieve del invierno.", "Erster Schnee des Winters.", "冬天的第一场雪。", "冬の初雪。", "겨울의 첫눈.");
            Row("Meteor shower: the {0}.", "Sciame di meteore: le {0}.", "Lluvia de estrellas: las {0}.", "Sternschnuppenregen: die {0}.", "流星雨：{0}。", "流星群：{0}。", "유성우: {0}.");
            Row("Happy Diwali. The desktop lit its lamps.", "Buon Diwali. Il desktop ha acceso le sue lampade.", "Feliz Diwali. El escritorio encendió sus lámparas.", "Frohes Diwali. Der Desktop entzündete seine Lampen.", "排灯节快乐，桌面点亮了灯。", "ディワリおめでとう。デスクトップがランプを灯しました。", "디왈리 축하합니다. 데스크톱이 등불을 밝혔습니다.");
            Row("Happy New Year!", "Buon anno!", "¡Feliz año nuevo!", "Frohes neues Jahr!", "新年快乐！", "あけましておめでとう！", "새해 복 많이 받으세요!");
            Row("Bats at dusk. Happy Halloween.", "Pipistrelli al tramonto. Buon Halloween.", "Murciélagos al atardecer. Feliz Halloween.", "Fledermäuse in der Dämmerung. Frohes Halloween.", "黄昏的蝙蝠，万圣节快乐。", "夕暮れのコウモリ。ハッピーハロウィン。", "해질녘의 박쥐. 해피 할로윈.");
            Row("Merry Christmas.", "Buon Natale.", "Feliz Navidad.", "Frohe Weihnachten.", "圣诞快乐。", "メリークリスマス。", "메리 크리스마스.");
            // -------- mentre eri via / bentornato
            Row("Welcome back", "Bentornato", "Bienvenido de nuevo", "Willkommen zurück", "欢迎回来", "おかえりなさい", "다시 오신 것을 환영합니다");
            Row("{0} leaves fell", "sono cadute {0} foglie", "cayeron {0} hojas", "{0} Blätter fielen", "落了 {0} 片叶子", "{0} 枚の葉が落ちました", "잎 {0}개가 떨어졌습니다");
            Row("a leaf fell", "è caduta una foglia", "cayó una hoja", "ein Blatt fiel", "落下一片叶子", "葉が1枚落ちました", "잎 한 개가 떨어졌습니다");
            Row("{0} petals drifted down", "sono scesi {0} petali", "bajaron {0} pétalos", "{0} Blütenblätter schwebten herab", "飘落 {0} 片花瓣", "{0} 枚の花びらが舞いました", "꽃잎 {0}개가 흩날렸습니다");
            Row("a petal drifted down", "è sceso un petalo", "bajó un pétalo", "ein Blütenblatt schwebte herab", "飘落一片花瓣", "花びらが1枚舞いました", "꽃잎 한 개가 흩날렸습니다");
            Row("about {0} snowflakes came down", "sono venuti giù circa {0} fiocchi di neve", "cayeron unos {0} copos de nieve", "etwa {0} Schneeflocken fielen", "飘下约 {0} 片雪", "約 {0} 個の雪が降りました", "눈송이 약 {0}개가 내렸습니다");
            Row("{0} birds stopped by", "{0} uccelli si sono fermati", "{0} aves se detuvieron", "{0} Vögel machten Halt", "有 {0} 只鸟来访", "{0} 羽の鳥が立ち寄りました", "새 {0}마리가 들렀습니다");
            Row("a bird stopped by", "un uccello si è fermato", "un ave se detuvo", "ein Vogel machte Halt", "有只鸟来访", "鳥が1羽立ち寄りました", "새 한 마리가 들렀습니다");
            Row("{0} butterflies passed", "sono passate {0} farfalle", "pasaron {0} mariposas", "{0} Schmetterlinge zogen vorbei", "飞过 {0} 只蝴蝶", "{0} 匹の蝶が通り過ぎました", "나비 {0}마리가 지나갔습니다");
            Row("a butterfly passed", "è passata una farfalla", "pasó una mariposa", "ein Schmetterling zog vorbei", "飞过一只蝴蝶", "蝶が1匹通り過ぎました", "나비 한 마리가 지나갔습니다");
            Row("lightning struck {0} times", "il fulmine ha colpito {0} volte", "el rayo cayó {0} veces", "der Blitz schlug {0} Mal ein", "闪电击了 {0} 次", "雷が {0} 回光りました", "번개가 {0}번 쳤습니다");
            Row("lightning struck once", "il fulmine ha colpito una volta", "el rayo cayó una vez", "der Blitz schlug einmal ein", "闪电击了一次", "雷が1回光りました", "번개가 한 번 쳤습니다");
            Row("{0} shooting stars went by unseen", "{0} stelle cadenti sono passate inosservate", "pasaron {0} estrellas fugaces sin que las vieras", "{0} Sternschnuppen zogen unbemerkt vorbei", "{0} 颗流星悄然而过", "{0} 個の流れ星がこっそり流れました", "별똥별 {0}개가 눈에 띄지 않게 지나갔습니다");
            Row("a shooting star went by unseen", "una stella cadente è passata inosservata", "pasó una estrella fugaz sin que la vieras", "eine Sternschnuppe zog unbemerkt vorbei", "一颗流星悄然而过", "流れ星が1つこっそり流れました", "별똥별 하나가 눈에 띄지 않게 지나갔습니다");
            Row("geese flew over", "oche selvatiche sono passate", "gansos pasaron por encima", "Gänse zogen vorüber", "雁群飞过", "雁が渡りました", "기러기가 날아갔습니다");
            Row("While you were away, {0}.", "Mentre eri via, {0}.", "Mientras no estabas, {0}.", "Während du weg warst, {0}.", "你不在时，{0}。", "留守中、{0}。", "자리를 비운 동안 {0}.");
            Row("In the last {0}: {1}.", "Nelle ultime {0}: {1}.", "En las últimas {0}: {1}.", "In den letzten {0}: {1}.", "过去 {0} 内：{1}。", "直近の {0}：{1}。", "최근 {0} 동안: {1}.");
            Row("{0} hours", "{0} ore", "{0} horas", "{0} Stunden", "{0} 小时", "{0} 時間", "{0}시간");
            Row("{0} hour", "{0} ora", "{0} hora", "{0} Stunde", "{0} 小时", "{0} 時間", "{0}시간");
            Row("{0} minutes", "{0} minuti", "{0} minutos", "{0} Minuten", "{0} 分钟", "{0} 分", "{0}분");
            Row("{0} minute", "{0} minuto", "{0} minuto", "{0} Minute", "{0} 分钟", "{0} 分", "{0}분");
            Row(" and ", " e ", " y ", " und ", "、", "、", ", ");
            // -------- equinozi e solstizi
            Row("The spring equinox: day and night are equal today.", "L'equinozio di primavera: oggi giorno e notte durano uguale.", "Equinoccio de primavera: hoy día y noche duran igual.", "Frühlingsäquinoktium: Tag und Nacht sind heute gleich lang.", "春分：今天昼夜一样长。", "春分：今日は昼と夜が同じ長さ。", "춘분: 오늘은 낮과 밤이 같습니다.");
            Row("The autumn equinox: day and night are equal today.", "L'equinozio d'autunno: oggi giorno e notte durano uguale.", "Equinoccio de otoño: hoy día y noche duran igual.", "Herbstäquinoktium: Tag und Nacht sind heute gleich lang.", "秋分：今天昼夜一样长。", "秋分：今日は昼と夜が同じ長さ。", "추분: 오늘은 낮과 밤이 같습니다.");
            Row("The summer solstice: the longest day of the year.", "Il solstizio d'estate: il giorno più lungo dell'anno.", "Solsticio de verano: el día más largo del año.", "Sommersonnenwende: der längste Tag des Jahres.", "夏至：一年中最长的一天。", "夏至：一年で最も長い日。", "하지: 한 해에서 가장 긴 낮.");
            Row("The winter solstice: the longest night of the year.", "Il solstizio d'inverno: la notte più lunga dell'anno.", "Solsticio de invierno: la noche más larga del año.", "Wintersonnenwende: die längste Nacht des Jahres.", "冬至：一年中最长的夜晚。", "冬至：一年で最も長い夜。", "동지: 한 해에서 가장 긴 밤.");
            // -------- pannello di stato (italiano; le altre lingue usano l'inglese)
            RowIt("Panel…", "Pannello…");
            RowIt("Panel", "Pannello");
            RowIt("Live state", "Stato in tempo reale");
            RowIt("Advanced settings", "Impostazioni avanzate");
            RowIt("Copy state", "Copia stato");
            RowIt("Copied", "Copiato");
            RowIt("Reset counters", "Azzera contatori");
            RowIt("Reset defaults", "Ripristina default");
            RowIt("Close", "Chiudi");
            RowIt("Leaf density", "Densità foglie");
            RowIt("Fall speed", "Velocità caduta");
            RowIt("Wind strength", "Vento (forza)");
            RowIt("Rain intensity", "Pioggia intensità");
            RowIt("Rain slant", "Pioggia inclinazione");
            RowIt("Snow amount", "Neve quantità");
            RowIt("Snow style", "Stile neve");
            RowIt("Mixed", "Mista");
            RowIt("yes", "sì");
            RowIt("no", "no");
            RowIt("backend", "backend");
            RowIt("fallback", "fallback");
            RowIt("overlay", "overlay");
            RowIt("windows", "finestre");
            RowIt("screen", "schermo");
            RowIt("scale", "scala");
            RowIt("frame", "frame");
            RowIt("render", "render");
            RowIt("leaves", "foglie");
            RowIt("resting", "posate");
            RowIt("flakes", "fiocchi");
            RowIt("density", "densità");
            RowIt("sun", "sole");
            RowIt("hour", "ora");
            RowIt("wind", "vento");
            RowIt("gust", "raffica");
            RowIt("rain", "pioggia");
            RowIt("snow", "neve");
            RowIt("storm", "temporale");
            RowIt("snow style", "stile neve");
            RowIt("AUDIO", "AUDIO");
            RowIt("open", "aperto");
            RowIt("opens", "aperture");
            RowIt("audible", "udibile");
            RowIt("voices", "voci");
            RowIt("crickets", "grilli");
            RowIt("last audio error", "ultimo errore audio");
            RowIt("last frame error", "ultimo errore frame");
            RowIt("acorn dispenser", "distributore di ghiande");
            RowIt("bird feeder", "mangiatoia");
            RowIt("Show acorn dispenser", "Mostra distributore di ghiande");
            RowIt("Show bird feeder", "Mostra mangiatoia per uccelli");
            RowIt("visible", "visibile");
            RowIt("next launch", "prossimo lancio");
            RowIt("memory", "memoria");
            RowIt("managed", "gestita");
            RowIt("charge", "carica");
            RowIt("acorn out", "ghianda in giro");
            RowIt("Dots", "Tondi");
            RowIt("Crystals", "Cristalli");
            RowIt("Big only", "Solo grossi");
            RowIt("Master volume", "Volume generale");
            RowIt("Rain volume", "Volume pioggia");
            RowIt("Wind volume", "Volume vento");
            RowIt("30 fps cap", "Limite 30 fps");
            RowIt("Mouse wind", "Vento del mouse");
            RowIt("Start with Windows", "Avvio con Windows");
            Row("Acorns", "Ghiande", "Bellotas", "Eicheln", "橡子", "どんぐり", "도토리");
            Row("Squirrels", "Scoiattoli", "Ardillas", "Eichhörnchen", "松鼠", "リス", "다람쥐");
            Row("A squirrel carried off an acorn.", "Uno scoiattolo ha portato via una ghianda.", "Una ardilla se llevó una bellota.", "Ein Eichhörnchen trug eine Eichel davon.", "一只松鼠叼走了一颗橡子。", "リスがどんぐりを運び去りました。", "다람쥐가 도토리를 물어갔습니다.");
        }
    }
}
