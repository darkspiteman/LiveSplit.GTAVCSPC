// GTA Vice City Stories, 20th Anniversary Edition (Windows x64, December 2026).
// Read just the PE headers until LiveSplit selects a matching memory layout.
// TimeDateStamp and SizeOfImage are at PE + 8 and PE + 0x50 respectively.
state("gta_vcs")
{
    int peOffset           : 0x3C;
    ushort originalMachine : 0x124;
    int originalStamp      : 0x128;
    int originalSize       : 0x170;
    ushort fix2Machine     : 0x11C;
    int fix2Stamp          : 0x120;
    int fix2Size           : 0x168;
}

state("gta_vcs", "20th Anniversary PC (14.12.2026)")
{
    int build        : 0x128;
    int imageSize    : 0x170;
    int mainSize     : 0xE49724;
    uint clockMs     : 0xF2782C;

    // ScriptSpace + mainSize. A mission starts with NAME, or with
    // REGISTER_MISSION_GIVEN followed by NAME / LOAD_MISSION_TEXT.
    ushort opcode    : 0xE29273;
    string8 name3    : 0xE29276;
    string8 name5    : 0xE29278;

    int attempts     : 0xE6DFF0;
    int passed       : 0xE6DFF4;
    string8 last     : 0xE6DFF8;
    int passTime     : 0xE4973C;
    int attacksWon   : 0xE6E2F8;

    int balloons     : 0xF36A88;
    int jumps        : 0xE6DFE0;
    int rampages     : 0xE6DEE8;
}

state("gta_vcs", "Fast Fix 2 x64")
{
    int build        : 0x120;
    int imageSize    : 0x168;
    int mainSize     : 0x198212C;
    uint clockMs     : 0x1A9F320;

    // ScriptSpace (0x19251A0) + mainSize (0x3CAE3).
    ushort opcode    : 0x1961C83;
    string8 name3    : 0x1961C86;
    string8 name5    : 0x1961C88;

    int attempts     : 0x19C0930;
    int passed       : 0x19C0934;
    string8 last     : 0x19C0938;
    int passTime     : 0x1982144;
    int attacksWon   : 0x19C0C38;

    int balloons     : 0x1AB13E8;
    int jumps        : 0x19C0920;
    int rampages     : 0x19C0828;
}

