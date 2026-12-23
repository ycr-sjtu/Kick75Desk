using System;
using System.Linq;
using System.IO;
using System.Windows.Media;
using System.Collections.Generic;

namespace KickDesk
{
    internal static partial class Tests
    {
        static void Frames()
        {
            int mode = 0;
            bool bad = false;
            byte status = 0;
            Func<byte[], byte[]> loop = packet =>
            {
                Assert(packet[0] == 85 && packet.Length == 64, "frame");
                Assert(packet[3] == (byte)packet.Skip(4).Sum(b => (int)b), "checksum");
                var answer = packet.ToArray();
                answer[0] = 170;
                answer[2] = status;
                if (packet[1] == 0xee)
                {
                    for (int j = 4; j < 64; j++)
                        answer[j] ^= 33;
                }
                else
                {
                    Assert((packet[7] ^ 33) == mode, "matching mode");
                    if (packet[1] == 0xb3)
                        Assert((packet[5] ^ 33) == 0x3a && (packet[6] ^ 33) == 3 && (packet[8] ^ 33) == 1 &&
                                   (packet[9] ^ 33) == 6,
                               "write address, endianness");
                }
                answer[3] = (byte)answer.Skip(4).Sum(b => (int)b);
                if (bad)
                    answer[3]++;
                return answer;
            };
            var d = new Protocol(loop);
            d.Write(0xb3, 826, new byte[] { 1, 6 });
            for (mode = 0; mode < 2; mode++)
            {
                d.Write(0xd6, 1, new byte[] { 49 }, mode);
                d.Read(0xd5, 0, 17, mode);
            }
            mode = 0;
            status = 0xff;
            Reject(() => d.Read(0xa1, 0, 8), "error response with valid checksum accepted");
            status = 0;
            bad = true;
            Reject(() => d.Read(0xb2, 0, 2), "corrupt report accepted");
            try
            {
                d.Write(0xf1, 0, new byte[0]);
                throw new Exception("factory erase available");
            }
            catch (ArgumentException)
            {
                checks++;
            }
        }

