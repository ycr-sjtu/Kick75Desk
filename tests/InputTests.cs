using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;

namespace KickDesk
{
    internal static partial class Tests
    {
        static void LocalTests()
        {
            var single = new LocalRule(64, 0, 180, Sample());
            var repeat = new LocalRule(65, 1, 230, Sample());
            var press = new LocalRule(66, 2, 20, Sample());
            var rules = new List<LocalRule> { single, repeat, press };
            LocalRule.Check(rules);
            Reject(() => LocalRule.Check(new[] { single, single }), "duplicate local shortcut");
            Reject(() => new LocalRule(69, 1, 25, Sample()), "F12 reserved");
            Reject(() => new LocalRule(61, 2, 1, Sample()), "invalid interval");
            Reject(() => new LocalRule(61, 3, 100, Sample()), "invalid style");
            Reject(() => new LocalRule(61, 1, 100, new List<Stroke> { new Stroke(6, true, 30) }), "held key");
            var conflict =
                new LocalRule(67, 1, 200, new List<Stroke> { new Stroke(65, true, 10), new Stroke(65, false, 10) });
            Reject(() => LocalRule.Check(new[] { repeat, conflict }), "recursive hotkeys");
            var stream = new List<int>();
            var play = new Playback((k, down) => stream.Add(down ? k : -k));
            play.Start(single);
            Assert(play.Step() == 10 && play.Step() == 15 && play.Step() == 30 && play.Step() == -1 &&
                       play.Rule == null && play.Rounds == 1,
                   "single playback");
            Assert(stream.SequenceEqual(new[] { 224, 6, -6, -224 }), "modifier key order");
            stream.Clear();
            play.Start(repeat);
            for (int i = 0; i < 10000; i++)
            {
                play.Step();
                play.Step();
                play.Step();
                if (play.Step() != 230)
                    throw new Exception("gap");
            }
            Assert(play.Rounds == 10000 && stream.Count == 40000 && play.Rule == repeat,
                   "unbounded playback without expanding data");
            stream.Clear();
            play.Step();
            play.Step();
            play.Stop();
            play.Stop();
            Assert(stream.SequenceEqual(new[] { 224, 6, -6, -224 }) && play.Step() == -1, "stop while held");
            stream.Clear();
            play.Start(press);
            play.Step();
            play.Stop();
            Assert(stream.SequenceEqual(new[] { 224, -224 }) && play.Rounds == 0, "release held shortcut");
            var failed = new Playback((k, down) =>
                                      {
                                          if (k == 6 && down)
                                              throw new IOException();
                                          stream.Add(down ? k : -k);
                                      });
            stream.Clear();
            failed.Start(single);
            failed.Step();
            Reject(() => failed.Step(), "emission failed");
            Assert(stream.SequenceEqual(new[] { 224, -224 }) && failed.Rule == null, "release on output failure");
            var drag = new LocalRule(65, 1, 200,
                                     new List<Stroke> { new Stroke(209, true, 100), new Stroke(209, false, 30) });
            stream.Clear();
            play.Start(drag);
            play.Step();
            play.Stop();
            Assert(stream.SequenceEqual(new[] { 209, -209 }), "mouse button stop");
            Assert(NativeOutput.Vk(64) == 118 && NativeOutput.Vk(107) == 127 && NativeOutput.Vk(226) == 164 &&
                       NativeOutput.Vk(230) == 165,
                   "Win virtual keys");
            Assert(NativeOutput.Pack(209, true).payload.mouse.flags == 2 &&
                       NativeOutput.Pack(213, false).payload.mouse.data == 2 &&
                       NativeOutput.Pack(219, true).payload.mouse.data == -120,
                   "mouse codes");
            Assert(NativeOutput.Pack(228, false).payload.key.flags == 3 &&
                       NativeOutput.Pack(88, true).payload.key.flags == 1,
                   "extended keys");
            Assert(System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeOutput.Input)) ==
                       (IntPtr.Size == 8 ? 40 : 28),
                   "INPUT alignment");
            Assert(Mapping.Labels.Keys.Where(Macros.IsKey).All(k => NativeOutput.Vk(k) != 0 || k >= 209 && k <= 220),
                   "supported keyboard actions");
            var file = Path.Combine("build", "rule-" + Guid.NewGuid().ToString("N") + ".k75local");
            LocalFiles.Save(file, rules);
            var parsed = LocalFiles.Load(file);
            Assert(parsed.Count == 3 && parsed[1].Gap == 230 && parsed[2].Style == 2 && parsed[0].Events[1].Key == 6,
                   "local file roundtrip");
            File.WriteAllText(file, "[]");
            Reject(() => LocalFiles.Load(file), "empty ruleset");
            var live = Board.Read(new Fake { modeId = 1 });
            live.Factory = Offline.Factory();
            var snapshot = file + ".k75";
            live.Source.Save(snapshot, live.Version);
            var saved = Offline.Open(snapshot);
            var work = saved.Source.Copy();
            work.Set(4, 13, 12);
            work.Lights[18] = 47;
            live.Source.Lights[5] = 59;
            var candidate = Offline.Reconnect(saved, work, live);
            Assert(candidate.Get(4, 13) == 12 && candidate.Lights[18] == 47 && candidate.Lights[5] == 59 &&
                       work.Lights[5] != 59,
                   "keep draft and inactive lights");
            Assert(live.Source.Changes(candidate).Count() == 2 && saved.Source.Get(4, 13) == 76,
                   "do not apply on reconnect");
            live.Source.Set(0, 13, 17);
            Reject(() => Offline.Reconnect(saved, work, live), "external change during offline edit");
            live.Source.Set(0, 13, 76);
            live.Mode = 0;
            Reject(() => Offline.Reconnect(saved, work, live), "physical switch while offline");
            live.Mode = 1;
            live.Factory[134] = 0xfe;
            Reject(() => Offline.Reconnect(saved, work, live), "wrong factory table");
            Assert(work.Get(4, 13) == 12 && work.Lights[18] == 47, "offline conflict preserves draft");
        }

        static void MapTests()
        {
            var t = new MapCheck(null);
            Assert(t.Remaining.Length == 80 && !t.Remaining.Contains(74) && t.FnCheck, "physical coverage");
            Assert(t.Input(4, true, 4) && t.Down.SetEquals(new[] { 46 }) && t.Passed == 0,
                   "press highlights position only");
            Assert(!t.Input(4, true, 6) && !t.Input(4, true, 8, true) && t.Counts[4].Downs == 1, "ignore key repeat");
            t.Input(225, true, 14);
            t.Input(26, true, 21);
            Assert(t.Peak == 3 && t.Down.SetEquals(new[] { 46, 60, 32 }), "three concurrent keys");
            t.Input(4, false, 100);
            t.Input(225, false, 120);
            Assert(t.Passed == 2 && t.Done.SetEquals(new[] { 46, 60 }) && t.Down.SetEquals(new[] { 32 }),
                   "independent releases");
            t.Blur();
            Assert(t.Down.Count == 0 && !t.Done.Contains(32) && !t.Input(26, true, 125),
                   "blur clears pressed without credit");
            t.Resume(k => false);
            t.Input(26, true, 135);
            t.Input(26, false, 155);
            Assert(t.Passed == 3 && t.Counts[26].Ups == 1, "retest after focus loss");
            t.Input(4, true, 160);
            t.Input(4, false, 180);
            Assert(t.Passed == 3 && t.Counts[4].Ups == 2, "repeated taps count once");
            t.Input(73, true, 189);
            t.Input(73, false, 200);
            Assert(t.Done.Contains(86) && !t.Done.Contains(13), "Fn marker with Insert");
            t.Input(168, true, 201);
            t.Input(168, false, 203);
            Assert(t.Done.Contains(74) && t.Passed == 4, "knob separate from key count");
            t.Reset();
            Assert(t.Counts.Count == 0 && t.Passed == 0 && t.Peak == 0, "reset coverage");
            t.Paused = true;
            Assert(!t.Input(4, true, 240) && t.Down.Count == 0, "paused");
            foreach (int mode in new[] { 0, 1 })
            {
                t = new MapCheck(null, mode);
                foreach (int pos in Desktop.ByLed)
                {
                    int code = pos == 86 ? 73 : t.Code(pos);
                    t.Input(code, true, 0);
                    t.Input(code, false, 90);
                }
                Assert(t.Passed == 80 && t.Remaining.Length == 0, "complete map " + mode);
            }
            var b = Board.Read(new Fake { modeId = 1 });
            b.Source.Set(5, 13, 73);
            b.Source.Set(4, 46, 5);
            b.Source.Set(4, 66, 4);
            t = new MapCheck(b);
            t.Input(5, true, 40);
            t.Input(5, false, 70);
            Assert(t.Done.Contains(46) && !t.Done.Contains(66), "committed remapping");
            b.Source.Set(4, 66, 5);
            t = new MapCheck(b);
            t.Input(5, true, 10);
            t.Input(5, false, 18);
            Assert(t.Passed == 0 && t.Pending.Length == 2 && !t.Confirm(48) && t.Confirm(46) && t.Passed == 1,
                   "ambiguous output needs an explicit position");
            b.Source.Set(4, 46, 73);
            Assert(!new MapCheck(b).FnCheck, "no Fn inference on ambiguity");
            Assert(MapCheck.FromRaw(16, 42, false) == 225 && MapCheck.FromRaw(16, 54, false) == 229 &&
                       MapCheck.FromRaw(18, 56, true) == 230 && MapCheck.FromRaw(18, 56, false) == 226,
                   "left and right modifiers");
            Assert(MapCheck.FromRaw(87, 17, false) == 26 && MapCheck.FromRaw(13, 28, true) == 88 &&
                       MapCheck.FromRaw(46, 83, true) == 76,
                   "raw key conversion");
            var devices = new DeviceLinks();
            Assert(devices.Source("HID#VID_19F5&PID_1026&MI_01") == Link.Usb &&
                       devices.Source("hid#vid_19f5&pid_2620&mi_00") == Link.Radio &&
                       devices.Source("HID#VID_1234&PID_1234") == Link.None,
                   "USB input filter");
            string bt = "VID&0107D7_PID&0000_REV&0110_1234ABCD5678&COL01";
            string address = BluetoothInfo.Address(@"BTHLE\Dev_1234abcd5678\7&1234&2&1234abcd5678");
            Assert(address == "1234abcd5678" && DeviceLinks.Matches(bt, address) &&
                       BluetoothInfo.Address(@"BTHLE\Dev_1234abcd567Z\7&0") == null, "BLE instance path");
            Assert(devices.Source(bt) == Link.None, "Ignore other BLE models");
            devices.Channels[address] = Link.Bluetooth2;
            Assert(devices.Source(bt) == Link.Bluetooth2 && devices.Source(bt.Replace("5678", "5679")) == Link.None,
                   "BLE identity and channel");
            var view = new Desktop(true);
            view.Use(b);
            view.mode = 0;
            view.layer = 2;
            view.draft.Set(4, 44, 99);
            view.StartMap();
            view.MapEvent(4, true, 0, false);
            view.LeaveMap();
            Assert(view.draft.Get(4, 44) == 99 && view.mode == 0 && view.layer == 2 && view.map == null,
                   "draft and selection survive testing");
        }
    }
}
