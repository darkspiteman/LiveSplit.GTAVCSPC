// Offline ASL test for the .NET Framework version of LiveSplit.
// Only the "old" and "current" observations are synthetic.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using LiveSplit.ASL;
using LiveSplit.ComponentUtil;
using LiveSplit.Model;
using LiveSplit.Model.Comparisons;
using LiveSplit.Model.RunFactories;

public static class Replay
{
    static ASLScript script;
    static ASLSettings settings;
    static LiveSplitState state;
    static TimerModel timer;
    static string project;
    static string source;
    static string[][] missions;
    static string version = "";
    static string profile;
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [STAThread]
    public static int Main(string[] args)
    {
        project = args[1];
        profile = args[2];
        AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            foreach (string dir in new[] { args[0], Path.Combine(args[0], "Components") })
            {
                string path = Path.Combine(dir, name);
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        try
        {
            RunTests();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }

    static object Field(object obj, string name)
    {
        return obj.GetType().GetField(name, Members).GetValue(obj);
    }

    // Invoke LiveSplit's compiled ASL actions without attaching to a process.
    static bool Call(string name, ExpandoObject old, ExpandoObject cur)
    {
        var method = (ASLMethod)Field(Field(script, "_methods"), name);
        var fn = typeof(ASLMethod).GetMethod("Call", Members);
        var args = new object[] {state, script.Vars, version, 60.0, Field(settings, "Reader"), old, cur, null};
        var result = fn.Invoke(method, args);
        if (name == "init") version = (string)args[2];
        return result == null ? name == "update" : (bool)result;
    }

    static ExpandoObject Probe(ASLState descriptor, byte[] header)
    {
        var fields = new ExpandoObject();
        foreach (var def in descriptor.ValueDefinitions)
        {
            int offset = (int)Field(def.Pointer, "_base");
            object value;
            if (def.Type == "ushort") value = BitConverter.ToUInt16(header, offset);
            else if (def.Type == "int") value = BitConverter.ToInt32(header, offset);
            else throw new Exception("Unexpected header field " + def.Identifier);
            ((IDictionary<string, object>)fields).Add(def.Identifier, value);
        }
        return fields;
    }

    static Dictionary<string, int> Addresses()
    {
        return File.ReadAllLines("addresses.txt").Select(s => s.Split(' '))
            .ToDictionary(a => a[0], a => Int32.Parse(a[1]));
    }

    static void CheckBuild(byte[] header)
    {
        var all = (Dictionary<string, List<ASLState>>)Field(script, "_states");
        var states = all["gta_vcs"];
        var probe = states.Single(s => s.GameVersion == "");
        var pe = BitConverter.ToInt32(header, 0x3C);
        string expected = profile == "fix2" ? "Fast Fix 2 x64" : "20th Anniversary PC (14.12.2026)";
        foreach (int i in new[] {0x3C, pe + 4, pe + 8, pe + 0x50})
        {
            var bad = (byte[])header.Clone();
            bad[i] ^= 1;
            var rejected = Probe(probe, bad);
            Call("init", rejected, rejected);
            Check(version == "Unsupported gta_vcs.exe" && !Call("update", rejected, rejected),
                "Unknown PE header accepted at " + i);
        }
        var input = Probe(probe, header);
        Call("init", input, input);
        Check(version == expected, "Wrong selected version: " + version);
        var layout = states.Single(s => s.GameVersion == version);
        var addresses = Addresses();
        Check(layout.ValueDefinitions.Count == addresses.Count, "Incomplete layout");
        foreach (var def in layout.ValueDefinitions)
        {
            string field = def.Identifier;
            string type = field == "clockMs" ? "uint" : field == "opcode" ? "ushort"
                : field == "name3" || field == "name5" || field == "last" ? "string8" : "int";
            Check(def.Type == type && (int)Field(def.Pointer, "_base") == addresses[field],
                  "Bad field " + version + " / " + field);
        }
        Console.WriteLine("OK - {0}: actual PE header, {1} ASL fields and rejected variants",
            version, addresses.Count);
    }

    // Exercise LiveSplit's own DoInit, state switch, memory reads and timer
    // events against a private managed array in this test process.
    static void CheckConnection(byte[] header)
    {
        LoadRun(true);
        var engine = ASLParser.Parse(source);
        engine.RunStartup(state);
        var all = (Dictionary<string, List<ASLState>>)Field(engine, "_states");
        var states = all["gta_vcs"];
        var offsets = Addresses();
        var image = new byte[BitConverter.ToInt32(header, offsets["imageSize"])];
        header.CopyTo(image, 0);
        var buffer = GCHandle.Alloc(image, GCHandleType.Pinned);
        try
        {
            foreach (var layout in states)
                foreach (var def in layout.ValueDefinitions)
                {
                    int rva = (int)Field(def.Pointer, "_base");
                    def.Pointer = new DeepPointer(IntPtr.Add(buffer.AddrOfPinnedObject(), rva));
                }
            using (var self = Process.GetCurrentProcess())
            {
                all[self.ProcessName] = states;
                typeof(ASLScript).GetField("_game", Members).SetValue(engine, self);
                typeof(ASLScript).GetField("_timer", Members).SetValue(engine, timer);
                typeof(ASLScript).GetProperty("State", Members).SetValue(engine,
                    states.Single(s => s.GameVersion == ""), null);
                engine.Update(state);
                Check(engine.State.GameVersion == version, "LiveSplit selected the wrong state");
                engine.Update(state);
                Check(state.CurrentPhase == TimerPhase.NotRunning, "Started in menu");
                BitConverter.GetBytes(0x3CAE3).CopyTo(image, offsets["mainSize"]);
                BitConverter.GetBytes(-1).CopyTo(image, offsets["passTime"]);
                BitConverter.GetBytes((ushort)0x1EA).CopyTo(image, offsets["opcode"]);
                Encoding.ASCII.GetBytes("JER_A1").CopyTo(image, offsets["name5"]);
                BitConverter.GetBytes(1).CopyTo(image, offsets["attempts"]);
                BitConverter.GetBytes(35u).CopyTo(image, offsets["clockMs"]);
                engine.Update(state);
                Check(state.CurrentPhase == TimerPhase.Running && state.CurrentSplitIndex == 0,
                    "LiveSplit missed Soldier");
                Encoding.ASCII.GetBytes("JER_A01").CopyTo(image, offsets["last"]);
                BitConverter.GetBytes(1).CopyTo(image, offsets["passed"]);
                BitConverter.GetBytes(92000).CopyTo(image, offsets["passTime"]);
                engine.Update(state);
                engine.Update(state);
                Check(state.CurrentSplitIndex == 1 && state.CurrentSplit.Name == "Cleaning House",
                    "LiveSplit missed or duplicated the first split");
                Console.WriteLine("OK - LiveSplit selected {0}, started and split once", engine.State.GameVersion);
            }
        }
        finally { buffer.Free(); }
    }

    static ExpandoObject Copy(ExpandoObject src)
    {
        var dst = new ExpandoObject();
        foreach (var kv in (IDictionary<string, object>)src)
            ((IDictionary<string, object>)dst).Add(kv);
        return dst;
    }

    static void LoadRun(bool nmg)
    {
        string file = Path.Combine(project, nmg ? "GTA VCS PC - NMG 62.lss" : "GTA VCS PC - Story 59.lss");
        IRun run;
        using (var stream = File.OpenRead(file))
            run = new StandardFormatsRunFactory(stream, file).Create(new StandardComparisonGeneratorsFactory());
        Check(String.IsNullOrEmpty(run.LayoutPath), "A public split template must not link to a local path");
        state = new LiveSplitState(run, null, new LiveSplit.UI.Layout(),
            new LiveSplit.Options.LayoutSettings(), new LiveSplit.Options.Settings());
        timer = new TimerModel {CurrentState = state};
    }

    static void RunTests()
    {
        LoadRun(true);
        source = File.ReadAllText(Path.Combine(project, "LiveSplit.GTAVCSPC.asl"));
        script = ASLParser.Parse(source);
        settings = script.RunStartup(state);
        missions = File.ReadAllLines("events.txt").Select(l => l.Split(' ')).ToArray();
        var header = File.ReadAllBytes("header.bin");
        CheckBuild(header);
        int pe = BitConverter.ToInt32(header, 0x3C);
        dynamic menu = new ExpandoObject();
        menu.build = BitConverter.ToInt32(header, pe + 8);
        menu.imageSize = BitConverter.ToInt32(header, pe + 0x50);
        menu.mainSize = 0;
        menu.name3 = menu.name5 = menu.last = "";
        menu.opcode = (ushort)0;
        menu.clockMs = 0u;
        menu.attempts = menu.passed = menu.attacksWon = 0;
        menu.balloons = menu.rampages = menu.jumps = 0;
        menu.passTime = -1;
        Check(!Call("update", menu, menu), "Main menu");
        dynamic first = Copy(menu);
        first.mainSize = 0x3CAE3;
        first.name5 = "JER_A1";
        first.opcode = (ushort)0x1EA;
        first.attempts = 1;
        first.clockMs = 78u;
        CheckSoldierRestart(first);
        dynamic bad = Copy(first);
        bad.build++;
        Check(!Call("update", menu, bad), "Unknown build");
        bad = Copy(first);
        bad.mainSize++;
        Check(!Call("update", menu, bad), "Wrong script size");
        for (int scenario = 0; scenario < 5; scenario++)
        {
            bool nmg = scenario < 2;
            bool starts = scenario == 4;
            if (scenario != 0) LoadRun(nmg);
            settings.Settings["strict"].Value = scenario % 2 == 1 || starts;
            settings.Settings["begins"].Value = starts;
            Check(Call("update", menu, first) && Call("start", menu, first), "New game");
            timer.Start();
            if (scenario != 0) Call("onStart", menu, first);
            Check(state.CurrentPhase == TimerPhase.Running, "Timer did not start");
            Check(Call("update", first, first) && !Call("start", first, first), "Hot attach");
            if (scenario == 0) NegativeChecks(first);
            Route(first, nmg, starts);
        }
        LoadRun(false);
        timer.Start();
        settings.Settings["story"].Value = false;
        settings.Settings["balloons"].Value = true;
        settings.Settings["tens"].Value = true;
        settings.Settings["jumps"].Value = true;
        settings.Settings["rampages"].Value = true;
        dynamic prev = Copy(first);
        for (int i = 1; i <= 99; i++)
        {
            dynamic next = Copy(prev);
            next.balloons = i;
            Check(Call("split", prev, next) == (i % 10 == 0 || i == 99), "Balloon " + i);
            prev = next;
        }
        dynamic extra = Copy(first);
        extra.jumps = 1;
        Check(Call("split", first, extra), "Jump");
        extra.jumps = 0;
        extra.rampages = 1;
        Check(Call("split", first, extra), "Rampage");
        Console.WriteLine("OK - menu, version, reload, retries, empire filters and optional events");
        CheckIndividual(first);
        CheckConnection(header);
    }

    static string Row(int i)
    {
        return ((dynamic)script.Vars).rowAt(state, i);
    }

    static void CustomStart()
    {
        script = ASLParser.Parse(source);
        settings = script.RunStartup(state);
        Check(!settings.Settings["individual"].Value, "Individual mode must be opt-in");
        settings.Settings["individual"].Value = true;
        timer.Start();
    }

    static ExpandoObject Pass(dynamic before, string key)
    {
        dynamic after = Copy(before);
        after.passed++;
        after.passTime += 5000;
        after.last = key;
        after.clockMs += 5000u;
        return after;
    }

    static void CheckIndividual(dynamic first)
    {
        foreach (bool nmg in new[] {true, false})
        {
            LoadRun(nmg);
            CustomStart();
            for (int i = 0; i < state.Run.Count; i++)
                Check(settings.Settings[Row(i)].Value, "Unrecognized split " + state.Run[i].Name);
            Route(first, nmg, false);
        }

        LoadRun(true);
        CustomStart();
        int skips = 0;
        state.OnSkipSplit += (s, e) => { skips++; };
        for (int i = 0; i < 30; i++) timer.SkipSplit();
        skips = 0;
        settings.Settings[Row(30) + "_skip"].Value = true;
        dynamic next = Pass(first, "LAN_C01");
        Check(!Call("split", first, Pass(first, "PHI_A01")), "Skipped on unrelated mission");
        settings.BasicSettings["split"].Value = false;
        Check(!Call("split", first, next), "Split disabled");
        settings.BasicSettings["split"].Value = true;
        timer.Pause();
        Check(!Call("split", first, next), "Paused");
        timer.Pause();
        Check(state.CurrentSplitIndex == 30 && skips == 0, "Skip before validation");
        Check(Call("split", first, next), "NMG: missed Brawn of the Dead");
        timer.Split();
        Check(state.CurrentSplitIndex == 32 && skips == 1, "NMG: expected one skip, one split");
        Check(!state.Run[30].SplitTime.RealTime.HasValue && state.Run[31].SplitTime.RealTime.HasValue,
            "NMG: incorrect split time placement");
        Check(!Call("split", first, next), "Duplicate after skip");
        settings.Settings[Row(32)].Value = false;
        dynamic attack = Copy(next);
        attack.attacksWon++;
        attack.opcode = (ushort)0x238;
        attack.name3 = "BUILD";
        Check(!Call("split", next, attack), "Disabled row accepted an attack");
        Check(!Call("split", next, Pass(next, "LAN_C03")), "Manual row skipped itself");
        timer.Split();
        dynamic blitz = Pass(attack, "LAN_C03");
        Check(Call("split", attack, blitz), "Mission after a manual split");
        timer.Split();
        settings.Settings[Row(34) + "_skip"].Value = true;
        dynamic won = Copy(blitz);
        won.attacksWon++;
        Check(Call("split", blitz, won), "Optional business victory");
        timer.Split();
        Check(skips == 1 && state.CurrentSplitIndex == 35, "Optional business was skipped");

        // A short, reordered route with two extra rows bearing the same name.
        LoadRun(false);
        state.Run.Clear();
        foreach (var label in new[] {"First", "Checkpoint", "Checkpoint", "[JER_A02] Custom", "Soldier"})
            state.Run.Add(new Segment(label));
        CustomStart();
        Check(Row(1) != Row(2), "Duplicate setting IDs");
        Check(!settings.Settings[Row(0)].Value, "Unknown labels should default to manual");
        Check(!settings.Settings.ContainsKey(Row(4) + "_skip"), "Last row can be skipped");
        settings.Settings[Row(0)].Value = true;
        settings.Settings[Row(0) + "_attack"].Value = true;
        Check(!Call("split", first, next), "Required business skipped on mission");
        Check(Call("split", first, attack), "Custom business missed");
        timer.Split();
        var id = Row(1);
        settings.Settings[id].Value = true;
        settings.Settings[id + "_skip"].Value = true;
        dynamic cleaning = Pass(attack, "JER_A02");
        Check(!Call("split", attack, cleaning) && state.CurrentSplitIndex == 1, "Skipped into a manual row");
        settings.Settings[Row(2)].Value = true;
        settings.Settings[Row(2) + "_skip"].Value = true;
        Check(!Call("split", attack, Pass(attack, "LAN_C01")) && state.CurrentSplitIndex == 1,
            "Ignored custom mission tag");
        Check(Call("split", attack, cleaning), "Two optional extras before tagged mission");
        timer.Split();
        Check(state.CurrentSplitIndex == 4 && !state.Run[1].SplitTime.RealTime.HasValue
            && !state.Run[2].SplitTime.RealTime.HasValue && state.Run[3].SplitTime.RealTime.HasValue,
            "Custom route: wrong segment received time");
        Check(Call("split", cleaning, Pass(cleaning, "JER_A01")), "Custom last mission");
        timer.Split();
        Check(state.CurrentPhase == TimerPhase.Ended, "Custom finish");
        Console.WriteLine("OK - individual settings, manual, captures, optional skips, duplicates, custom finish");
        CheckLayoutSettings();
        CheckAutoSkipPreset(first);
    }

    static void CheckAutoSkipPreset(dynamic cur)
    {
        LoadRun(true);
        script = ASLParser.Parse(source);
        settings = script.RunStartup(state);
        var doc = new XmlDocument();
        doc.Load(Path.Combine(project, "GTA VCS PC - NMG AutoSkip.lsl"));
        using (var panel = new LiveSplit.UI.Components.ComponentSettings())
        {
            panel.SetSettings(doc.SelectSingleNode("//Component[Path='LiveSplit.ScriptableAutoSplit.dll']/Settings"));
            panel.SetASLSettings(settings);
            Check(settings.Settings["individual"].Value, "AutoSkip preset inactive");
            timer.Start();
            int skipped = 0;
            state.OnSkipSplit += (s, e) => { skipped++; };
            foreach (var mission in missions)
            {
                var next = Pass(cur, mission[0]);
                Check(Call("update", cur, next) && Call("split", cur, next), "Preset: missed " + mission[0]);
                timer.Split();
                cur = next;
            }
            Check(state.CurrentPhase == TimerPhase.Ended && skipped == 3, "AutoSkip preset finish");
            for (int i = 0; i < state.Run.Count; i++)
                Check(state.Run[i].SplitTime.RealTime.HasValue == (i != 30 && i != 32 && i != 34),
                    "AutoSkip preset: incorrect time at " + (i + 1));
        }
        Console.WriteLine("OK - NMG AutoSkip preset, 59 timed missions, blanks at 31/33/35, finished");
    }

    static void CheckLayoutSettings()
    {
        LoadRun(true);
        script = ASLParser.Parse(source);
        settings = script.RunStartup(state);
        string hospital = Row(30);
        string shop = Row(32);
        var doc = new XmlDocument();
        doc.Load(Path.Combine(project, "GTA VCS PC.lsl"));
        XmlNode saved;
        using (var panel = new LiveSplit.UI.Components.ComponentSettings())
        {
            panel.SetSettings(doc.SelectSingleNode("//Component[Path='LiveSplit.ScriptableAutoSplit.dll']/Settings"));
            panel.SetASLSettings(settings);
            var tree = (TreeView)Field(panel, "treeCustomSettings");
            var group = tree.Nodes.Cast<TreeNode>().Single(n => ((ASLSetting)n.Tag).Id == "individual");
            Check(!group.Checked && group.Nodes.Count == 63, "Missing segment controls");
            group.Checked = true;
            var node = group.Nodes.Cast<TreeNode>().Single(n => ((ASLSetting)n.Tag).Id == hospital);
            Check(node.Nodes[0].Checked && !node.Nodes[1].Checked, "Default capture settings");
            node.Nodes[1].Checked = true;
            group.Nodes.Cast<TreeNode>().Single(n => ((ASLSetting)n.Tag).Id == shop).Checked = false;
            saved = panel.GetSettings(new XmlDocument());
        }
        string temp = state.Run[30].Name;
        state.Run[30].Name = state.Run[32].Name;
        state.Run[32].Name = temp;
        script = ASLParser.Parse(source);
        settings = script.RunStartup(state);
        using (var panel = new LiveSplit.UI.Components.ComponentSettings())
        {
            panel.SetSettings(saved);
            panel.SetASLSettings(settings);
            Check(settings.Settings["individual"].Value, "Individual setting not persisted");
            Check(Row(32) == hospital && settings.Settings[Row(32) + "_skip"].Value, "Lost optional row");
            Check(Row(30) == shop && !settings.Settings[Row(30)].Value, "Lost manual row");
        }
        Console.WriteLine("OK - LiveSplit settings UI, layout XML round trip and reordered rows");
    }

    static void CheckSoldierRestart(dynamic first)
    {
        // Recorded restart while Soldier was active. After the
        // clock reset the script header and attempt counter were still old.
        dynamic previous = Copy(first);
        previous.clockMs = 60000u;
        dynamic stale = Copy(previous);
        stale.clockMs = 0u;
        dynamic cleared = Copy(stale);
        cleared.clockMs = 2u;
        cleared.name5 = "";
        cleared.opcode = (ushort)0;
        cleared.attempts = 0;
        dynamic init = Copy(cleared);
        init.clockMs = 35u;
        init.opcode = (ushort)0x238;
        init.name3 = "INITPU";
        dynamic soldier = Copy(first);
        soldier.clockMs = 35u;

        CheckStartSignal(previous, stale, false, "clock reset with stale JER_A1");
        CheckStartSignal(stale, stale, false, "loading");
        CheckStartSignal(stale, cleared, false, "cleared script buffer");
        CheckStartSignal(cleared, init, false, "INITPU");
        CheckStartSignal(init, soldier, true, "Soldier initialization");
        CheckStartSignal(soldier, soldier, false, "duplicate start");
        CheckStartSignal(cleared, soldier, true, "skipped INITPU");
        CheckStartSignal(stale, init, false, "skipped clear");
        CheckStartSignal(init, soldier, true, "Soldier after skipped clear");
        CheckStartSignal(previous, first, false, "clock rollback alone");
        Console.WriteLine("OK - Soldier restart: stale mission ignored, first initialized attempt accepted");
    }

    static void CheckStartSignal(ExpandoObject old, ExpandoObject cur, bool expected, string label)
    {
        Check(Call("update", old, cur), "Update: " + label);
        Check(Call("start", old, cur) == expected, "Start: " + label);
        Check(Call("reset", old, cur) == expected, "Reset: " + label);
    }

    static void NegativeChecks(dynamic first)
    {
        dynamic load = Copy(first);
        load.last = "JER_A01";
        load.attempts = 3;
        Check(!Call("split", first, load), "Restored mission key");
        load.passed = 1;
        Check(!Call("split", first, load), "Pass without timestamp");
        load.passed = 2;
        load.passTime = 5000;
        Check(!Call("split", first, load), "Counter jump");
        dynamic retry = Copy(first);
        retry.attempts++;
        Check(!Call("split", first, retry), "Retry");
        retry.attacksWon++;
        retry.opcode = (ushort)0x238;
        retry.name3 = "BUILD";
        Check(!Call("split", first, retry), "Off-route takeover");
    }

    static void Route(dynamic cur, bool nmg, bool starts)
    {
        int j = 0;
        for (int i = 0; i < state.Run.Count; i++)
        {
            dynamic next = Copy(cur);
            bool attack = nmg && (i == 30 || i == 32 || i == 34);
            if (attack)
            {
                next.attacksWon++;
                Check(!Call("split", cur, next), "Wrong script at empire slot " + i);
                next.opcode = (ushort)0x238;
                next.name3 = "BUILD";
            }
            else
            {
                if (starts && i < 58)
                {
                    var fields = missions[j + 1];
                    next.attempts++;
                    next.opcode = UInt16.Parse(fields[1]);
                    next.name3 = next.opcode == 0x238 ? fields[2] : "";
                    next.name5 = next.opcode == 0x1EA ? fields[2] : "";
                }
                else
                {
                    next.opcode = (ushort)0;
                    next.passed++;
                    next.last = missions[j][0];
                    next.passTime = 1000 + i * 10000;
                }
                j++;
            }
            next.clockMs += 1000u;
            Check(Call("update", cur, next) && !Call("reset", cur, next), "Update " + i);
            Check(Call("split", cur, next), "Missed " + state.CurrentSplit.Name);
            Check(!Call("split", next, next), "Held event " + i);
            if (!attack) Check(!Call("split", cur, next), "Duplicate " + i);
            timer.Split();
            Check(state.CurrentSplitIndex == i + 1, "Timer index " + i);
            cur = next;
        }
        Check(j == 59 && state.CurrentPhase == TimerPhase.Ended, "Finish");
        Console.WriteLine("OK - {0} splits, strict={1}, starts={2}, individual={3}, phase={4}",
            state.CurrentSplitIndex, settings.Settings["strict"].Value, starts,
            settings.Settings["individual"].Value, state.CurrentPhase);
    }
}