startup
{
    bool ru = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
    settings.Add("story", true, (ru ? "Сюжетные миссии" : "Story missions"));
    settings.Add("empires", true, (ru ? "Захваты бизнесов в маршруте NMG (62 сегмента)" : "Empire takeovers in NMG (62 segments)"), "story");
    settings.SetToolTip("empires", (ru ? "Сегменты 31, 33 и 35. В остальных местах захваты игнорируются." : "Only segments 31, 33 and 35 respond to takeovers."));
    settings.Add("strict", false, (ru ? "Проверять порядок миссий в маршруте 59 / 62" : "Match the mission order of the 59 / 62 route"), "story");
    settings.Add("begins", false, (ru ? "Сплит при старте следующей миссии (только маршрут 59)" : "Split on the next mission start (Story 59 only)"), "story");
    settings.SetToolTip("begins", (ru ? "Первый сплит при начале Cleaning House. Финальный сплит при прохождении Last Stand." : "First split when Cleaning House begins. Finish when Last Stand is complete."));
    settings.Add("balloons", false, (ru ? "Красные шары" : "Red balloons"));
    settings.Add("tens", false, (ru ? "Каждые 10 шаров и последний (99)" : "Every 10 balloons and the last one (99)"), "balloons");
    settings.Add("jumps", false, (ru ? "Уникальные прыжки" : "Unique stunt jumps"));
    settings.Add("rampages", false, "Rampages");

    // GXT keys passed to the common mission-success routine in main.scm.
    string route = "JER_A01 JER_A02 JER_A03 PHI_A01 MAR_A01 MAR_A02 PHI_A02 LOU_A01 MAR_A03 MAR_A04 "
        + "LOU_A02 PHI_A03 MAR_A05 PHI_A04 LOU_A03 LOU_A04 LAN_B01 LOU_B01 LAN_B02 UMB_B01 "
        + "UMB_B02 UMB_B03 UMB_B04 LOU_B02 BRY_B01 LAN_B04 BRY_B03 BRY_B04 LAN_B05 LAN_B06 "
        + "LAN_C01 LAN_C03 MEN_C01 MEN_C02 REN_C01 LAN_C04 MEN_C03 REN_C02 REN_C03 GON_C02 "
        + "GON_C03 LAN_C05 REN_C04 LAN_C06 LAN_C07 REN_C05 MEN_C05 DIA_C01 DIA_C02 GON_C04 "
        + "MEN_C06 LAN_C08 LAN_C09 DIA_C03 REN_C06 REN_C07 LAN_C10 DIA_C04 DIA_C05";
    vars.route = route.Split(' ');
    var nmg = new List<string>((string[])vars.route);
    nmg.Insert(30, "BUILD");
    nmg.Insert(32, "BUILD");
    nmg.Insert(34, "BUILD");
    vars.nmg = nmg.ToArray();

    var names = new Dictionary<string, string>();
    foreach (string key in (string[])vars.route)
    {
        string name = key[5] == '0' ? key.Remove(5, 1) : key;
        names.Add(name, key);
    }
    // The port uses these two thread names instead of the mission text key.
    names.Add("RENC7", "REN_C07");
    names.Add("TEMP1", "DIA_C01");
    vars.names = names;
    vars.seen = new List<string>();

    // The settings tree is built from the open .lss, including custom routes.
    // Recognize game titles and the three takeover splits in the NMG template.
    string titles =
          "Soldier|Cleaning House|Conduct Unbecoming|Cholo Victory|Shakedown"
        + "|Fear the Repo|Boomshine Blowout|When Funday Comes|Waking Up the Neighbors|O, Brothel, Where Art Thou?"
        + "|Takin' Out the White-Trash|Truck Stop|Got Protection?|Marked Men|D.I.V.O.R.C.E."
        + "|To Victor, the Spoils|Jive Drive|Hose the Hoes|The Audition|Nice Package"
        + "|Balls|Papi Don't Screech|Havana Good Time|Robbing the Cradle|Money for Nothing"
        + "|Caught as an Act|Leap and Bound|The Bum Deal|Snitch Hitch|From Zero to Hero"
        + "|Brawn of the Dead|Blitzkrieg|The Mugshot Longshot|Hostile Takeover|Accidents Will Happen"
        + "|Turn on, Tune in, Bug out|Unfriendly Competition|The Colonel's Coke|Kill Phil|Home's on the Range"
        + "|Purple Haze|Taking the Fall|Say Cheese|White Lies|Where it Hurts Most"
        + "|Kill Phil: Part 2|High Wire|Steal the Deal|The Exchange|Farewell To Arms"
        + "|Burning Bridges|Blitzkrieg Strikes Again|Lost and Found|Domo Arigato Domestoboto|So Long Schlong"
        + "|In The Air Tonight|Light My Pyre|Over the Top|Last Stand";
    string[] canonical = titles.Split('|');
    string[] ids = (string[])vars.route;
    var codes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < ids.Length; i++)
        codes[canonical[i]] = ids[i];
    codes["Takeover 1 - Hospital"] = "BUILD";
    codes["Takeover 2 - Weapon shop"] = "BUILD";
    codes["Takeover 3 - Clothing store"] = "BUILD";

    settings.Add("individual", false, (ru ? "Свой маршрут (вместо общих настроек)" : "Custom route (overrides the settings above)"));
    settings.SetToolTip("individual", (ru ? "Отметьте автоматические сегменты. Снимите галочку у ручных. Сохраните макет через Save Layout As." : "Check automatic segments and uncheck manual ones. Use Save Layout As to keep your selections."));
    settings.Add("matchNames", true, (ru ? "Проверять названия миссий" : "Match mission names"), "individual");
    settings.SetToolTip("matchNames", (ru ? "Для своих названий укажите код в начале, например [JER_A01] Старт. При автопропуске известная миссия всегда проверяется." : "Prefix a custom label with a mission ID, e.g. [JER_A01] Start. Skipping always checks known mission names."));

    var rows = new Dictionary<string, List<string>>();
    var targets = new Dictionary<string, string>();
    for (int i = 0; timer.Run != null && i < timer.Run.Count; i++)
    {
        string label = (timer.Run[i].Name ?? "").Trim();
        if (!rows.ContainsKey(label))
            rows[label] = new List<string>();
        // A change in the split order must not transfer a rule to another split.
        string row = "vcs_" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(label))
            + "_" + rows[label].Count;
        rows[label].Add(row);
        string target;
        if (!codes.TryGetValue(label, out target))
            target = "";
        if (label.Length >= 9 && label[0] == '[' && label[8] == ']')
        {
            string tag = label.Substring(1, 7).ToUpperInvariant();
            if (Array.IndexOf(ids, tag) >= 0)
                target = tag;
        }
        bool capture = target == "BUILD";
        targets[row] = capture ? "" : target;
        string description = targets[row] == "" ? (ru ? "любая сюжетная миссия" : "any story mission")
            : canonical[Array.IndexOf(ids, target)] + " [" + target + "]";
        settings.Add(row, target != "", (i + 1).ToString("00") + " · " + label, "individual");
        settings.SetToolTip(row, (ru ? "Снимите галочку для ручного сплита. Если оба условия ниже выключены, сработает " : "Uncheck to split manually. With both suboptions off, split on ") + description + ".");
        settings.Add(row + "_attack", capture, (ru ? "Захват бизнеса" : "Empire takeover"), row);
        settings.SetToolTip(row + "_attack", (ru ? "Сплит при успешной атаке на бизнес. Покупки и защита не учитываются." : "Split on a successful attack. Purchases and defenses do not count."));
        if (i + 1 < timer.Run.Count)
        {
            settings.Add(row + "_skip", false, (ru ? "Пропустить при следующей миссии" : "Skip on next mission"), row);
            settings.SetToolTip(row + "_skip", (ru ? "Оставить эту строку без времени и засчитать следующую миссию. До неё возможен ручной сплит или выбранный захват." : "Leave this segment blank and time the next mission. You can still split manually or complete a selected takeover."));
        }
    }
    vars.targets = targets;
    vars.rowAt = new Func<LiveSplitState, int, string>((state, position) =>
    {
        string label = (state.Run[position].Name ?? "").Trim();
        List<string> matches;
        if (!rows.TryGetValue(label, out matches))
            return null;
        int occurrence = 0;
        for (int k = 0; k < position; k++)
            if ((state.Run[k].Name ?? "").Trim() == label)
                occurrence++;
        return occurrence < matches.Count ? matches[occurrence] : null;
    });
    vars.skipper = new TimerModel();
}

