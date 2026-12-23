using static KickDesk.UI;

namespace KickDesk;

internal partial class Desktop
{
    static async Task<string> SelectFile(Window owner, string ext, string suggested = null)
    {
        var storage = owner.StorageProvider;
        var type = new FilePickerFileType(ext.ToUpperInvariant()) { Patterns = ["*." + ext] };
        IStorageFile file;
        if (suggested == null)
        {
            var options = new FilePickerOpenOptions { Title = "打开文件", FileTypeFilter = [type] };
            if (ext == "k75rgb")
                options.SuggestedStartLocation = await storage.TryGetFolderFromPathAsync(
                    new Uri(Path.Combine(AppContext.BaseDirectory, "palettes")));
            file = (await storage.OpenFilePickerAsync(options)).FirstOrDefault();
        }
        else
        {
            file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "另存为", FileTypeChoices = [type], SuggestedFileName = suggested, DefaultExtension = ext,
                ShowOverwritePrompt = true
            });
        }
        if (file == null) return null;
        using (file)
            return file.TryGetLocalPath() ?? throw new IOException("请选择本机可访问的文件。");
    }

    async void OpenSnapshot(string path = null)
    {
        try
        {
            path ??= await SelectFile(this, "k75");
            if (path == null) return;
            var snapshot = Offline.Open(path);
            if (Different && !await Ask(this, "打开离线快照", "此操作会丢弃当前草稿。", "继续打开")) return;
            statusLights.Release();
            page = Page.Keys;
            LoadBoard(snapshot, false);
        }
        catch (Exception ex) { Alert(this, ex.Message); }
    }

    async void Import(string path = null)
    {
        try
        {
            path ??= await SelectFile(this, "k75");
            if (path == null) return;
            var saved = Profile.Load(path, board.Version, draft);
            bool lights = saved.PrepareImport(board);
            if (await RestoreWindow(saved, lights, Path.GetFileName(path)).ShowDialog<bool>(this)) Draw();
        }
        catch (Exception ex) { Alert(this, ex.Message); }
    }

    async void Export(bool edits)
    {
        try
        {
            string kind = edits ? "Draft" : "Backup";
            var path = await SelectFile(this, "k75", $"Kick75-{kind}-{DateTime.Now:yyyyMMdd-HHmmss}.k75");
            if (path == null) return;
            var profile = edits ? draft : board.Source;
            profile.Save(path, board.Version);
            Profile.Load(path, board.Version);
            message = "已保存 " + Path.GetFileName(path);
            Draw();
        }
        catch (Exception ex) { Alert(this, ex.Message); }
    }

    void DrawFiles()
    {
        At(body, Text("备份与恢复", 23, Ink, true), 0, 0);
        At(body, Text("兼容 Windows 版 .k75 文件。备份含宏内容，请妥善保管。", 14, Muted), 160, 9);
        At(body, Btn("打开离线快照", () => OpenSnapshot(), Teal, Paper, null), 811, 0, 177, 42);
        var actions = Card(body, 0, 62, 988, 106);
        At(actions, Text("配置文件", 18, Ink, true), 23, 16);
        At(actions, Text(board == null ? "打开快照即可离线编辑。接线核对后才能写入。" :
            "可选择键位、宏、设置与灯光，恢复前会预览改动。", 14, Muted), 23, 57);
        At(actions, Btn("导出原配置", () => Export(false)), 485, 31, 147, 43).IsEnabled = board != null;
        At(actions, Btn("导出草稿", () => Export(true)), 644, 31, 147, 43).IsEnabled = Different;
        At(actions, Btn("分项导入", () => Import(), Ink, Paper, null), 803, 31, 161, 43).IsEnabled = board != null;
        var card = Card(body, 0, 188, 988, 352);
        At(card, Text("写入前自动备份", 18, Ink, true), 23, 19);
        var list = new StackPanel();
        At(card, new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            23, 67, 940, 262);
        try
        {
            string directory = Apply.BackupDir;
            Tip(At(card, Text(directory, 14, Muted), 198, 23, 751), directory);
            if (Directory.Exists(directory))
            {
                foreach (var path in Directory.EnumerateFiles(directory, "*.k75").OrderDescending())
                {
                    var row = new Canvas { Height = 54 };
                    At(row, Box(Bg, 7), 0, 0, 917, 49);
                    At(row, Text(Path.GetFileName(path), 15, Ink, true), 17, 12, 696);
                    At(row, Btn(board == null ? "打开快照" : "分项恢复", () => {
                        if (board == null) OpenSnapshot(path);
                        else Import(path);
                    }), 774, 6, 131, 37);
                    list.Children.Add(row);
                }
            }
            if (list.Children.Count == 0)
                At(card, Text("暂无自动备份。首次写入时会先保存并校验原配置。", 15, Muted), 296, 177);
        }
        catch (Exception ex) { At(card, Text(ex.Message, 14, Muted), 24, 161, 920); }
    }
}
