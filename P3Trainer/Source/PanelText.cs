using System;
using System.Globalization;

// The three translations live side by side. The first two arrays follow the
// visible row order. The editor arrays follow the ValuesV20 file format.
sealed class PanelText {
    public static readonly string[] Codes={"zh-CN","en","de"};
    public static readonly string[] Languages={"简体中文","English","Deutsch"};
    public readonly int Index;
    public readonly CultureInfo Numbers;
    public readonly string[] Names, Descriptions, Fields, Units, Notes;
    public readonly string Game, Trainer, Players, Towns, Language, Enabled, Mayor, Toggle, EditorName,
        Acceleration, RangeBonus, DisableAll, EnableAll, Reset, Apply, DefaultsReady, AlreadyDefault,
        Unsaved, CloseQuestion, Discard, Cancel, OK, WriteFailed, WriteHelp, LanguageHelp,
        SightError, IntegerError, BadConfig, Pending, PendingHelp, EditHelp, Saved, Warning,
        Waiting, StartHelp, NoData, LockedFree, LockedPaid, Unlocked, Inactive, Conflict, InitFailed,
        Restart, OldPlugin, Loaded, SoloOnly, Crew, NoShips, Summary, Syncing, LastData, Off, Connected,
        Warehouse, LastWarehouse, Free, Rent, Stats, SyncHelp, Invalid, InvalidHelp, Missing,
        MissingHelp, Unreadable, Permissions;