init
{
    if (current.peOffset == 0x118 && current.fix2Machine == 0x8664
        && current.fix2Stamp == 0x6B2233C4 && current.fix2Size == 0x2609000)
        version = "Fast Fix 2 x64";
    else if (current.peOffset == 0x120 && current.originalMachine == 0x8664
        && current.originalStamp == 0x6B1F8DAC && current.originalSize == 0x186A000)
        version = "20th Anniversary PC (14.12.2026)";
    else
        version = "Unsupported gta_vcs.exe";
}

update
{
    // An unsupported process stays on the header-only state.
    bool matched = (version == "Fast Fix 2 x64"
            && current.build == 0x6B2233C4 && current.imageSize == 0x2609000)
        || (version == "20th Anniversary PC (14.12.2026)"
            && current.build == 0x6B1F8DAC && current.imageSize == 0x186A000);
    if (!matched || current.mainSize != 0x3CAE3)
        return false;

    // On restart the clock resets while the previous JER_A1 is still in memory.
    // Wait for the first registered attempt and the new Soldier script together.
    vars.newGame = current.attempts == 1 && current.passed == 0
        && current.passTime == -1 && current.opcode == 0x1EA && current.name5 == "JER_A1"
        && (old.attempts != 1 || old.name5 != "JER_A1" || old.opcode != 0x1EA);
}

start
{
    return vars.newGame;
}

reset
{
    // When Reset is enabled, starting a fresh game also restarts a running timer.
    return vars.newGame;
}

onStart
{
    vars.seen.Clear();
}

