using System;
using Microsoft.Win32;

namespace KickDesk
{
    internal partial class Desktop
    {
        bool receiver;

        void OfflineFile(string file = null)
        {
            if (file == null)
            {
                var open = new OpenFileDialog { Title = "选择离线编辑的起始备份", Filter = Filter };
                if (open.ShowDialog(this) != true)
                    return;
                file = open.FileName;
            }
            if (!ConfirmDiscard("打开备份"))
                return;
            try
            {
                var b = Offline.Open(file);
                UseOffline(b);
                Draw();
            }
            catch (Exception e)
            {
                Report(e);
            }
        }

        internal void UseOffline(Board b)
        {
            Use(b);
            online = false;
            message = "离线草稿 · 接线并核对后才能写入";
            page = 0;
        }

        async void Reconnect()
        {
            if (busy || online || board == null || Count == 0)
                return;
            SetBusy("正在核对有线设备和草稿原始配置…");
            try
            {
                var b = await System.Threading.Tasks.Task.Run(() => { statusLights.Release(); return Board.Connect(); });
                var target = Offline.Reconnect(board, draft, b);
                Use(b);
                draft = target;
                message = "已核对 · " + Count + " 项草稿尚未写入";
            }
            catch (Exception e)
            {
                message = "已保留离线草稿 · 连接数据线后重试";
                Report(e);
            }
            finally
            {
                busy = false;
                Draw();
            }
        }
    }
}