        static void BacklightLevels()
        {
            string dir = Path.Combine("build", "lighting-" + Guid.NewGuid().ToString("N"));
            foreach (byte mode in new byte[] { 0, 1 })
            {
                var device = new Fake { modeId = mode };
                var b = Board.Read(device);
                int a = mode * 17;
                foreach (byte level in new byte[] { 50, 50, 35, 0, 1, 100 })
                {
                    var edit = b.Source.Copy();
                    edit.Lights[a + 1] = level;
                    edit.Lights[a + 4] = edit.Lights[a + 5] = 0;
                    var rgb = edit.Lights[a + 6] == 255 ? new byte[] { 64, 184, 255 } : new byte[] { 255, 89, 61 };
                    rgb.CopyTo(edit.Lights, a + 6);
                    Assert(b.Source.Changes(edit).Count() == 1, "one colour change in review");
                    b = Apply.Run(device, b, edit, dir);
                    Assert(device.mainOutput == level * 2 && b.Source.Lights[a + 1] == level,
                           "new colour must match the selected brightness on the LEDs");
                    Assert(b.Source.Lights.Skip(a + 6).Take(3).SequenceEqual(rgb), "preserve selected colour");
                }
                var side = b.Source.Copy();
                side.Lights[a + 10] = 35;
                side.Lights[a + 14] = 120;
                int n = device.writes;
                b = Apply.Run(device, b, side, dir);
                Assert(device.writes == n + 1 && device.mainOutput == 200, "side light has independent brightness");
                var brightness = b.Source.Copy();
                brightness.Lights[a + 1] = 25;
                b = Apply.Run(device, b, brightness, dir);
                Assert(device.writes == n + 2 && device.mainOutput == 50, "one brightness-only write");
                var black = b.Source.Copy();
                Array.Clear(black.Lights, a + 6, 3);
                b = Apply.Run(device, b, black, dir);
                Assert(device.writes == n + 3 && device.mainOutput == 0, "keep a black swatch off");
                var automatic = b.Source.Copy();
                automatic.Lights[a + 4] = 1;
                b = Apply.Run(device, b, automatic, dir);
                Assert(device.mainOutput == 50, "automatic colours can light up after a black swatch");
                var blue = b.Source.Copy();
                new byte[] { 3, 50, 2, 0, 0, 0, 64, 184, 255 }.CopyTo(blue.Lights, a);
                b = Apply.Run(device, b, blue, dir);
                var autoBlue = b.Source.Copy();
                autoBlue.Lights[a + 4] = 1;
                Assert(b.Source.Changes(autoBlue).Count() == 1, "automatic colour is one reviewed change");
                b = Apply.Run(device, b, autoBlue, dir);
                Assert(device.mainOutput == 100 && !b.Source.Changes(autoBlue).Any(),
                       "switching from solid blue to automatic must keep 50% and the base colour");
                var wave = b.Source.Copy();
                wave.Lights[a] = 6;
                n = device.writes;
                b = Apply.Run(device, b, wave, dir);
                Assert(device.writes == n + 1 && device.mainOutput == 100, "effect-only write preserves output");
                foreach (byte level in new byte[] { 35, 35, 0, 1, 50, 100 })
                {
                    var speed = b.Source.Copy();
                    speed.Lights[a + 1] = level;
                    speed.Lights[a + 2] = (byte)((speed.Lights[a + 2] + 1) % 5);
                    b = Apply.Run(device, b, speed, dir);
                    Assert(device.mainOutput == 2 * level && !b.Source.Changes(speed).Any(),
                           "speed change preserves automatic brightness");
                }
                var reverse = b.Source.Copy();
                reverse.Lights[a + 1] = 25;
                reverse.Lights[a + 3] = 1;
                b = Apply.Run(device, b, reverse, dir);
                Assert(device.mainOutput == 50 && !b.Source.Changes(reverse).Any(),
                       "direction change respects brightness");
                var perKey = b.Source.Lights.Skip(a).Take(9).ToArray();
                perKey[0] = 21;
                perKey[4] = 0;
                n = device.writes;
                new Edit(0xd6, 0, perKey, mode).Apply(device);
                Assert(device.writes == n + 1, "no extra brightness write for per-key mode");
            }
            var switched = new Fake { flipOnWrite = true };
            var previous = Board.Read(switched);
            var color = previous.Source.Copy();
            new byte[] { 0, 0, 255, 89, 61 }.CopyTo(color.Lights, 4);
            Reject(() => Apply.Run(switched, previous, color, dir), "switch after colour write");
            Assert(switched.writes == 1, "do not reapply brightness after a mode switch");
            var interrupted = new Fake { breakAt = 2 };
            var before = Board.Read(interrupted);
            var automaticWave = before.Source.Copy();
            automaticWave.Lights[0] = 6;
            automaticWave.Lights[2] = 1;
            Reject(() => Apply.Run(interrupted, before, automaticWave, dir), "automatic level write failed");
            Assert(interrupted.writes == 2, "failed level command must not count as a successful colour write");
        }