split
{
    if (timer.CurrentPhase != TimerPhase.Running || old.mainSize != current.mainSize)
        return false;

    bool passed = current.passed == old.passed + 1 && current.passTime != -1
        && current.passTime != old.passTime;
    // Opcode 050A follows EM_PASS in BUILD. Story awards, losses, buying
    // a business and restoring the number of owned sites are not victories.
    bool attack = current.attacksWon == old.attacksWon + 1
        && current.opcode == 0x238 && current.name3 == "BUILD";

    if (settings["individual"])
    {
        // ASL still calls split when the standard Split checkbox is off.
        // Never call SkipSplit in that case, or on unrelated game events.
        if (!settings.SplitEnabled || (!passed && !attack))
            return false;
        string mission = current.last;
        bool validPass = passed && !String.IsNullOrEmpty(mission)
            && Array.IndexOf((string[])vars.route, mission) >= 0 && !vars.seen.Contains(mission);
        int index = timer.CurrentSplitIndex;
        if (index < 0 || index >= timer.Run.Count)
            return false;

        // Validate the entire chain before advancing anything. A manual row,
        // a required attack or the end of the run stops the look-ahead.
        int next = index;
        while (next < timer.Run.Count)
        {
            string row = vars.rowAt(timer, next);
            if (row == null || !settings[row])
                return false;
            bool capture = settings[row + "_attack"];
            if (capture && next == index && attack)
                return true;
            if (!validPass)
                return false;
            if (settings.ContainsKey(row + "_skip") && settings[row + "_skip"])
            {
                next++;
                continue;
            }
            if (capture)
                return false;
            string expected = vars.targets[row];
            if (expected != "" && (settings["matchNames"] || next != index) && expected != mission)
                return false;

            if (next != index)
            {
                TimerModel model = vars.skipper;
                if (model.CurrentState != timer)
                    model.CurrentState = timer;
                for (int k = index; k < next; k++)
                {
                    model.SkipSplit();
                    if (timer.CurrentSplitIndex != k + 1)
                        return false;
                }
            }
            vars.seen.Add(mission);
            return true;
        }
        return false;
    }

    if (settings["story"])
    {
        int index = timer.CurrentSplitIndex;
        int count = timer.Run.Count;
        string[] route = count == 62 ? (string[])vars.nmg : (string[])vars.route;
        bool known = count == route.Length && index >= 0 && index < count;
        bool empire = known && count == 62 && settings["empires"] && route[index] == "BUILD";

        if (empire)
            return attack;

        string mission = "";
        bool begins = count == 59 && settings["begins"];
        bool entering = false;
        // The game restores the name of the last mission from a save, but
        // only a new pass updates the counter and records the pass timestamp.
        if (passed && (!begins || current.last == "DIA_C05"))
        {
            mission = current.last;
        }
        else if (begins && current.attempts == old.attempts + 1)
        {
            string name = current.opcode == 0x1EA ? current.name5 : current.name3;
            if (!String.IsNullOrEmpty(name) && name != "JER_A1" && vars.names.ContainsKey(name))
            {
                mission = vars.names[name];
                entering = true;
            }
        }

        if (!String.IsNullOrEmpty(mission) && Array.IndexOf((string[])vars.route, mission) >= 0)
        {
            // In start mode Last Stand has two events, entry and completion.
            if (known && index == count - 1 && (mission != "DIA_C05" || entering))
                return false;
            if (known && settings["strict"] && (mission != route[index + (entering ? 1 : 0)]
                || (begins && index < count - 1 && !entering)))
                return false;
            string key = entering ? "start " + mission : mission;
            if (vars.seen.Contains(key))
                return false;
            vars.seen.Add(key);
            return true;
        }
    }

    if (current.attempts != old.attempts || current.clockMs < old.clockMs)
        return false;
    if (settings["balloons"] && current.balloons == old.balloons + 1
        && current.balloons <= 99 && (!settings["tens"] || current.balloons % 10 == 0 || current.balloons == 99))
        return true;
    if (settings["jumps"] && current.jumps == old.jumps + 1 && current.jumps <= 36)
        return true;
    if (settings["rampages"] && current.rampages == old.rampages + 1 && current.rampages <= 35)
        return true;
    return false;
}