    public static int Resolve(string saved,CultureInfo system) {
        for(int i=0;i<Codes.Length;i++)
            if(String.Equals(saved,Codes[i],StringComparison.OrdinalIgnoreCase))return i;
        switch(system.TwoLetterISOLanguageName) {
            case "zh":return 0;
            case "de":return 2;
            default:return 1;
        }
    }
    string T(string zh,string en,string de) {return Index==0?zh:Index==1?en:de;}
    public string Format(string pattern,params object[] args) {
        return String.Format(Numbers,pattern,args);
    }
    public PanelText(int index) {
        Index=index;
        Numbers=CultureInfo.GetCultureInfo(index==2?"de-DE":index==1?"en-US":"zh-CN");
        Game=T("大航海家 3","Patrician III","Patrizier III");
        Trainer=T("单机修改器","Single-player trainer","Einzelspieler-Trainer");
        Players=T("玩家与船队","Player and fleet","Spieler und Flotte");
        Towns=T("城镇与商会","Towns and trading offices","Städte und Kontore");
        Language=T("语言","Language","Sprache");
        Enabled=T("已开启  {0} / {1}","Enabled  {0} / {1}","Aktiv  {0} / {1}");
        Mayor=T("仅限市长","Mayor only","Nur als Bürgermeister");
        Toggle=T("{0}开关","Toggle {0}","{0} umschalten");
        EditorName=T("{0}（{1}）","{0} ({1})","{0} ({1})");
        Acceleration=T("加速度 +","Accel. +","Beschl. +");
        RangeBonus=T("射程 +","Range +","Reichw. +");

        Names=new string[21]{
            T("现金锁定","Lock cash","Bargeld fixieren"),
            T("最高声望","Max reputation","Höchstes Ansehen"),
            T("船只无敌","Invincible ships","Unverwundbare Schiffe"),
            T("船员满员","Full crews","Volle Besatzung"),
            T("船员士气","Crew morale","Moral der Besatzung"),
            T("扩充货舱","Larger holds","Mehr Laderaum"),
            T("大地图航速","Map speed","Reisegeschwindigkeit"),
            T("海战航速","Battle speed","Seeschlacht"),
            T("舰载武器装填","Ship weapons","Schiffswaffen"),
            T("船只视野","Ship sight","Sichtweite"),
            T("仓库容量","Storage capacity","Lagerkapazität"),
            T("仓库货物","Lock goods","Warenvorrat fixieren"),
            T("仓库武器","Lock weapons","Waffenvorrat fixieren"),
            T("仓库免租","No storage rent","Keine Lagermiete"),
            T("瞬间建造","Instant construction","Sofortbau"),
            T("生产建筑产能","Production","Produktion"),
            T("拆除非己方建筑","Demolish others’ buildings","Fremde Gebäude abreißen"),
            T("会议表决","Deciding vote","Entscheidende Stimme"),
            T("陆战士兵","Town guards","Stadtwache"),
            T("海防炮","Harbor guns","Hafenkanonen"),
            T("陆防炮","Defense towers","Wehrtürme")
        };
        string damage=T("伤害 +","Damage +","Schaden +");
        Descriptions=new string[21]{
            "",
            T("所有城镇与世界声望","In every town and worldwide","In allen Städten und weltweit"),
            T("保护己方船只与船员","Protect your ships and crews","Schützt eigene Schiffe und Seeleute"),
            T("按各船上限自动补齐","Fill each ship to its crew limit","Füllt jede Besatzung automatisch auf"),
            T("己方船员锁定最高，永不红脸","Keep morale at its maximum","Hält die Moral auf dem Höchstwert"),
            T("原始最大容量 × 100","Original capacity × 100","Ursprüngliche Kapazität × 100"),
            T("航速 +","Speed +","Tempo +"),
            T("最高速 +","Top speed +","Max. Tempo +"),
            T("装填速度 +","Reload speed +","Ladetempo +"),
            T("大地图侦察范围","Map sight range","Auf der Seekarte"),
            T("商会与自建仓库","Offices and warehouses","Kontore und Lager"),
            T("20 种货物 · 每种 1,000","1,000 of each of 20 goods","Je 1.000 Stück von 20 Warenarten"),
            T("11 种武器 · 每种","Each of 11 types","Je Waffenart (11)"),
            T("免收超出仓容的租金","No rent on excess stock","Keine Miete für Überbestände"),
            T("己方在建和新建建筑","Your new and ongoing projects","Eigene Neubauten und Bauprojekte"),
            T("同步消耗原料","Uses more materials","Mit Rohstoffverbrauch"),
            T("住房与生产建筑","Houses and businesses","Wohnhäuser und Betriebe"),
            T("按你的投票决定结果","Your vote decides the outcome","Deine Stimme entscheidet"),
            T("守军伤害 +","Guard damage +","Schaden der Wache +"),
            damage,damage
        };
        Fields=new string[14]{
            Names[0],
            T("大地图航速增幅","Map speed bonus","Bonus auf Reisegeschwindigkeit"),
            T("海战加速度增幅","Battle acceleration bonus","Beschleunigungsbonus im Gefecht"),
            T("海战最高航速增幅","Battle top speed bonus","Bonus auf Höchsttempo im Gefecht"),
            T("仓库每种武器","Stock per weapon type","Lagervorrat je Waffenart"),
            T("生产建筑产能","Production multiplier","Produktionsfaktor"),
            T("舰载武器装填速度增幅","Reload speed bonus","Bonus auf Ladetempo"),
            T("己方船只视野","Ship sight range","Sichtweite der Schiffe"),
            Names[10],
            T("陆战士兵伤害增幅","Town guard damage bonus","Schadensbonus der Stadtwache"),
            T("海防炮射程增幅","Harbor gun range bonus","Reichweitenbonus der Hafenkanonen"),
            T("海防炮伤害增幅","Harbor gun damage bonus","Schadensbonus der Hafenkanonen"),
            T("陆防炮射程增幅","Tower range bonus","Reichweitenbonus der Wehrtürme"),
            T("陆防炮伤害增幅","Tower damage bonus","Schadensbonus der Wehrtürme")
        };
        Units=new string[14]{T("金币","gold","Gold"),"%","%","%",T("件","pcs","Stk."),"×","%","×","×","%","%","%","%","%"};
        string defense=T("仅限你担任市长的城镇。填 100 翻倍，填 0 保持原值。",
            "Only where you are mayor. Enter 100 to double the value or 0 to keep the base value.",
            "Nur als Bürgermeister. 100 verdoppelt den Wert, 0 lässt ihn unverändert.");
        Notes=new string[14]{
            T("现金高于目标时也会调低，0 会清空现金。",
              "Higher balances are reduced to this amount. Entering 0 removes all cash.",
              "Auch höhere Beträge werden auf diesen Wert gesenkt. 0 löscht dein gesamtes Bargeld."),
            T("100 表示原速的 2 倍，重新指定目的港可刷新。",
              "100 doubles speed. Set the destination again to refresh the route.",
              "100 verdoppelt das Tempo. Wähle das Ziel erneut, um die Route zu aktualisieren."),
            T("只影响提速过程，0 保留原加速度。",
              "Only affects acceleration. Enter 0 to keep the original rate.",
              "Gilt nur beim Beschleunigen. 0 behält die ursprüngliche Beschleunigung bei."),
            T("0 保留原上限，风向和帆位仍有影响。",
              "0 keeps the original limit. Wind and sail settings still matter.",
              "0 behält das ursprüngliche Limit bei. Wind und Segelstellung wirken weiterhin."),
            T("所有己方仓库各自锁定，0 会清空仓库武器。",
              "Applies to each of your warehouses. Entering 0 removes all stored weapons.",
              "Gilt für jedes eigene Lager. 0 entfernt alle eingelagerten Waffen."),
            T("1 为原产能，产出和原料消耗同步变化。",
              "1 keeps normal output. Material use scales with production.",
              "1 entspricht der normalen Produktion. Der Rohstoffverbrauch steigt mit der Menge."),
            T("填 100 耗时减半，填 0 保持原速。",
              "100 halves reload time. Enter 0 for normal speed.",
              "100 halbiert die Ladezeit. 0 behält das normale Ladetempo bei."),
            T("可填 1.5 等小数。填 1 恢复原视野。",
              "Decimals such as 1.5 are allowed. Enter 1 for normal sight.",
              "Dezimalwerte wie 1,5 sind möglich. 1 stellt die normale Sichtweite wieder her."),
            T("各城商会自带仓库和自建仓库共用此倍数，填 1 恢复原容量。",
              "Applies to all your trading offices and warehouses. Enter 1 for normal capacity.",
              "Gilt für alle eigenen Kontore und Lager. 1 stellt die normale Kapazität wieder her."),
            defense,defense,defense,defense,defense
        };

        DisableAll=T("全部关闭","Disable all","Alle aus");
        EnableAll=T("全部开启","Enable all","Alle an");
        Reset=T("恢复默认值","Defaults","Standardwerte");
        Apply=T("应用数值","Apply values","Übernehmen");
        DefaultsReady=T("已填入默认值，请点击“应用数值”。","Defaults filled in. Click Apply values to save.","Standardwerte eingetragen. Klicke zum Speichern auf „Übernehmen“.");
        AlreadyDefault=T("当前已是默认值。","Already using the default values.","Die Standardwerte sind bereits eingestellt.");
        Unsaved=T("数值未保存","Unsaved values","Ungespeicherte Werte");
        CloseQuestion=T("有尚未应用的数值。是否在关闭前应用？","Apply your changes before closing?","Geänderte Werte vor dem Schließen übernehmen?");
        Discard=T("放弃更改","Discard","Verwerfen");
        Cancel=T("取消","Cancel","Abbrechen");
        OK=T("确定","OK","OK");
        WriteFailed=T("设置未保存","Settings not saved","Einstellungen nicht gespeichert");
        WriteHelp=T("无法保存 P3Trainer.ini，请检查游戏文件夹的写入权限。",
            "Could not save P3Trainer.ini. Check write access to the game folder.",
            "P3Trainer.ini konnte nicht gespeichert werden. Prüfe die Schreibrechte für den Spielordner.");
        LanguageHelp=T("当前语言仅本次生效。无法写入 P3Trainer.ini，请检查游戏文件夹的写入权限。",
            "Language changed for this session only. Check write access to P3Trainer.ini in the game folder.",
            "Die Sprache gilt nur für diese Sitzung. Prüfe die Schreibrechte für P3Trainer.ini im Spielordner.");
        SightError=T("己方船只视野可填 {0}，最多保留两位小数。",
            "Enter a sight range of {0} with up to two decimal places.",
            "Für die Sichtweite ist ein Wert von {0} mit bis zu zwei Nachkommastellen erlaubt.");
        IntegerError=T("“{0}”需填整数，范围为 {1}。","Enter a whole number in the range {1} for “{0}”.","Gib für „{0}“ eine ganze Zahl im Bereich {1} ein.");
        BadConfig=T("数值配置格式错误，已暂停自定义功能。请核对数值并应用。",
            "Invalid settings. Custom features are paused. Check and apply the values.",
            "Ungültige Einstellungen. Angepasste Funktionen pausieren. Prüfe und übernimm die Werte.");
        Pending=T("未应用","Pending","Geändert");
        PendingHelp=T("数值尚未应用。按回车或点击“应用数值”保存。","Unsaved changes. Press Enter or click Apply values to save.","Ungespeicherte Werte. Drücke die Eingabetaste oder klicke auf „Übernehmen“.");
        EditHelp=T("开关自动保存。修改数值后，按回车或点击“应用数值”。",
            "Switches save automatically. Press Enter or click Apply values after editing a number.",
            "Schalter werden automatisch gespeichert. Bestätige Zahlen mit der Eingabetaste oder „Übernehmen“.");
        Saved=T("数值已保存。已开启的项目将在游戏继续运行时同步。","Values saved. Enabled changes take effect when play resumes.","Werte gespeichert. Aktive Änderungen gelten, sobald das Spiel weiterläuft.");
        Warning=T("建造、拆除、船员和库存等变化会随游戏保存。建议另存进度，停用扩舱前先卸下超量货物。",
            "Construction, demolition, crews and stock persist in saves. Use a separate save and unload excess cargo before disabling larger holds.",
            "Bau, Abriss, Besatzung und Vorräte bleiben im Spielstand. Speichere separat und entlade überschüssige Fracht, bevor du den Laderaum verkleinerst.");

        Waiting=T("等待游戏启动","Waiting for the game","Warte auf Spielstart");
        StartHelp=T("从 Steam 启动游戏，进入单人局后自动应用。","Start the game in Steam and enter a single-player session.","Starte das Spiel über Steam und öffne eine Einzelspielerpartie.");
        NoData=T("进入单人局后显示船员与建造进度","Crew and construction data appear in single-player.","Besatzung und Baufortschritt erscheinen im Einzelspielermodus.");
        LockedFree=T("每种货物锁定 1,000 件，超出仓容免租。","1,000 of each good. No rent on excess stock.","Je 1.000 Stück pro Ware. Keine Miete für Überbestände.");
        LockedPaid=T("每种货物锁定 1,000 件，超过仓容可能产生租金。","1,000 of each good. Excess stock may incur rent.","Je 1.000 Stück pro Ware. Für Überbestände kann Miete anfallen.");
        Unlocked=T("仓库货物锁定已关闭，现有库存仍会保留。","Goods lock off. Current stock is kept.","Warenvorrat nicht fixiert. Der Bestand bleibt erhalten.");
        Inactive=T("插件未启用","Plugin inactive","Plugin inaktiv");
        Conflict=T("版本或插件冲突，未修改游戏。","Version or plugin conflict. No changes were made.","Versions- oder Pluginkonflikt. Das Spiel blieb unverändert.");
        InitFailed=T("插件初始化失败，请重新启动游戏。","Plugin initialization failed. Restart the game.","Plugin konnte nicht starten. Starte das Spiel neu.");
        Restart=T("需重启游戏","Restart required","Neustart erforderlich");
        OldPlugin=T("当前游戏仍在运行旧版插件。请退出游戏，再从 Steam 启动。",
            "An older plugin is active. Exit the game and restart it in Steam.",
            "Eine ältere Pluginversion ist aktiv. Starte das Spiel über Steam neu.");
        Loaded=T("插件已加载","Plugin loaded","Plugin geladen");
        SoloOnly=T("等待进入单人游戏。多人游戏中不启用修改。",
            "Waiting for single-player. Changes are disabled in multiplayer.",
            "Warte auf Einzelspielerpartie. Im Mehrspielermodus ist der Trainer inaktiv.");
        Crew=T("首船船员  {0} 人","First ship’s crew  {0}","1. Schiff  {0} Mann");
        NoShips=T("暂无在役船只","No active ships","Keine aktiven Schiffe");
        Summary=T("{0}    辖城 {1} 座    完工 {2} 栋    表决 {3} 次",
            "{0}    Towns {1}    Built {2}    Votes {3}",
            "{0}    Städte {1}    Fertig {2}    Stimmen {3}");
        Syncing=T("等待游戏同步","Waiting for game update","Warte auf Aktualisierung");
        LastData=T("上次单人数据","Last single-player data","Letzte Einzelspielerdaten");
        Off=T("修改已关闭","All features off","Alle Funktionen aus");
        Connected=T("单人游戏已连接","Single-player connected","Einzelspieler verbunden");
        Warehouse=T("首仓占用  {0:N0} / {1:N0} 桶","First office  {0:N0} / {1:N0} barrels","1. Kontor  {0:N0} / {1:N0} Fass");
        LastWarehouse=T("上次首仓占用  {0:N0} / {1:N0} 桶","Last reading  {0:N0} / {1:N0} barrels","Zuletzt  {0:N0} / {1:N0} Fass");
        Free=T("    超出仓容免租","    No rent","    Mietfrei");
        Rent=T("    超出仓容，可能产生租金。","    Excess may incur rent","    Evtl. Zusatzmiete");
        Stats=T("己方船只  {0} 艘     商会仓库  {1} 处     现金  {2:N0}","Ships  {0}     Trading offices  {1}     Cash  {2:N0}","Schiffe  {0}     Kontore  {1}     Bargeld  {2:N0}");
        SyncHelp=T("设置已保存。切回游戏后，在下一次游戏更新时生效。","Settings saved. Return to the game to apply them on the next update.","Gespeichert. Kehre zum Spiel zurück, damit die Änderungen wirksam werden.");
        Invalid=T("数值未同步","Values not synced","Werte nicht übernommen");
        InvalidHelp=T("数值配置无效，自定义功能暂停。核对后请重新应用。","Invalid settings. Custom features paused. Check and reapply values.","Werte ungültig. Angepasste Funktionen pausieren. Werte prüfen und übernehmen.");
        Missing=T("缺少插件","Plugin missing","Plugin fehlt");
        MissingHelp=T(@"请将 Win32\P3Trainer.asi 放回游戏目录。",@"Restore Win32\P3Trainer.asi in the game folder.",@"Kopiere Win32\P3Trainer.asi zurück in den Spielordner.");
        Unreadable=T("无法读取游戏状态","Game status unavailable","Spielstatus nicht verfügbar");
        Permissions=T("请检查游戏和控制面板的运行权限是否一致。","Run the game and the panel with the same permissions.","Starte Spiel und Trainer mit denselben Berechtigungen.");
    }
}