        static void Transactions()
        {
            string dir = Path.Combine("build", "test-" + Guid.NewGuid().ToString("N"));
            var device = new Fake();
            var b = Board.Read(device);
            var original = b.Source;
            var edit = original.Copy();
            edit.Lights[18] = 49;
            Reject(() => Apply.Run(device, b, edit, dir), "inactive main brightness");
            edit = original.Copy();
            edit.Lights[27] = 99;
            Reject(() => Apply.Run(device, b, edit, dir), "inactive side brightness");
            Assert(device.writes == 0, "inactive writes reached hardware");
            edit = original.Copy();
            edit.Lights[1] = 49;
            device.deriveRgbOnLevel = true;
            var result = Apply.Run(device, b, edit, dir);
            device.deriveRgbOnLevel = false;
            Assert(result.Source.Lights[18] == 50 && result.Source.Lights[1] == 49 && result.Source.Lights[6] == 125,
                   "mode or derived brightness mismatch");
            var backup = Directory.GetFiles(dir, "*.k75").Single();
            Assert(!original.Changes(Profile.Load(backup, b.Version)).Any(), "backup");
            edit = result.Source.Copy();
            edit.Set(4, 45, 0x106);
            edit.Set(0, 90, 0x4b);
            edit.Lights[0] = 4;
            edit.Lights[10] = 28;
            edit.Lights[9] = 1;
            edit.Sleep[1] = 14;
            var applied = Apply.Run(device, result, edit, dir);
            Assert(!edit.Changes(applied.Source).Any() && device.writes == 6, "diff or write");
            Assert(!Apply.Run(device, applied, Profile.Load(backup, b.Version), dir).Source.Changes(original).Any(),
                   "restore");
            var old = device.writes;
            var bad = original.Copy();
            bad.Set(0, 86, 4);
            Reject(() => Apply.Run(device, b, bad, dir), "Fn overwritten");
            bad = original.Copy();
            bad.Sleep[1] = 0;
            Reject(() => Apply.Run(device, b, bad, dir), "invalid timers");
            bad = original.Copy();
            bad.Set(1, 61, 5);
            Reject(() => Apply.Run(device, b, bad, dir), "hidden slot");
            bad = original.Copy();
            bad.Set(0, 48, 0x7e13);
            Reject(() => Apply.Run(device, b, bad, dir), "arbitrary reset assignment");
            bad = original.Copy();
            bad.Lights[1] = 255;
            Reject(() => Apply.Run(device, b, bad, dir), "brightness overflow");
            bad = original.Copy();
            bad.Lights[12] = 9;
            Reject(() => Apply.Run(device, b, bad, dir), "unknown side light flag");
            var special = new Fake();
            special.p.Set(0, 42, 0x7700);
            Reject(() => Apply.Run(special, Board.Read(special), original, dir), "non-restorable edit");
            Assert(special.writes == 0, "write before restore check");
            device.p.Sleep[2]++;
            Reject(() => Apply.Run(device, b, edit, dir), "out-of-date write");
            Assert(device.writes == old, "unexpected writes");
            device.p.Sleep[2]--;
            var damaged = File.ReadAllBytes(backup);
            damaged[211] ^= 0x55;
            File.WriteAllBytes(backup, damaged);
            Reject(() => Profile.Load(backup, b.Version), "bad backup");
            device.ignore = true;
            Reject(() => Apply.Run(device, b, edit, dir), "ignored write");
            var positions = Desktop.Layout().Select(t => t.Item1).ToArray();
            Assert(positions.Length == 81 && positions.Distinct().Count() == 81 &&
                       !positions.Intersect(Profile.Blanks).Any(),
                   "matrix layout");
            var win = new Fake { modeId = 1, mirrorSide = true };
            var live = Board.Read(win);
            var updated = live.Source.Copy();
            updated.Lights[27] = 95;
            updated.Lights[31] = 44;
            win.p.Lights[10] = 176;
            var current = Apply.Run(win, live, updated, dir);
            Assert(current.Source.Lights[27] == 95 && current.Source.Lights[10] == 176 && win.writes == 1,
                   "volatile inactive light blocked active edit");
            var v4 = Path.Combine(dir, "windows.k75");
            current.Source.Save(v4, current.Version);
            var loaded = Profile.Load(v4, current.Version);
            Assert(loaded.LightingMode == 1 && loaded.PrepareImport(live) && loaded.Lights[10] == 60 &&
                       loaded.Lights[27] == 95,
                   "active light import");
            Assert(!loaded.PrepareImport(b) && loaded.Lights.SequenceEqual(original.Lights), "cross-mode import");
            var switched = new Fake { flipOnWrite = true };
            var pick = original.Copy();
            pick.Set(0, 20, 110);
            pick.Lights[10] = 58;
            Reject(() => Apply.Run(switched, b, pick, dir), "switch during commit");
            Assert(switched.writes == 1 && switched.p.Lights[10] == 60, "light written after mode switch");
        }

        static List<Stroke> Sample()
        {
            return new List<Stroke> { new Stroke(224, true, 10), new Stroke(6, true, 15), new Stroke(6, false, 30),
                                      new Stroke(224, false, 20) };
        }

