namespace KickDesk
{
    internal partial class Desktop
    {
        readonly Stack<Profile> paintHistory = new Stack<Profile>(), paintFuture = new Stack<Profile>();

        void ResetPaint()
        {
            paintHistory.Clear();
            paintFuture.Clear();
            dropper = false;
        }

        void StartPaint()
        {
            paintHistory.Push(draft.Copy());
            paintFuture.Clear();
            draft.PixelMode = board.Mode;
            draft.Lights[17 * board.Mode] = 21;
        }

        internal void StepPaint(bool redo)
        {
            var from = redo ? paintFuture : paintHistory;
            if (from.Count == 0)
                return;
            (redo ? paintHistory : paintFuture).Push(draft.Copy());
            var prior = from.Pop();
            draft.Pixels = prior.Pixels;
            draft.PixelMode = prior.PixelMode;
            draft.Lights[board.Mode * 17] = prior.Lights[board.Mode * 17];
            message = "";
        }

        internal void SetPalette(byte[] rgb)
        {
            if (rgb.Length != 240)
                throw new InvalidDataException("需要 80 个 RGB 色值。");
            StartPaint();
            draft.Pixels = rgb.ToArray();
            message = "";
        }

        string brush = "#FF693C";
        bool dropper;
        static string[] swatches = { "#FF693C", "#FFBC3F", "#FFEF76", "#5CE48D", "#22D9C1", "#2CA4FF",
                                     "#7165FB", "#CC69FF", "#FF70B1", "#FFFFFF", "#000000" };

        Action PalettePreview(Canvas card, int offset)
        {
            UI.At(card, UI.Text("逐键配色预览", 19, UI.Ink, true), 24, 19);
            UI.At(card, UI.Text("80 键", 14, UI.Teal, true), 344, 24);
            var sample = new Canvas();
            UI.At(card, UI.Box(UI.Ink, 13), 24, 66, 374, 169).Child = sample;
            var chip = UI.At(card, UI.Box(UI.Ink, 9, UI.Line), 24, 258, 46, 46);
            var name = UI.At(card, UI.Text("", 16, UI.Ink, true), 84, 256, 312);
            var value = UI.At(card, UI.Text("", 14, UI.Muted), 84, 281, 312);
            Action<int> inspect = pos =>
            {
                int i = Array.IndexOf(ByLed, pos) * 3;
                var v = draft.Pixels;
                string hex = UI.Hex(v, i);
                chip.Background = UI.B(hex);
                name.Text = Mapping.Position(board, pos) + "     " + hex;
                value.Text = "RGB   " + v[i] + "   /   " + v[i + 1] + "   /   " + v[i + 2];
            };
            foreach (var k in Layout())
            {
                int pos = k.Item1, index = Array.IndexOf(ByLed, pos);
                double x = 12 + 21.6 * k.Item2, y = 15 + 22 * k.Item3;
                if (index < 0)
                {
                    UI.At(sample, UI.Box("#486363", 10), x, y, 19, 19);
                    continue;
                }
                var tile = UI.Box(UI.Hex(draft.Pixels, index * 3), 3, "#486363");
                tile.PointerEntered += delegate
                {
                    inspect(pos);
                };
                UI.At(sample, tile, x, y, 21.6 * k.Item4 - 2, 19);
            }
            inspect(ByLed[0]);
            UI.At(card, UI.Box(UI.Line, 0), 24, 328, 374, 1);
            UI.At(card, UI.Text("在预览上移动鼠标可查看每个键的色值。", 14, UI.Muted), 24, 352);
            UI.At(card, UI.Text("左侧调节整体亮度，单键颜色请在「逐键灯」修改。", 14, UI.Muted), 24, 384);
            UI.At(card, UI.Text("切换灯效前，建议先保存逐键配色。", 14, UI.Teal), 24, 426);
            Action refresh = () => sample.Opacity = draft.Lights[offset + 1] / 100.0;
            refresh();
            return refresh;
        }

