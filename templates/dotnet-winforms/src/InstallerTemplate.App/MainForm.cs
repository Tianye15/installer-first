using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace InstallerFirst
{
    internal class MainForm : Form
    {
        private readonly TextBox txtGame = new TextBox();
        private readonly TextBox txtTool = new TextBox();
        private readonly Label lblEnv = new Label();
        private readonly ListView lv = new ListView();
        private readonly TextBox txtDetails = new TextBox();
        private readonly Label lblMsg = new Label();
        private readonly GameProfile _profile = InstallerCore.Profile;
        private readonly string _version;

        private List<PackageInfo> _packages = new List<PackageInfo>();
        private InstallerConfig _cfg = new InstallerConfig();

        public MainForm()
        {
            _version = Assembly.GetExecutingAssembly().GetName().Version != null
                ? Assembly.GetExecutingAssembly().GetName().Version.ToString(3)
                : "1.0.0";

            Text = _profile.installerName + " v" + _version;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(860, 744);
            Font = new Font("Microsoft YaHei UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;

            // ── 环境区 ──
            Controls.Add(new Label { Text = "游戏目录：", Location = new Point(12, 16), AutoSize = true });
            txtGame.Location = new Point(112, 12);
            txtGame.Size = new Size(504, 24);
            txtGame.TextChanged += (s, e) => { RefreshEnvLabel(); };
            Controls.Add(txtGame);

            var btnAuto = new Button { Text = "自动检测", Location = new Point(624, 10), Size = new Size(84, 28) };
            btnAuto.Click += (s, e) => DoAutoDetect();
            Controls.Add(btnAuto);

            var btnBrowse = new Button { Text = "浏览…", Location = new Point(716, 10), Size = new Size(74, 28) };
            btnBrowse.Click += (s, e) => BrowseGame();
            Controls.Add(btnBrowse);

            var btnOpenGame = new Button { Text = "打开", Location = new Point(798, 10), Size = new Size(50, 28) };
            btnOpenGame.Click += (s, e) => OpenDir(txtGame.Text);
            Controls.Add(btnOpenGame);

            Controls.Add(new Label { Text = _profile.toolName + "目录：", Location = new Point(12, 52), AutoSize = true });
            txtTool.Location = new Point(112, 48);
            txtTool.Size = new Size(504, 24);
            txtTool.TextChanged += (s, e) => { RefreshEnvLabel(); };
            Controls.Add(txtTool);

            var btnTool = new Button { Text = "更改…", Location = new Point(624, 46), Size = new Size(84, 28) };
            btnTool.Click += (s, e) => BrowseTool();
            Controls.Add(btnTool);

            var btnOpenTool = new Button { Text = "打开", Location = new Point(798, 46), Size = new Size(50, 28) };
            btnOpenTool.Click += (s, e) => OpenDir(txtTool.Text);
            Controls.Add(btnOpenTool);

            lblEnv.Location = new Point(12, 84);
            lblEnv.Size = new Size(836, 20);
            lblEnv.AutoEllipsis = true;
            lblEnv.ForeColor = Color.DimGray;
            Controls.Add(lblEnv);

            // ── Mod 列表 ──
            lv.Location = new Point(12, 110);
            lv.Size = new Size(836, 298);
            lv.View = View.Details;
            lv.FullRowSelect = true;
            lv.GridLines = true;
            lv.HideSelection = false;
            lv.MultiSelect = false;
            lv.ShowItemToolTips = true;
            lv.Columns.Add("安装包", 226);
            lv.Columns.Add("版本", 112);
            lv.Columns.Add("类型", 74);
            lv.Columns.Add("依赖", 98);
            lv.Columns.Add("状态", 132);
            lv.Columns.Add("来源文件", 190);
            lv.SelectedIndexChanged += (s, e) => UpdateDetails();
            Controls.Add(lv);

            // ── 按钮行（固定 8 个，顺序见 docs/UI_STANDARD.md）──
            int by = 418;
            var bImport = MakeButton("导入压缩包…", 12, by, 108);
            bImport.Click += (s, e) => DoImport();
            Controls.Add(bImport);

            var bInstall = MakeButton("安装 / 更新所选", 126, by, 122);
            bInstall.Click += (s, e) => DoInstallSelected();
            Controls.Add(bInstall);

            var bUninstall = MakeButton("卸载所选", 254, by, 92);
            bUninstall.Click += (s, e) => DoUninstallSelected();
            Controls.Add(bUninstall);

            var bAll = MakeButton("一键安装 / 更新全部", 352, by, 142);
            bAll.Click += (s, e) => DoInstallAll();
            Controls.Add(bAll);

            var bRefresh = MakeButton("刷新", 500, by, 60);
            bRefresh.Click += (s, e) => RefreshList(null);
            Controls.Add(bRefresh);

            var bLib = MakeButton("打开 Mod 库", 566, by, 98);
            bLib.Click += (s, e) => OpenDir(InstallerCore.ModLibDir);
            Controls.Add(bLib);

            var bLog = MakeButton("查看日志", 670, by, 78);
            bLog.Click += (s, e) => OpenLog();
            Controls.Add(bLog);

            var bBackup = MakeButton("打开备份", 754, by, 76);
            bBackup.Click += (s, e) => OpenDir(InstallerCore.BackupRoot);
            Controls.Add(bBackup);

            // ── 详情 / 消息 / 脚注 ──
            txtDetails.Location = new Point(12, 460);
            txtDetails.Size = new Size(836, 190);
            txtDetails.Multiline = true;
            txtDetails.ReadOnly = true;
            txtDetails.ScrollBars = ScrollBars.Vertical;
            txtDetails.BackColor = SystemColors.Window;
            Controls.Add(txtDetails);

            lblMsg.Location = new Point(12, 658);
            lblMsg.Size = new Size(836, 22);
            lblMsg.AutoEllipsis = true;
            lblMsg.ForeColor = Color.DimGray;
            Controls.Add(lblMsg);

            var foot = new Label
            {
                Text = "规则：只写入安装包 manifest 里声明、且位于白名单内的文件（游戏本体文件默认禁止覆盖；覆盖模式文件会先备份、卸载时还原）。\n" +
                       "覆盖前自动备份到「备份」目录，卸载时校验哈希、只删自己装的文件并恢复备份；卸载运行环境时会清理其运行期生成物。\n" +
                       "安装 / 卸载前请先关闭游戏；安装或卸载" + _profile.toolName + "前请先关闭 " + _profile.toolExe + "。",
                Location = new Point(12, 684),
                Size = new Size(836, 52),
                ForeColor = Color.DimGray
            };
            Controls.Add(foot);

            Load += (s, e) => OnLoadInit();
        }

        private static Button MakeButton(string text, int x, int y, int w)
        {
            return new Button { Text = text, Location = new Point(x, y), Size = new Size(w, 32) };
        }

        // ───────────────────────── 初始化 / 环境 ─────────────────────────

        private void OnLoadInit()
        {
            _cfg = InstallerCore.LoadConfig();
            if (!InstallerCore.IsValidGameDir(_cfg.gameDir))
            {
                string auto = InstallerCore.DetectGameDir();
                if (!string.IsNullOrEmpty(auto)) { _cfg.gameDir = auto; InstallerCore.SaveConfig(_cfg); }
            }
            string tool = InstallerCore.ResolveToolDir(_cfg, _cfg.gameDir);
            if (string.IsNullOrEmpty(_cfg.toolDir) || !string.Equals(_cfg.toolDir, tool, StringComparison.OrdinalIgnoreCase))
            {
                _cfg.toolDir = tool;
                InstallerCore.SaveConfig(_cfg);
            }

            txtGame.Text = _cfg.gameDir ?? "";
            txtTool.Text = _cfg.toolDir ?? "";
            RefreshList(null);
            SetMsg("Mod 库：" + InstallerCore.ModLibDir + "    数据目录：" + InstallerCore.DataDir, false);
        }

        private void SyncCfgFromTextBoxes()
        {
            _cfg.gameDir = txtGame.Text.Trim();
            _cfg.toolDir = txtTool.Text.Trim();
            InstallerCore.SaveConfig(_cfg);
        }

        private void RefreshEnvLabel()
        {
            string game = txtGame.Text.Trim();
            string tool = txtTool.Text.Trim();
            bool gameOk = InstallerCore.IsValidGameDir(game);
            bool runtimeOk = gameOk && InstallerCore.IsRuntimePresent(game);
            bool toolOk = InstallerCore.IsToolPresent(tool);
            lblEnv.ForeColor = (gameOk ? Color.SeaGreen : Color.Firebrick);
            lblEnv.Text = "游戏：" + (gameOk ? "✔ 已找到" : "✘ 未找到（请点「浏览…」指定）")
                        + "     │  " + _profile.runtimeLabel + "：" + (runtimeOk ? "✔ 已在游戏目录" : "— 未安装")
                        + "     │  " + _profile.toolName + "：" + (toolOk ? "✔ 已就位" : "— 未安装")
                        + "     │  数据：" + InstallerCore.DataDir;
        }

        private void DoAutoDetect()
        {
            string auto = InstallerCore.DetectGameDir();
            if (!string.IsNullOrEmpty(auto))
            {
                txtGame.Text = auto;
                SyncCfgFromTextBoxes();
                RefreshList(null);
                SetMsg("✔ 已自动检测到游戏目录：" + auto, false);
            }
            else
            {
                MessageBox.Show(this, "没有在 Steam 注册表 / 库文件夹里找到《" + _profile.gameName + "》。\n请点「浏览…」手动选择游戏目录（里面有 " + _profile.gameExe + " 的那一层）。", _profile.installerName);
            }
        }

        private void BrowseGame()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择游戏目录（里面有 " + _profile.gameExe + " 的那一层）";
                if (InstallerCore.IsValidGameDir(txtGame.Text)) dlg.SelectedPath = txtGame.Text;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!InstallerCore.IsValidGameDir(dlg.SelectedPath))
                {
                    MessageBox.Show(this, "这个目录里没有 " + _profile.gameExe + "，不是游戏目录。", _profile.installerName);
                    return;
                }
                txtGame.Text = dlg.SelectedPath;
                SyncCfgFromTextBoxes();
                RefreshList(null);
            }
        }

        private void BrowseTool()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择" + _profile.toolName + "目录（" + _profile.toolExe + " 等程序装到这里，不放进游戏目录）";
                if (Directory.Exists(txtTool.Text)) dlg.SelectedPath = txtTool.Text;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                txtTool.Text = dlg.SelectedPath;
                SyncCfgFromTextBoxes();
                RefreshList(null);
            }
        }

        private void OpenDir(string dir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) { SetMsg("✘ 打不开目录：" + ex.Message, true); }
        }

        private void OpenLog()
        {
            try
            {
                if (!File.Exists(InstallerCore.LogPath)) { SetMsg("还没有日志（尚未安装或卸载过）", false); return; }
                Process.Start(new ProcessStartInfo(InstallerCore.LogPath) { UseShellExecute = true });
            }
            catch (Exception ex) { SetMsg("✘ 打不开日志：" + ex.Message, true); }
        }

        private void SetMsg(string text, bool error)
        {
            lblMsg.ForeColor = error ? Color.Firebrick : Color.DimGray;
            lblMsg.Text = text;
        }

        // ───────────────────────── 列表 ─────────────────────────

        private void RefreshList(string selectZip)
        {
            if (string.IsNullOrEmpty(selectZip) && lv.SelectedItems.Count > 0)
            {
                var cur = lv.SelectedItems[0].Tag as PackageInfo;
                if (cur != null) selectZip = cur.ZipName;
            }
            try { _packages = InstallerCore.ScanLibrary(); }
            catch (Exception ex)
            {
                _packages = new List<PackageInfo>();
                SetMsg("✘ 扫描 Mod 库失败：" + ex.Message, true);
            }
            RefreshEnvLabel();

            lv.BeginUpdate();
            lv.Items.Clear();
            ListViewItem selItem = null;
            foreach (var p in _packages)
            {
                var m = p.Manifest;
                var it = new ListViewItem(p.ReadError == null ? m.name : Path.GetFileNameWithoutExtension(p.ZipName));
                it.SubItems.Add(p.ReadError == null ? (m.version ?? "—") : "—");
                it.SubItems.Add(p.KindText);
                it.SubItems.Add(DepsText(p));
                it.SubItems.Add(string.IsNullOrEmpty(p.StatusText) ? (p.ReadError != null ? "✘ 无效安装包" : "未安装") : p.StatusText);
                it.SubItems.Add(p.ZipName);
                it.Tag = p;
                it.ToolTipText = p.ReadError != null ? ("无效安装包：" + p.ReadError) : (m.description ?? "");
                if (p.ReadError != null) it.ForeColor = Color.Firebrick;
                else if (p.StatusOk) it.ForeColor = Color.FromArgb(0, 110, 60);
                else it.ForeColor = Color.DimGray;
                lv.Items.Add(it);
                if (!string.IsNullOrEmpty(selectZip) && string.Equals(p.ZipName, selectZip, StringComparison.OrdinalIgnoreCase)) selItem = it;
            }
            lv.EndUpdate();
            if (selItem != null) { selItem.Selected = true; selItem.EnsureVisible(); }
            else if (lv.Items.Count > 0 && lv.SelectedItems.Count == 0) lv.Items[0].Selected = true;
            UpdateDetails();
        }

        private string DepsText(PackageInfo p)
        {
            if (p.ReadError != null || p.Manifest.requires == null || p.Manifest.requires.Count == 0) return "—";
            var names = new List<string>();
            foreach (var r in p.Manifest.requires)
            {
                var d = _packages.FirstOrDefault(x => x.ReadError == null && string.Equals(x.Manifest.id, r, StringComparison.OrdinalIgnoreCase));
                names.Add(d != null ? d.Manifest.name : r);
            }
            return string.Join("、", names);
        }

        private PackageInfo SelectedPackage()
        {
            if (lv.SelectedItems.Count == 0) return null;
            return lv.SelectedItems[0].Tag as PackageInfo;
        }

        private void UpdateDetails()
        {
            var p = SelectedPackage();
            if (p == null) { txtDetails.Text = ""; return; }
            if (p.ReadError != null)
            {
                txtDetails.Text = "✘ 这个压缩包不是有效的安装包：\r\n" + p.ReadError + "\r\n\r\n文件：" + p.ZipPath;
                return;
            }
            var m = p.Manifest;
            var sb = new StringBuilder();
            sb.AppendLine("名称：" + m.name + "    版本：" + m.version + "    作者：" + (string.IsNullOrEmpty(m.author) ? "—" : m.author));
            sb.AppendLine("ID：" + m.id + "    类型：" + p.KindText + "    安装位置：" + (m.target == "game" ? "游戏目录" : _profile.toolName + "目录（" + txtTool.Text.Trim() + "）"));
            sb.AppendLine("依赖：" + DepsText(p) + "    状态：" + p.StatusText);
            sb.AppendLine("来源压缩包：" + p.ZipPath);
            if (!string.IsNullOrEmpty(m.description)) sb.AppendLine("说明：" + m.description);
            string note = m.target == "game"
                ? (_profile.overlayFiles.Count > 0 ? "，只写入白名单内路径（覆盖模式文件会备份并还原）" : "，只写入白名单内路径，不动游戏本体")
                : "";
            sb.AppendLine("安装内容（共 " + m.files.Count + " 个文件" + note + "）：");
            int show = Math.Min(m.files.Count, 14);
            for (int i = 0; i < show; i++) sb.AppendLine("    " + m.files[i].src + "  →  " + m.files[i].dst);
            if (m.files.Count > show) sb.AppendLine("    …… 其余 " + (m.files.Count - show) + " 个文件");
            if (m.uninstallCleanup != null && m.uninstallCleanup.Count > 0)
                sb.AppendLine("卸载时顺带清理的运行期生成物：" + string.Join("、", m.uninstallCleanup));
            txtDetails.Text = sb.ToString();
        }

        // ───────────────────────── 操作 ─────────────────────────

        private void DoImport()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "选择要导入的安装包（.zip，可多选）";
                ofd.Filter = "Mod 安装包 (*.zip)|*.zip";
                ofd.Multiselect = true;
                ofd.InitialDirectory = Directory.Exists(InstallerCore.ModLibDir) ? InstallerCore.ModLibDir : InstallerCore.DataDir;
                if (ofd.ShowDialog(this) != DialogResult.OK) return;

                int ok = 0;
                var errs = new List<string>();
                string firstImported = null;
                foreach (var f in ofd.FileNames)
                {
                    try
                    {
                        var pi = InstallerCore.ReadPackage(f);
                        if (pi.ReadError != null) { errs.Add(Path.GetFileName(f) + "：" + pi.ReadError); continue; }
                        string dst = InstallerCore.ImportZipToLibrary(f);
                        ok++;
                        if (firstImported == null) firstImported = Path.GetFileName(dst);
                    }
                    catch (Exception ex) { errs.Add(Path.GetFileName(f) + "：" + ex.Message); }
                }
                RefreshList(firstImported);
                if (errs.Count == 0) SetMsg("✔ 已导入 " + ok + " 个安装包到 Mod 库，选中后点「安装 / 更新所选」", false);
                else
                {
                    SetMsg("已导入 " + ok + " 个；" + errs.Count + " 个无法识别", true);
                    MessageBox.Show(this, "以下文件未能导入：\r\n\r\n" + string.Join("\r\n", errs), _profile.installerName);
                }
            }
        }

        /// <summary>把要装的包连同缺失 / 旧版的前置按顺序排好（运行环境 → Mod → 配套工具）</summary>
        private List<PackageInfo> BuildInstallPlan(PackageInfo target, List<PackageInfo> library, out string error)
        {
            string localErr = null;
            error = null;
            var state = InstallerCore.LoadState();
            var plan = new List<PackageInfo>();

            Func<PackageInfo, bool> addWithDeps = null;
            addWithDeps = p =>
            {
                if (plan.Any(x => string.Equals(x.Manifest.id, p.Manifest.id, StringComparison.OrdinalIgnoreCase))) return true;
                foreach (var req in (p.Manifest.requires ?? new List<string>()))
                {
                    var dep = library.FirstOrDefault(x => x.ReadError == null && string.Equals(x.Manifest.id, req, StringComparison.OrdinalIgnoreCase));
                    if (dep == null) { localErr = "缺少前置安装包：" + req + "（对应压缩包不在 Mod 库里，请先导入）"; return false; }
                    bool depReady = state.packages.Any(sp => string.Equals(sp.id, dep.Manifest.id, StringComparison.OrdinalIgnoreCase)
                                                         && string.Equals(sp.version, dep.Manifest.version, StringComparison.OrdinalIgnoreCase));
                    if (!depReady && !ReferenceEquals(dep, target))
                    {
                        if (!addWithDeps(dep)) return false;
                    }
                }
                plan.Add(p);
                return true;
            };

            if (!addWithDeps(target)) { error = localErr ?? "依赖解析失败"; return null; }
            return plan.OrderBy(x => InstallerCore.KindOrder(x.Manifest.kind)).ToList();
        }

        private InstallerConfig CurrentCfg()
        {
            return new InstallerConfig { gameDir = txtGame.Text.Trim(), toolDir = txtTool.Text.Trim() };
        }

        private void DoInstallSelected()
        {
            var p = SelectedPackage();
            if (p == null) { SetMsg("先在列表里选中一个安装包", true); return; }
            if (p.ReadError != null) { SetMsg("✘ 这个安装包无效：" + p.ReadError, true); return; }
            SyncCfgFromTextBoxes();
            string err;
            var plan = BuildInstallPlan(p, _packages, out err);
            if (plan == null) { SetMsg("✘ " + err, true); MessageBox.Show(this, err, _profile.installerName); return; }

            var cfg = CurrentCfg();
            var okMsgs = new List<string>();
            var warnMsgs = new List<string>();
            string fail = null;
            foreach (var item in plan)
            {
                var r = InstallerCore.Install(item, cfg);
                if (!r.Ok) { fail = "「" + item.Manifest.name + "」安装失败：" + r.Message; break; }
                okMsgs.Add(r.Message);
                warnMsgs.AddRange(r.Warnings);
            }
            RefreshList(p.ZipName);
            if (fail != null)
            {
                SetMsg("✘ " + fail, true);
                MessageBox.Show(this, fail + (okMsgs.Count > 0 ? "\r\n\r\n此前已完成：\r\n" + string.Join("\r\n", okMsgs) : ""), _profile.installerName);
                return;
            }
            SetMsg(string.Join("    ", okMsgs) + "    重启游戏后生效", false);
            if (warnMsgs.Count > 0)
                MessageBox.Show(this, "安装完成，但有需要注意的地方：\r\n\r\n" + string.Join("\r\n", warnMsgs), _profile.installerName);
        }

        private void DoUninstallSelected()
        {
            var p = SelectedPackage();
            if (p == null) { SetMsg("先在列表里选中一个安装包", true); return; }
            if (p.ReadError != null || !p.Installed) { SetMsg("「" + (p.Manifest != null ? p.Manifest.name : p.ZipName) + "」当前未安装", false); return; }
            SyncCfgFromTextBoxes();
            var m = p.Manifest;
            string target = p.InstalledVersion != null && p.InstalledVersion != m.version ? ("已安装的 v" + p.InstalledVersion) : ("v" + m.version);
            string extra = m.kind == "runtime" ? "\r\n\r\n会一并清理运行环境在白名单内生成的缓存 / 配置 / 日志等运行期文件。" : "";
            var ans = MessageBox.Show(this,
                "确定要卸载「" + m.name + "」" + target + " 吗？\r\n只删除安装器记录在案、且内容未被改动的文件；被覆盖过的原文件会自动恢复。" + extra,
                "确认卸载", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (ans != DialogResult.Yes) return;

            var r = InstallerCore.Uninstall(m.id, CurrentCfg());
            RefreshList(p.ZipName);
            if (!r.Ok) { SetMsg("✘ " + r.Message, true); MessageBox.Show(this, r.Message, _profile.installerName); return; }
            SetMsg(r.Message + "    重启游戏后生效", false);
            if (r.Warnings.Count > 0)
                MessageBox.Show(this, r.Message + "\r\n\r\n注意：\r\n" + string.Join("\r\n", r.Warnings), _profile.installerName);
        }

        private void DoInstallAll()
        {
            SyncCfgFromTextBoxes();
            var valid = _packages.Where(x => x.ReadError == null).OrderBy(x => InstallerCore.KindOrder(x.Manifest.kind)).ToList();
            if (valid.Count == 0) { SetMsg("Mod 库里没有有效的安装包", true); return; }
            var todo = valid.Where(x => !x.Installed || x.UpdateAvailable || !x.FilesIntact).ToList();
            if (todo.Count == 0) { SetMsg("✔ 全部安装包都已安装且是最新版本", false); return; }

            var ans = MessageBox.Show(this,
                "将按顺序安装 / 更新以下 " + todo.Count + " 项：\r\n\r\n" + string.Join("\r\n", todo.Select(x => "  · " + x.Manifest.name + " v" + x.Manifest.version + "（" + x.KindText + "）"))
                + "\r\n\r\n安装前请确认游戏和" + _profile.toolName + "都已关闭。继续吗？",
                "一键安装 / 更新全部", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ans != DialogResult.Yes) return;

            var cfg = CurrentCfg();
            var okMsgs = new List<string>();
            string fail = null;
            foreach (var item in todo)
            {
                var r = InstallerCore.Install(item, cfg);
                if (!r.Ok) { fail = "「" + item.Manifest.name + "」失败：" + r.Message; break; }
                okMsgs.Add(r.Message);
            }
            RefreshList(null);
            if (fail != null) SetMsg("✘ " + fail + "（已完成 " + okMsgs.Count + " 项）", true);
            else SetMsg("✔ 全部完成：" + okMsgs.Count + " 项。重启游戏后生效", false);
            if (fail != null)
                MessageBox.Show(this, fail + (okMsgs.Count > 0 ? "\r\n\r\n此前已完成：\r\n" + string.Join("\r\n", okMsgs) : ""), _profile.installerName);
        }
    }
}