        static void Timing(string dir)
        {
            var list = new List<Stroke>();
            var take = new MacroTake(list);
            take.Record(108, true, 46349);
            Assert(!take.Record(108, true, 46400) && !take.Record(0, false, 46401), "repeat and unknown input");
            take.Record(108, false, 46424);
            take.Record(109, true, 46489);
            take.Record(109, false, 46565);
            take.Finish(60000);
            int[] times = { 75, 65, 76, 10 };
            Assert(list.Select(e => e.Delay).SequenceEqual(times), "delay belongs to preceding action");
            var p = new Fake().p;
            Macros.Put(p, 0, 0, list);
            Assert(Macros.Get(p, 0, 0).Select(e => e.Delay).SequenceEqual(times), "onboard timing");
            var path = Path.Combine(dir, "timing.json");
            Recording.Save(path, 0, list);
            Assert(Recording.Open(path).Select(e => e.Delay).SequenceEqual(times), "JSON timing");
            take = new MacroTake(list, 8);
            take.Record(224, true, 1500);
            take.Record(6, true, 1500);
            Assert(take.Full && !take.Record(7, true, 1800), "reserve releases");
            take.Finish(72000);
            Macros.Check(list);
            Assert(list.Take(4).Select(e => e.Delay).SequenceEqual(times), "append changed older take");
            Assert(list.Skip(4).Select(e => e.Delay).SequenceEqual(new[] { 1, 65535, 10, 10 }), "time limits");
            Assert(list.Count == 8 && list[6].Key == 6 && list[7].Key == 224, "reverse release");
        }

        static void ExtendedTransactions()
        {
            string dir = Path.Combine("build", "test-" + Guid.NewGuid().ToString("N"));
            var d = new Fake();
            var b = Board.Read(d);
            var draft = b.Source.Copy();
            Macros.Put(draft, 1, 31, Sample());
            Macros.Put(draft, 0, 0, Sample());
            Assert(Macros.Get(draft, 1, 31).Count == 4 && draft.Extra[64 + 14] == 128, "macro encoding");
            Macros.Put(draft, 0, 9, Sample());
            Macros.Put(draft, 0, 0, new List<Stroke>());
            Assert(Macros.Get(draft, 0, 9).Count == 4 && Macros.Get(draft, 0, 0).Count == 0, "macro compaction");
            Reject(() => Macros.Put(draft, 0, 0, new List<Stroke> { new Stroke(4, true, 100) }), "stuck key");
            Reject(() => Macros.Put(draft, 0, 0, Enumerable.Range(0, 125).SelectMany(i => Sample()).ToList()),
                   "oversize");
            draft.Set(0, 20, 0x7709);
            draft.Set(5, 16, 0x771f);
            draft.Set(0, 45, 0x7f40);
            draft.Set(4, 45, 0x7f80);
            new byte[] { 0, 4, 0, 5, 0, 6, 0, 200 }.CopyTo(draft.Extra, 4096);
            Advanced.Put(draft.Extra, 4608 + 64, 5);
            draft.Set(4, 46, 0x7f00);
            draft.Set(4, 48, 0x7f01);
            new byte[] { 0, 4, 1, 1, 0, 7, 0, 1 }.CopyTo(draft.Extra, 4736 + 128);
            draft.Extra[4997] = 1;
            draft.PixelMode = 0;
            draft.Lights[0] = 21;
            for (int i = 0; i < 240; i++)
                draft.Pixels[i] = (byte)i;
            var applied = Apply.Run(d, b, draft, dir);
            Assert(applied.Source.Pixels.SequenceEqual(draft.Pixels), "pixel frame");
            Assert(applied.Source.Extra.SequenceEqual(draft.Extra), "advanced data");
            var old = Profile.Load(Directory.GetFiles(dir).Single(), b.Version);
            Timing(dir);
            d.breakAt = d.writes + 2;
            Reject(() => Apply.Run(d, applied, old, dir), "interrupt restore");
            Assert(d.p.Get(0, 20) == old.Get(0, 20) && d.p.Extra.SequenceEqual(draft.Extra),
                   "unbind before clearing slots");
            applied = Board.Read(d);
            var restored = Apply.Run(d, applied, old, dir);
            Assert(!restored.Source.Changes(b.Source).Any(), "restore all");
            var again = draft.Copy();
            again.PixelMode = 1;
            again.Lights[17] = 21;
            Reject(() => Apply.Run(d, restored, again, dir), "inactive mode");
            again = draft.Copy();
            again.Set(4, 46, 4);
            Reject(() => Apply.Run(d, restored, again, dir), "orphaned pair");
            string json = Path.Combine(dir, "test.json");
            Recording.Save(json, 1, Sample());
            Assert(Recording.Open(json).Select(x => x.ToString()).SequenceEqual(Sample().Select(x => x.ToString())),
                   "JSON");
            Assert(Desktop.ByLed.Length == 80 && Desktop.ByLed[0] == 0 && Desktop.ByLed[14] == 15 &&
                       Desktop.ByLed.Last() == 89,
                   "led mapping");
            Assert(Recording.Code(System.Windows.Input.Key.A) == 4 &&
                       Recording.Code(System.Windows.Input.Key.LeftCtrl) == 224,
                   "record keys");
            var broken = new Fake { breakAt = 2 };
            var original = Board.Read(broken);
            var change = original.Source.Copy();
            Macros.Put(change, 0, 2, Sample());
            Reject(() => Apply.Run(broken, original, change, dir), "macro interrupt");
            Assert(!original.Source.Changes(Board.Read(broken).Source).Any(), "macro rollback");
            var dark = new Fake { breakAt = 3 };
            var first = Board.Read(dark);
            var paint = first.Source.Copy();
            paint.PixelMode = 0;
            paint.Lights[0] = 21;
            paint.Pixels[0] = 17;
            Reject(() => Apply.Run(dark, first, paint, dir), "RGB interrupt");
            Assert(dark.p.Lights[0] == 3, "RGB rollback");
            var oldFile = Path.Combine(dir, "legacy.k75");
            var plain = System.Text.Encoding.ASCII.GetBytes("Kick75Desk/19F5-1026/2\n")
                            .Concat(b.Version)
                            .Concat(b.Source.Keys)
                            .Concat(b.Source.Lights)
                            .Concat(b.Source.Sleep)
                            .ToArray();
            using (var sha = System.Security.Cryptography.SHA256.Create())
                File.WriteAllBytes(oldFile, plain.Concat(sha.ComputeHash(plain)).ToArray());
            Assert(Profile.Load(oldFile, b.Version, draft).Extra.SequenceEqual(draft.Extra),
                   "legacy import doesn't drop macros");
        }