        void DrawPixels(TextBlock hint)
        {
            var c = UI.At(body, new Canvas(), 0, 59, 988, 491);
            var use = UI.At(c, UI.Btn("使用此配色", () => {
                StartPaint();
                message = "";
                Draw();
            }, UI.Mint, UI.Ink, null), 0, 0, 132, 40);
            UI.Tip(use, "将下图的 80 个颜色设为草稿的主背光，确认写入后生效");
            var active = UI.At(c, UI.Text("逐键配色", 17, UI.Teal, true), 0, 7, 130);
            UI.At(c, UI.Text("80 键", 14, UI.Muted), 151, 9, 58);
            var grid = UI.At(c, new Canvas(), 0, 58, 988, 365);
            UI.At(grid, UI.Box(UI.Ink, 18), 0, 0, 988, 365);
            var keys = new Button[80];
            Action refresh = () =>
            {
                bool enabled = draft.PixelMode == board.Mode;
                use.IsVisible = !enabled;
                active.IsVisible = enabled;
                for (int i = 0; i < 80; i++)
                {
                    int a = i * 3;
                    var v = draft.Pixels;
                    var key = keys[i];
                    string color = UI.Hex(v, a);
                    key.Background = UI.B(color);
                    var label = (TextBlock)((Viewbox)key.Content).Child;
                    label.Foreground =
                        UI.B((v[a] * 299 + v[a + 1] * 587 + v[a + 2] * 114) > 130000 ? UI.Ink : UI.Paper);
                    UI.Tip(key, Mapping.Position(board, ByLed[i]) + "   " + color);
                }
                hint.Text = dropper ? "点击键帽吸取颜色。" : "单击或拖动涂色，右键熄灯。断电可能丢色，请保存方案。";
            };
            Button undo = null, redo = null;
            Action begin = () =>
            {
                StartPaint();
                undo.IsEnabled = true;
                redo.IsEnabled = false;
            };
            Action<int, string> colorKey = (id, color) =>
            {
                var rgb = UI.B(color).Color;
                new byte[] { rgb.R, rgb.G, rgb.B }.CopyTo(draft.Pixels, 3 * id);
            };
            Action<int> preset = n =>
            {
                begin();
                int[] gaming = { 31, 32, 33, 46, 47, 48, 81, 60, 75, 87, 88, 89, 73 };
                for (int i = 0; i < 80; i++)
                {
                    int pos = ByLed[i];
                    if (n == 4 && !gaming.Contains(pos))
                        continue;
                    colorKey(i, n == 0   ? brush
                                : n == 1 ? "#000000"
                                : n == 2 ? swatches[Math.Min(8, (pos % 15) * 9 / 15)]
                                : n == 3 ? (gaming.Contains(pos) ? "#FF642A" : "#11283C")
                                         : brush);
                }
                Dirty();
                Draw();
            };
            // Avalonia captures the pointer on press. Track the stroke on the
            // shared canvas so dragging across a gap still reaches the next key.
            IPointer painter = null;
            int painted = -1;
            bool erase = false;
            void PaintKey(int id)
            {
                if (id == painted) return;
                painted = id;
                colorKey(id, erase ? "#000000" : brush);
                refresh();
                Dirty();
            }
            foreach (var tuple in Layout())
            {
                int p = tuple.Item1, id = Array.IndexOf(ByLed, p);
                double x = 23 + 58 * tuple.Item2, y = 16 + 52 * tuple.Item3;
                if (id < 0)
                {
                    UI.Tip(UI.At(grid, UI.Box("#46585B", 23), x + 4, y, 46, 46), "旋钮没有独立按键灯");
                    continue;
                }
                var key = UI.Btn("", () => {}, UI.Ink, UI.Paper, "#597378");
                key.Content = new Viewbox { Child = UI.Text(Mapping.Position(board, p), 14, UI.Paper, true),
                                            Margin = new Thickness(4), StretchDirection = StretchDirection.DownOnly };
                keys[id] = key;
                UI.At(grid, key, x, y, 58 * tuple.Item4 - 4, 48);
                key.AddHandler(PointerPressedEvent, (_, e) =>
                {
                    var state = e.GetCurrentPoint(key).Properties;
                    if (painter != null || !state.IsLeftButtonPressed && !state.IsRightButtonPressed) return;
                    e.Handled = true;
                    if (dropper)
                    {
                        brush = UI.Hex(draft.Pixels, id * 3);
                        dropper = false;
                        Draw();
                        return;
                    }
                    erase = state.IsRightButtonPressed;
                    painter = e.Pointer;
                    painter.Capture(grid);
                    painted = -1;
                    begin();
                    PaintKey(id);
                }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            }
            grid.PointerMoved += (_, e) =>
            {
                if (painter != e.Pointer) return;
                var pt = e.GetPosition(grid);
                int id = Array.FindIndex(keys, k => k.Bounds.Contains(pt));
                if (id >= 0) PaintKey(id);
            };
            grid.PointerReleased += (_, e) =>
            {
                if (painter == e.Pointer) painter.Capture(null);
            };
            grid.PointerCaptureLost += (_, e) => { if (painter == e.Pointer) painter = null; };
            UI.Tip(UI.At(c, UI.Btn("游戏预设", () => preset(3)), 218, 0, 78, 40), "整张键位图换成橙色游戏键和深蓝底色");
            UI.At(c, UI.Btn("彩虹", () => preset(2)), 304, 0, 63, 40);
            UI.At(c, UI.Btn("渐变", async () => {
                if (await GradientWindow().ShowDialog<bool>(this))
                    Draw();
            }, UI.Mint, UI.Ink, null), 375, 0, 71, 40);
            UI.At(c, UI.Btn("全填色", () => preset(0)), 454, 0, 81, 40);
            UI.At(c, UI.Btn("全熄灭", () => preset(1)), 543, 0, 81, 40);
            undo = UI.At(c, UI.Btn("撤销", () => {
                StepPaint(false);
                Draw();
            }), 632, 0, 77, 40);
            redo = UI.At(c, UI.Btn("重做", () => {
                StepPaint(true);
                Draw();
            }), 717, 0, 77, 40);
            undo.IsEnabled = paintHistory.Count > 0;
            redo.IsEnabled = paintFuture.Count > 0;
            UI.At(c, UI.Btn("打开", () => PixelFile(true), UI.Paper, UI.Ink, UI.Line, "\uE8E5"), 804, 0, 86, 40);
            UI.At(c, UI.Btn("保存", () => PixelFile(false), UI.Teal, UI.Paper, null, "\uE74E"), 900, 0, 88, 40);
            for (int i = 0; i < swatches.Length; i++)
            {
                string s = swatches[i];
                var b = UI.Btn("", () => {
                    brush = s;
                    dropper = false;
                    Draw();
                }, s, UI.Ink, s == brush ? UI.Ink : UI.Line);
                if (s == brush)
                    b.BorderThickness = new Thickness(3);
                UI.Tip(b, s);
                UI.At(c, b, 53 * i, 441, 43, 41);
            }
            UI.At(c, UI.Btn(brush + "   调色", () => {
                UI.PickColor(UI.B(brush).Color, color => {
                    brush = string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
                    dropper = false;
                    Draw();
                });
            }), 588, 441, 152, 41);
            UI.At(c, UI.Btn(dropper ? "取消取色" : "吸取颜色", () => {
                dropper = !dropper;
                Draw();
            }, dropper ? UI.Mint : UI.Paper), 749, 441, 103, 41);
            UI.Tip(UI.At(c, UI.Btn("仅涂游戏区", () => preset(4)), 861, 441, 127, 41), "用当前颜色涂游戏键，保留其他键的颜色");
            refresh();
        }

        async void PixelFile(bool load)
        {
            try
            {
                string path = await SelectFile(this, "k75rgb", load ? null : "Kick75-RGB.k75rgb");
                if (path == null) return;
                if (load)
                {
                    if (new FileInfo(path).Length != 240)
                        throw new InvalidDataException("该文件不是 80 键 RGB 方案。");
                    byte[] colors = File.ReadAllBytes(path);
                    if (colors.Length != 240)
                        throw new InvalidDataException();
                    SetPalette(colors);
                    Draw();
                }
                else
                {
                    File.WriteAllBytes(path, draft.Pixels);
                    message = "逐键配色已保存";
                    DrawFooter();
                }
            }
            catch (Exception ex)
            {
                UI.Alert(this, ex.Message);
            }
        }
    }
}
