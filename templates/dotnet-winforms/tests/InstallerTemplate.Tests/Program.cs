using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace InstallerFirst.Tests
{
    internal static class Program
    {
        private static int _pass, _fail;
        private static string _root, _gameDir, _toolDir, _dataDir;

        private static int Main()
        {
            try
            {
                NewSandbox();
                TestManifestValidation();
                TestInstallUninstallFlow();
                TestUpdateRemovesOldFiles();
                TestOverlayRestore();
                TestTamperSkip();
                Console.WriteLine("PASS=" + _pass + " FAIL=" + _fail);
                return _fail == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("UNEXPECTED=" + ex);
                return 2;
            }
        }

        private static void NewSandbox()
        {
            _root = Path.Combine(Path.GetTempPath(), "installer_first_tpl_" + Guid.NewGuid().ToString("N"));
            _gameDir = Path.Combine(_root, "game");
            _toolDir = Path.Combine(_root, "tool");
            _dataDir = Path.Combine(_root, "data");
            Directory.CreateDirectory(_gameDir);
            Directory.CreateDirectory(_toolDir);
            File.WriteAllText(Path.Combine(_gameDir, "Game.exe"), "GAME-EXE-ORIGINAL");
            Directory.CreateDirectory(Path.Combine(_gameDir, "data"));
            File.WriteAllText(Path.Combine(_gameDir, "data", "config.ini"), "ORIG-INI");

            var profile = new GameProfile
            {
                installerName = "测试安装器",
                gameName = "Test Game",
                gameExe = "Game.exe",
                gameProcess = "GameProcess_NeverRunning_X",
                toolName = "配套窗口",
                toolExe = "Tool.exe",
                toolProcess = "ToolProcess_NeverRunning_X",
                allowedDirs = new List<string> { "BepInEx/", "dotnet/" },
                allowedFiles = new List<string> { "winhttp.dll", "doorstop_config.ini" },
                overlayFiles = new List<string> { "data/config.ini" },
                cleanupPrefixes = new List<string> { "BepInEx/" },
                cleanupRootPatterns = new List<string> { "preloader_*.log" },
                pluginsDirRel = "BepInEx/plugins",
                pluginCfgRel = "BepInEx\\config\\sample.mod.cfg",
                runtimeMarkerRel = "BepInEx/core/runtime.dll",
                runtimeLabel = "BepInEx 运行环境",
                defaultToolDir = _toolDir,
                installerDataFallback = "TestInstaller"
            };
            profile.NormalizeAndValidate();
            Directory.CreateDirectory(_dataDir);
            InstallerCore.Init(_dataDir, profile);
        }

        private static void Check(bool cond, string name)
        {
            if (cond) { _pass++; Console.WriteLine("PASS " + name); }
            else { _fail++; Console.WriteLine("FAIL " + name); }
        }

        private static string LibDir { get { return Path.Combine(_dataDir, "Mod库"); } }

        private static string MakeZip(string fileName, string id, string name, string version, string kind, string target,
            Dictionary<string, string> files, string[] requires = null, string[] cleanup = null,
            bool syncSharedDir = false, string defaultToolDir = null)
        {
            Directory.CreateDirectory(LibDir);
            string zipPath = Path.Combine(LibDir, fileName);
            var manifestFiles = files.Keys.Select(k => new { src = k, dst = k.Substring("payload/".Length) }).ToArray();
            var manifest = new
            {
                schema = 2,
                id,
                name,
                version,
                author = "tests",
                description = "test package",
                kind,
                target,
                requires = requires ?? new string[0],
                files = manifestFiles,
                uninstallCleanup = cleanup ?? new string[0],
                defaultToolDir,
                syncSharedDir
            };
            string json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
            if (File.Exists(zipPath)) File.Delete(zipPath);
            using (var fs = File.Create(zipPath))
            using (var za = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var me = za.CreateEntry("manifest.json");
                using (var s = me.Open()) { var b = Encoding.UTF8.GetBytes(json); s.Write(b, 0, b.Length); }
                foreach (var kv in files)
                {
                    var e = za.CreateEntry(kv.Key);
                    using (var s = e.Open()) { var b = Encoding.UTF8.GetBytes(kv.Value); s.Write(b, 0, b.Length); }
                }
            }
            return zipPath;
        }

        private static InstallerConfig Cfg()
        {
            return new InstallerConfig { gameDir = _gameDir, toolDir = _toolDir };
        }

        private static void TestManifestValidation()
        {
            var badSrc = new ModManifest { schema = 2, id = "bad.src", name = "x", version = "1", kind = "mod", target = "game",
                files = new List<ManifestFile> { new ManifestFile { src = "payload/../x.dll", dst = "BepInEx/plugins/x.dll" } } };
            Check(InstallerCore.ValidateManifest(badSrc) != null, "拒绝不安全 src（..）");

            var badDst = new ModManifest { schema = 2, id = "bad.dst", name = "x", version = "1", kind = "mod", target = "game",
                files = new List<ManifestFile> { new ManifestFile { src = "payload/x.dll", dst = "Game.exe" } } };
            Check(InstallerCore.ValidateManifest(badDst) != null, "拒绝写入游戏本体文件");

            var badEscape = new ModManifest { schema = 2, id = "bad.esc", name = "x", version = "1", kind = "mod", target = "game",
                files = new List<ManifestFile> { new ManifestFile { src = "payload/x.dll", dst = "BepInEx/../../x.dll" } } };
            Check(InstallerCore.ValidateManifest(badEscape) != null, "拒绝目标路径越界");

            var badCleanup = new ModManifest { schema = 2, id = "bad.clean", name = "x", version = "1", kind = "runtime", target = "game",
                files = new List<ManifestFile> { new ManifestFile { src = "payload/x.dll", dst = "BepInEx/x.dll" } },
                uninstallCleanup = new List<string> { "data/config.ini" } };
            Check(InstallerCore.ValidateManifest(badCleanup) != null, "拒绝清理白名单外文件");

            var okOverlay = new ModManifest { schema = 2, id = "ok.overlay", name = "x", version = "1", kind = "mod", target = "game",
                files = new List<ManifestFile> { new ManifestFile { src = "payload/config.ini", dst = "data/config.ini" } } };
            Check(InstallerCore.ValidateManifest(okOverlay) == null, "允许覆盖模式文件");

            var okCleanup = new ModManifest { schema = 2, id = "ok.clean", name = "x", version = "1", kind = "runtime", target = "game",
                files = new List<ManifestFile> { new ManifestFile { src = "payload/x.dll", dst = "BepInEx/x.dll" } },
                uninstallCleanup = new List<string> { "preloader_*.log", "BepInEx/cache" } };
            Check(InstallerCore.ValidateManifest(okCleanup) == null, "允许档案内的清理白名单");
        }

        private static void TestInstallUninstallFlow()
        {
            MakeZip("01_runtime.zip", "runtime.test", "运行环境", "1.0.0", "runtime", "game",
                new Dictionary<string, string>
                {
                    { "payload/BepInEx/core/runtime.dll", "RUNTIME" },
                    { "payload/BepInEx/config/sample.mod.cfg", "[General]\r\nSharedDir = old\r\n" }
                },
                cleanup: new[] { "BepInEx/cache", "preloader_*.log" });
            MakeZip("02_mod_alpha.zip", "mod.alpha", "Alpha", "1.0.0", "mod", "game",
                new Dictionary<string, string> { { "payload/BepInEx/plugins/Alpha.dll", "ALPHA" } },
                requires: new[] { "runtime.test" });
            MakeZip("03_mod_beta.zip", "mod.beta", "Beta", "1.0.0", "mod", "game",
                new Dictionary<string, string> { { "payload/BepInEx/plugins/Beta.dll", "BETA" } },
                requires: new[] { "runtime.test" });
            MakeZip("04_tool.zip", "tool.ui", "配套窗口", "1.0.0", "tool", "tool",
                new Dictionary<string, string> { { "payload/Tool.exe", "TOOL" } },
                syncSharedDir: true, defaultToolDir: _toolDir);

            var lib = InstallerCore.ScanLibrary();
            Check(lib.Count == 4 && lib[0].Manifest.kind == "runtime" && lib[3].Manifest.kind == "tool", "扫描排序：运行环境 → Mod → 配套工具");
            var runtime = lib.First(p => p.Manifest.id == "runtime.test");
            var alpha = lib.First(p => p.Manifest.id == "mod.alpha");
            var beta = lib.First(p => p.Manifest.id == "mod.beta");
            var tool = lib.First(p => p.Manifest.id == "tool.ui");

            var r0 = InstallerCore.Install(alpha, Cfg());
            Check(!r0.Ok && r0.Message.Contains("缺少前置"), "缺前置时拒绝安装 Mod");

            var r1 = InstallerCore.Install(runtime, Cfg());
            Check(r1.Ok && File.Exists(Path.Combine(_gameDir, "BepInEx\\core\\runtime.dll")), "安装运行环境成功");

            var r2 = InstallerCore.Install(alpha, Cfg());
            Check(r2.Ok && File.Exists(Path.Combine(_gameDir, "BepInEx\\plugins\\Alpha.dll")), "安装 Mod 成功");

            var rDep = InstallerCore.Uninstall("runtime.test", Cfg());
            Check(!rDep.Ok && rDep.Message.Contains("依赖"), "被依赖时拒绝卸载运行环境");

            var rTool = InstallerCore.Install(tool, Cfg());
            string cfgText = File.ReadAllText(Path.Combine(_gameDir, "BepInEx\\config\\sample.mod.cfg"));
            Check(rTool.Ok && File.Exists(Path.Combine(_toolDir, "Tool.exe")), "安装配套工具成功");
            Check(cfgText.Contains("SharedDir = " + _toolDir), "安装工具后同步 SharedDir");

            var lib2 = InstallerCore.ScanLibrary();
            Check(lib2.First(p => p.Manifest.id == "mod.alpha").StatusText == "✔ 已安装", "安装后状态显示已安装");

            var rToolUn = InstallerCore.Uninstall("tool.ui", Cfg());
            Check(rToolUn.Ok && !File.Exists(Path.Combine(_toolDir, "Tool.exe")), "卸载配套工具成功");

            var rAlphaUn = InstallerCore.Uninstall("mod.alpha", Cfg());
            Check(rAlphaUn.Ok && !File.Exists(Path.Combine(_gameDir, "BepInEx\\plugins\\Alpha.dll")), "卸载 Mod 成功并删除文件");

            var rBetaIn = InstallerCore.Install(beta, Cfg());
            var rBetaUn = InstallerCore.Uninstall("mod.beta", Cfg());
            Check(rBetaIn.Ok && rBetaUn.Ok && !File.Exists(Path.Combine(_gameDir, "BepInEx\\plugins\\Beta.dll")), "安装并正常卸载 Beta");

            // 生成运行期文件，验证运行环境卸载清理
            Directory.CreateDirectory(Path.Combine(_gameDir, "BepInEx\\cache"));
            File.WriteAllText(Path.Combine(_gameDir, "BepInEx\\cache\\junk.bin"), "junk");
            File.WriteAllText(Path.Combine(_gameDir, "preloader_1.log"), "log");
            var rRunUn = InstallerCore.Uninstall("runtime.test", Cfg());
            Check(rRunUn.Ok, "卸载运行环境成功");
            Check(!File.Exists(Path.Combine(_gameDir, "BepInEx\\core\\runtime.dll")), "运行环境文件已删除");
            Check(!Directory.Exists(Path.Combine(_gameDir, "BepInEx\\cache")), "运行期生成目录已清理");
            Check(!File.Exists(Path.Combine(_gameDir, "preloader_1.log")), "preloader_*.log 已清理");
            Check(InstallerCore.Sha256File(Path.Combine(_gameDir, "Game.exe")) == InstallerCore.Sha256Text("GAME-EXE-ORIGINAL"), "游戏本体 exe 哈希未变");
        }

        private static void TestUpdateRemovesOldFiles()
        {
            MakeZip("02_mod_beta.zip", "mod.beta", "Beta", "1.0.0", "mod", "game",
                new Dictionary<string, string>
                {
                    { "payload/BepInEx/plugins/Beta.dll", "BETA-V1" },
                    { "payload/BepInEx/plugins/BetaOld.dll", "OLD" }
                });
            var p1 = InstallerCore.ScanLibrary().First(p => p.Manifest.id == "mod.beta");
            Check(InstallerCore.Install(p1, Cfg()).Ok, "安装 Beta v1（含旧文件）");

            MakeZip("02_mod_beta.zip", "mod.beta", "Beta", "2.0.0", "mod", "game",
                new Dictionary<string, string> { { "payload/BepInEx/plugins/Beta.dll", "BETA-V2" } });
            var p2 = InstallerCore.ScanLibrary().First(p => p.Manifest.id == "mod.beta");
            Check(p2.UpdateAvailable, "检测到 Beta 可更新");
            var ru = InstallerCore.Install(p2, Cfg());
            Check(ru.Ok, "更新 Beta v2 成功");
            Check(File.ReadAllText(Path.Combine(_gameDir, "BepInEx\\plugins\\Beta.dll")) == "BETA-V2", "Beta.dll 已更新为 v2");
            Check(!File.Exists(Path.Combine(_gameDir, "BepInEx\\plugins\\BetaOld.dll")), "更新后旧版本残留文件已删除");
            Check(InstallerCore.Uninstall("mod.beta", Cfg()).Ok, "卸载 Beta v2 成功");
        }

        private static void TestOverlayRestore()
        {
            MakeZip("05_overlay.zip", "mod.overlay", "覆盖模式", "1.0.0", "mod", "game",
                new Dictionary<string, string> { { "payload/data/config.ini", "MODDED-INI" } });
            var po = InstallerCore.ScanLibrary().First(p => p.Manifest.id == "mod.overlay");
            var ri = InstallerCore.Install(po, Cfg());
            string path = Path.Combine(_gameDir, "data\\config.ini");
            Check(ri.Ok && File.ReadAllText(path) == "MODDED-INI", "覆盖模式文件写入成功");
            var rUn = InstallerCore.Uninstall("mod.overlay", Cfg());
            Check(rUn.Ok && File.ReadAllText(path) == "ORIG-INI", "卸载覆盖模式文件后恢复原文件");
        }

        private static void TestTamperSkip()
        {
            MakeZip("06_tamper.zip", "mod.tamper", "防篡改", "1.0.0", "mod", "game",
                new Dictionary<string, string> { { "payload/BepInEx/plugins/Tamper.dll", "ORIGINAL" } });
            var pt = InstallerCore.ScanLibrary().First(p => p.Manifest.id == "mod.tamper");
            InstallerCore.Install(pt, Cfg());
            string f = Path.Combine(_gameDir, "BepInEx\\plugins\\Tamper.dll");
            File.WriteAllText(f, "CHANGED-BY-USER");
            var r = InstallerCore.Uninstall("mod.tamper", Cfg());
            Check(r.Ok && r.Warnings.Count > 0 && File.Exists(f), "文件被改动后卸载跳过不删并告警");
            File.Delete(f);
        }
    }
}