        static void TestHardwareModes()
        {
            var mac = Board.Read(new Fake());
            var win = Board.Read(new Fake { modeId = 1 });
            Assert(Desktop.TestCode(mac, 76) == 226 && Desktop.TestCode(mac, 77) == 227 &&
                       Desktop.TestCode(mac, 85) == 231,
                   "Mac Option/Command positions");
            Assert(Desktop.TestCode(win, 76) == 227 && Desktop.TestCode(win, 77) == 226 &&
                       Desktop.TestCode(win, 85) == 230,
                   "Windows Alt positions");
            mac.Source.Set(1, 4, 61);
            Assert(Desktop.TestCode(mac, 4) == 61, "Fn + F4 on Mac");
            mac.Source.Set(0, 77, 226);
            Assert(Desktop.TestCode(mac, 77) == 226, "tester uses committed mapping");
            var counter = new TestKeyCounts();
            Assert(!counter.Accept(false, false) && counter.Accept(true, false) && !counter.Accept(true, true) &&
                       !counter.Accept(true, false),
                   "filter repeats");
            Assert(counter.Accept(false, false) && counter.Downs == 1 && counter.Ups == 1, "pair count");
            counter.Accept(true, false);
            counter.Blur();
            Assert(!counter.Accept(true, true) && counter.Accept(true, false) && counter.Downs == 3 &&
                       counter.Ups == 1,
                   "refocus and ignore auto-repeat");
            var view = new Desktop(true);
            view.Use(mac);
            view.layer = 3;
            view.Use(win);
            Assert(view.mode == 1 && view.layer == 0, "refresh follows Windows switch");
            view.Use(mac);
            Assert(view.mode == 0 && view.layer == 0, "refresh follows Mac switch");
        }

