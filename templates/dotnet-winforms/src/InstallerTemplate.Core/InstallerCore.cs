using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace InstallerFirst
{
    /// <summary>
    /// 通用 Mod 安装器核心逻辑（不依赖界面，方便测试），全部游戏相关常量来自 GameProfile：
    ///   · 只写安装包 manifest.files 里声明、且在 GameProfile 白名单内的文件
    ///   · 安装前把被覆盖的原有文件备份；卸载时校验哈希、只删自己装的文件，并恢复备份
    ///   · 安装状态记录在安装器自己的 installed.json，不往游戏目录写额外标记文件
    /// </summary>
    public static class InstallerCore
    {
        public static GameProfile Profile { get; private set; }

        public static string DataDir { get; private set; } = AppContext.BaseDirectory;
        public static string ModLibDir { get { return Path.Combine(DataDir, "Mod库"); } }
        public static string ConfigPath { get { return Path.Combine(DataDir, "installer.config.json"); } }
        public static string StatePath { get { return Path.Combine(DataDir, "installed.json"); } }
        public static string BackupRoot { get { return Path.Combine(DataDir, "备份"); } }
        public static string LogPath { get { return Path.Combine(DataDir, "安装日志.txt"); } }

        private static readonly JsonSerializerOptions JsonOpt = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public static void Init(string dataDir, GameProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (!string.IsNullOrEmpty(dataDir)) DataDir = dataDir;
            Profile = profile;
            if (!Directory.Exists(DataDir)) Directory.CreateDirectory(DataDir);
            if (!Directory.Exists(ModLibDir)) Directory.CreateDirectory(ModLibDir);
        }

        private static GameProfile P
        {
            get
            {
                if (Profile == null) throw new InvalidOperationException("InstallerCore 尚未初始化 GameProfile，请先调用 Init(dataDir, profile)");
                return Profile;
            }
        }

        public static void Log(string line)
        {
            try
            {
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        // ───────────────────────── 配置 / 状态 ─────────────────────────

        public static InstallerConfig LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var c = JsonSerializer.Deserialize<InstallerConfig>(File.ReadAllText(ConfigPath, Encoding.UTF8), JsonOpt);
                    if (c != null) return c;
                }
            }
            catch { }
            return new InstallerConfig();
        }

        public static void SaveConfig(InstallerConfig cfg)
        {
            try { File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, JsonOpt), new UTF8Encoding(false)); } catch { }
        }

        public static InstallerState LoadState()
        {
            try
            {
                if (File.Exists(StatePath))
                {
                    var s = JsonSerializer.Deserialize<InstallerState>(File.ReadAllText(StatePath, Encoding.UTF8), JsonOpt);
                    if (s != null) { if (s.packages == null) s.packages = new List<InstalledPackage>(); return s; }
                }
            }
            catch (Exception ex)
            {
                try { File.Copy(StatePath, StatePath + ".corrupt_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"), true); } catch { }
                Log("[警告] 读取 installed.json 失败，已另存损坏副本：" + ex.Message);
            }
            return new InstallerState();
        }

        public static void SaveState(InstallerState state)
        {
            string tmp = StatePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(state, JsonOpt), new UTF8Encoding(false));
            File.Move(tmp, StatePath, true);
        }

        // ───────────────────────── 环境探测 ─────────────────────────

        public static bool IsProcessRunning(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            try
            {
                var ps = Process.GetProcessesByName(name);
                bool any = ps.Length > 0;
                foreach (var p in ps) p.Dispose();
                return any;
            }
            catch { return false; }
        }

        public static bool IsValidGameDir(string dir)
        {
            try { return !string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, P.gameExe)); } catch { return false; }
        }

        public static bool IsRuntimePresent(string gameDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(P.runtimeMarkerRel)) return false;
                return !string.IsNullOrWhiteSpace(gameDir) && File.Exists(Path.Combine(gameDir, P.runtimeMarkerRel));
            }
            catch { return false; }
        }

        public static bool IsToolPresent(string toolDir)
        {
            try
            {
                return !string.IsNullOrWhiteSpace(toolDir)
                    && !string.IsNullOrWhiteSpace(P.toolExe)
                    && File.Exists(Path.Combine(toolDir, P.toolExe));
            }
            catch { return false; }
        }

        /// <summary>从 Steam 注册表 + libraryfolders.vdf + appmanifest 自动寻找游戏目录；找不到返回 null</summary>
        public static string DetectGameDir()
        {
            var steamRoots = new List<string>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    var v = k != null ? k.GetValue("SteamPath") as string : null;
                    if (!string.IsNullOrEmpty(v)) steamRoots.Add(v.Replace('/', '\\'));
                }
            }
            catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                {
                    var v = k != null ? k.GetValue("InstallPath") as string : null;
                    if (!string.IsNullOrEmpty(v)) steamRoots.Add(v);
                }
            }
            catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Valve\Steam"))
                {
                    var v = k != null ? k.GetValue("InstallPath") as string : null;
                    if (!string.IsNullOrEmpty(v)) steamRoots.Add(v);
                }
            }
            catch { }

            var libs = new List<string>();
            foreach (var sr in steamRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!libs.Contains(sr, StringComparer.OrdinalIgnoreCase)) libs.Add(sr);
                foreach (var vdf in new[] { Path.Combine(sr, @"steamapps\libraryfolders.vdf"), Path.Combine(sr, @"config\libraryfolders.vdf") })
                {
                    try
                    {
                        if (!File.Exists(vdf)) continue;
                        string text = File.ReadAllText(vdf);
                        foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                        {
                            string p = m.Groups[1].Value.Replace(@"\\", @"\");
                            if (!libs.Contains(p, StringComparer.OrdinalIgnoreCase)) libs.Add(p);
                        }
                    }
                    catch { }
                }
            }
            foreach (var drv in DriveInfo.GetDrives())
            {
                try
                {
                    if (drv.DriveType != DriveType.Fixed) continue;
                    foreach (var sub in new[] { @"SteamLibrary", @"Steam", @"SteamLibrary2", @"Games\Steam", @"Program Files (x86)\Steam", @"Program Files\Steam" })
                    {
                        string p = Path.Combine(drv.Name, sub);
                        if (Directory.Exists(p) && !libs.Contains(p, StringComparer.OrdinalIgnoreCase)) libs.Add(p);
                    }
                }
                catch { }
            }

            foreach (var lib in libs)
            {
                // 优先用 appmanifest_<appid>.acf 里真实的 installdir
                if (!string.IsNullOrWhiteSpace(P.steamAppId))
                {
                    try
                    {
                        string acf = Path.Combine(lib, @"steamapps\appmanifest_" + P.steamAppId.Trim() + ".acf");
                        if (File.Exists(acf))
                        {
                            var m = Regex.Match(File.ReadAllText(acf), "\"installdir\"\\s+\"([^\"]+)\"");
                            if (m.Success)
                            {
                                string cand = Path.Combine(lib, @"steamapps\common", m.Groups[1].Value);
                                if (IsValidGameDir(cand)) return cand;
                            }
                        }
                    }
                    catch { }
                }
                if (!string.IsNullOrWhiteSpace(P.steamInstallDir))
                {
                    string cand = Path.Combine(lib, @"steamapps\common", P.steamInstallDir.Trim());
                    if (IsValidGameDir(cand)) return cand;
                }
                if (!string.IsNullOrWhiteSpace(P.gameName))
                {
                    string cand = Path.Combine(lib, @"steamapps\common", P.gameName.Trim());
                    if (IsValidGameDir(cand)) return cand;
                }
            }
            return null;
        }

        /// <summary>配套工具目录：已保存的 → 插件配置里现有 SharedDir → 安装包里声明的默认值 → 档案默认值</summary>
        public static string ResolveToolDir(InstallerConfig cfg, string gameDir)
        {
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.toolDir))
                return Environment.ExpandEnvironmentVariables(cfg.toolDir.Trim());
            if (!string.IsNullOrWhiteSpace(P.pluginCfgRel) && !string.IsNullOrEmpty(gameDir))
            {
                string shared = ReadSharedDirFromCfg(gameDir);
                if (!string.IsNullOrWhiteSpace(shared)) return shared;
            }
            return DefaultToolDirFromLibrary();
        }

        public static string DefaultToolDirFromLibrary()
        {
            try
            {
                if (Directory.Exists(ModLibDir))
                {
                    foreach (var zip in Directory.GetFiles(ModLibDir, "*.zip"))
                    {
                        var pi = ReadPackage(zip);
                        if (pi.ReadError == null && pi.Manifest.target == "tool" && !string.IsNullOrWhiteSpace(pi.Manifest.defaultToolDir))
                            return Environment.ExpandEnvironmentVariables(pi.Manifest.defaultToolDir.Trim());
                    }
                }
            }
            catch { }
            if (!string.IsNullOrWhiteSpace(P.defaultToolDir))
                return Environment.ExpandEnvironmentVariables(P.defaultToolDir.Trim());
            string safeName = Regex.Replace(P.toolName ?? "Tool", @"[\\/:*?""<>|]", "_");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), safeName);
        }

        public static string ReadSharedDirFromCfg(string gameDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(P.pluginCfgRel)) return null;
                string p = Path.Combine(gameDir, P.pluginCfgRel);
                if (!File.Exists(p)) return null;
                var m = Regex.Match(File.ReadAllText(p, Encoding.UTF8), @"(?m)^SharedDir\s*=\s*(.+?)\s*$");
                if (m.Success) return m.Groups[1].Value.Trim();
            }
            catch { }
            return null;
        }

        // ───────────────────────── 安装包读取与校验 ─────────────────────────

        public static string ValidateManifest(ModManifest m)
        {
            if (m == null) return "manifest.json 为空";
            if (m.schema != 2) return "不支持的 manifest schema（需要 2，实际 " + m.schema + "）";
            if (string.IsNullOrWhiteSpace(m.id) || !Regex.IsMatch(m.id, @"^[a-z0-9][a-z0-9._-]{1,63}$")) return "manifest.id 不合法（只能是小写字母/数字/._-）";
            if (string.IsNullOrWhiteSpace(m.name)) return "manifest.name 不能为空";
            if (string.IsNullOrWhiteSpace(m.version)) return "manifest.version 不能为空";
            if (m.kind != "runtime" && m.kind != "mod" && m.kind != "tool") return "manifest.kind 必须是 runtime / mod / tool";
            if (m.target != "game" && m.target != "tool") return "manifest.target 必须是 game / tool";
            if (m.kind == "tool") { if (m.target != "tool") return "kind=tool 时 target 必须是 tool"; }
            else { if (m.target != "game") return "kind=" + m.kind + " 时 target 必须是 game"; }
            if (m.files == null || m.files.Count == 0) return "manifest.files 不能为空";
            foreach (var f in m.files)
            {
                if (f == null || string.IsNullOrWhiteSpace(f.src) || string.IsNullOrWhiteSpace(f.dst)) return "manifest.files 里有空的 src / dst";
                if (!IsSafeRelative(f.src)) return "manifest.files.src 路径不合法：" + f.src;
                if (!IsSafeRelative(f.dst)) return "manifest.files.dst 路径不合法：" + f.dst;
                if (m.target == "game" && !IsGameAllowedDst(f.dst)) return "目标路径不在允许范围（安装器禁止写入游戏本体文件）：" + f.dst;
            }
            foreach (var d in (m.directories ?? new List<string>()))
            {
                if (string.IsNullOrWhiteSpace(d) || !IsSafeRelative(d)) return "manifest.directories 路径不合法：" + d;
                if (m.target == "game" && !IsGameAllowedDst(d.Replace('\\', '/').TrimEnd('/') + "/x")) return "manifest.directories 超出允许范围：" + d;
            }
            foreach (var c in (m.uninstallCleanup ?? new List<string>()))
            {
                if (string.IsNullOrWhiteSpace(c)) return "manifest.uninstallCleanup 里有空路径";
                string n = c.Replace('\\', '/');
                if (IsCleanupRootPattern(n)) continue;
                if (!IsSafeRelative(c)) return "manifest.uninstallCleanup 路径不合法：" + c;
                if (!IsCleanupPrefixAllowed(n)) return "uninstallCleanup 不在档案允许清理的目录前缀内：" + c;
            }
            foreach (var r in (m.requires ?? new List<string>()))
            {
                if (string.IsNullOrWhiteSpace(r) || !Regex.IsMatch(r, @"^[a-z0-9][a-z0-9._-]{1,63}$")) return "manifest.requires 里的 id 不合法：" + r;
            }
            return null;
        }

        public static bool IsSafeRelative(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return false;
            string q = p.Replace('\\', '/');
            if (q.StartsWith("/")) return false;
            if (q.Contains(":")) return false;
            foreach (var seg in q.Split('/'))
            {
                if (seg.Length == 0 || seg == "." || seg == "..") return false;
                if (seg.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            }
            return true;
        }

        public static bool IsGameAllowedDst(string dst)
        {
            string q = dst.Replace('\\', '/').TrimStart('/');
            if (P.allowedFiles.Any(x => string.Equals(x, q, StringComparison.OrdinalIgnoreCase))) return true;
            if (P.overlayFiles.Any(x => string.Equals(x, q, StringComparison.OrdinalIgnoreCase))) return true;
            foreach (var d in P.allowedDirs)
            {
                string dd = d.Replace('\\', '/').TrimEnd('/') + "/";
                if (q.StartsWith(dd, StringComparison.OrdinalIgnoreCase) && q.Length > dd.Length) return true;
            }
            return false;
        }

        public static bool IsCleanupPrefixAllowed(string norm)
        {
            foreach (var prefix in P.cleanupPrefixes)
            {
                string pp = prefix.Replace('\\', '/').TrimEnd('/') + "/";
                if (norm.StartsWith(pp, StringComparison.OrdinalIgnoreCase) && norm.Length > pp.Length) return true;
            }
            return false;
        }

        public static bool IsCleanupRootPattern(string norm)
        {
            if (string.IsNullOrWhiteSpace(norm)) return false;
            foreach (var pat in P.cleanupRootPatterns)
            {
                if (!string.IsNullOrWhiteSpace(pat) && string.Equals(norm, pat, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static bool IsOverlayFile(string rel)
        {
            string q = rel.Replace('\\', '/').TrimStart('/');
            return P.overlayFiles.Any(x => string.Equals(x, q, StringComparison.OrdinalIgnoreCase));
        }

        public static PackageInfo ReadPackage(string zipPath)
        {
            var pi = new PackageInfo { ZipPath = zipPath, ZipName = Path.GetFileName(zipPath) };
            try
            {
                using (var za = ZipFile.OpenRead(zipPath))
                {
                    var me = za.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/'), "manifest.json", StringComparison.OrdinalIgnoreCase));
                    if (me == null) throw new Exception("压缩包根目录缺少 manifest.json（不是本安装器能识别的安装包）");
                    string json;
                    using (var sr = new StreamReader(me.Open(), Encoding.UTF8)) json = sr.ReadToEnd();
                    var m = JsonSerializer.Deserialize<ModManifest>(json, JsonOpt);
                    string err = ValidateManifest(m);
                    if (err != null) throw new Exception("manifest.json 无效：" + err);
                    foreach (var f in m.files)
                    {
                        string src = f.src.Replace('\\', '/');
                        if (!za.Entries.Any(e => string.Equals(e.FullName.Replace('\\', '/'), src, StringComparison.OrdinalIgnoreCase)))
                            throw new Exception("压缩包里缺少 manifest 里声明的文件：" + f.src);
                    }
                    pi.Manifest = m;
                }
            }
            catch (Exception ex)
            {
                pi.ReadError = ex.Message;
                if (pi.Manifest == null) pi.Manifest = new ModManifest { id = "", name = Path.GetFileNameWithoutExtension(zipPath), version = "—" };
            }
            return pi;
        }

        public static int KindOrder(string kind)
        {
            switch (kind) { case "runtime": return 0; case "mod": return 1; case "tool": return 2; default: return 9; }
        }

        public static List<PackageInfo> ScanLibrary()
        {
            if (!Directory.Exists(ModLibDir)) Directory.CreateDirectory(ModLibDir);
            var state = LoadState();
            var list = new List<PackageInfo>();
            foreach (var zip in Directory.GetFiles(ModLibDir, "*.zip").OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            {
                var pi = ReadPackage(zip);
                if (pi.ReadError != null) { pi.StatusText = "✘ 无效安装包"; pi.StatusOk = false; list.Add(pi); continue; }
                Decorate(pi, state);
                list.Add(pi);
            }
            return list.OrderBy(p => KindOrder(p.Manifest != null ? p.Manifest.kind : null))
                       .ThenBy(p => p.ZipName, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void Decorate(PackageInfo pi, InstallerState state)
        {
            var m = pi.Manifest;
            var rec = state.packages.FirstOrDefault(p => string.Equals(p.id, m.id, StringComparison.OrdinalIgnoreCase));
            if (rec == null)
            {
                pi.Installed = false; pi.StatusText = "未安装"; pi.StatusOk = false; return;
            }
            pi.Installed = true;
            pi.InstalledVersion = rec.version;
            pi.UpdateAvailable = !string.Equals(rec.version, m.version, StringComparison.OrdinalIgnoreCase);
            bool allExist = rec.files != null && rec.files.Count > 0 && rec.files.All(f => File.Exists(Path.Combine(rec.installDir ?? "", f.rel)));
            pi.FilesIntact = allExist;
            if (!allExist) { pi.StatusText = "⚠ 文件不完整"; pi.StatusOk = false; }
            else if (pi.UpdateAvailable) { pi.StatusText = "已装 v" + rec.version + "（可更新）"; pi.StatusOk = true; }
            else { pi.StatusText = "✔ 已安装"; pi.StatusOk = true; }
        }

        public static string ImportZipToLibrary(string zipPath)
        {
            if (!Directory.Exists(ModLibDir)) Directory.CreateDirectory(ModLibDir);
            string dst = Path.Combine(ModLibDir, Path.GetFileName(zipPath));
            if (!string.Equals(Path.GetFullPath(zipPath), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
                File.Copy(zipPath, dst, true);
            return dst;
        }

        // ───────────────────────── 安装 / 卸载 ─────────────────────────

        private static OpResult Fail(OpResult r, string msg) { r.Ok = false; r.Message = msg; return r; }

        public static OpResult Install(PackageInfo pkg, InstallerConfig cfg)
        {
            var res = new OpResult();
            if (pkg == null) return Fail(res, "未选择安装包");
            if (!string.IsNullOrEmpty(pkg.ReadError)) return Fail(res, "安装包无效：" + pkg.ReadError);
            var m = pkg.Manifest;

            string root;
            if (m.target == "game")
            {
                root = cfg != null ? cfg.gameDir : null;
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return Fail(res, "未找到游戏目录，请先在上方指定游戏目录");
                if (!File.Exists(Path.Combine(root, P.gameExe))) return Fail(res, "游戏目录不正确（里面没有 " + P.gameExe + "）");
                if (IsProcessRunning(P.gameProcess)) return Fail(res, "游戏正在运行，请先关闭游戏再安装");
            }
            else
            {
                root = cfg != null ? cfg.toolDir : null;
                if (string.IsNullOrWhiteSpace(root)) return Fail(res, "未设置" + P.toolName + "目录");
                root = Environment.ExpandEnvironmentVariables(root.Trim());
                if (IsProcessRunning(P.toolProcess)) return Fail(res, P.toolName + "（" + P.toolExe + "）正在运行，请先关闭再安装");
                try { Directory.CreateDirectory(root); } catch (Exception ex) { return Fail(res, "无法创建" + P.toolName + "目录：" + ex.Message); }
            }
            root = Path.GetFullPath(root);

            var state = LoadState();
            foreach (var req in (m.requires ?? new List<string>()))
            {
                if (!state.packages.Any(p => string.Equals(p.id, req, StringComparison.OrdinalIgnoreCase)))
                {
                    var dep = ScanLibrary().FirstOrDefault(p => p.ReadError == null && string.Equals(p.Manifest.id, req, StringComparison.OrdinalIgnoreCase));
                    string dn = dep != null ? "「" + dep.Manifest.name + "」" : req;
                    return Fail(res, "缺少前置安装包：请先安装 " + dn);
                }
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string backupDir = Path.Combine(BackupRoot, stamp, m.id);
            string staging = Path.Combine(DataDir, "_staging_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                // ① 先把包内文件解到暂存区并算哈希（这一步不动目标目录，任何错误都不会留下半截安装）
                var staged = new List<Tuple<ManifestFile, string, string, long>>();
                using (var za = ZipFile.OpenRead(pkg.ZipPath))
                {
                    int idx = 0;
                    foreach (var f in m.files)
                    {
                        string src = f.src.Replace('\\', '/');
                        var ze = za.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/'), src, StringComparison.OrdinalIgnoreCase));
                        if (ze == null) return Fail(res, "压缩包缺少文件：" + f.src);
                        string tmp = Path.Combine(staging, (idx++) + ".bin");
                        using (var s = ze.Open())
                        using (var fs = File.Create(tmp)) s.CopyTo(fs);
                        staged.Add(Tuple.Create(f, tmp, Sha256File(tmp), new FileInfo(tmp).Length));
                    }
                }

                var created = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                // ①b 建立安装包里声明要顺带创建的目录
                if (m.directories != null)
                {
                    string rootPrefix0 = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    foreach (var d in m.directories)
                    {
                        string dAbs = Path.GetFullPath(Path.Combine(root, d.Replace('/', Path.DirectorySeparatorChar)));
                        if (!dAbs.StartsWith(rootPrefix0, StringComparison.OrdinalIgnoreCase)) return Fail(res, "目录路径越界：" + d);
                        EnsureDir(root, dAbs, created);
                    }
                }
                // ② 逐个提交到目标目录（已有同名且内容不同的文件先备份）
                var old = state.packages.FirstOrDefault(p => string.Equals(p.id, m.id, StringComparison.OrdinalIgnoreCase));
                var rec = new InstalledPackage
                {
                    id = m.id, name = m.name, version = m.version, kind = m.kind, target = m.target,
                    zipName = pkg.ZipName, installedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    installDir = root,
                    requires = m.requires ?? new List<string>(),
                    uninstallCleanup = m.uninstallCleanup ?? new List<string>(),
                    files = new List<InstalledFile>(),
                    createdDirs = new List<string>()
                };
                string rootPrefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

                foreach (var t in staged)
                {
                    string rel = t.Item1.dst.Replace('\\', '/');
                    string dst = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
                    if (!dst.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) return Fail(res, "目标路径越界：" + rel);
                    EnsureDir(root, Path.GetDirectoryName(dst), created);

                    string backup = null;
                    bool same = false;
                    if (File.Exists(dst))
                    {
                        string existHash = Sha256File(dst);
                        if (string.Equals(existHash, t.Item3, StringComparison.OrdinalIgnoreCase)) same = true;
                        else
                        {
                            string bk = Path.Combine(backupDir, rel.Replace('/', Path.DirectorySeparatorChar));
                            Directory.CreateDirectory(Path.GetDirectoryName(bk));
                            File.Copy(dst, bk, true);
                            backup = bk;
                            res.Details.Add("已备份原有文件：" + rel);
                        }
                    }
                    if (!same)
                    {
                        string tmpDst = dst + ".installing";
                        File.Copy(t.Item2, tmpDst, true);
                        File.Move(tmpDst, dst, true);
                    }
                    rec.files.Add(new InstalledFile { rel = rel, sha256 = t.Item3, size = t.Item4, backup = backup });
                }

                // ③ 更新场景：旧版本多出来的文件清掉（只删哈希一致的）
                if (old != null)
                {
                    var newSet = new HashSet<string>(rec.files.Select(x => x.rel), StringComparer.OrdinalIgnoreCase);
                    foreach (var of in (old.files ?? new List<InstalledFile>()))
                    {
                        if (newSet.Contains(of.rel)) continue;
                        try
                        {
                            string abs = Path.Combine(old.installDir ?? root, of.rel);
                            if (File.Exists(abs))
                            {
                                if (string.Equals(Sha256File(abs), of.sha256, StringComparison.OrdinalIgnoreCase)) { File.Delete(abs); res.Details.Add("已移除旧版本残留：" + of.rel); }
                                else res.Warnings.Add("旧版本文件与记录不一致，未删除：" + of.rel);
                            }
                        }
                        catch (Exception ex) { res.Warnings.Add("旧版本残留未清理：" + of.rel + "（" + ex.Message + "）"); }
                    }
                    state.packages.Remove(old);
                }

                rec.createdDirs = created.ToList();
                state.packages.Add(rec);
                SaveState(state);

                res.Ok = true;
                res.Message = "✔ 已安装「" + m.name + "」v" + m.version + "（" + rec.files.Count + " 个文件）";

                if (m.syncSharedDir && m.target == "tool" && cfg != null && !string.IsNullOrEmpty(cfg.gameDir))
                {
                    string note;
                    SyncSharedDir(cfg.gameDir, root, out note);
                    if (!string.IsNullOrEmpty(note)) res.Details.Add(note);
                }
                Log("[安装] " + m.name + " v" + m.version + " → " + root + "（" + rec.files.Count + " 个文件）");
                return res;
            }
            catch (Exception ex)
            {
                return Fail(res, "安装失败：" + ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
            }
        }

        public static OpResult Uninstall(string id, InstallerConfig cfg)
        {
            var res = new OpResult();
            var state = LoadState();
            var rec = state.packages.FirstOrDefault(p => string.Equals(p.id, id, StringComparison.OrdinalIgnoreCase));
            if (rec == null) return Fail(res, "该安装包当前未安装");

            var deps = state.packages.Where(p => !string.Equals(p.id, id, StringComparison.OrdinalIgnoreCase)
                                              && p.requires != null
                                              && p.requires.Any(r => string.Equals(r, id, StringComparison.OrdinalIgnoreCase))).ToList();
            if (deps.Count > 0) return Fail(res, "以下安装包依赖它，请先卸载：" + string.Join("、", deps.Select(d => d.name)));

            bool gameTarget = rec.target == "game";
            if (gameTarget && IsProcessRunning(P.gameProcess)) return Fail(res, "游戏正在运行，请先关闭游戏再卸载");
            if (!gameTarget && IsProcessRunning(P.toolProcess)) return Fail(res, P.toolName + "（" + P.toolExe + "）正在运行，请先关闭再卸载");

            string root = rec.installDir;
            if (string.IsNullOrWhiteSpace(root)) return Fail(res, "安装记录里缺少安装目录");
            try
            {
                int removed = 0, skipped = 0, restored = 0;
                foreach (var f in (rec.files ?? new List<InstalledFile>()).AsEnumerable().Reverse())
                {
                    string abs = Path.Combine(root, f.rel);
                    if (!File.Exists(abs)) { res.Details.Add("已不存在：" + f.rel); continue; }
                    string h = Sha256File(abs);
                    if (!string.Equals(h, f.sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        res.Warnings.Add("文件与安装时不一致，出于安全跳过不删：" + f.rel);
                        skipped++;
                        continue;
                    }
                    if (!string.IsNullOrEmpty(f.backup) && File.Exists(f.backup))
                    {
                        File.Copy(f.backup, abs, true);
                        restored++;
                        res.Details.Add("已恢复安装前原文件：" + f.rel);
                    }
                    else
                    {
                        File.Delete(abs);
                        removed++;
                    }
                }

                foreach (var d in (rec.createdDirs ?? new List<string>()).OrderByDescending(x => x.Length))
                {
                    try
                    {
                        string abs = Path.Combine(root, d);
                        if (Directory.Exists(abs) && !Directory.EnumerateFileSystemEntries(abs).Any()) Directory.Delete(abs);
                    }
                    catch { }
                }

                if (rec.uninstallCleanup != null && rec.uninstallCleanup.Count > 0 && Directory.Exists(root))
                {
                    bool pluginsOccupied = false;
                    if (!string.IsNullOrWhiteSpace(P.pluginsDirRel))
                    {
                        string pluginsDir = Path.Combine(root, P.pluginsDirRel.Replace('/', Path.DirectorySeparatorChar));
                        pluginsOccupied = Directory.Exists(pluginsDir) && Directory.EnumerateFiles(pluginsDir, "*", SearchOption.AllDirectories).Any();
                    }
                    if (pluginsOccupied) res.Warnings.Add(P.pluginsDirRel + " 里仍有其它插件，已保留运行环境生成文件");
                    else
                    {
                        foreach (var rel in rec.uninstallCleanup)
                        {
                            try
                            {
                                string norm = rel.Replace('\\', '/');
                                if (norm.Contains("*"))
                                {
                                    if (!IsCleanupRootPattern(norm)) continue;
                                    foreach (var p in Directory.GetFiles(root, norm)) { File.Delete(p); res.Details.Add("已清理运行期生成文件：" + Path.GetFileName(p)); }
                                    continue;
                                }
                                if (!IsCleanupPrefixAllowed(norm)) continue;
                                string abs = Path.GetFullPath(Path.Combine(root, norm.Replace('/', Path.DirectorySeparatorChar)));
                                string rootPrefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                                if (!abs.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                                if (Directory.Exists(abs))
                                {
                                    int cnt = Directory.GetFiles(abs, "*", SearchOption.AllDirectories).Length;
                                    Directory.Delete(abs, true);
                                    res.Details.Add("已清理运行期生成目录：" + norm + "（" + cnt + " 个文件）");
                                }
                                else if (File.Exists(abs)) { File.Delete(abs); res.Details.Add("已清理运行期生成文件：" + norm); }
                            }
                            catch (Exception ex) { res.Warnings.Add("清理未完成：" + rel + "（" + ex.Message + "）"); }
                        }
                        foreach (var prefix in P.cleanupPrefixes)
                        {
                            try
                            {
                                string top = Path.Combine(root, prefix.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));
                                if (Directory.Exists(top) && !Directory.EnumerateFileSystemEntries(top).Any()) Directory.Delete(top);
                            }
                            catch { }
                        }
                    }
                }

                state.packages.Remove(rec);
                SaveState(state);
                res.Ok = true;
                res.Message = "✔ 已卸载「" + rec.name + "」：删除 " + removed + " 个文件"
                            + (restored > 0 ? "，恢复原文件 " + restored + " 个" : "")
                            + (skipped > 0 ? "，跳过 " + skipped + " 个（已改动）" : "");
                Log("[卸载] " + rec.name + " v" + rec.version + " ← " + root + "：" + res.Message);
                return res;
            }
            catch (Exception ex)
            {
                return Fail(res, "卸载失败：" + ex.Message);
            }
        }

        /// <summary>把插件配置里的 SharedDir 同步为工具目录（需要档案里配置 pluginCfgRel）</summary>
        public static void SyncSharedDir(string gameDir, string toolDir, out string note)
        {
            note = null;
            if (string.IsNullOrWhiteSpace(P.pluginCfgRel))
            {
                note = "档案未配置 pluginCfgRel，跳过 SharedDir 同步";
                return;
            }
            if (string.IsNullOrWhiteSpace(gameDir)) return;
            if (!string.IsNullOrWhiteSpace(P.runtimeMarkerRel) && !File.Exists(Path.Combine(gameDir, P.runtimeMarkerRel)))
            {
                note = "未检测到" + P.runtimeLabel + "，暂未同步插件配置 SharedDir（请先装运行环境，再重新安装本配套工具）";
                return;
            }
            string cfgPath = Path.Combine(gameDir, P.pluginCfgRel);
            string dir = Path.GetFullPath(toolDir);
            try
            {
                if (File.Exists(cfgPath))
                {
                    string text = File.ReadAllText(cfgPath, Encoding.UTF8);
                    var rx = new Regex(@"(?m)^SharedDir\s*=.*$");
                    if (rx.IsMatch(text))
                    {
                        var mm = rx.Match(text);
                        string cur = mm.Value.Substring(mm.Value.IndexOf('=') + 1).Trim();
                        if (string.Equals(cur, dir, StringComparison.OrdinalIgnoreCase)) { note = "插件配置 SharedDir 已是：" + dir; return; }
                        string bkDir = Path.Combine(BackupRoot, "配置备份_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                        Directory.CreateDirectory(bkDir);
                        File.Copy(cfgPath, Path.Combine(bkDir, Path.GetFileName(cfgPath)), true);
                        text = rx.Replace(text, m => "SharedDir = " + dir);
                        File.WriteAllText(cfgPath, text, new UTF8Encoding(false));
                        note = "已同步插件配置 SharedDir = " + dir + "（原配置已备份到 备份\\配置备份_…）";
                    }
                    else
                    {
                        if (Regex.IsMatch(text, @"(?m)^\[General\]\s*$"))
                            text = Regex.Replace(text, @"(?m)^\[General\]\s*$", m => "[General]\r\nSharedDir = " + dir);
                        else
                            text = text.TrimEnd() + "\r\n\r\n[General]\r\nSharedDir = " + dir + "\r\n";
                        File.WriteAllText(cfgPath, text, new UTF8Encoding(false));
                        note = "已写入插件配置 SharedDir = " + dir;
                    }
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cfgPath));
                    string text = "[General]\r\nSharedDir = " + dir + "\r\n";
                    File.WriteAllText(cfgPath, text, new UTF8Encoding(false));
                    note = "已写入插件配置 SharedDir = " + dir;
                }
            }
            catch (Exception ex) { note = "同步插件配置 SharedDir 失败：" + ex.Message; }
        }

        // ───────────────────────── 工具方法 ─────────────────────────

        private static void EnsureDir(string root, string dir, HashSet<string> created)
        {
            if (string.IsNullOrEmpty(dir)) return;
            string full = Path.GetFullPath(dir);
            string rootPrefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) return;
            var missing = new Stack<string>();
            string cur = full;
            while (!Directory.Exists(cur) && cur.Length > root.Length)
            {
                missing.Push(cur);
                cur = Path.GetDirectoryName(cur);
                if (string.IsNullOrEmpty(cur)) break;
            }
            Directory.CreateDirectory(full);
            while (missing.Count > 0)
            {
                string c = missing.Pop();
                string rel = c.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/');
                created.Add(rel);
            }
        }

        public static string Sha256File(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                byte[] h = sha.ComputeHash(fs);
                var sb = new StringBuilder(h.Length * 2);
                foreach (var b in h) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }

        public static string Sha256Text(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
                var sb = new StringBuilder(h.Length * 2);
                foreach (var b in h) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }
    }
}