        static void SetPair(Profile p)
        {
            new byte[] { 0, 114, 1, 1, 0, 115, 0, 1 }.CopyTo(p.Extra, Advanced.Addr(1, 0x7f00));
            p.Set(4, 44, 0x7f00);
            p.Set(4, 59, 0x7f01);
        }

        static void Extras()
        {
            Reject(() => Board.Read(new Fake { flipOnFrame = true }), "switch during read");
            var b = Board.Read(new Fake { modeId = 1 });
            Assert(Mapping.Position(b, 77, 0) == "左Cmd" && Mapping.Position(b, 85, 0) == "右Cmd" &&
                       Mapping.Position(b, 76, 0) == "左Opt",
                   "Mac bottom row");
            Assert(Mapping.Position(b, 77) == "左Alt" && Mapping.Position(b, 85) == "右Alt" &&
                       Mapping.Position(b, 4, 0) == "F4",
                   "Win modifiers and physical F row");
            Assert(new Stroke(227, true, 10).Label(0) == "左Cmd" && new Stroke(227, true, 10).Label(1) == "左Win" &&
                       Mapping.Label(0xc06, 0) == "Opt+Cmd+C",
                   "modifier labels");
            var d = b.Source.Copy();
            var s = Sample();
            var twice = Macros.Repeat(s, 2, 120);
            Assert(twice.Count == 8 && twice[3].Delay == 120 && twice[7].Delay == 20 && s.Last().Delay == 20,
                   "repeat interval");
            twice[0].Delay = 410;
            Assert(s[0].Delay == 10 && twice[4].Delay == 10, "repeat independent copies");
            Reject(() => Macros.Repeat(s, 3, 0, 11), "repeat capacity");
            Reject(() => Macros.Repeat(s, 2, -1), "negative interval");
            Reject(() => Macros.Repeat(s, int.MaxValue, 20), "repeat overflow");
            foreach (int fixedDelay in new[] { 0, 75 })
            {
                var items = Sample();
                var take = new MacroTake(items, 6, fixedDelay);
                take.Record(6, true, 1200);
                take.Finish(1495);
                Assert(items.Count == 6 && items[3].Delay == 20 && items[4].Delay == fixedDelay && !items[5].Down &&
                           items[5].Delay == fixedDelay,
                       "record interval");
            }
            Reject(() => new MacroTake(s, 496, 65536), "invalid fixed delay");
            Macros.Put(d, 1, 5, twice);
            Macros.CopyToEmpty(d, 1, 5, 0, 1);
            Assert(Macros.Get(d, 0, 1).Count == 8 && Macros.Get(d, 0, 1)[3].Delay == 120, "cross bank copy");
            Reject(() => Macros.CopyToEmpty(d, 1, 5, 0, 1), "occupied slot");
            Reject(() => Macros.CopyToEmpty(d, 0, 0, 1, 0), "empty source");
            Macros.Bind(d, 4, 13, 5, false, b.Factory);
            Macros.Bind(d, 5, 91, 5, false, b.Factory);
            Assert(d.Get(5, 91) == 0x7705 && d.Get(4, 13) == 0x7705, "multiple macro bindings");
            Reject(() => Macros.Bind(d, 4, 13, 1, false, b.Factory), "existing binding");
            Reject(() => Macros.Bind(d, 4, 86, 5, false, b.Factory), "Fn");
            Reject(() => Macros.Bind(d, 4, 14, 5, false, b.Factory), "missing key");
            Reject(() => Macros.Bind(d, 4, 12, 1, false, b.Factory), "empty slot");
            Macros.Bind(d, 4, 13, 5, true, b.Factory);
            Assert(d.Get(4, 13) == 76 && d.Get(5, 91) == 0x7705, "selective unbind");
            Assert(Mapping.Allowed(176) && Mapping.Allowed(219) && Mapping.Allowed(220), "extra keycodes");
            SetPair(d);
            for (int i = 0; i < 4; i++)
            {
                Assert(Advanced.PairRule(d, 4, 0x7f00, i) == i && Advanced.PairRule(d, 4, 0x7f01) == new[] {
                    0, 1, 3, 2
                }[i], "SOCD priority by side");
            }
            Reject(() => Advanced.PairRule(d, 5, 0x7f00, 0), "missing partner on layer");
            Reject(() => Advanced.PairRule(d, 4, 0x7f00, 4), "invalid rule");
            d.Extra[4996] = 3;
            d.Extra[4993] = 1;
            d.Sleep[1] = 16;
            d.Set(0, 13, 41);
            d.Lights[18] = 20;
            var clean = b.Source;
            Reject(() => Recovery.Merge(b, d, clean, Parts.WinMacros), "restore would orphan a macro");
            var keys = Recovery.Merge(b, d, clean, Parts.WinKeys);
            Assert(keys.Get(4, 44) == clean.Get(4, 44) && keys.Get(0, 13) == 41 &&
                       Macros.Get(keys, 1, 5).Count == 8 && keys.Extra[4996] == 3 &&
                       keys.Extra[Advanced.Addr(1, 0x7f00)] == 255,
                   "restore keys and associated tables");
            var mac = Recovery.Merge(b, d, clean, Parts.MacSettings | Parts.MacMacros);
            Assert(mac.Extra[4993] == 0 && mac.Extra[4996] == 3 && Macros.Get(mac, 0, 1).Count == 0 &&
                       mac.Sleep[1] == 16,
                   "independent parts");
            var lights = Recovery.Merge(b, d, clean, Parts.Light | Parts.Timers);
            Assert(lights.Lights[18] == 50 && lights.Sleep[1] == 6 && lights.Get(0, 13) == 41 && d.Sleep[1] == 16,
                   "light and sleep restore");
            var other = clean.Copy();
            other.LightingMode = 0;
            Reject(() => Recovery.Merge(b, d, other, Parts.Light), "foreign lights");
            Assert(!clean.Changes(Recovery.Merge(b, d, clean, Parts.All)).Any(), "restore all sections");
            for (int i = 0; i < 4; i++)
            {
                var rgb = Desktop.MixPalette(Colors.Red, Colors.Blue, i, 100);
                Assert(rgb.Length == 240 && rgb.Where((v, k) => k % 3 == 0).Max() == 255 &&
                           rgb.Where((v, k) => k % 3 == 2).Max() == 255 &&
                           Enumerable.Range(0, 80).All(k => rgb[3 * k + 1] == 0 &&
                                                            Math.Abs(rgb[3 * k] + rgb[3 * k + 2] - 255) <= 1),
                       "gradient covers every LED");
            }
            Reject(() => Desktop.MixPalette(Colors.Red, Colors.Blue, 4, 100), "invalid direction");
            var view = new Desktop(true);
            view.Use(b);
            var frame = Desktop.MixPalette(Colors.Red, Colors.Blue, 3, 65);
            view.SetPalette(frame);
            view.draft.Set(4, 13, 41);
            view.StepPaint(false);
            Assert(view.draft.Get(4, 13) == 41 && view.draft.PixelMode == -1 &&
                       view.draft.Pixels.SequenceEqual(clean.Pixels),
                   "undo paint keeps keys");
            view.StepPaint(true);
            Assert(view.draft.Pixels.SequenceEqual(frame) && view.draft.PixelMode == 1 && view.draft.Lights[17] == 21,
                   "redo paint");
            view.StepPaint(false);
            view.SetPalette(new byte[240]);
            view.StepPaint(true);
            Assert(view.draft.Pixels.All(x => x == 0), "fresh paint drops future");
            var count = new TestKeyCounts();
            count.Accept(true, false, int.MaxValue - 9);
            count.Accept(false, false, int.MinValue + 10);
            count.Accept(true, false, 10);
            count.Blur();
            count.Accept(true, false, 20);
            count.Accept(false, false, 160);
            Assert(count.Min == 20 && count.Max == 140 && count.Total == 160 && count.Downs == 3 && count.Ups == 2,
                   "duration wrap and blur");
        }
    }
}
